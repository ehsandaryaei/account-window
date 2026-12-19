import base64
from dataclasses import replace
import json
import os
from pathlib import Path
import struct
import subprocess
import sys
import tempfile
import unittest
from unittest.mock import Mock, patch

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "unix"))

from account_data import AUTH, PROFILE, AccountError, Store, saved_identity, validate_profile
from desktop_runtime import (Desktop, NativeApp, check_backend, launch_command, launch_environment,
                             mac_arguments, matches_profile)


def token(payload):
    encoded = base64.urlsafe_b64encode(json.dumps(payload).encode()).decode().rstrip("=")
    return f"test.{encoded}.fixture"


class DesktopPreviewTests(unittest.TestCase):
    def setUp(self):
        temporary = tempfile.TemporaryDirectory(prefix="AccountWindow tests ")
        self.addCleanup(temporary.cleanup)
        self.root = Path(temporary.name).resolve()
        self.store = Store(self.root)
        self.row = self.store.create("Test")
        self.profile = self.store.profile(self.row)
        self.app = NativeApp(self.root / "ChatGPT.app", self.root / "ChatGPT", self.root / "Resources")

    def save_login(self, subject="user", workspace="other", access_email="person@example.test"):
        email = "person@example.test"
        identity = token({"sub": "user", "email": email, AUTH: {"chatgpt_account_id": "original", "user_id": "id"}})
        access = token({"sub": subject, PROFILE: {"email": access_email},
                        AUTH: {"chatgpt_account_id": workspace, "user_id": "id"}})
        login = {"tokens": {"account_id": "other", "id_token": identity, "access_token": access}}
        (self.profile.home / "auth.json").write_text(json.dumps(login), encoding="utf-8")

    def test_account_removal_only_changes_settings(self):
        self.save_login()
        self.store.backup(self.profile)
        other = self.store.create("Other")
        state = self.store.load()
        state["profiles"] = [self.row, other]
        self.store.save(state)
        history = self.profile.desktop / "history"
        history.write_text("fixture", encoding="utf-8")
        self.store.save(state | {"profiles": [other]})
        self.assertEqual(self.store.load()["profiles"], [other])
        self.assertEqual(history.read_text(encoding="utf-8"), "fixture")
        login = (self.profile.home / "auth.json").read_bytes()
        backup, = (self.root / "Backups" / self.profile.id).glob("*/auth.json")
        self.assertEqual(backup.read_bytes(), login)
        self.assertNotIn("access_token", self.store.path.read_text(encoding="utf-8"))

    def test_workspace_change_preserves_pin(self):
        self.save_login()
        pinned = replace(self.profile, account="original", email="person@example.test")
        self.assertEqual(saved_identity(pinned), ("original", "person@example.test", "other"))
        self.assertEqual(validate_profile(pinned), ("original", "person@example.test"))
        for values in ({"subject": "wrong"}, {"workspace": "wrong"}, {"access_email": "wrong"}):
            with self.subTest(values=values), self.assertRaises(AccountError):
                self.save_login(**values)
                validate_profile(pinned)

    def test_pinned_account_change_and_sqlite_override_block_launch(self):
        self.save_login()
        with self.assertRaisesRegex(AccountError, "pinned"):
            validate_profile(replace(self.profile, account="wrong"))
        config = self.profile.home / "config.toml"
        config.write_text('"sqlite_home" = "/somewhere/else"\n', encoding="utf-8")
        with self.assertRaisesRegex(AccountError, "sqlite_home"):
            validate_profile(self.profile)

    def test_launch_isolated_from_inherited_credentials(self):
        other = self.store.profile(self.store.create("Other"))
        inherited = {"CODEX_HOME": "wrong", "openai_api_key": "fixture",
                     "CHATGPT_ACCESS_TOKEN": "fixture", "DISPLAY": ":1"}
        env, overrides = launch_environment(self.profile, inherited)
        self.assertEqual(env, {"DISPLAY": ":1"} | overrides)
        self.assertEqual(env["CODEX_SQLITE_HOME"], str(self.profile.home))
        for platform, profile in (("darwin", self.profile), ("linux", other)):
            command, env = launch_command(platform, self.app, profile)
            self.assertIn(f"--user-data-dir={profile.desktop}", command)
            self.assertEqual(env["CODEX_HOME"], str(profile.home))
            self.assertEqual(env["CODEX_ELECTRON_USER_DATA_PATH"], str(profile.desktop))
        self.assertIn("--ozone-platform=x11", command)

    def test_exact_arguments_reject_prefix_duplicate_and_helper(self):
        directory = str(self.profile.desktop)
        argument = f"--user-data-dir={directory}"
        self.assertTrue(matches_profile(["ChatGPT", argument], self.profile.desktop))
        self.assertTrue(matches_profile(["ChatGPT", "--user-data-dir", directory], self.profile.desktop))
        for args in ([argument + "-wrong"], [argument, argument], [argument, "--type=renderer"],
                     ["--user-data-dir"], ["--user-data-dir", "--type"], ["--user-data-dir=relative"]):
            self.assertFalse(matches_profile(["ChatGPT", *args], self.profile.desktop))

    def test_macos_process_arguments_keep_spaces_and_ignore_environment(self):
        executable = "/Applications/Chat GPT.app/Contents/MacOS/ChatGPT"
        arguments = [executable, "--user-data-dir=/profile with spaces"]
        buffer = (struct.pack("=i", len(arguments)) + os.fsencode(executable) + b"\0\0"
                  + b"\0".join(map(os.fsencode, arguments)) + b"\0SECRET=fixture\0")
        self.assertEqual(mac_arguments(buffer), (executable, arguments))

    def test_unknown_executable_and_duplicates_are_rejected(self):
        desktop = Desktop("linux")
        desktop.process_ids = Mock(return_value=[11, 12])
        args = ["ChatGPT", f"--user-data-dir={self.profile.desktop}"]
        desktop.process = Mock(return_value=(str(self.app.executable), args))
        with self.assertRaisesRegex(AccountError, "More than one"):
            desktop.find_profile(self.app, self.profile)
        desktop.process.return_value = (str(self.root / "other"), args)
        with self.assertRaisesRegex(AccountError, "Another executable"):
            desktop.find_profile(self.app, self.profile)

    @unittest.skipUnless(sys.platform == "linux", "requires Linux /proc")
    def test_linux_real_processes_remain_distinct(self):
        executable = Path(sys.executable).resolve()
        app = NativeApp(executable, executable, self.root)
        other = self.store.profile(self.store.create("Other"))
        desktop = Desktop("linux")
        for profile in (self.profile, other):
            process = subprocess.Popen(
                [str(executable), "-c", "import time; time.sleep(20)",
                 f"--user-data-dir={profile.desktop}"],
            )
            self.addCleanup(process.wait, 5)
            self.addCleanup(process.terminate)
            self.assertEqual(desktop.find_profile(app, profile), process.pid)
        self.assertNotEqual(desktop.find_profile(app, self.profile), desktop.find_profile(app, other))

    @unittest.skipUnless(sys.platform in ("darwin", "linux"), "requires Unix pipe selection")
    def test_backend_checks_saved_identity_without_refresh(self):
        self.save_login()
        self.app.resources.mkdir()
        backend = self.app.resources / "codex"
        backend.write_text(
            "#!" + sys.executable + "\n"
            "import json, os, sys\n"
            "assert sys.argv[1:] == ['app-server']\n"
            "assert os.environ['CODEX_HOME'] == " + repr(str(self.profile.home)) + "\n"
            "for line in sys.stdin:\n"
            "    request = json.loads(line)\n"
            "    if request['method'] == 'initialize':\n"
            "        print(json.dumps({'id': request['id'], 'result': {}}), flush=True)\n"
            "    if request['method'] == 'account/read':\n"
            "        assert request['params'] == {'refreshToken': False}\n"
            "        result = {'account': {'email': 'PERSON@example.test'}}\n"
            "        print(json.dumps({'id': request['id'], 'result': result}), flush=True)\n",
            encoding="utf-8",
        )
        backend.chmod(0o700)
        self.assertEqual(check_backend(self.app, self.profile), ("original", "person@example.test"))

    def test_reuses_running_account_without_launch_or_backup(self):
        desktop = Desktop("linux")
        desktop.check_session = Mock()
        desktop.find_profile = Mock(return_value=15)
        desktop.activate = Mock(return_value="active")
        desktop.launch = Mock()
        backup = Mock()
        self.assertTrue(desktop.switch(self.app, self.profile, backup))
        desktop.activate.assert_called_once_with(15, self.app, self.profile)
        desktop.launch.assert_not_called()
        backup.assert_not_called()

    def test_hidden_account_does_not_launch_a_duplicate(self):
        desktop = Desktop("linux")
        desktop.check_session = Mock()
        desktop.find_profile = Mock(return_value=15)
        desktop.activate = Mock(return_value="missing")
        desktop.launch = Mock()
        with self.assertRaisesRegex(AccountError, "no accessible window"):
            desktop.switch(self.app, self.profile, Mock())
        desktop.launch.assert_not_called()

    @patch("desktop_runtime.run_command")
    @patch("desktop_runtime.time.sleep")
    def test_x11_focus_requires_observed_window_and_owner(self, _, run):
        desktop = Desktop("linux")
        desktop.owns_profile = Mock(return_value=True)
        desktop.x11_windows = Mock(return_value=[0x1234])
        desktop.x11_foreground = Mock(return_value=0x4567)
        self.assertEqual(desktop.activate(15, self.app, self.profile), "denied")
        run.assert_called_with(["wmctrl", "-ia", "0x1234"])
        desktop.x11_foreground.side_effect = [0x4567, 0x1234]
        self.assertEqual(desktop.activate(15, self.app, self.profile), "active")
        desktop.x11_foreground.side_effect = [0x4567] + [0x1234] * 8
        desktop.owns_profile.side_effect = [True] + [False] * 8
        self.assertEqual(desktop.activate(15, self.app, self.profile), "denied")


if __name__ == "__main__":
    unittest.main()
