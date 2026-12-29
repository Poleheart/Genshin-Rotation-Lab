"""Prepare and audit the optional offline reference images used by the Android UI.

No user input, roster or game installation is read. Network is opt-in via
--fetch. The pinned inventory is the only allowed source of asset names.
"""
import argparse
import base64
import hashlib
import json
from collections import Counter
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path
import re
import struct
import time
from urllib.request import Request, urlopen

ROOT = Path(__file__).resolve().parents[1]
INDEX = ROOT / "art" / "catalog.tsv"
CACHE = ROOT / "out" / "artbuild" / "incoming"
ELEMENTS = "https://raw.githubusercontent.com/theBowja/genshin-db/e6c893cb33a7bcdc827b4ac8aec499ba6292b08e/src/data/image/elements.json"


def load_index():
    groups, files = {}, {}
    for line in INDEX.read_text("utf-8").splitlines():
        key, name, digest = line.split("\t")
        if (not re.fullmatch(r"(?:[pew]/[a-z0-9]+|r/[a-z0-9]+/[0-4]|t/[a-z0-9]+/(?:attack|skill|burst))", key)
                or not re.fullmatch(r"[a-zA-Z0-9_-]{1,110}", name)
                or not re.fullmatch(r"[a-f0-9]{64}", digest)
                or key in groups or files.get(name, digest) != digest):
            raise ValueError("Invalid icon entry: " + key)
        groups[key] = name
        files[name] = digest
    for key in groups:
        if key.startswith("p/"):
            for kind in ("attack", "skill", "burst"):
                if "t/" + key[2:] + "/" + kind not in groups:
                    raise ValueError("Missing skill icon: " + key + "/" + kind)
    return groups, files


def download(url):
    request = Request(url, headers={"User-Agent": "RotationLab-reference/1.0"})
    with urlopen(request, timeout=35) as response:
        return response.read(1_048_577)


def valid(data, digest):
    return (24 <= len(data) <= 1_048_576 and data.startswith(b"\x89PNG\r\n\x1a\n")
            and data[-8:-4] == b"IEND" and all(24 <= x <= 512 for x in struct.unpack(">II", data[16:24]))
            and hashlib.sha256(data).hexdigest() == digest)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--fetch", action="store_true", help="download missing images with the pinned hashes")
    args = parser.parse_args()
    groups, files = load_index()
    pending = []
    for key, digest in files.items():
        f = CACHE / (key + ".png")
        if f.is_symlink() or (f.exists() and not valid(f.read_bytes(), digest)):
            raise SystemExit("Unexpected cached image: " + str(f))
        if not f.exists():
            pending.append(key)
    if pending and not args.fetch:
        raise SystemExit(f"Missing {len(pending)} reference icons. Run again with --fetch to prepare them.")
    if pending:
        CACHE.mkdir(exist_ok=True, parents=True)
        elements = json.loads(download(ELEMENTS)) if any(k.startswith("element_") for k in pending) else {}

        def prepare(name):
            try:
                if name.startswith("element_"):
                    blob = base64.b64decode(elements[name[8:]]["base64"].split(",")[1], validate=True)
                else:
                    time.sleep(.33)
                    blob = download("https://enka.network/ui/" + name + ".png")
                if not valid(blob, files[name]):
                    return name + " (different bytes)"
                f = CACHE / (name + ".png")
                with f.open("xb") as stream:
                    stream.write(blob)
            except (OSError, ValueError, KeyError) as error:
                return f"{name} ({type(error).__name__})"

        with ThreadPoolExecutor(max_workers=4) as pool:
            errors = [s for s in pool.map(prepare, pending) if s]
        if errors:
            raise SystemExit(f"Unresolved icons: {len(errors)}. " + ", ".join(errors[:10]))
    print(f"Verified {len(files)} images and {len(groups)} references", dict(Counter(k[0] for k in groups)))


if __name__ == "__main__":
    main()
