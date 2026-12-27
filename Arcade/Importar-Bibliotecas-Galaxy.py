import argparse
from contextlib import closing, contextmanager
from datetime import datetime, timezone
import hashlib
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


RELATIONS_VERSION = 1
OWNED_QUERY = """
select distinct r.releaseKey, coalesce(p.isDlc,0) from LibraryReleases r
 join LicensedReleases l on l.libraryId=r.id
 left join ReleaseProperties p on p.releaseKey=r.releaseKey
 where l.isOwned=1
"""
PIECE_QUERY = """
select g.releaseKey, g.gamePieceTypeId, g.value from GamePieces g
 where g.gamePieceTypeId in (3,4,17) and g.releaseKey in
 (select r.releaseKey from LibraryReleases r join LicensedReleases l on l.libraryId=r.id where l.isOwned=1)
"""


def read_relations(connection, cancel_file=None):
    """Copias del mismo juego, juego base de cada DLC y año, solo entre las fichas propias."""
    owned = {key: dlc == 1 for key, dlc in connection.execute(OWNED_QUERY)
             if isinstance(key, str) and RELEASE_KEY.fullmatch(key)}
    parent = {key: key for key, dlc in owned.items() if not dlc}

    def root(key):
        while parent[key] != key:
            parent[key] = parent[parent[key]]
            key = parent[key]
        return key

    dlc = {key: None for key, extra in owned.items() if extra}
    year = {}
    for key, piece, blob in connection.execute(PIECE_QUERY):
        ensure_running(cancel_file)
        try:
            value = json.loads(blob)
        except (TypeError, ValueError):
            continue
        if not isinstance(value, dict) or key not in owned:
            continue
        if piece == 3 and key in parent:
            for other in value.get("releases") or []:
                if other in parent:
                    first, second = sorted((root(key), root(other)))
                    parent[second] = first
        elif piece == 4 and key in parent:
            for extra in value.get("dlcs") or []:
                if extra in dlc:
                    dlc[extra] = min(key, dlc[extra] or key)
        elif piece == 17 and isinstance(value.get("releaseDate"), (int, float)):
            try:
                released = datetime.fromtimestamp(value["releaseDate"], timezone.utc).year
            except (OverflowError, OSError, ValueError):
                continue
            if 1971 <= released <= 2100:
                year[key] = released
    sizes = {}
    for key in parent:
        sizes[root(key)] = sizes.get(root(key), 0) + 1
    return {
        "version": RELATIONS_VERSION,
        "work": {key: root(key) for key in sorted(parent) if sizes[root(key)] > 1},
        "dlc": dict(sorted(dlc.items())),
        "year": dict(sorted(year.items())),
    }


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


def sync_galaxy_covers(games, portadas_dir):
    try:
        from PIL import Image
    except ImportError:
        return
    webcache = Path(os.environ.get("ProgramData", r"C:\ProgramData")) / "GOG.com" / "Galaxy" / "webcache"
    if not webcache.is_dir():
        return
    portadas_dir.mkdir(exist_ok=True)
    vertical_dir = portadas_dir.parent / "Portadas-Verticales"
    for game in games:
        key = game.get("key") or ""
        if "_" not in key:
            continue
        eid = "galaxy-" + key
        dest = portadas_dir / f"{eid}.jpg"
        if dest.exists() or (vertical_dir / f"{eid}.jpg").exists():
            continue
        grp, pid = key.split("_", 1)
        matches = list(webcache.glob(f"*/{grp}/{pid}/*vertical_cover*"))
        if not matches:
            continue
        try:
            with Image.open(matches[0]) as image:
                image.convert("RGB").save(dest, "JPEG", quality=88)
        except OSError:
            pass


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
        return games, {}, None, None, {}, None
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
    checks = previous.get("sourceChecks")
    if not isinstance(checks, dict) or set(checks) != set(PLATFORMS) or any(
        not isinstance(value, dict) or value.get("status") not in {"current", "empty", "stale"}
        for value in checks.values()
    ):
        checks = {}
    relations = previous.get("relations")
    current = isinstance(relations, dict) and relations.get("version") == RELATIONS_VERSION
    return (games, successes, cache_utc, previous.get("databaseStamp") if current else None, checks,
            relations if current else None)


def database_stamp(database):
    files = []
    for path in (database, database.with_name(database.name + "-wal")):
        try:
            with path.open("rb") as file:
                stat = os.fstat(file.fileno())
                # El encabezado recoge el contador de cambios de SQLite y las sales del WAL.
                # Una muestra del final protege frente a rellenos reutilizados en la misma longitud.
                head = file.read(128)
                tail = b""
                if path != database and stat.st_size > 128:
                    file.seek(max(128, stat.st_size - 256))
                    tail = file.read(256)
            sample = hashlib.sha256(head + tail).hexdigest()
            files.append([stat.st_dev, stat.st_ino, stat.st_size, stat.st_mtime_ns, stat.st_ctime_ns, sample])
        except FileNotFoundError:
            if path == database:
                raise
            files.append(None)
    path_key = hashlib.sha256(os.fsencode(os.path.normcase(str(database)))).hexdigest()
    return {"pathKey": path_key, "files": files}


class ImportCancelled(Exception):
    pass


class LibraryImportError(ValueError):
    pass


