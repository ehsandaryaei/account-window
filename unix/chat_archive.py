"""Read conversations from an official ChatGPT export without extracting the ZIP."""

from dataclasses import dataclass
import json
import os
from pathlib import Path
import re
import tempfile
from zipfile import ZipFile


MAX_FILE_BYTES = 128 * 1024 * 1024
MAX_ARCHIVE_BYTES = 256 * 1024 * 1024
CONVERSATION_FILE = re.compile(r"conversations(?:[-_][0-9]+)?\.json", re.IGNORECASE)


class ArchiveError(ValueError):
    pass


@dataclass(frozen=True)
class ArchivedChat:
    data: dict
    title: str
    transcript: str


def object_value(value):
    return value if isinstance(value, dict) else {}


def transcript(data):
    mapping = object_value(data.get("mapping"))
    node = data.get("current_node")
    if isinstance(node, str) and node in mapping:
        nodes, seen = [], set()
        while isinstance(node, str) and node in mapping and node not in seen:
            seen.add(node)
            item = object_value(mapping[node])
            nodes.append(item)
            node = item.get("parent")
        nodes.reverse()
    else:
        nodes = mapping.values()

    messages = []
    for node in nodes:
        message = object_value(object_value(node).get("message"))
        role = object_value(message.get("author")).get("role")
        if role not in ("user", "assistant"):
            continue
        content = object_value(message.get("content"))
        parts = content.get("parts")
        body = "\n".join(part for part in parts if isinstance(part, str)) if isinstance(parts, list) else content.get("text")
        if isinstance(body, str) and body.strip():
            messages.append(f"{'User' if role == 'user' else 'ChatGPT'}\n{body}")
    return "\n\n".join(messages)


def read_archive(path):
    chats, seen = [], set()
    with ZipFile(path) as archive:
        files = [entry for entry in archive.infolist()
                 if not entry.is_dir() and CONVERSATION_FILE.fullmatch(entry.filename.rsplit("/", 1)[-1])]
        if (any(entry.file_size > MAX_FILE_BYTES for entry in files)
                or sum(entry.file_size for entry in files) > MAX_ARCHIVE_BYTES):
            raise ArchiveError("too_large")
        for entry in files:
            with archive.open(entry) as stream:
                body = stream.read(entry.file_size + 1)
            if len(body) != entry.file_size:
                raise ArchiveError("invalid")
            rows = json.loads(body)
            if not isinstance(rows, list):
                raise ArchiveError("invalid")
            for row in rows:
                if not isinstance(row, dict) or "mapping" not in row:
                    raise ArchiveError("invalid")
                key = row.get("id")
                if isinstance(key, str) and key:
                    if key in seen:
                        continue
                    seen.add(key)
                title = row.get("title")
                chats.append(ArchivedChat(row, title.strip() if isinstance(title, str) else "", transcript(row)))
    if not chats:
        raise ArchiveError("empty")
    return chats


def save_selection(path, chats):
    path = Path(path)
    temporary = None
    try:
        with tempfile.NamedTemporaryFile(mode="w", encoding="utf-8", dir=path.parent, delete=False) as stream:
            temporary = Path(stream.name)
            stream.write("[")
            for index, chat in enumerate(chats):
                if index:
                    stream.write(",")
                json.dump(chat.data, stream, ensure_ascii=False, separators=(",", ":"), allow_nan=False)
            stream.write("]")
        os.replace(temporary, path)
    finally:
        if temporary is not None:
            temporary.unlink(missing_ok=True)
