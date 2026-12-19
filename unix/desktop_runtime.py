"""Launch the installed native client and verify window activation by process."""

import ctypes
from dataclasses import dataclass
import json
import os
from pathlib import Path
import re
import selectors
import shutil
import struct
import subprocess
import sys
import time

from account_data import AccountError, same_identity, validate_profile


@dataclass(frozen=True)
class NativeApp:
    entry: Path
    executable: Path
    resources: Path


def native_app(platform, selection=""):
    if platform == "darwin":
        import plistlib
        bundle = Path(selection or "/Applications/ChatGPT.app").expanduser().resolve()
        try:
            with (bundle / "Contents" / "Info.plist").open("rb") as handle:
                executable_name = plistlib.load(handle)["CFBundleExecutable"]
            if not isinstance(executable_name, str) or Path(executable_name).name != executable_name:
                raise ValueError()
        except (OSError, KeyError, ValueError, plistlib.InvalidFileException) as error:
            raise AccountError("Choose the installed ChatGPT.app bundle.") from error
        executable = bundle / "Contents" / "MacOS" / executable_name
        app = NativeApp(bundle, executable.resolve(), bundle / "Contents" / "Resources")
    else:
        executable = Path(selection or "/usr/lib/chatgpt/ChatGPT").expanduser().resolve()
        app = NativeApp(executable, executable, executable.parent / "resources")
    if not app.executable.is_file() or not os.access(app.executable, os.X_OK):
        raise AccountError("Choose the installed ChatGPT executable.")
    return app


def validate_installation(app):
    marker = b"CODEX_ELECTRON_USER_DATA_PATH"
    try:
        with (app.resources / "app.asar").open("rb") as handle:
            tail = b""
            while chunk := handle.read(1024 * 1024):
                if marker in tail + chunk:
                    return
                tail = chunk[-len(marker):]
    except OSError as error:
        raise AccountError("The installed app's resources could not be read.") from error
    raise AccountError("This ChatGPT build is missing the independent-profile startup option.")


def launch_environment(profile, inherited):
    overrides = {
        "CODEX_HOME": str(profile.home),
        "CODEX_SQLITE_HOME": str(profile.home),
        "CODEX_ELECTRON_USER_DATA_PATH": str(profile.desktop),
    }
    clean = {key: value for key, value in inherited.items()
             if not key.upper().startswith(("CODEX_", "ELECTRON_", "OPENAI_", "OAI_"))
             and key.upper() != "CHATGPT_ACCESS_TOKEN"}
    return external_environment(clean) | overrides, overrides


def external_environment(inherited):
    env = dict(inherited)
    if getattr(sys, "frozen", False):
        if "LD_LIBRARY_PATH_ORIG" in env:
            env["LD_LIBRARY_PATH"] = env.pop("LD_LIBRARY_PATH_ORIG")
        else:
            env.pop("LD_LIBRARY_PATH", None)
        bundle = getattr(sys, "_MEIPASS", None)
        for key in ("TCL_LIBRARY", "TK_LIBRARY"):
            if bundle and env.get(key, "").startswith(bundle + os.sep):
                env.pop(key)
    return env


def launch_command(platform, app, profile):
    env, overrides = launch_environment(profile, os.environ)
    argument = f"--user-data-dir={profile.desktop}"
    if platform == "darwin":
        command = ["/usr/bin/open", "-n"]
        for key, value in overrides.items():
            command.extend(("--env", f"{key}={value}"))
        command.extend((str(app.entry), "--args", argument))
    else:
        command = [str(app.entry), argument, "--ozone-platform=x11"]
    return command, env


def matches_profile(args, desktop):
    paths = []
    arguments = iter(args[1:])
    for arg in arguments:
        if arg == "--type" or arg.startswith("--type="):
            return False
        if arg == "--user-data-dir":
            value = next(arguments, "")
            if not value or value.startswith("--"):
                return False
            paths.append(value)
        elif arg.startswith("--user-data-dir="):
            paths.append(arg.partition("=")[2])
    return (len(paths) == 1 and os.path.isabs(paths[0])
            and os.path.realpath(paths[0]) == str(desktop))


def mac_arguments(buffer):
    if len(buffer) < 5:
        return "", []
    count = struct.unpack_from("=i", buffer)[0]
    executable, separator, argv = buffer[4:].partition(b"\0")
    if not separator or count <= 0:
        return "", []
    # KERN_PROCARGS2 appends the environment after argc NUL-terminated arguments.
    parts = argv.lstrip(b"\0").split(b"\0", count)
    if len(parts) != count + 1:
        return "", []
    return os.fsdecode(executable), [os.fsdecode(arg) for arg in parts[:count]]


def run_command(command, timeout=5):
    result = subprocess.run(command, stdin=subprocess.DEVNULL, capture_output=True,
                            text=True, errors="replace", timeout=timeout, check=True,
                            env=external_environment(os.environ))
    return result.stdout.strip()


