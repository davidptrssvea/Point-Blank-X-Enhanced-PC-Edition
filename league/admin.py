"""Local host console. Never expose administration via the web service."""
import sqlite3

try:
    from server import DEFAULT_DB, backup, create_app, init, manage, uvicorn
except ImportError:
    print("Install the server dependencies with python -m pip install -r requirements.txt")
    raise SystemExit(1)

def menu():
    init(DEFAULT_DB)
    while True:
        print("\n  POINT BLANK X    /    Private league\n")
        print("  1   Create a league and its first player")
        print("  2   Create a one-time invite code")
        print("  3   Start the server at 127.0.0.1:8787")
        print("  4   Replace a lost key with a one-time code")
        print("  5   Revoke player access")
        print("  6   Back up all leagues")
        print("  0   Exit\n")
        choice = input("  Choose  >  ").strip()
        if choice == "0":
            return
        if choice == "6":
            try:
                print("  Backup verified and saved to", backup(DEFAULT_DB))
            except (OSError, sqlite3.Error, ValueError) as error:
                print("  Backup failed.", error)
            continue
        if choice == "3":
            print("\nOpen http://127.0.0.1:8787 on this PC. To stop the server, press Ctrl+C.")
            uvicorn.run(create_app(DEFAULT_DB), host="127.0.0.1", port=8787,
                        proxy_headers=False, access_log=False)
            return
        action = {"1":"new", "2":"code", "4":"recover", "5":"revoke"}.get(choice)
        if not action:
            continue
        league = input("  League name  >  ").strip()
        name = input("  Player name  >  ").strip()
        if action in ("recover","revoke"):
            if input("  The old key or code will stop working. Type YES to proceed  >  ") != "YES":
                continue
        try:
            key = manage(DEFAULT_DB, action, league, name)
        except (ValueError, sqlite3.IntegrityError) as error:
            print("  Check the player and league names.", error)
            continue
        if action in ("code","recover"):
            print("  Give this code privately to "+name+". Enter it in Private League within 24 hours.\n  "+key)
        elif key:
            print("\n  Copy this key now. Only share it with " + name + ".\n\n  " + key)
        else:
            print("  Access revoked. Existing scores have been kept.")

if __name__ == "__main__":
    try:
        menu()
    except (EOFError, KeyboardInterrupt):
        pass
