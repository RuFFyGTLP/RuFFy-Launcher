import argparse
from contextlib import closing, contextmanager
from datetime import datetime, timezone
import json
import os
from pathlib import Path
import re
import sqlite3
import tempfile


HOME = Path(__file__).resolve().parent
PLATFORMS = ("gog", "epic", "xboxone", "origin", "uplay", "psn")
RELEASE_KEY = re.compile(r"[a-z0-9]+_[A-Za-z0-9._:-]{1,120}")
QUERY = """
select distinct r.releaseKey, l.isOwned, coalesce(p.isDlc,0),
 (select g.value from GamePieces g
  where g.releaseKey=r.releaseKey and g.gamePieceTypeId=20
  order by (g.userId=r.userId) desc, (g.languageId is null) desc limit 1)
 from LibraryReleases r join LicensedReleases l on l.libraryId=r.id
 join ReleaseProperties p on p.releaseKey=r.releaseKey
 left join UserReleaseProperties h on h.releaseKey=r.releaseKey and h.userId=r.userId
 where (p.isVisibleInLibrary=1 or p.isDlc=1) and coalesce(h.isHidden,0)=0
 and substr(r.releaseKey,1,instr(r.releaseKey,'_')-1) in ('gog','epic','xboxone','origin','uplay','psn')
"""


def empty_library():
    return {group: {} for group in PLATFORMS}


@contextmanager
def cache_lock(cache):
    lock_path = cache.with_suffix(cache.suffix + ".lock")
    with lock_path.open("a+b") as lock:
        lock.seek(0)
        if os.name == "nt":
            import msvcrt

            msvcrt.locking(lock.fileno(), msvcrt.LK_LOCK, 1)
        else:
            import fcntl

            fcntl.flock(lock, fcntl.LOCK_EX)
        try:
            yield
        finally:
            if os.name == "nt":
                lock.seek(0)
                msvcrt.locking(lock.fileno(), msvcrt.LK_UNLCK, 1)
            else:
                fcntl.flock(lock, fcntl.LOCK_UN)


def write_json(path, data):
    pending = None
    try:
        with tempfile.NamedTemporaryFile(
            dir=path.parent, prefix=path.name + ".", suffix=".tmp",
            mode="w", encoding="utf-8", delete=False,
        ) as file:
            pending = Path(file.name)
            json.dump(data, file, ensure_ascii=False)
            file.write("\n")
            file.flush()
            os.fsync(file.fileno())
        os.replace(pending, path)
    finally:
        if pending is not None:
            pending.unlink(missing_ok=True)


def load_previous(cache):
    games = empty_library()
    try:
        previous = json.loads(cache.read_text(encoding="utf-8-sig"))
    except FileNotFoundError:
        return games, {}, None
    for game in previous["games"]:
        group, key, title = game["group"], game["key"], game["title"]
        if (
            group not in games
            or not RELEASE_KEY.fullmatch(key)
            or not key.startswith(group + "_")
            or not isinstance(title, str)
        ):
            raise ValueError("La copia Galaxy contiene una ficha inválida.")
        games[group][key] = game
    cache_utc = previous.get("cacheUtc")
    successes = previous.get("sourceSuccessUtc")
    if successes is None:
        successes = {group: cache_utc for group in PLATFORMS if games[group]}
    if not isinstance(successes, dict):
        raise ValueError("La copia Galaxy contiene fechas de sincronización inválidas.")
    return games, successes, cache_utc


class ImportCancelled(Exception):
    pass


def ensure_running(cancel_file):
    if cancel_file is not None and cancel_file.exists():
        raise ImportCancelled()


def read_database(database, cancel_file=None):
    games = empty_library()
    rejected = {group: set() for group in PLATFORMS}
    # Una sola lectura SQLite conserva un snapshot y ve el WAL confirmado.
    # mode=ro evita crear o modificar la base principal.
    with closing(sqlite3.connect(database.as_uri() + "?mode=ro", uri=True, timeout=5)) as connection:
        if cancel_file is not None:
            connection.set_progress_handler(lambda: int(cancel_file.exists()), 2500)
        for key, owned, dlc, blob in connection.execute(QUERY):
            ensure_running(cancel_file)
            if owned != 1 or not isinstance(key, str):
                continue
            group = key.partition("_")[0]
            if group not in games:
                continue
            try:
                title = json.loads(blob)["title"].strip()
            except (TypeError, KeyError, ValueError, AttributeError):
                rejected[group].add(key)
                continue
            if not RELEASE_KEY.fullmatch(key) or not title or len(title) > 220:
                rejected[group].add(key)
                continue
            game = {"key": key, "group": group, "title": title}
            if dlc == 1 or games[group].get(key, {}).get("contentKind") == "dlc":
                game["contentKind"] = "dlc"
            games[group][key] = game
    return games, rejected


