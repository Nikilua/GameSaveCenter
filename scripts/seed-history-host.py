"""Install indexed A1/B7 *visual-only* fixtures in an ephemeral GitHub Playnite profile."""
from __future__ import annotations

import argparse
import hashlib
import importlib
import json
import os
import sqlite3
import struct
import time
import uuid
import zlib
from datetime import datetime, timedelta, timezone
from pathlib import Path

guard = importlib.import_module("seed-comfort-a2c-host")
OUTPUT = "history-fixture.json"
TITLE = "GSC Audit Synthetic 001"
ART_MODES = ("none", "cover-only", "full")
ART = {
    "cover": ("v1-game-cover.png", 240, 360, (137, 65, 123), (243, 181, 105)),
    "background": ("v1-game-background.png", 960, 540, (33, 75, 117), (81, 154, 150)),
    "version": ("v1-version-cover.png", 480, 270, (74, 103, 58), (220, 163, 91)),
}
B7_VERSION = "backup-20261216T071500Z.zip"
B7_MEDIA = "gsc-v1-visual-b7-cover"


def isolated_profile(profile: Path, *, art: bool) -> tuple[Path, dict]:
    if os.name != "nt" or os.environ.get("GITHUB_ACTIONS") != "true" or os.environ.get("RUNNER_ENVIRONMENT") != "github-hosted":
        raise RuntimeError("The history fixtures are only allowed on ephemeral Windows Actions runners.")
    if art and (os.environ.get("GITHUB_REPOSITORY") != "Nikilua/GameSaveCenter"
                or os.environ.get("GITHUB_HEAD_REF") != "dot/ui-blueprint-20261215"):
        raise RuntimeError("The V1 art fixture is only allowed on the existing blueprint PR.")
    profile = guard.ensure_isolated_profile(profile, Path(__file__).resolve().parents[1])
    marker_file = profile / ".gsc-playnite-audit-profile.json"
    marker = json.loads(marker_file.read_text(encoding="utf-8-sig"))
    if marker.get("CreatedBy") != "blueprint-host-ci" or marker.get("SchemaVersion") != 2:
        raise RuntimeError("Refusing any profile not marked by the hosted audit workflow.")
    return profile, marker


def art_roles(mode: str) -> tuple[str, ...]:
    return {"none": (), "cover-only": ("cover",), "full": ("cover", "background", "version")}[mode]