class Desktop:
    def __init__(self, platform):
        self.platform = platform
        if platform == "darwin":
            self.sysctl = ctypes.CDLL("/usr/lib/libSystem.B.dylib").sysctl
            self.sysctl.argtypes = (ctypes.POINTER(ctypes.c_int), ctypes.c_uint,
                                    ctypes.c_void_p, ctypes.POINTER(ctypes.c_size_t),
                                    ctypes.c_void_p, ctypes.c_size_t)

    def check_session(self):
        if self.platform == "linux":
            if not os.environ.get("DISPLAY") or not all(shutil.which(x) for x in ("wmctrl", "xprop")):
                raise AccountError("Window switching needs X11 or XWayland, wmctrl, and xprop.")
            try:
                run_command(["wmctrl", "-m"])
            except (subprocess.SubprocessError, OSError) as error:
                raise AccountError("The X11 window manager could not be reached.") from error

    def process_ids(self):
        if self.platform == "darwin":
            output = run_command(["/bin/ps", "-ax", "-o", "uid=", "-o", "pid="])
            for line in output.splitlines():
                uid, pid = line.split()
                if int(uid) == os.getuid():
                    yield int(pid)
        else:
            for entry in Path("/proc").iterdir():
                if entry.name.isdecimal():
                    try:
                        if entry.stat().st_uid == os.getuid():
                            yield int(entry.name)
                    except (FileNotFoundError, PermissionError, ProcessLookupError):
                        continue

    def process(self, pid):
        if self.platform == "darwin":
            query = (ctypes.c_int * 3)(1, 49, pid)  # CTL_KERN, KERN_PROCARGS2, pid
            size = ctypes.c_size_t()
            if self.sysctl(query, 3, None, ctypes.byref(size), None, 0) != 0 or not size.value:
                return "", []
            raw = ctypes.create_string_buffer(size.value)
            if self.sysctl(query, 3, raw, ctypes.byref(size), None, 0) != 0:
                return "", []
            return mac_arguments(raw.raw[:size.value])
        entry = Path("/proc") / str(pid)
        try:
            executable = os.readlink(entry / "exe").removesuffix(" (deleted)")
            raw = (entry / "cmdline").read_bytes()
        except (FileNotFoundError, PermissionError, ProcessLookupError):
            return "", []
        return executable, [os.fsdecode(arg) for arg in raw.rstrip(b"\0").split(b"\0")]

    def owns_profile(self, pid, app, profile):
        executable, argv = self.process(pid)
        return (matches_profile(argv, profile.desktop)
                and os.path.realpath(executable) == str(app.executable))

    def find_profile(self, app, profile):
        matches = []
        for pid in self.process_ids():
            executable, argv = self.process(pid)
            if matches_profile(argv, profile.desktop):
                if os.path.realpath(executable) != str(app.executable):
                    raise AccountError("Another executable is using this profile.")
                matches.append(pid)
        if len(matches) > 1:
            raise AccountError("More than one main process matches this profile.")
        return matches[0] if matches else None

    def launch(self, app, profile):
        command, env = launch_command(self.platform, app, profile)
        if self.platform == "darwin":
            subprocess.run(command, cwd=profile.root, env=env, stdin=subprocess.DEVNULL,
                           stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL,
                           timeout=15, check=True)
        else:
            return subprocess.Popen(command, cwd=profile.root, env=env, start_new_session=True,
                                    stdin=subprocess.DEVNULL, stdout=subprocess.DEVNULL,
                                    stderr=subprocess.DEVNULL)

    def x11_windows(self, pid):
        windows = []
        for row in run_command(["wmctrl", "-lp"]).splitlines():
            columns = row.split(maxsplit=4)
            if (len(columns) == 5 and columns[2] == str(pid)
                    and re.fullmatch(r"0x[0-9a-fA-F]+", columns[0])):
                windows.append(int(columns[0], 16))
        return windows

    def x11_foreground(self):
        output = run_command(["xprop", "-root", "_NET_ACTIVE_WINDOW"])
        match = re.search(r"window id #\s*(0x[0-9a-fA-F]+)", output)
        return int(match[1], 16) if match else None

    def activate(self, pid, app, profile):
        if not self.owns_profile(pid, app, profile):
            return "missing"
        if self.platform == "darwin":
            try:
                status = run_command(
                    ["/usr/bin/osascript", "-e", MAC_ACTIVATE, str(pid)], timeout=15,
                )
            except subprocess.CalledProcessError as error:
                raise AccountError("Allow this launcher to control System Events in macOS "
                                   "Accessibility and Automation settings.") from error
            if status == "active" and not self.owns_profile(pid, app, profile):
                return "missing"
            return status
        windows = self.x11_windows(pid)
        if not windows:
            return "missing"
        foreground = self.x11_foreground()
        target = foreground if foreground in windows else windows[0]
        run_command(["wmctrl", "-ia", hex(target)])
        for _ in range(8):
            if (self.x11_foreground() == target and target in self.x11_windows(pid)
                    and self.owns_profile(pid, app, profile)):
                return "active"
            time.sleep(0.06)
        return "denied"

    def switch(self, app, profile, backup):
        self.check_session()
        validate_profile(profile)
        pid = self.find_profile(app, profile)
        if pid is not None:
            state = self.activate(pid, app, profile)
            if state == "missing":
                raise AccountError("This account is running with no accessible window. "
                                   "Restore it in ChatGPT or quit that instance before reopening it.")
            return state == "active"
        validate_installation(app)
        backup(profile)
        process = self.launch(app, profile)
        end = time.monotonic() + 35
        while time.monotonic() < end:
            pid = self.find_profile(app, profile)
            if pid is not None:
                state = self.activate(pid, app, profile)
                if state != "missing":
                    return state == "active"
            elif process is not None and process.poll() not in (None, 0):
                raise AccountError("The installed app exited before its window was ready.")
            time.sleep(0.4)
        raise AccountError("The account window could not be verified. Check the native app before retrying.")


