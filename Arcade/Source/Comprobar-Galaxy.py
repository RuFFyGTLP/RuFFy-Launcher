import hashlib
from contextlib import closing
import importlib.util
import json
from pathlib import Path
import sqlite3
import subprocess
import sys
import tempfile


SCRIPT = Path(__file__).resolve().parents[1] / "Importar-Bibliotecas-Galaxy.py"
CUT = """
import importlib.util
import os
from pathlib import Path
import sys

script, mode, database, cache, report = sys.argv[1:]
spec = importlib.util.spec_from_file_location('fixture', script)
fixture = importlib.util.module_from_spec(spec)
spec.loader.exec_module(fixture)
replace = fixture.os.replace
def cut(source, target):
    if target == Path(cache) and mode == 'before':
        os._exit(79)
    replace(source, target)
    if target == Path(cache) and mode == 'after':
        os._exit(79)
fixture.os.replace = cut
sys.argv = [script, '--database', database, '--cache', cache, '--status', report]
sys.exit(fixture.main())
"""


def run_import(database, cache, report):
    return [sys.executable, "-I", str(SCRIPT), "--database", str(database),
            "--cache", str(cache), "--status", str(report)]


def read_json(path):
    return json.loads(path.read_text(encoding="utf-8"))


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def read_result(command):
    result = subprocess.run(command, capture_output=True, check=True, text=True, timeout=30)
    return json.loads(result.stdout)


def seed(connection):
    connection.executescript("""
        create table LibraryReleases(id integer, releaseKey text, userId integer);
        create table LicensedReleases(libraryId integer, isOwned integer);
        create table ReleaseProperties(releaseKey text, isDlc integer, isVisibleInLibrary integer);
        create table UserReleaseProperties(releaseKey text, userId integer, isHidden integer);
        create table GamePieces(releaseKey text, gamePieceTypeId integer, userId integer, languageId integer, value text);
        insert into LibraryReleases values (1,'gog_fixture',1), (2,'epic_fixture',1);
        insert into LicensedReleases values (1,1),(2,1);
        insert into ReleaseProperties values ('gog_fixture',0,1),('epic_fixture',0,1);
    """)
    for group in ("gog", "epic"):
        connection.execute("insert into GamePieces values (?,20,1,null,?)",
                           (group + "_fixture", json.dumps({"title": group + " v1"})))
    connection.commit()


def set_title(connection, title):
    connection.execute("update GamePieces set value=? where releaseKey='gog_fixture'",
                       (json.dumps({"title": title}),))
    connection.commit()


def verify_progress(database, root):
    spec = importlib.util.spec_from_file_location("galaxy_progress_fixture", SCRIPT)
    importer = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(importer)
    progress = root / "progress.json"
    events = []
    write = importer.write_json

    def observe(path, data):
        if path == progress:
            events.append((data["phase"], data["source"], len(data["completed"])))
        return write(path, data)

    importer.write_json = observe
    importer.synchronize(database, root / "progress-cache.json", root / "progress-report.json", progress_file=progress)
    assert events == ([("reading", None, 0)] +
                      [("comparing", source, number) for number, source in enumerate(importer.PLATFORMS)] +
                      [("saving", None, 6), ("finished", None, 6)])
    assert read_json(progress)["phase"] == "finished"


def verify_relations(root):
    spec = importlib.util.spec_from_file_location("galaxy_relations_fixture", SCRIPT)
    importer = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(importer)
    database, cache = root / "relations.db", root / "relations-cache.json"
    with closing(sqlite3.connect(database)) as connection:
        seed(connection)
        connection.execute("insert into LibraryReleases values (3,'gog_extra',1)")
        connection.execute("insert into LicensedReleases values (3,1)")
        connection.execute("insert into ReleaseProperties values ('gog_extra',1,1)")
        pieces = [("gog_extra", 20, {"title": "extra"}),
                  ("gog_fixture", 3, {"releases": ["gog_fixture", "epic_fixture", "psn_ajeno"]}),
                  ("gog_fixture", 4, {"dlcs": ["gog_extra", "gog_ajeno"]}),
                  ("gog_fixture", 17, {"releaseDate": 1009843200}),
                  ("epic_fixture", 4, {"dlcs": None})]
        connection.executemany("insert into GamePieces values (?,?,1,null,?)",
                               [(key, piece, json.dumps(value)) for key, piece, value in pieces])
        connection.commit()
    importer.synchronize(database, cache, root / "relations-report.json")
    saved = read_json(cache)
    relations = saved["relations"]
    assert relations["work"] == {"epic_fixture": "epic_fixture", "gog_fixture": "epic_fixture"}
    assert relations["dlc"] == {"gog_extra": "gog_fixture"}
    assert relations["year"] == {"gog_fixture": 2002}
    # Una copia anterior, sin relaciones, se completa aunque la base no haya cambiado.
    del saved["relations"]
    cache.write_text(json.dumps(saved), encoding="utf-8")
    importer.synchronize(database, cache, root / "relations-report.json")
    assert read_json(cache)["relations"] == relations


