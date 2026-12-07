#!/usr/bin/env python3
"""Check the generated Unity payload before publishing it to GitHub Pages."""
import hashlib
import json
from pathlib import Path
import re
import shutil
import sys

src, dst, sha = Path(sys.argv[1]), Path(sys.argv[2]), sys.argv[3]
if not re.fullmatch(r"[0-9a-f]{40}", sha):
    raise SystemExit("Commit SHA is invalid.")
matches = [p for p in src.rglob("index.html") if (p.parent / "Build").is_dir()]
if len(matches) != 1:
    raise SystemExit(f"Expected one Unity WebGL index, got {matches}")
index = matches[0]
html = index.read_text()
if "{{{" in html or "createUnityInstance" not in html:
    raise SystemExit("Unity template was not processed correctly.")
manifest = {}
for pattern in (r"loader\.src='(Build/[^']+)'",r"dataUrl:'(Build/[^']+)'",
                r"frameworkUrl:'(Build/[^']+)'",r"codeUrl:'(Build/[^']+)'"):
    m = re.search(pattern,html)
    if not m:
        raise SystemExit(f"WebGL template failed to produce {pattern}")
    url = m.group(1)
    f = index.parent / url
    if not f.resolve().is_relative_to(index.parent.resolve()) or not f.is_file() or f.stat().st_size == 0:
        raise SystemExit(f"Missing or invalid runtime file: {url}")
    h = hashlib.sha256()
    with f.open("rb") as stream:
        for block in iter(lambda: stream.read(1024*1024), b""):
            h.update(block)
    manifest[url] = {"bytes": f.stat().st_size,"sha256":h.hexdigest()}
if dst.exists():
    raise SystemExit(f"Staging destination already exists: {dst}")
shutil.copytree(index.parent,dst)
(dst / ".nojekyll").touch()
(dst / "build.json").write_text(json.dumps({"commit":sha,"files":manifest}, indent=2)+"\n")
print("Unity WebGL package verified:", ", ".join(manifest))