MAC_ACTIVATE = """
on run argv
    set targetPID to (item 1 of argv) as integer
    tell application "System Events"
        set matches to application processes whose unix id is targetPID
        if (count of matches) is 0 then return "missing"
        set targetProcess to item 1 of matches
        tell targetProcess
            if unix id is not targetPID then return "missing"
            if (count of windows) is 0 then return "missing"
            set visible to true
            set targetWindow to first window
            if (value of attribute "AXMinimized" of targetWindow) is true then
                set value of attribute "AXMinimized" of targetWindow to false
            end if
            set frontmost to true
            perform action "AXRaise" of targetWindow
        end tell
        repeat 8 times
            set activePID to unix id of first application process whose frontmost is true
            if activePID is targetPID and (value of attribute "AXMain" of targetWindow) is true and ¬
                (value of attribute "AXMinimized" of targetWindow) is false then return "active"
            delay 0.06
        end repeat
    end tell
    return "denied"
end run
"""


def check_backend(app, profile):
    account, email = validate_profile(profile)
    if not account or not email:
        raise AccountError("Sign in to this profile in the native app first.")
    candidates = (app.resources / "codex", app.resources / "bin" / "codex")
    executable = next((path for path in candidates if path.is_file() and os.access(path, os.X_OK)), None)
    if executable is None:
        raise AccountError("The installed app's bundled Codex backend could not be found.")
    env, _ = launch_environment(profile, os.environ)
    process = subprocess.Popen([str(executable), "app-server"], cwd=profile.root, env=env,
                               stdin=subprocess.PIPE, stdout=subprocess.PIPE,
                               stderr=subprocess.DEVNULL)
    try:
        with selectors.DefaultSelector() as selector:
            selector.register(process.stdout, selectors.EVENT_READ)
            buffered = b""

            def send(message):
                process.stdin.write(json.dumps(message).encode() + b"\n")
                process.stdin.flush()

            def receive(request_id):
                nonlocal buffered
                deadline = time.monotonic() + 12
                while time.monotonic() < deadline:
                    if b"\n" not in buffered:
                        if not selector.select(max(0, deadline - time.monotonic())):
                            break
                        chunk = os.read(process.stdout.fileno(), 8192)
                        if not chunk or len(buffered) + len(chunk) > 1024 * 1024:
                            break
                        buffered += chunk
                        continue
                    line, buffered = buffered.split(b"\n", 1)
                    response = json.loads(line)
                    if isinstance(response, dict) and response.get("id") == request_id:
                        if isinstance(response.get("result"), dict) and "error" not in response:
                            return response["result"]
                        break
                raise AccountError("The native identity service did not return a usable response.")

            send({"id": 1, "method": "initialize",
                  "params": {"clientInfo": {"name": "account_window", "version": "0.1.0"}}})
            receive(1)
            send({"method": "initialized", "params": {}})
            send({"id": 2, "method": "account/read", "params": {"refreshToken": False}})
            returned = receive(2).get("account")
            current_account, current_email = validate_profile(profile)
            native_email = returned.get("email") if isinstance(returned, dict) else None
            if (not isinstance(native_email, str) or not same_identity(email, native_email, email=True)
                    or current_account != account or not same_identity(email, current_email, email=True)):
                raise AccountError("The native backend identity differs from the saved account.")
    finally:
        process.stdin.close()
        try:
            process.wait(timeout=1)
        except subprocess.TimeoutExpired:
            process.kill()
            process.wait()
        process.stdout.close()
    return account, email
