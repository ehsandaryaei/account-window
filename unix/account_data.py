"""Local profiles and saved identity for the macOS and Linux preview."""

import base64
from dataclasses import dataclass
import json
import os
from pathlib import Path
import re
import tempfile
import uuid


class AccountError(Exception):
    pass


def atomic_write(path, data):
    handle = tempfile.NamedTemporaryFile(dir=path.parent, delete=False)
    temporary = Path(handle.name)
    try:
        with handle:
            handle.write(data)
            handle.flush()
            os.fsync(handle.fileno())
        temporary.replace(path)
    finally:
        temporary.unlink(missing_ok=True)


@dataclass(frozen=True)
class Profile:
    id: str
    name: str
    root: Path
    account: str = ""
    email: str = ""

    @property
    def home(self):
        return self.root / "codex"

    @property
    def desktop(self):
        return self.root / "desktop"


class Store:
    def __init__(self, directory):
        self.directory = directory.resolve()
        self.directory.mkdir(mode=0o700, parents=True, exist_ok=True)
        self.profiles_directory = self.directory / "Profiles"
        self.profiles_directory.mkdir(mode=0o700, exist_ok=True)
        if self.profiles_directory.is_symlink():
            raise AccountError("The profile directory must be local to AccountWindow.")
        self.path = self.directory / "settings.json"

    def load(self):
        if not self.path.exists():
            return {"version": 1, "profiles": [], "language": "en", "app": ""}
        try:
            data = json.loads(self.path.read_text(encoding="utf-8"))
            if not isinstance(data, dict) or data["version"] != 1:
                raise ValueError()
            if data["language"] not in ("en", "fa") or not isinstance(data["app"], str):
                raise ValueError()
            if not isinstance(data["profiles"], list):
                raise ValueError()
            profiles = [self.profile(row) for row in data["profiles"]]
            if len({profile.id for profile in profiles}) != len(profiles):
                raise ValueError()
            return data
        except (ValueError, KeyError, TypeError) as error:
            raise AccountError("The AccountWindow settings format is invalid.") from error

    def save(self, data):
        atomic_write(self.path, (json.dumps(data, ensure_ascii=False) + "\n").encode())

    def profile(self, row):
        profile_id = row["id"]
        if not re.fullmatch(r"[a-f0-9]{32}", profile_id):
            raise ValueError()
        values = (row["name"], row.get("account", ""), row.get("email", ""))
        if not all(isinstance(value, str) for value in values) or not values[0].strip():
            raise ValueError()
        return Profile(profile_id, values[0], self.profiles_directory / profile_id, *values[1:])

    def create(self, name):
        row = {"id": uuid.uuid4().hex, "name": name}
        profile = self.profile(row)
        profile.root.mkdir(mode=0o700)
        profile.home.mkdir(mode=0o700)
        profile.desktop.mkdir(mode=0o700)
        atomic_write(profile.home / "config.toml", b'cli_auth_credentials_store = "file"\n')
        return row

    def backup(self, profile):
        login = profile.home / "auth.json"
        if not login.is_file():
            return
        root = self.directory / "Backups" / profile.id
        root.mkdir(mode=0o700, parents=True, exist_ok=True)
        if root.resolve() != root:
            raise AccountError("The login backup path points outside its own folder.")
        recovery = Path(tempfile.mkdtemp(dir=root))
        data = login.read_bytes()
        atomic_write(recovery / "auth.json", data)
        if (recovery / "auth.json").read_bytes() != data:
            raise AccountError("The login backup could not be verified.")
        config = profile.home / "config.toml"
        if config.is_file():
            atomic_write(recovery / "config.toml", config.read_bytes())


AUTH = "https://api.openai.com/auth"
PROFILE = "https://api.openai.com/profile"


def claims(token):
    if not token:
        return {}
    _, body, _ = token.split(".")
    decoded = json.loads(base64.urlsafe_b64decode(body + "=" * (-len(body) % 4)))
    if not isinstance(decoded, dict):
        raise ValueError()
    return decoded


def field(mapping, name):
    value = mapping.get(name) if isinstance(mapping, dict) else None
    return value if isinstance(value, str) else ""


def same_identity(first, second, *, email=False):
    if email:
        first, second = first.casefold(), second.casefold()
    return bool(first) and first == second


def saved_identity(profile):
    login = profile.home / "auth.json"
    if login.is_symlink() or profile.home.resolve() != profile.home:
        raise AccountError("The saved login path is redirected.")
    try:
        with login.open("rb") as handle:
            raw = handle.read(1024 * 1024 + 1)
    except FileNotFoundError:
        return "", "", ""
    try:
        if len(raw) > 1024 * 1024:
            raise ValueError()
        tokens = json.loads(raw).get("tokens") or {}
        workspace = field(tokens, "account_id")
        identity = claims(field(tokens, "id_token"))
        identity_auth = identity.get(AUTH)
        account = field(identity_auth, "chatgpt_account_id")
        email = field(identity, "email")
        if account and workspace != account:
            access = claims(field(tokens, "access_token"))
            access_auth = access.get(AUTH)
            bound = (
                same_identity(field(identity, "sub"), field(access, "sub"))
                and same_identity(field(identity_auth, "user_id"), field(access_auth, "user_id"))
                and same_identity(email, field(access.get(PROFILE), "email"), email=True)
                and same_identity(workspace, field(access_auth, "chatgpt_account_id"))
            )
            if not bound:
                raise AccountError("Saved identity fields disagree. Check sign-in in the native app.")
        return (account or workspace, email, workspace) if workspace else ("", "", "")
    except (ValueError, AttributeError) as error:
        raise AccountError("The saved identity could not be read.") from error


def validate_profile(profile):
    for folder in (profile.root, profile.home, profile.desktop):
        if not folder.is_dir() or folder.resolve() != folder:
            raise AccountError("A profile folder is missing or redirected.")
    for filename in ("auth.json", "config.toml"):
        if (profile.home / filename).is_symlink():
            raise AccountError("A profile login or config file is redirected.")
    config = profile.home / "config.toml"
    if config.is_file():
        # Match the Windows guard, including quoted keys.
        if re.search(r"""^\s*(?:sqlite_home|"sqlite_home"|'sqlite_home')\s*=""",
                     config.read_text(encoding="utf-8-sig"), re.MULTILINE):
            raise AccountError("A sqlite_home override is present. Review the profile configuration.")
    account, email, _ = saved_identity(profile)
    if profile.account and not same_identity(profile.account, account):
        raise AccountError("The saved account differs from the profile's pinned identity.")
    if profile.email and not same_identity(profile.email, email, email=True):
        raise AccountError("The saved email differs from the profile's pinned identity.")
    return account, email
