#!/usr/bin/env python3
"""Only unpack a bounded ZIP with files from a Unity generated web build."""
from pathlib import Path, PurePosixPath
import stat
import sys
import zipfile

archive, target = map(Path, sys.argv[1:])
if target.exists() or not archive.is_file() or archive.stat().st_size > 512 * 1024 * 1024:
    raise SystemExit("WebGL ZIP veya çıktı yolu geçersiz.")
with zipfile.ZipFile(archive) as z:
    files = z.infolist()
    if len(files) > 2048 or sum(f.file_size for f in files) > 800 * 1024 * 1024:
        raise SystemExit("WebGL ZIP beklenenden büyük.")
    seen = set()
    for f in files:
        name = f.filename.rstrip("/")
        p = PurePosixPath(name)
        parts = name.split("/")
        mode = stat.S_IFMT(f.external_attr >> 16)
        if (not name or "\\" in name or ":" in name or p.is_absolute() or
                any(x in {"", ".", ".."} for x in parts) or mode not in {0, stat.S_IFREG, stat.S_IFDIR} or
                f.flag_bits & 1 or name.casefold() in seen):
            raise SystemExit(f"ZIP içinde geçersiz dosya: {name!r}")
        if name != "index.html" and parts[0] not in {"Build", "TemplateData", "StreamingAssets"}:
            raise SystemExit(f"Beklenmeyen WebGL dosyası: {name!r}")
        seen.add(name.casefold())
    if "index.html" not in seen:
        raise SystemExit("ZIP kökünde index.html bulunmalı.")
    target.mkdir()
    z.extractall(target)
