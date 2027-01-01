"""Exercise the actual .NET queue, local server, durable DB and browser. No real invitations."""
import json
import socket
import subprocess
import sys
import tempfile
import threading
import time
from pathlib import Path
import uvicorn
from playwright.sync_api import sync_playwright

root = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(root / "league"))
from server import create_app, manage

def run(directory):
    db = directory / "league.sqlite3"
    init = create_app(db)
    tokens = [manage(db, "new", "Friday League", "Saga"), manage(db, "code", "Friday League", "Alex").lower()]
    inputs = []
    if len(sys.argv) > 1:
        inputs = [json.loads(p.read_text(encoding="utf-8-sig")) for p in Path(sys.argv[1]).glob("*.json")]
    else:
        for i in [1,2]:
            inputs.append(dict(id=str(i)*32+"-end", slot=i, mode="PRACTICE", stage="", points=i*5300,
                               continues=0, players=2, cleared=True))
    for event in inputs:
        (directory/(event["id"]+".json")).write_text(json.dumps(event,separators=(",",":")),encoding="ascii")
    assert len(inputs) >= 2
    for attempt in range(2):
        with socket.socket() as sock:
            sock.bind(("127.0.0.1", 0))
            url = "http://127.0.0.1:" + str(sock.getsockname()[1])
            server = uvicorn.Server(uvicorn.Config(init if not attempt else create_app(db), access_log=False,
                                                  log_level="error", log_config=None, proxy_headers=False))
            thread = threading.Thread(target=lambda: server.run(sockets=[sock]), daemon=True)
            thread.start()
            for _ in range(200):
                if server.started:
                    break
                time.sleep(.025)
            assert server.started
            try:
                if not attempt:
                    subprocess.run([str(root/"tests/tmp/Checks.exe"),url,str(directory)],input="\n".join(tokens)+"\n",
                                   text=True, check=True, timeout=30)
                else:
                    with sync_playwright() as pw:
                        browser=pw.chromium.launch(headless=True)
                        page=browser.new_page(viewport={"width":1160,"height":780})
                        errors=[]
                        page.on("pageerror",lambda e: errors.append(str(e)))
                        page.goto(url)
                        page.fill("#key",tokens[0])
                        page.click("#login button")
                        page.wait_for_selector("#league")
                        assert page.locator("#title").inner_text()=="Friday League"
                        assert page.locator("html").get_attribute("lang")=="en"
                        finals={}
                        for device in sorted({row.get("device","legacy") for row in inputs}):
                            if device=="legacy":
                                assert page.locator("#device option").count()==4
                                page.click("#earlier")
                            else:
                                page.select_option("#device",device)
                            chosen=[row for row in inputs if row.get("device","legacy")==device]
                            for stage in sorted({row["stage"] for row in chosen}):
                                page.select_option("#stage",stage)
                                displayed=[int(t.replace("\u00a0","").replace(" ","").replace(",","")) for t in page.locator("#rows tr td:last-child").all_text_contents()]
                                expected=sorted([row["points"] for row in chosen if row["stage"]==stage],reverse=True)
                                assert displayed==expected,(device,stage,displayed,expected)
                                if not stage:
                                    finals[device]=expected
                            page.select_option("#stage","")
                            if device=="legacy":
                                page.click("#earlier")
                        page.screenshot(path=str(root/"tests/tmp/board.png"))
                        page.set_viewport_size({"width":390,"height":820})
                        assert page.evaluate("document.documentElement.scrollWidth <= window.innerWidth")
                        assert not errors,errors
                        page.click("#exit")
                        assert page.locator("#key").is_visible()
                        browser.close()
                        print("PASS server restart, desktop & mobile, private board",finals)
            finally:
                server.should_exit=True
                thread.join(5)

if __name__=="__main__":
    with tempfile.TemporaryDirectory() as tmp:
        run(Path(tmp))