def safe_import_issue(error):
    if isinstance(error, LibraryImportError):
        return "library", str(error)
    if isinstance(error, FileNotFoundError):
        return "missing", "No se encontró un archivo de Galaxy necesario para la sincronización."
    if isinstance(error, PermissionError):
        return "permission", "Windows no permitió acceder a los archivos de sincronización."
    if isinstance(error, sqlite3.Error):
        return "sqlite", "La base de Galaxy no se pudo leer o no tiene la estructura esperada."
    if isinstance(error, OSError):
        return "filesystem", "No se pudo leer, bloquear o guardar un archivo de sincronización."
    return "invalid", "La copia local o los datos de Galaxy no tienen el formato esperado."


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
        try:
            relations = read_relations(connection, cancel_file)
        except sqlite3.Error:
            ensure_running(cancel_file)
            relations = None  # Una base sin estos datos sigue sirviendo para la biblioteca.
    return games, rejected, relations


def synchronize(database, cache, report, cancel_file=None, progress_file=None):
    old, successes, cache_utc = empty_library(), {}, None
    now = datetime.now(timezone.utc).isoformat()
    result = {"version": 1, "attemptUtc": now, "status": "error", "sources": {}}

    def progress(phase, source=None):
        if progress_file is None:
            return
        try:
            write_json(progress_file, {"phase": phase, "source": source, "completed": list(result["sources"])})
        except OSError:
            pass

    try:
        ensure_running(cancel_file)
        progress("reading")
        old, successes, cache_utc, previous_stamp, previous_checks, previous_relations = load_previous(cache)
        stamp = database_stamp(database)
        if stamp == previous_stamp and previous_checks:
            result.update(
                status="partial" if any(source["status"] == "stale" for source in previous_checks.values()) else "ok",
                reused=True,
                changes=0,
                sources={group: dict(previous_checks[group], changes=0, reused=True) for group in PLATFORMS},
            )
            ensure_running(cancel_file)
            progress("saving")
            write_json(report, result)
            progress("finished")
            return result
        fresh, rejected, relations = read_database(database, cancel_file)
        relations = relations or previous_relations
        stable_stamp = stamp if stamp == database_stamp(database) else None
        if not any(fresh.values()):
            raise LibraryImportError("Galaxy no devuelve fichas válidas. Se conserva la última copia.")

        updated = dict(successes)
        for group in PLATFORMS:
            ensure_running(cancel_file)
            progress("comparing", group)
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
            source["changes"] = sum(
                old[group].get(key) != fresh[group].get(key) for key in old[group].keys() | fresh[group].keys()
            )
            source["reused"] = source["changes"] == 0
            result["sources"][group] = source

        changes = sum(source["changes"] for source in result["sources"].values())
        result.update(changes=changes, reused=changes == 0)
        games = [game for entries in fresh.values() for game in entries.values()]
        ensure_running(cancel_file)
        progress("saving")
        if changes or stable_stamp != previous_stamp or not previous_checks or relations != previous_relations:
            write_json(cache, {
                "cacheUtc": now if changes or not cache_utc else cache_utc,
                "sourceSuccessUtc": updated,
                "games": sorted(games, key=lambda game: game["key"]),
                "databaseStamp": stable_stamp,
                "sourceChecks": result["sources"],
                **({"relations": relations} if relations else {}),
            })
        sync_galaxy_covers(games, cache.parent / "Portadas")
        result["status"] = (
            "partial" if any(source["status"] == "stale" for source in result["sources"].values())
            else "ok"
        )
    except (OSError, sqlite3.Error, ValueError, KeyError, TypeError, AttributeError) as error:
        ensure_running(cancel_file)
        code, message = safe_import_issue(error)
        result.update(code=code, message=message)
        result["sources"] = {
            group: {
                "status": "stale" if old[group] else "error",
                "count": len(old[group]),
                "lastSuccessUtc": successes.get(group),
                "message": message,
            }
            for group in PLATFORMS
        }
    write_json(report, result)
    progress("finished")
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
    parser.add_argument("--progress-file", type=Path)
    args = parser.parse_args()
    database = args.database.resolve()
    cache = args.cache.resolve()
    report_name = "Galaxy-sincronizacion.json"
    if cache.name != "Galaxy-bibliotecas-locales.json":
        report_name = cache.stem + "-sincronizacion.json"
    report = (args.status or cache.with_name(report_name)).resolve()
    lock = cache.with_suffix(cache.suffix + ".lock")
    progress_file = args.progress_file.resolve() if args.progress_file is not None else None
    cancel_file = args.cancel_file.resolve() if args.cancel_file is not None else None
    paths = [path for path in (database, cache, report, lock, progress_file, cancel_file) if path is not None]
    if len(set(paths)) != len(paths):
        parser.error("La base, la caché, el estado y los archivos de control necesitan rutas distintas.")
    try:
        with cache_lock(cache):
            result = synchronize(database, cache, report, cancel_file, progress_file)
    except ImportCancelled:
        result = {"version": 1, "status": "cancelled", "message": "Actualización cancelada antes de guardar."}
    except OSError as error:
        code, message = safe_import_issue(error)
        result = {
            "version": 1,
            "attemptUtc": datetime.now(timezone.utc).isoformat(),
            "status": "error",
            "code": code,
            "message": message,
            "sources": {},
        }
    print(json.dumps(result, ensure_ascii=True))
    return {"ok": 0, "partial": 2, "error": 1, "cancelled": 3}[result["status"]]


if __name__ == "__main__":
    raise SystemExit(main())