def art_png(role: str) -> bytes:
    _, width, height, base, accent = ART[role]
    # Geometry is synthetic, not a game image or design mock; colors visibly identify each role.
    scanlines = b"".join(
        b"\0" + b"".join(bytes(accent if abs(x * height - y * width) < width * height // 8
                              else tuple(channel + 12 * (y * 5 // height) for channel in base))
                       for x in range(width))
        for y in range(height))
    return (b"\x89PNG\r\n\x1a\n"
            + guard.png_chunk(b"IHDR", struct.pack(">IIBBBBB", width, height, 8, 2, 0, 0, 0))
            + guard.png_chunk(b"IDAT", zlib.compress(scanlines))
            + guard.png_chunk(b"IEND", b""))


def prepare_art(profile: Path, mode: str) -> None:
    profile, _ = isolated_profile(profile, art=True)
    for role in art_roles(mode):
        path = profile / "audit-fixtures" / ART[role][0]
        guard.ensure_output_path(path)
        with path.open("xb") as file:
            file.write(art_png(role))


def verify_art(seed_dir: Path, manifest: dict, mode: str) -> dict:
    if manifest.get("historyArtMode") != mode:
        raise RuntimeError("The live Playnite SDK seeder did not confirm the requested art mode.")
    assets = {}
    for role, key in (("cover", "historyGameBCover"), ("background", "historyGameBBackground"),
                      ("version", None)):
        present = role in art_roles(mode)
        ref = manifest.get(key, "") if key else ""
        if key and bool(ref) != present:
            raise RuntimeError(f"Unexpected Playnite SDK file reference for {role}.")
        if not present:
            continue
        name, width, height, *_ = ART[role]
        path = guard.ensure_regular_path(seed_dir / name)
        payload = path.read_bytes()
        digest = hashlib.sha256(payload).hexdigest()
        if key and manifest.get(key + "Sha256", "").lower() != digest:
            raise RuntimeError(f"The Playnite library did not preserve the synthetic {role} bytes.")
        assets[role] = {"name": name, "width": width, "height": height, "sha256": digest,
                        "length": len(payload), "sdkReference": ref or None}
    return assets


def seed(profile: Path, run_id: str, art_mode: str | None = None) -> Path:
    profile, marker = isolated_profile(profile, art=art_mode is not None)
    seed_dir = profile / "audit-fixtures"
    manifest_path = guard.ensure_regular_path(seed_dir / "synthetic-library-manifest.json")
    manifest = json.loads(manifest_path.read_text(encoding="utf-8-sig"))
    run_token = uuid.UUID(run_id)
    if uuid.UUID(manifest["runId"]) != run_token or manifest.get("status") != "seeded":
        raise RuntimeError("The seeder did not confirm the requested run.")
    games = {"A1": str(uuid.UUID(manifest["historyGameA"])), "B7": str(uuid.UUID(manifest["historyGameB"]))}
    if len(set(games.values())) != 2:
        raise RuntimeError("Same-name fixture games must have different Playnite GUIDs.")
    art = verify_art(seed_dir, manifest, art_mode) if art_mode else None
    version_art = (seed_dir / ART["version"][0], art["version"]) if art and "version" in art else None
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
                    required = {"games", "backup_versions"}
                    if version_art:
                        required.update(("media", "backup_covers"))
                    if required.issubset(tables):
                        db.execute("PRAGMA foreign_keys=ON")
                        insert_fixture(db, games, version_art)
                        break
            except sqlite3.OperationalError as exc:
                if "locked" not in str(exc):
                    raise
        time.sleep(0.25)
    else:
        raise RuntimeError("The scoped Worker SQLite schema was not initialized.")
    evidence = {"runId": str(run_token), "status": "seeded", "source": "synthetic Worker history index, not archive or restore evidence",
                "title": TITLE, "games": games, "rows": {"A1": 1, "B7": 7}, "profileId": marker["ProfileId"]}
    if art_mode:
        evidence["visualArt"] = {"mode": art_mode, "assets": art, "gameKey": "gsc-ui-audit-r23-04-0002", "selectedVersion": B7_VERSION,
                                 "indexedVersion": B7_VERSION if version_art else None}
    with tmp_path.open("x", encoding="utf-8") as file:
        json.dump(evidence, file, ensure_ascii=False, indent=2)
    tmp_path.rename(output_path)
    return output_path


def insert_fixture(db: sqlite3.Connection, games: dict[str, str],
                   version_art: tuple[Path, dict] | None = None) -> None:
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
    if version_art:
        source, asset = version_art
        game = games["B7"]
        db.execute(
            "INSERT INTO media(media_id,playnite_id,kind,source,archive_path,original_path,captured_utc,"
            "size_bytes,sha256,cloud_state,classification_state) VALUES(?,?,?,?,?,?,?,?,?,?,?)",
            (B7_MEDIA, game, 0, 99, str(source), str(source), "2026-12-16T07:15:00.0000000Z",
             asset["length"], asset["sha256"], "Disabled", "Assigned"))
        db.execute("INSERT INTO backup_covers(playnite_id,backup_id,media_id) VALUES(?,?,?)",
                   (game, B7_VERSION, B7_MEDIA))
        if db.execute("SELECT COUNT(*) FROM backup_covers WHERE playnite_id=? AND backup_id=? AND media_id=?",
                      (game, B7_VERSION, B7_MEDIA)).fetchone()[0] != 1:
            raise RuntimeError("The B7 version cover was not indexed.")
    db.commit()


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("profile", type=Path)
    parser.add_argument("run_id", nargs="?")
    art_mode = parser.add_mutually_exclusive_group()
    art_mode.add_argument("--prepare-art", choices=ART_MODES)
    art_mode.add_argument("--art-mode", choices=ART_MODES)
    args = parser.parse_args()
    if args.prepare_art:
        prepare_art(args.profile, args.prepare_art)
    else:
        if not args.run_id:
            parser.error("run_id is required when writing the Worker fixture")
        print(seed(args.profile, args.run_id, args.art_mode))
