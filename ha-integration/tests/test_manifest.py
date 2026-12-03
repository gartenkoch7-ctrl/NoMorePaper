"""The manifest names the version HACS shows; M6 added the contract sensors, so it is no longer 0.1.0."""

import json
from pathlib import Path

MANIFEST = Path(__file__).resolve().parents[2] / "custom_components" / "nomorepaper" / "manifest.json"


def test_manifest_version_is_the_m6_release() -> None:
    manifest = json.loads(MANIFEST.read_text(encoding="utf-8"))

    assert manifest["domain"] == "nomorepaper"
    assert manifest["version"] == "0.2.0"
