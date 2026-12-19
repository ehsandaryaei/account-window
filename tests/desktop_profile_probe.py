"""Launch two clean profiles of the installed ChatGPT app for manual acceptance."""

import argparse
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile


def launch(app, profile, platform):
    home = profile / "codex"
    desktop = profile / "desktop"
    home.mkdir(mode=0o700, parents=True)
    desktop.mkdir(mode=0o700)
    overrides = {
        "CODEX_HOME": str(home),
        "CODEX_SQLITE_HOME": str(home),
        "CODEX_ELECTRON_USER_DATA_PATH": str(desktop),
    }
    env = {
        key: value
        for key, value in os.environ.items()
        if not key.upper().startswith(("CODEX_", "ELECTRON_", "OPENAI_", "OAI_"))
        and key.upper() != "CHATGPT_ACCESS_TOKEN"
    }
    env.update(overrides)
    profile_argument = f"--user-data-dir={desktop}"
    if platform == "darwin":
        command = ["/usr/bin/open", "-n"]
        for key, value in overrides.items():
            command.extend(["--env", f"{key}={value}"])
        command.extend([str(app), "--args", profile_argument])
        subprocess.run(command, env=env, check=True)
    else:
        process = subprocess.Popen(
            [str(app), profile_argument], env=env, start_new_session=True,
            stdin=subprocess.DEVNULL, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL,
        )
        try:
            code = process.wait(timeout=2)
        except subprocess.TimeoutExpired:
            return
        if code:
            raise RuntimeError(f"ChatGPT exited during launch (status {code}).")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--app", type=Path, help="Installed ChatGPT.app bundle or Linux launcher")
    args = parser.parse_args()
    if sys.platform == "darwin":
        app = (args.app or Path("/Applications/ChatGPT.app")).expanduser().resolve()
        if not (app / "Contents" / "Info.plist").is_file():
            parser.error("Set --app to the installed ChatGPT.app bundle.")
    elif sys.platform == "linux":
        if not (os.environ.get("DISPLAY") or os.environ.get("WAYLAND_DISPLAY")):
            parser.error("Run this probe from a Linux desktop session.")
        launcher = args.app or shutil.which("chatgpt")
        if not launcher:
            parser.error("Install the official ChatGPT app or provide its path with --app.")
        app = Path(launcher).expanduser().absolute()
        if not app.is_file() or not os.access(app, os.X_OK):
            parser.error("Set --app to an executable ChatGPT launcher.")
    else:
        parser.error("Run this probe on macOS or Linux.")

    root = Path(tempfile.mkdtemp(prefix="accountwindow-probe-"))
    print(f"Test profiles are stored at {root}", flush=True)
    try:
        launch(app, root / "A", sys.platform)
        input("Sign in to test account A in the new window. Leave it open, then press Enter here: ")
        launch(app, root / "B", sys.platform)
    except (OSError, EOFError, RuntimeError, subprocess.CalledProcessError) as error:
        parser.exit(1, f"Probe stopped: {error}\n")
    print("Check that window B starts signed out. Sign in to test account B, then switch A → B → A.")
    print("For each switch, check the account shown in the target window and confirm both windows remain open.")


if __name__ == "__main__":
    main()
