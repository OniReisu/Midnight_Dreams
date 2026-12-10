#!/usr/bin/env python3
"""
rebrand.py - turns the upstream product name into yours, after every upstream merge or pasted fix.

  python tools/rebrand.py            dry run: lists what would change (changes nothing)
  python tools/rebrand.py --apply    rewrites the files
  python tools/rebrand.py --check    exit code 1 if anything still needs renaming (for a git hook / CI)
  python tools/rebrand.py --staged --apply   only files staged in git (use from a pre-commit hook)

Only tracked text files are touched. Namespaces like Skua.Core are NOT renamed. Lines that build folder paths,
URLs or global mutex names are skipped on purpose (renaming them would move your AppData folder or break updates).
Edit branding.json to change the new name or add rules.
"""
import argparse, json, os, re, subprocess, sys

# Dry-run output may include Unicode from source files (for example ✦).
# Avoid crashing when Windows redirects output through a legacy code page.
if hasattr(sys.stdout, "reconfigure"):
    sys.stdout.reconfigure(errors="backslashreplace")

def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--root", default=".")
    ap.add_argument("--config", default=os.path.join(os.path.dirname(os.path.abspath(__file__)), "branding.json"))
    ap.add_argument("--apply", action="store_true")
    ap.add_argument("--check", action="store_true")
    ap.add_argument("--staged", action="store_true")
    ap.add_argument("--verbose", action="store_true", help="print every changed line")
    a = ap.parse_args()

    cfg = json.load(open(a.config, encoding="utf-8"))
    sub = {"identifier": cfg["identifier"], "display": cfg["display"]}
    rules = [(re.compile(r["regex"]), r["to"].format(**sub), bool(r.get("even_in_skipped"))) for r in cfg["rules"]]
    skip_lines = [re.compile(p) for p in cfg.get("skipLines", [])]
    skip_paths = cfg.get("skipPaths", [])

    git = ["git", "-C", a.root]
    cmd = git + (["diff", "--cached", "--name-only", "--diff-filter=ACMR"] if a.staged else ["ls-files"])
    files = subprocess.run(cmd, capture_output=True, text=True, check=True).stdout.splitlines()

    total_files = total_lines = skipped_lines = 0
    for rel in files:
        norm = "/" + rel.replace("\\", "/")
        if any(p in norm for p in skip_paths):
            continue
        path = os.path.join(a.root, rel)
        try:
            raw = open(path, "rb").read()
        except OSError:
            continue
        if b"\0" in raw:
            continue
        bom = raw.startswith(b"\xef\xbb\xbf")
        try:
            text = raw.decode("utf-8-sig" if bom else "utf-8")
        except UnicodeDecodeError:
            continue
        if not re.search("(?i)vibe ?skua", text):
            continue
        out, changed = [], 0
        for line in text.splitlines(keepends=True):
            new = line
            is_skip = any(p.search(line) for p in skip_lines)
            for rx, to, always in rules:
                if is_skip and not always:
                    continue
                new = rx.sub(to, new)
            if new != line:
                changed += 1
                if a.verbose or not a.apply:
                    print(f"{rel}: {line.strip()[:110]}  ->  {new.strip()[:110]}")
            elif is_skip and re.search("(?i)vibe ?skua", line):
                skipped_lines += 1
            out.append(new)
        if changed:
            total_files += 1
            total_lines += changed
            if a.apply:
                data = "".join(out).encode("utf-8")
                open(path, "wb").write((b"\xef\xbb\xbf" if bom else b"") + data)
                if a.staged:
                    subprocess.run(git + ["add", rel], check=True)
    mode = "rewrote" if a.apply else "would change"
    print(f"\n{mode} {total_lines} line(s) in {total_files} file(s); {skipped_lines} line(s) kept on purpose (paths/URLs/mutexes).")
    if a.check and total_lines:
        sys.exit(1)

if __name__ == "__main__":
    main()
