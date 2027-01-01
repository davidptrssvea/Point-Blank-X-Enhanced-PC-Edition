"""Private PBX competitions. Administrative commands run locally, outside HTTP."""
import argparse
import hashlib
import secrets
import sqlite3
from contextlib import contextmanager
from datetime import datetime, timezone
from pathlib import Path
from typing import Literal
from uuid import uuid4

import uvicorn
from fastapi import Depends, FastAPI, Header, HTTPException, Request
from fastapi.responses import FileResponse, Response
from pydantic import BaseModel, ConfigDict, Field

ROOT = Path(__file__).resolve().parent
DEFAULT_DB = ROOT / "private" / "scores.sqlite3"
SCHEMA = """
CREATE TABLE IF NOT EXISTS leagues (
    id TEXT PRIMARY KEY, title TEXT NOT NULL, title_key TEXT UNIQUE NOT NULL
);
CREATE TABLE IF NOT EXISTS members (
    id TEXT PRIMARY KEY, league TEXT NOT NULL REFERENCES leagues(id),
    name TEXT NOT NULL, name_key TEXT NOT NULL, digest TEXT UNIQUE,
    invite_hash TEXT, invite_until INTEGER,
    UNIQUE(league, name_key)
);
CREATE TABLE IF NOT EXISTS scores (
    seq INTEGER PRIMARY KEY, member TEXT NOT NULL REFERENCES members(id),
    event TEXT NOT NULL, slot INTEGER NOT NULL, mode TEXT NOT NULL, stage TEXT NOT NULL,
    points INTEGER NOT NULL, continues INTEGER NOT NULL, players INTEGER NOT NULL,
    cleared INTEGER NOT NULL, received TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP,
    device TEXT NOT NULL DEFAULT 'legacy' CHECK(device IN ('legacy','mouse','gamepad','lightgun','keyboard')),
    UNIQUE(member, event)
);
CREATE INDEX IF NOT EXISTS by_member ON scores(member, mode, players, stage, points);
CREATE INDEX IF NOT EXISTS recent_games ON scores(member, stage, seq DESC);
"""

@contextmanager
def db(file):
    con = sqlite3.connect(file, timeout=5)
    con.row_factory = sqlite3.Row
    con.execute("PRAGMA foreign_keys=ON")
    try:
        with con:
            yield con
    finally:
        con.close()

def init(file):
    file.parent.mkdir(parents=True, exist_ok=True)
    with db(file) as con:
        con.execute("PRAGMA journal_mode=WAL")
        con.executescript(SCHEMA)
        if "device" not in {row["name"] for row in con.execute("PRAGMA table_info(scores)")}:
            con.execute("ALTER TABLE scores ADD COLUMN device TEXT NOT NULL DEFAULT 'legacy'")
        columns={row["name"] for row in con.execute("PRAGMA table_info(members)")}
        for field,kind in [("invite_hash","TEXT"),("invite_until","INTEGER")]:
            if field not in columns:
                con.execute(f"ALTER TABLE members ADD COLUMN {field} {kind}")
        con.execute("CREATE UNIQUE INDEX IF NOT EXISTS by_invite ON members(invite_hash)")

def backup(file):
    if not file.is_file():
        raise ValueError("Database not found.")
    folder = file.parent / "backups"
    folder.mkdir(exist_ok=True)
    stamp = datetime.now(timezone.utc).strftime("%Y%m%d-%H%M%S-%f")
    destination = folder / f"{file.stem}-{stamp}.sqlite3"
    destination.touch(exist_ok=False)
    with db(file) as source, db(destination) as target:
        source.backup(target)
        if target.execute("PRAGMA integrity_check").fetchone()[0] != "ok":
            raise sqlite3.DatabaseError("Snapshot integrity check failed.")
    return destination

def digest(code):
    return hashlib.sha256(code.encode("utf-8")).hexdigest()

def clean(s, length):
    s = s.strip()
    if not 1 <= len(s) <= length or not s.isprintable():
        raise ValueError(f"Use 1 to {length} printable characters.")
    return s

