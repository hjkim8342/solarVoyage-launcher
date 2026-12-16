#!/usr/bin/env python3
"""manifest.json 고치기 (배포 스크립트가 부른다).

  manifest.py game     VERSION MAC_ZIP WIN_ZIP MAC_URL WIN_URL NOTES_FILE
  manifest.py launcher VERSION MAC_ZIP WIN_ZIP MAC_URL WIN_URL MAC_DMG MAC_DMG_URL

mac · windows zip은 런처가 스스로 업데이트할 때, macDmg는 사람이 웹페이지에서 받을 때 쓴다.

NOTES_FILE: 한 줄에 소식 하나. 게임 버전을 올리면 history 맨 앞에 넣는다.
"""
import datetime, hashlib, json, os, sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
PATH = os.path.join(ROOT, "manifest.json")


def package(zip_path, url):
    h = hashlib.sha256()
    with open(zip_path, "rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""):
            h.update(chunk)
    return {"url": url, "size": os.path.getsize(zip_path), "sha256": h.hexdigest().upper()}


def main():
    kind, version, mac_zip, win_zip, mac_url, win_url = sys.argv[1:7]
    m = json.load(open(PATH, encoding="utf-8")) if os.path.exists(PATH) else {"game": {}, "launcher": {}, "history": []}
    today = datetime.date.today().strftime("%Y.%m.%d")
    entry = {"version": version, "mac": package(mac_zip, mac_url), "windows": package(win_zip, win_url)}
    if kind == "game":
        notes = [l.strip() for l in open(sys.argv[7], encoding="utf-8") if l.strip()]
        entry["date"] = today
        m["game"] = entry
        m["history"] = [h for h in m.get("history", []) if h.get("version") != version]
        m["history"].insert(0, {"version": version, "date": today, "notes": notes})
    elif kind == "launcher":
        entry["macDmg"] = package(sys.argv[7], sys.argv[8])
        m["launcher"] = entry
    else:
        sys.exit("kind는 game 또는 launcher")
    with open(PATH, "w", encoding="utf-8") as f:
        json.dump(m, f, ensure_ascii=False, indent=2)
        f.write("\n")
    print(f"manifest.json: {kind} {version}")


if __name__ == "__main__":
    main()
