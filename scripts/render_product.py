#!/usr/bin/env python3
"""Render packaging / extension files from shared/product.json."""

from __future__ import annotations

import argparse
import json
import sys
from pathlib import Path


ROOT = Path(__file__).resolve().parents[1]
PRODUCT_PATH = ROOT / "shared" / "product.json"
EXT_DIR = ROOT / "installer" / "linux" / "gnome-shell-extension"


def load_product() -> dict:
    return json.loads(PRODUCT_PATH.read_text(encoding="utf-8"))


def render_extension(product: dict, output_dir: Path) -> None:
    output_dir.mkdir(parents=True, exist_ok=True)

    js_template = (EXT_DIR / "extension.js.template").read_text(encoding="utf-8")
    js = js_template.replace("__PRODUCT_JSON__", json.dumps(product, indent=2))
    (output_dir / "extension.js").write_text(js, encoding="utf-8")

    meta_template = (EXT_DIR / "metadata.json.template").read_text(encoding="utf-8")
    meta = (
        meta_template
        .replace("__EXTENSION_UUID__", product["extensionUuid"])
        .replace("__DISPLAY_NAME__", product["displayName"])
    )
    (output_dir / "metadata.json").write_text(meta, encoding="utf-8")


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument(
        "action",
        choices=("get", "render-extension"),
        help="get <key> prints a product field; render-extension writes the GNOME extension",
    )
    parser.add_argument("key_or_outdir", nargs="?")
    args = parser.parse_args()

    product = load_product()

    if args.action == "get":
        if not args.key_or_outdir:
            print("Usage: render_product.py get <key>", file=sys.stderr)
            return 2
        value = product.get(args.key_or_outdir)
        if value is None:
            print(f"Unknown key: {args.key_or_outdir}", file=sys.stderr)
            return 1
        if isinstance(value, (dict, list)):
            json.dump(value, sys.stdout)
            print()
        else:
            print(value)
        return 0

    out = Path(args.key_or_outdir) if args.key_or_outdir else EXT_DIR / product["extensionUuid"]
    render_extension(product, out)
    print(out)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