def manage(file, command, title, name):
    title, name = clean(title, 44), clean(name, 22)
    key = secrets.token_urlsafe(32)
    with db(file) as con:
        if command == "new":
            con.execute("INSERT INTO leagues VALUES (?,?,?)", (uuid4().hex, title, title.casefold()))
        row = con.execute("SELECT id FROM leagues WHERE title_key=?", (title.casefold(),)).fetchone()
        if not row:
            raise ValueError("League not found.")
        lid = row["id"]
        if command in ("code","recover"):
            code="".join(secrets.choice("ABCDEFGHJKLMNPQRSTUVWXYZ23456789") for _ in range(10))
            if command=="recover":
                n=con.execute("""UPDATE members SET digest=NULL,invite_hash=?,invite_until=CAST(strftime('%s','now') AS INTEGER)+86400
                                 WHERE league=? AND name_key=?""",(digest(code),lid,name.casefold())).rowcount
                if n!=1:
                    raise ValueError("Player not found.")
            else:
                n=con.execute("""INSERT INTO members(id,league,name,name_key,invite_hash,invite_until)
                               VALUES (?,?,?,?,?,CAST(strftime('%s','now') AS INTEGER)+86400)
                               ON CONFLICT(league,name_key) DO UPDATE SET invite_hash=excluded.invite_hash,invite_until=excluded.invite_until
                               WHERE members.digest IS NULL AND members.invite_hash IS NOT NULL""",
                            (uuid4().hex,lid,name,name.casefold(),digest(code))).rowcount
                if n!=1:
                    raise ValueError("Name already in use.")
            return code[:5]+"-"+code[5:]
        if command in ("new", "invite"):
            con.execute("INSERT INTO members(id,league,name,name_key,digest) VALUES (?,?,?,?,?)",
                        (uuid4().hex, lid, name, name.casefold(), digest(key)))
        else:
            value = None if command == "revoke" else digest(key)
            n = con.execute("UPDATE members SET digest=?,invite_hash=NULL,invite_until=NULL WHERE league=? AND name_key=?",
                            (value, lid, name.casefold())).rowcount
            if n != 1:
                raise ValueError("Player not found.")
    return key if command != "revoke" else None

class Invitation(BaseModel):
    model_config = ConfigDict(extra="forbid", strict=True)
    code: str = Field(pattern=r"^[A-HJ-NP-Z2-9]{10}$")

class Event(BaseModel):
    model_config = ConfigDict(extra="forbid", strict=True)
    id: str = Field(pattern=r"^[a-f0-9]{32}-(end|[1-9][0-9]{0,3})$")
    slot: int = Field(ge=1, le=2)
    mode: Literal["PRACTICE", "BEGINNER", "EXPERT", "INSANE", "KIDS"]
    stage: str = Field(pattern=r"^([A-Z0-9][A-Z0-9_.-]{0,39})?$")
    points: int = Field(ge=0, le=2147483647)
    continues: int = Field(ge=0, le=999)
    players: int = Field(ge=1, le=2)
    cleared: bool
    device: Literal["mouse", "gamepad", "lightgun", "keyboard", "legacy"] = "legacy"

