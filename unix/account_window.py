"""AccountWindow desktop preview for macOS and Linux."""

import argparse
from concurrent.futures import ThreadPoolExecutor
import os
from pathlib import Path
import subprocess
import sys
import tkinter as tk
from tkinter import messagebox, simpledialog, ttk

from account_data import AccountError, Store, saved_identity, validate_profile
from desktop_runtime import Desktop, check_backend, native_app, validate_installation


class AccountWindow:
    def __init__(self, root, store, settings, desktop, demo=False):
        self.root, self.store, self.settings, self.desktop = root, store, settings, desktop
        self.demo = demo
        self.busy = False
        self.pool = ThreadPoolExecutor(max_workers=1)
        root.title("AccountWindow")
        root.minsize(630, 400)
        root.geometry("800x490")
        root.protocol("WM_DELETE_WINDOW", self.close)
        self.style()
        self.build()

    def style(self):
        canvas, surface, ink, muted, mint = "#0c1118", "#17202b", "#ecf2f8", "#a9bacb", "#67deb8"
        self.root.configure(background=canvas)
        style = ttk.Style(self.root)
        style.theme_use("clam")
        style.configure("TFrame", background=canvas)
        style.configure("TLabel", background=canvas, foreground=ink)
        style.configure("Status.TLabel", foreground=muted)
        style.configure("TButton", background=surface, foreground=ink, padding=(12, 8),
                        bordercolor="#3c4d60", lightcolor=surface, darkcolor=surface)
        style.map("TButton", background=[("pressed", "#2e3f52"), ("active", "#213041")],
                  foreground=[("disabled", muted)])
        style.configure("Primary.TButton", background=mint, foreground=canvas,
                        lightcolor=mint, darkcolor=mint, bordercolor=mint)
        style.map("Primary.TButton", background=[("active", "#83e7c7"), ("disabled", surface)])
        style.configure("Treeview", background=surface, fieldbackground=surface, foreground=ink,
                        bordercolor="#3c4d60", rowheight=32)
        style.configure("Treeview.Heading", background="#213041", foreground=ink, padding=(8, 8))
        style.map("Treeview", background=[("selected", "#30445a")], foreground=[("selected", ink)])

    def t(self, en, fa):
        return fa if self.settings["language"] == "fa" else en

    def build(self):
        for child in self.root.winfo_children():
            child.destroy()
        frame = ttk.Frame(self.root, padding=22)
        frame.pack(fill="both", expand=True)
        ttk.Label(frame, text="AccountWindow", font=("TkDefaultFont", 20, "bold")).pack(anchor="w")
        toolbar = ttk.Frame(frame)
        toolbar.pack(fill="x", pady=(14, 12))
        actions = ttk.Frame(frame)
        self.buttons = []

        def button(parent, title, action, primary=False):
            control = ttk.Button(parent, text=self.t(*title), command=action,
                                 style="Primary.TButton" if primary else "TButton")
            control.pack(side="left", padx=(0, 7))
            self.buttons.append(control)

        button(toolbar, ("Add account", "افزودن اکانت"), self.add)
        button(toolbar, ("Choose ChatGPT…", "انتخاب ChatGPT…"), self.choose)
        button(toolbar, ("Refresh", "تازه‌سازی"), self.refresh)
        self.language_button = ttk.Button(toolbar, text=self.t("فارسی", "English"), command=self.change_language)
        self.language_button.pack(side="right")

        table_frame = ttk.Frame(frame)
        table_frame.pack(fill="both", expand=True)
        self.table = ttk.Treeview(table_frame, show="headings", columns=("name", "email", "status"),
                                  selectmode="browse")
        self.table.heading("name", text=self.t("Account", "اکانت"))
        self.table.heading("email", text=self.t("Saved email", "ایمیل ذخیره‌شده"))
        self.table.heading("status", text=self.t("Identity", "هویت"))
        self.table.column("name", width=150)
        self.table.column("email", width=225)
        self.table.column("status", width=210)
        scroll = ttk.Scrollbar(table_frame, orient="vertical", command=self.table.yview)
        self.table.configure(yscrollcommand=scroll.set)
        self.table.pack(side="left", fill="both", expand=True)
        scroll.pack(side="right", fill="y")
        self.table.bind("<Double-1>", lambda event: self.switch() if self.table.identify_row(event.y) else None)
        self.table.bind("<Return>", lambda event: self.switch())
        actions.pack(fill="x", pady=(14, 10))
        button(actions, ("Open / Switch", "بازکردن / سوییچ"), self.switch, primary=True)
        button(actions, ("Check identity", "بررسی هویت"), self.check)
        button(actions, ("Rename…", "تغییر نام…"), self.rename)
        button(actions, ("Remove…", "حذف…"), self.remove)
        self.status = ttk.Label(frame, wraplength=570, style="Status.TLabel")
        self.status.pack(fill="x")
        frame.bind("<Configure>", lambda event: self.status.configure(wraplength=max(200, event.width - 44)))
        self.refresh()
        self.notice(self.t("Select an account to open or switch to its window.",
                           "برای بازکردن پنجره یا سوییچ به آن، یک اکانت انتخاب کن."))

    def refresh(self):
        selected = self.table.selection()
        self.table.delete(*self.table.get_children())
        for row in self.settings["profiles"]:
            profile = self.store.profile(row)
            if self.demo:
                status = self.t("Demo account", "اکانت نمایشی")
                email = profile.email
            else:
                try:
                    account, email, workspace = saved_identity(profile)
                    if profile.account and (profile.account != account
                                            or profile.email.casefold() != email.casefold()):
                        status = self.t("Account mismatch", "اکانت متفاوت است")
                    elif account and workspace != account:
                        status = self.t("Same login · different workspace", "همان ورود · فضای کاری متفاوت")
                    elif account:
                        status = self.t("Saved identity", "هویت ذخیره‌شده")
                    else:
                        status = self.t("Sign in to ChatGPT", "ورود در ChatGPT")
                except (AccountError, OSError):
                    email = ""
                    status = self.t("Could not read identity", "هویت خوانده نشد")
            self.table.insert("", "end", iid=profile.id, values=(profile.name, email, status))
        if selected and self.table.exists(selected[0]):
            self.table.selection_set(selected[0])

    def notice(self, value):
        self.status.configure(text=value)

    def commit(self, **changes):
        updated = self.settings | changes
        if not self.demo:
            try:
                self.store.save(updated)
            except OSError:
                self.notice(self.t("Could not save your changes.", "ذخیرهٔ تغییرات انجام نشد."))
                return False
        self.settings = updated
        return True

    def change_language(self):
        if not self.busy and self.commit(language=self.t("fa", "en")):
            self.build()

    def selected(self):
        if self.busy:
            return None
        selection = self.table.selection()
        if selection:
            return next(row for row in self.settings["profiles"] if row["id"] == selection[0])
        self.notice(self.t("Select an account first.", "ابتدا یک اکانت انتخاب کن."))
        return None

    def set_busy(self, busy):
        self.busy = busy
        for control in [*self.buttons, self.language_button]:
            control.configure(state="disabled" if busy else "normal")

    def work(self, task, done):
        self.set_busy(True)
        self.notice(self.t("Working…", "در حال انجام…"))
        future = self.pool.submit(task)

        def poll():
            if not future.done():
                self.root.after(70, poll)
                return
            self.set_busy(False)
            try:
                done(future.result())
            except AccountError as error:
                self.notice(str(error))
            except (OSError, ValueError, subprocess.SubprocessError):
                self.notice(self.t("The operation could not complete. Check the installed app and try again.",
                                   "عملیات کامل نشد. برنامهٔ نصب‌شده را بررسی کن و دوباره تلاش کن."))
            self.refresh()

        self.root.after(70, poll)

    def add(self):
        if self.demo:
            return
        name = simpledialog.askstring("AccountWindow", self.t("Account name", "نام اکانت"), parent=self.root)
        if not name or not name.strip():
            return
        try:
            row = self.store.create(name.strip())
        except OSError:
            self.notice(self.t("Could not create the profile folders.", "پوشه‌های پروفایل ساخته نشدند."))
            return
        if self.commit(profiles=[*self.settings["profiles"], row]):
            self.refresh()
            self.table.selection_set(row["id"])
            self.switch()

    def update_profile(self, row, **fields):
        rows = [item | fields if item["id"] == row["id"] else item
                for item in self.settings["profiles"]]
        return self.commit(profiles=rows)

    def rename(self):
        row = self.selected()
        if row is None:
            return
        name = simpledialog.askstring("AccountWindow", self.t("Account name", "نام اکانت"),
                                      initialvalue=row["name"], parent=self.root)
        if name and name.strip() and self.update_profile(row, name=name.strip()):
            self.refresh()

    def remove(self):
        row = self.selected()
        if row is None:
            return
        name = row["name"]
        confirmed = messagebox.askyesno(
            "AccountWindow",
            self.t(f'Remove "{name}" from your account list?\n\nProfile files, sign-in, and open windows are kept.',
                   f'«{name}» از فهرست حذف شود؟\n\nفایل‌های پروفایل، اطلاعات ورود و پنجره‌های باز حفظ می‌شوند.'),
            default="no", parent=self.root,
        )
        if confirmed and self.commit(profiles=[item for item in self.settings["profiles"] if item["id"] != row["id"]]):
            self.refresh()
            self.notice(self.t("Account removed from AccountWindow.", "اکانت از فهرست AccountWindow حذف شد."))

    def choose(self):
        if self.demo:
            return
        default = "/Applications/ChatGPT.app" if sys.platform == "darwin" else "/usr/lib/chatgpt/ChatGPT"
        path = simpledialog.askstring("AccountWindow", self.t("Installed ChatGPT path", "مسیر نصب ChatGPT"),
                                      initialvalue=self.settings["app"] or default, parent=self.root)
        if path and path.strip():
            def validate():
                app = native_app(sys.platform, path.strip())
                validate_installation(app)
                return str(app.entry)

            def remember(selection):
                if self.commit(app=selection):
                    self.notice(self.t("ChatGPT installation selected.", "مسیر نصب ChatGPT انتخاب شد."))

            self.work(validate, remember)

    def switch(self):
        row = self.selected()
        if row is None or self.demo:
            return
        profile = self.store.profile(row)
        selection = self.settings["app"]

        def switch_account():
            app = native_app(sys.platform, selection)
            return self.desktop.switch(app, profile, self.store.backup)

        def switched(verified):
            message = self.t(f"Window verified: {profile.name}", f"پنجره تأیید شد: {profile.name}") if verified else (
                self.t("The account window is ready. The window manager did not confirm focus.",
                       "پنجره آماده است، اما مدیر پنجره فعال‌شدن آن را تأیید نکرد."))
            self.notice(message)

        self.work(switch_account, switched)

    def check(self):
        row = self.selected()
        if row is None or self.demo:
            return
        profile = self.store.profile(row)
        selection = self.settings["app"]

        def inspect():
            app = native_app(sys.platform, selection)
            return check_backend(app, profile)

        def checked(identity):
            account, email = identity
            if not profile.account:
                accepted = messagebox.askyesno(
                    "AccountWindow", self.t(f"Use {email} for this profile?", f"این پروفایل به {email} متصل شود؟"),
                    default="no", parent=self.root,
                )
                if not accepted:
                    self.notice(self.t("Account identity was not saved.", "هویت اکانت ذخیره نشد."))
                    return
                current_account, current_email = validate_profile(profile)
                if current_account != account or current_email.casefold() != email.casefold():
                    raise AccountError("The saved identity changed during confirmation.")
                if not self.update_profile(row, account=account, email=email):
                    return
            self.notice(self.t("Native backend identity matches this account.", "هویت سرویس اصلی با این اکانت مطابقت دارد."))

        self.work(inspect, checked)

    def close(self):
        if self.busy:
            self.notice(self.t("Wait for the current operation to finish.", "صبر کن تا عملیات فعلی تمام شود."))
            return
        self.pool.shutdown(wait=False)
        self.root.destroy()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--demo", action="store_true", help="show synthetic profiles without native access")
    parser.add_argument("--fa", action="store_true", help="display the Persian UI")
    parser.add_argument("--check-runtime", action="store_true", help=argparse.SUPPRESS)
    parser.add_argument("--smoke-test", action="store_true", help=argparse.SUPPRESS)
    args = parser.parse_args()
    if args.check_runtime:
        tk.Tcl().eval("info patchlevel")
        if sys.platform == "darwin":
            Desktop(sys.platform)
        return 0
    if args.smoke_test:
        args.demo = True
    if not args.demo and sys.platform not in ("darwin", "linux"):
        parser.error("Use build.ps1 for the Windows version.")
    root = tk.Tk()
    root.withdraw()
    lock = None
    try:
        if args.demo:
            # Use profile parsing without touching a settings directory.
            class DemoStore:
                profiles_directory = Path(".")
                profile = Store.profile

            store = DemoStore()
            settings = {"version": 1, "language": "en", "app": "", "profiles": [
                {"id": "a" * 32, "name": "Personal", "email": "personal@example.test"},
                {"id": "b" * 32, "name": "Work", "email": "work@example.test"},
            ]}
            desktop = None
        else:
            import fcntl
            if sys.platform == "darwin":
                directory = Path.home() / "Library" / "Application Support"
            else:
                data_home = Path(os.environ.get("XDG_DATA_HOME") or Path.home() / ".local" / "share")
                directory = data_home if data_home.is_absolute() else Path.home() / ".local" / "share"
            store = Store(directory / "AccountWindow")
            lock = (store.directory / "instance.lock").open("a")
            try:
                fcntl.flock(lock, fcntl.LOCK_EX | fcntl.LOCK_NB)
            except BlockingIOError as error:
                raise AccountError("AccountWindow is already running.") from error
            settings = store.load()
            desktop = Desktop(sys.platform)
        if args.fa:
            settings["language"] = "fa"
        window = AccountWindow(root, store, settings, desktop, demo=args.demo)
        root.deiconify()
        if args.smoke_test:
            root.update()
            if len(window.table.get_children()) != 2:
                raise RuntimeError("The bundled desktop did not render the demo accounts.")
            window.close()
            return 0
        root.mainloop()
    except (OSError, AccountError) as error:
        messagebox.showerror("AccountWindow", str(error), parent=root)
        return 1
    finally:
        if lock is not None:
            lock.close()
    return 0


if __name__ == "__main__":
    sys.exit(main())