def synchronize(database, cache, report, cancel_file=None):
    old, successes, cache_utc = empty_library(), {}, None
    now = datetime.now(timezone.utc).isoformat()
    result = {"version": 1, "attemptUtc": now, "status": "error", "sources": {}}
    try:
        ensure_running(cancel_file)
        old, successes, cache_utc = load_previous(cache)
        fresh, rejected = read_database(database, cancel_file)
        if not any(fresh.values()):
            raise ValueError("Galaxy no devuelve fichas válidas. Se conserva la última copia.")

        updated = dict(successes)
        for group in PLATFORMS:
            ensure_running(cancel_file)
            results = fresh[group]
            missed = (rejected[group] & old[group].keys()) - results.keys()
            source = {"status": "empty", "lastSuccessUtc": successes.get(group)}
            only_addons = bool(results) and all(game.get("contentKind") == "dlc" for game in results.values())
            missing_games = {
                key: game for key, game in old[group].items()
                if key not in results and game.get("contentKind") != "dlc"
            } if only_addons else {}
            if not results and old[group]:
                fresh[group] = old[group]
                source.update(status="stale", message="Galaxy no devolvió fichas para esta plataforma.")
            elif missing_games:
                results.update(missing_games)
                source.update(status="stale", message="Galaxy solo devolvió complementos. Conservamos las fichas anteriores.")
            elif missed or (not results and rejected[group]):
                results.update({key: old[group][key] for key in missed})
                source.update(status="stale", message="Galaxy devolvió fichas sin metadatos válidos.")
            elif results:
                source.update(status="current", lastSuccessUtc=now)
                updated[group] = now
            source["count"] = len(fresh[group])
            result["sources"][group] = source

        changed = any(source["status"] == "current" for source in result["sources"].values())
        games = [game for entries in fresh.values() for game in entries.values()]
        ensure_running(cancel_file)
        if changed or fresh != old:
            write_json(cache, {
                "cacheUtc": now if changed else cache_utc,
                "sourceSuccessUtc": updated,
                "games": sorted(games, key=lambda game: game["key"]),
            })
        result["status"] = (
            "partial" if any(source["status"] == "stale" for source in result["sources"].values())
            else "ok"
        )
    except (OSError, sqlite3.Error, ValueError, KeyError, TypeError, AttributeError) as error:
        ensure_running(cancel_file)
        result["message"] = str(error)
        result["sources"] = {
            group: {
                "status": "stale" if old[group] else "error",
                "count": len(old[group]),
                "lastSuccessUtc": successes.get(group),
                "message": str(error),
            }
            for group in PLATFORMS
        }
    write_json(report, result)
    return result


def main():
    parser = argparse.ArgumentParser(description="Importar bibliotecas locales desde GOG Galaxy.")
    default_database = (
        Path(os.environ.get("ProgramData", r"C:\ProgramData"))
        / "GOG.com" / "Galaxy" / "storage" / "galaxy-2.0.db"
    )
    parser.add_argument("--database", type=Path, default=default_database)
    parser.add_argument("--cache", type=Path, default=HOME / "Galaxy-bibliotecas-locales.json")
    parser.add_argument("--status", type=Path)
    parser.add_argument("--cancel-file", type=Path)
    args = parser.parse_args()
    database = args.database.resolve()
    cache = args.cache.resolve()
    report_name = "Galaxy-sincronizacion.json"
    if cache.name != "Galaxy-bibliotecas-locales.json":
        report_name = cache.stem + "-sincronizacion.json"
    report = (args.status or cache.with_name(report_name)).resolve()
    lock = cache.with_suffix(cache.suffix + ".lock")
    if len({database, cache, report, lock}) != 4:
        parser.error("La base, la caché, el estado y el bloqueo necesitan rutas distintas.")
    try:
        with cache_lock(cache):
            result = synchronize(database, cache, report, args.cancel_file)
    except ImportCancelled:
        result = {"version": 1, "status": "cancelled", "message": "Actualización cancelada antes de guardar."}
    except OSError as error:
        result = {
            "version": 1,
            "attemptUtc": datetime.now(timezone.utc).isoformat(),
            "status": "error",
            "message": str(error),
            "sources": {},
        }
    print(json.dumps(result, ensure_ascii=True))
    return {"ok": 0, "partial": 2, "error": 1, "cancelled": 3}[result["status"]]


if __name__ == "__main__":
    raise SystemExit(main())
