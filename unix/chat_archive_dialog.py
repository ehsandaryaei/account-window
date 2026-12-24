"""Local archive selection and preview for the Tk desktop app."""

from pathlib import Path
from queue import Empty, Queue
from threading import Thread
import tkinter as tk
from tkinter import filedialog, ttk
import webbrowser
from zipfile import BadZipFile
from zlib import error as CompressionError

from chat_archive import ArchiveError, read_archive, save_selection


EXPORT_HELP = "https://help.openai.com/en/articles/7260999-exporting-your-chatgpt-history-and-data"


class ChatArchiveDialog:
    def __init__(self, parent, translate):
        self.t = translate
        self.chats = []
        self.selected = set()
        self.busy = False
        self.window = tk.Toplevel(parent)
        self.window.title(self.t("Chat archive", "آرشیو چت‌ها"))
        self.window.configure(background="#0c1118")
        self.window.transient(parent)
        self.window.geometry("860x530")
        self.window.minsize(630, 400)
        self.window.protocol("WM_DELETE_WINDOW", self.close)
        self.window.grab_set()

        frame = ttk.Frame(self.window, padding=14)
        frame.pack(fill="both", expand=True)
        frame.columnconfigure(0, weight=1)
        frame.rowconfigure(3, weight=1)
        files = ttk.Frame(frame)
        files.grid(row=0, sticky="ew")
        self.open_button = self.button(files, ("Open ChatGPT ZIP…", "باز کردن ZIP چت‌جی‌پی‌تی…"), self.open_archive)
        self.button(files, ("Export guide", "راهنمای دریافت خروجی"), self.show_guide)
        ttk.Label(frame, text=self.t("Open a ChatGPT export, then choose which chats to save.",
                                    "خروجی ChatGPT را باز کن و چت‌های موردنیاز را انتخاب کن.")).grid(
                                        row=1, sticky="w", pady=6)

        filters = ttk.Frame(frame)
        filters.grid(row=2, sticky="ew", pady=(0, 6))
        ttk.Label(filters, text=self.t("Search chats", "جست‌وجوی چت‌ها")).pack(side="left", padx=(0, 6))
        self.query = tk.StringVar()
        self.search = ttk.Entry(filters, textvariable=self.query, width=35)
        self.search.pack(side="left")
        self.query.trace_add("write", lambda *_: self.render_list())

        split = ttk.Panedwindow(frame, orient="horizontal")
        split.grid(row=3, sticky="nsew")
        left, right = ttk.Frame(split), ttk.Frame(split)
        split.add(left, weight=1)
        split.add(right, weight=2)
        self.list = ttk.Treeview(left, columns=("selected", "title"), show="headings", selectmode="browse")
        self.list.heading("selected", text="✓")
        self.list.heading("title", text=self.t("Conversation", "گفت‌وگو"))
        self.list.column("selected", width=34, minwidth=34, stretch=False, anchor="center")
        self.list.column("title", width=220, minwidth=120)
        self.list.pack(side="left", fill="both", expand=True)
        scroll = ttk.Scrollbar(left, command=self.list.yview)
        scroll.pack(side="right", fill="y")
        self.list.configure(yscrollcommand=scroll.set)
        self.list.bind("<<TreeviewSelect>>", lambda _: self.show_preview())
        self.list.bind("<Double-1>", lambda event: self.toggle(self.list.identify_row(event.y))
                       if self.list.identify_column(event.x) == "#2" else "break")
        self.list.bind("<Button-1>", self.click_selection)
        self.list.bind("<space>", lambda _: self.toggle(next(iter(self.list.selection()), "")))

        self.preview = tk.Text(right, wrap="word", state="disabled", width=35, background="#17202b",
                               foreground="#ecf2f8", padx=8, pady=8, relief="flat")
        self.preview.pack(side="left", fill="both", expand=True)
        scroll = ttk.Scrollbar(right, command=self.preview.yview)
        scroll.pack(side="right", fill="y")
        self.preview.configure(yscrollcommand=scroll.set)

        actions = ttk.Frame(frame)
        actions.grid(row=4, sticky="ew", pady=(8, 0))
        self.select_all = self.button(actions, ("Select shown", "انتخاب موارد نمایش‌داده‌شده"), self.select_shown)
        self.clear = self.button(actions, ("Clear selection", "پاک کردن انتخاب"), self.clear_selection)
        self.save = self.button(actions, ("Save selected chats…", "ذخیرهٔ چت‌های انتخابی…"), self.save_chats)
        self.count = ttk.Label(actions)
        self.count.pack(side="left", padx=4)
        self.status = ttk.Label(frame, wraplength=560, style="Status.TLabel")
        self.status.grid(row=5, sticky="w", pady=(6, 0))
        self.update_controls()

    def button(self, row, labels, command):
        button = ttk.Button(row, text=self.t(*labels), command=command)
        button.pack(side="left", padx=(0, 5))
        return button

    def show_guide(self):
        try:
            if webbrowser.open(EXPORT_HELP):
                return
        except webbrowser.Error:
            pass
        self.status.configure(text=self.t("Could not open the browser.", "مرورگر باز نشد."))

    def close(self):
        if not self.busy:
            self.window.destroy()

    def render_list(self):
        previous = next(iter(self.list.selection()), "")
        self.list.delete(*self.list.get_children())
        query = self.query.get().strip().casefold()
        for index, chat in enumerate(self.chats):
            title = chat.title or self.t("Untitled chat", "چت بدون عنوان")
            if query and query not in title.casefold() and query not in chat.transcript.casefold():
                continue
            self.list.insert("", "end", iid=str(index), values=("☑" if index in self.selected else "☐", title))
        if previous and self.list.exists(previous):
            self.list.selection_set(previous)
        elif self.list.get_children():
            self.list.selection_set(self.list.get_children()[0])
        self.show_preview()
        self.update_controls()

    def show_preview(self):
        rows = self.list.selection()
        body = self.chats[int(rows[0])].transcript if rows else ""
        if rows and not body:
            body = self.t("This chat has no text to preview.", "این چت متن قابل‌نمایش ندارد.")
        if len(body) > 200000:
            body = body[:200000] + "\n… " + self.t("Preview shortened", "پیش‌نمایش کوتاه شده است")
        self.preview.configure(state="normal")
        self.preview.delete("1.0", "end")
        self.preview.insert("1.0", body)
        self.preview.configure(state="disabled")

    def click_selection(self, event):
        if self.list.identify_column(event.x) == "#1":
            return self.toggle(self.list.identify_row(event.y))
        return None

    def toggle(self, row):
        if row and not self.busy:
            index = int(row)
            self.selected.symmetric_difference_update({index})
            self.list.set(row, "selected", "☑" if index in self.selected else "☐")
            self.list.selection_set(row)
            self.update_controls()
        return "break"

    def select_shown(self):
        self.selected.update(map(int, self.list.get_children()))
        self.render_list()

    def clear_selection(self):
        self.selected.clear()
        self.render_list()

    def update_controls(self):
        for button, enabled in ((self.open_button, True), (self.search, bool(self.chats)),
                                (self.select_all, bool(self.list.get_children())),
                                (self.clear, bool(self.selected)), (self.save, bool(self.selected))):
            button.configure(state="normal" if not self.busy and enabled else "disabled")
        self.count.configure(text=self.t(f"{len(self.selected)} selected from {len(self.chats)}",
                                         f"{len(self.selected)} انتخاب از {len(self.chats)} چت"))

    def work(self, task, done, failed):
        self.busy = True
        self.update_controls()
        results = Queue(maxsize=1)

        def run():
            try:
                results.put((True, task()))
            except (OSError, EOFError, ValueError, BadZipFile, RuntimeError, CompressionError) as error:
                results.put((False, error))

        def poll():
            try:
                ok, result = results.get_nowait()
            except Empty:
                self.window.after(70, poll)
                return
            self.busy = False
            (done if ok else failed)(result)
            self.update_controls()

        Thread(target=run, daemon=True).start()
        self.window.after(70, poll)

    def open_archive(self):
        file = filedialog.askopenfilename(parent=self.window, filetypes=[("ChatGPT ZIP", "*.zip")])
        if not file:
            return
        self.status.configure(text=self.t("Reading the archive…", "در حال خواندن آرشیو…"))

        def loaded(chats):
            self.chats = chats
            self.selected.clear()
            self.query.set("")
            self.status.configure(text="")

        def failed(error):
            messages = {
                "too_large": ("This archive is too large to open.", "حجم آرشیو برای باز کردن زیاد است."),
                "empty": ("No conversation files found in this ZIP.", "در این ZIP فایل گفت‌وگو پیدا نشد."),
            }
            message = messages.get(str(error)) if isinstance(error, ArchiveError) else None
            self.status.configure(text=self.t(*(message or ("Could not read the ChatGPT export.",
                                                             "خواندن خروجی ChatGPT ممکن نشد."))))

        self.work(lambda: read_archive(file), loaded, failed)

    def save_chats(self):
        file = filedialog.asksaveasfilename(parent=self.window, filetypes=[("Conversation JSON", "*.json")],
                                            defaultextension=".json", initialfile="conversations.json")
        if not file:
            return
        if Path(file).suffix.lower() != ".json":
            self.status.configure(text=self.t("Choose a .json filename.", "نام فایل باید پسوند ‎.json داشته باشد."))
            return
        chosen = [self.chats[index] for index in sorted(self.selected)]
        self.status.configure(text=self.t("Saving selected chats…", "در حال ذخیرهٔ چت‌ها…"))
        self.work(lambda: save_selection(file, chosen),
                  lambda _: self.status.configure(text=self.t(
                      "Saved. Attach the JSON to a new chat in the destination account.",
                      "ذخیره شد. فایل JSON را به یک چت جدید در حساب مقصد پیوست کن.")),
                  lambda _: self.status.configure(text=self.t("Could not save the selected chats.",
                                                              "ذخیرهٔ چت‌های انتخابی ممکن نشد.")))