def main():
    with tempfile.TemporaryDirectory(prefix="RuFFy-Galaxy-Fixture-") as directory:
        root = Path(directory)
        database, cache, report = (root / f for f in ("fixture.db", "cache.json", "report.json"))
        command = run_import(database, cache, report)
        with closing(sqlite3.connect(database)) as connection:
            connection.execute("pragma journal_mode=wal")
            seed(connection)
            verify_progress(database, root)
            verify_relations(root)
            first = read_result(command)
            initial_hash = digest(cache)
            second = read_result(command)
            assert first["changes"] == 2 and second["changes"] == 0 and second["reused"]
            assert digest(cache) == initial_hash

            set_title(connection, "gog v2 desde WAL")
            changed = read_result(command)
            assert changed["sources"]["gog"]["changes"] == 1
            assert changed["sources"]["epic"]["changes"] == 0 and changed["sources"]["epic"]["reused"]
            assert {game["title"] for game in read_json(cache)["games"]} == {"gog v2 desde WAL", "epic v1"}

            for mode in ("before", "after"):
                before = digest(cache)
                title = "gog corte " + mode
                set_title(connection, title)
                task = subprocess.run([sys.executable, "-I", "-c", CUT, str(SCRIPT), mode,
                                       str(database), str(cache), str(report)], timeout=30)
                assert task.returncode == 79
                snapshot = read_json(cache)
                if mode == "before":
                    assert digest(cache) == before
                else:
                    assert digest(cache) != before
                    assert {game["title"] for game in snapshot["games"]} == {title, "epic v1"}
                    assert snapshot["sourceChecks"]["gog"]["count"] == 1
                followup = read_result(command)
                assert followup["changes"] == (1 if mode == "before" else 0)

            set_title(connection, "gog concurrente")
            children = [subprocess.Popen(command, stdout=subprocess.PIPE, stderr=subprocess.PIPE, text=True)
                        for _ in range(3)]
            results = []
            for child in children:
                out, err = child.communicate(timeout=30)
                assert child.returncode == 0, err
                results.append(json.loads(out))
            assert sorted(result["changes"] for result in results) == [0, 0, 1]
            assert {game["title"] for game in read_json(cache)["games"]} == {"gog concurrente", "epic v1"}
            assert read_json(report)["changes"] == 0

            signal = root / "cancel"
            signal.touch()
            set_title(connection, "gog sin guardar")
            before = (digest(cache), digest(report))
            stopped = subprocess.run(command + ["--cancel-file", str(signal)], capture_output=True, text=True, timeout=30)
            assert stopped.returncode == 3 and before == (digest(cache), digest(report))

            pretend_secret = "ABCDEF012345-usuario-ficticio"
            missing = subprocess.run(run_import(root / pretend_secret / "missing.db", cache, report),
                                     capture_output=True, text=True, timeout=30)
            assert missing.returncode == 1
            assert json.loads(missing.stdout)["code"] == "missing"
            assert pretend_secret not in missing.stdout and pretend_secret not in report.read_text(encoding="utf-8")
            assert digest(cache) == before[0]

    print("Galaxy: fases por fuente, reutilización, WAL, cortes de escritura, concurrencia, cancelación, relaciones entre fichas y diagnóstico sin rutas.")


if __name__ == "__main__":
    main()
