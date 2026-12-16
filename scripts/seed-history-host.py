"""Install indexed A1/B7 *visual-only* fixtures in an ephemeral GitHub Playnite profile."""
from __future__ import annotations

import argparse
import importlib
import json
import os
import sqlite3
import time
import uuid
from datetime import datetime, timedelta, timezone
from pathlib import Path

guard = importlib.import_module("seed-comfort-a2c-host")
OUTPUT = "history-fixture.json"
TITLE = "GSC Audit Synthetic 001"


def seed(profile: Path, run_id: str) -> Path:
    if os.name != "nt" or os.environ.get("GITHUB_ACTIONS") != "true" or os.environ.get("RUNNER_ENVIRONMENT") != "github-hosted":
        raise RuntimeError("The history fixtures are only allowed on ephemeral Windows Actions runners.")
    profile = guard.ensure_isolated_profile(profile, Path(__file__).resolve().parents[1])
    marker_file = profile / ".gsc-playnite-audit-profile.json"
    marker = json.loads(marker_file.read_text(encoding="utf-8-sig"))
    if marker.get("CreatedBy") != "blueprint-host-ci" or marker.get("SchemaVersion") != 2:
        raise RuntimeError("Refusing any profile not marked by the hosted audit workflow.")
    seed_dir = profile / "audit-fixtures"
    manifest_path = guard.ensure_regular_path(seed_dir / "synthetic-library-manifest.json")
    manifest = json.loads(manifest_path.read_text(encoding="utf-8-sig"))
    run_token = uuid.UUID(run_id)
    if uuid.UUID(manifest["runId"]) != run_token or manifest.get("status") != "seeded":
        raise RuntimeError("The seeder did not confirm the requested run.")
    games = {"A1": str(uuid.UUID(manifest["historyGameA"])), "B7": str(uuid.UUID(manifest["historyGameB"]))}
    if len(set(games.values())) != 2:
        raise RuntimeError("Same-name fixture games must have different Playnite GUIDs.")
    output_path = seed_dir / OUTPUT
    tmp_path = seed_dir / (OUTPUT + ".tmp")
    for path in (output_path, tmp_path):
        if path.exists() or path.is_symlink() or guard.is_reparse_point(path):
            raise RuntimeError(f"Refusing to overwrite {path}.")

    database = profile / "GameSaveCenter" / "gamesavecenter.db"
    deadline = time.monotonic() + 30
    while time.monotonic() < deadline:
        if database.exists():
            guard.ensure_regular_path(database)
            for suffix in ("-wal", "-shm", "-journal"):
                sidecar = database.with_name(database.name + suffix)
                if sidecar.exists() or sidecar.is_symlink():
                    guard.ensure_regular_path(sidecar)
            try:
                with sqlite3.connect(database.as_uri() + "?mode=rw", uri=True, timeout=1) as db:
                    tables = {r[0] for r in db.execute("SELECT name FROM sqlite_master WHERE type='table'")}
                    if {"games", "backup_versions"}.issubset(tables):
                        insert_fixture(db, games)
                        break
            except sqlite3.OperationalError as exc:
                if "locked" not in str(exc):
                    raise
        time.sleep(0.25)
    else:
        raise RuntimeError("The scoped Worker SQLite schema was not initialized.")
    evidence = {"runId": str(run_token), "status": "seeded", "source": "synthetic Worker history index, not archive or restore evidence",
                "title": TITLE, "games": games, "rows": {"A1": 1, "B7": 7}, "profileId": marker["ProfileId"]}
    with tmp_path.open("x", encoding="utf-8") as file:
        json.dump(evidence, file, ensure_ascii=False, indent=2)
    tmp_path.rename(output_path)
    return output_path


def insert_fixture(db: sqlite3.Connection, games: dict[str, str]) -> None:
    db.execute("BEGIN IMMEDIATE")
    if db.execute("SELECT EXISTS(SELECT 1 FROM backup_versions)").fetchone()[0]:
        raise RuntimeError("The isolated history store must be empty.")
    existing = dict(db.execute("SELECT lower(playnite_id), name FROM games"))
    if any(name != TITLE for identity, name in existing.items() if identity in games.values()):
        raise RuntimeError("Worker game identity conflicts with the synthetic library.")
    for label, count in (("A1", 1), ("B7", 7)):
        game = games[label]
        for n in range(1, count + 1):
            stamp = datetime(2026, 12, 16, 8, tzinfo=timezone.utc) - timedelta(minutes=45 * n)
            zipped = stamp.strftime("backup-%Y%m%dT%H%M%SZ.zip")
            db.execute("""
                INSERT INTO backup_versions(backup_id,playnite_id,ludusavi_name,created_utc,total_bytes,file_count,comment,source_device,operating_system)
                VALUES(?,?,?,?,?,?,?,?,?)
            """, (zipped, game, f"{TITLE} ({label})", stamp.isoformat(timespec="microseconds").replace("+00:00", "0Z"),
                  409600 + n * 2048, n, f"合成可见性样本 {label}-{n:02d}", f"fixture-{label}", "Windows"))
        count_readback = db.execute("SELECT COUNT(*) FROM backup_versions WHERE playnite_id=?", (game,)).fetchone()[0]
        if count_readback != count:
            raise RuntimeError("Worker index row count did not survive the insert.")
    db.commit()


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("profile", type=Path)
    parser.add_argument("run_id")
    args = parser.parse_args()
    print(seed(args.profile, args.run_id))
