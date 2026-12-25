"""Find newer AccountWindow packages in the public GitHub release list."""

from dataclasses import dataclass
import json
from pathlib import Path
import platform
import re
import ssl
import subprocess
import sys
from urllib.request import Request, urlopen


REPOSITORY = "ehsandaryaei/account-window"
RELEASES = f"https://github.com/{REPOSITORY}/releases"
API = f"https://api.github.com/repos/{REPOSITORY}/releases"
PAGE_SIZE = 30
MAX_RESPONSE = 4_000_000
VERSION_PATTERN = r"(?:0|[1-9][0-9]{0,9})\.(?:0|[1-9][0-9]{0,9})\.(?:0|[1-9][0-9]{0,9})"


def parse_version(text):
    if isinstance(text, str) and re.fullmatch(VERSION_PATTERN, text):
        return tuple(map(int, text.split(".")))
    return None


def installed_version():
    directory = Path(sys._MEIPASS) if getattr(sys, "frozen", False) else Path(__file__).resolve().parents[1]
    return (directory / "VERSION").read_text(encoding="ascii").strip()


def package_target(system, machine):
    architecture = {"x86_64": "x64", "amd64": "x64", "arm64": "arm64", "aarch64": "arm64"}.get(machine.lower())
    if not architecture:
        return None
    if system == "darwin":
        return f"macos-{architecture}.zip"
    if system == "linux":
        return f"linux-{architecture}.tar.gz"
    return None


def native_machine():
    machine = platform.machine()
    if sys.platform == "darwin" and machine == "x86_64":
        # A translated Intel build can also update to the native Apple Silicon package.
        try:
            result = subprocess.run(["/usr/sbin/sysctl", "-n", "hw.optional.arm64"],
                                    capture_output=True, timeout=2, check=False)
            if result.returncode == 0 and result.stdout.strip() == b"1":
                return "arm64"
        except (OSError, subprocess.TimeoutExpired):
            pass
    return machine


@dataclass(frozen=True)
class ReleaseUpdate:
    version: str
    preview: bool
    download_url: str
    notes_url: str


def select_update(releases, installed, target, include_previews):
    best = None
    for release in releases:
        if not isinstance(release, dict) or release.get("draft"):
            continue
        preview = bool(release.get("prerelease"))
        tag = release.get("tag_name")
        if (preview and not include_previews) or not isinstance(tag, str) or not tag.startswith("v"):
            continue
        version = parse_version(tag[1:])
        if version is None or version <= installed:
            continue
        package = f"AccountWindow-{tag[1:]}-{target}"
        assets = release.get("assets")
        if isinstance(assets, list) and any(isinstance(asset, dict) and asset.get("name") == package
                                            and asset.get("state") == "uploaded" for asset in assets):
            installed = version
            best = ReleaseUpdate(tag[1:], preview, f"{RELEASES}/download/{tag}/{package}", f"{RELEASES}/tag/{tag}")
    return best


def release_tls_context():
    context = ssl.create_default_context()
    if getattr(sys, "frozen", False):
        # A standalone macOS build can run without Python's system-wide CA bundle.
        import certifi
        context.load_verify_locations(cafile=certifi.where())
    return context


def find_update():
    target = package_target(sys.platform, native_machine())
    if target is None:
        return None
    installed = parse_version(installed_version())
    if installed is None:
        raise ValueError("Invalid installed version.")
    context = release_tls_context()
    best, page = None, 1
    while True:
        request = Request(f"{API}?per_page={PAGE_SIZE}&page={page}",
                          headers={"Accept": "application/vnd.github+json", "User-Agent": "AccountWindow"})
        with urlopen(request, timeout=8, context=context) as response:
            data = response.read(MAX_RESPONSE + 1)
        if len(data) > MAX_RESPONSE:
            raise ValueError("GitHub release list is too large.")
        releases = json.loads(data)
        if not isinstance(releases, list):
            raise ValueError("GitHub did not return a release list.")
        update = select_update(releases, installed, target, include_previews=False)
        if update is not None:
            best, installed = update, parse_version(update.version)
        if len(releases) < PAGE_SIZE:
            return best
        page += 1