def create_app(file):
    init(file)
    app = FastAPI(docs_url=None, redoc_url=None, openapi_url=None)

    @app.middleware("http")
    async def policy(request: Request, call_next):
        if request.method == "POST":
            size = request.headers.get("content-length", "")
            if not size.isdecimal() or len(size) > 5 or int(size) > 2048:
                return Response(status_code=413)
            if request.headers.get("content-type", "").split(";")[0] != "application/json":
                return Response(status_code=415)
        reply = await call_next(request)
        reply.headers.update({"Cache-Control": "no-store", "X-Content-Type-Options": "nosniff",
            "Referrer-Policy": "no-referrer",
            "Content-Security-Policy": "default-src 'self'; base-uri 'none'; frame-ancestors 'none'; object-src 'none'; form-action 'self'"})
        return reply

    def member(authorization: str = Header(default="")):
        if authorization.startswith("Bearer ") and len(authorization) == 50:
            with db(file) as con:
                row = con.execute("""SELECT m.id,m.name,m.league,l.title FROM members m
                    JOIN leagues l ON l.id=m.league WHERE m.digest=?""",
                    (digest(authorization[7:]),)).fetchone()
                if row:
                    return dict(row)
        raise HTTPException(401, "Unknown or revoked invitation.")

    @app.get("/")
    def home():
        return FileResponse(ROOT / "index.html")

    @app.get("/board.js")
    def js():
        return FileResponse(ROOT / "board.js", media_type="text/javascript")

    @app.get("/board.css")
    def css():
        return FileResponse(ROOT / "board.css", media_type="text/css")

    @app.get("/api/me")
    def profile(user=Depends(member)):
        return user

    @app.post("/api/join")
    def join(invitation: Invitation):
        key=secrets.token_urlsafe(32)
        with db(file) as con:
            changed=con.execute("""UPDATE members SET digest=?,invite_hash=NULL,invite_until=NULL
                WHERE digest IS NULL AND invite_hash=? AND invite_until>CAST(strftime('%s','now') AS INTEGER)""",
                (digest(key),digest(invitation.code))).rowcount
        if changed != 1:
            raise HTTPException(401,"Invite invalid, expired or already used.")
        return {"key":key}

    @app.post("/api/scores")
    def submit(event: Event, user=Depends(member)):
        if event.id.endswith("-end") != (event.stage == ""):
            raise HTTPException(422, "Event type does not match stage.")
        fields = (user["id"], event.id, event.slot, event.mode, event.stage, event.points,
                  event.continues, event.players, event.cleared, event.device)
        with db(file) as con:
            created = con.execute("""INSERT INTO scores(member,event,slot,mode,stage,points,continues,players,cleared,device)
                VALUES (?,?,?,?,?,?,?,?,?,?) ON CONFLICT(member,event) DO NOTHING""", fields).rowcount
            if not created:
                prior = con.execute("""SELECT member,event,slot,mode,stage,points,continues,players,cleared,device
                    FROM scores WHERE member=? AND event=?""", fields[:2]).fetchone()
                if tuple(prior) != fields:
                    raise HTTPException(409, "Different result with the same ID.")
        return {"stored": bool(created)}

    @app.get("/api/board")
    def board(activity: bool = False, user=Depends(member)):
        # Only the strongest personal result per ruleset. Ties keep the earlier attempt.
        with db(file) as con:
            rows = con.execute("""WITH ranked AS (
                SELECT m.name,s.mode,s.stage,s.players,s.continues,s.points,s.cleared,s.received,s.seq,s.device,
                    ROW_NUMBER() OVER (PARTITION BY member,mode,stage,players,(continues>0),device
                        ORDER BY points DESC,seq ASC) AS place
                FROM scores s JOIN members m ON m.id=s.member WHERE m.league=?)
                SELECT name,mode,stage,players,continues,points,cleared,received,seq,device
                FROM ranked WHERE place=1 ORDER BY points DESC,received,name""",
                (user["league"],)).fetchall()
            result = {"title": user["title"], "name": user["name"], "records": [dict(row) for row in rows]}
            if activity:
                recent = con.execute("""SELECT m.name,s.mode,s.stage,s.players,s.continues,s.points,s.cleared,s.received,s.seq,s.device
                    FROM members m JOIN scores s ON m.id=s.member WHERE m.league=? AND s.stage=''
                    ORDER BY s.seq DESC LIMIT 30""", (user["league"],)).fetchall()
                result["recent"] = [dict(row) for row in recent]
            return result

    return app

if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--db", type=Path, default=DEFAULT_DB)
    sub = parser.add_subparsers(dest="command", required=True)
    for action in ("new", "invite", "code", "recover", "rotate", "revoke"):
        p = sub.add_parser(action)
        p.add_argument("league")
        p.add_argument("player")
    serve = sub.add_parser("serve")
    sub.add_parser("backup")
    serve.add_argument("--port", type=int, default=8787)
    options = parser.parse_args()
    if options.command == "serve":
        uvicorn.run(create_app(options.db), host="127.0.0.1", port=options.port, access_log=False,
                    proxy_headers=False)
    elif options.command == "backup":
        print(backup(options.db))
    else:
        init(options.db)
        try:
            token = manage(options.db, options.command, options.league, options.player)
        except (ValueError, sqlite3.IntegrityError) as e:
            parser.error(str(e))
        print("Private player key (shown once)" if token else "Access revoked")
        if token:
            print(token)
