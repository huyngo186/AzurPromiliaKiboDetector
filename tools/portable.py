"""Windows desktop entry point for Kibo Detector."""
import logging
from logging.handlers import RotatingFileHandler
import os
from pathlib import Path
from queue import SimpleQueue
import threading
import time
from tkinter import filedialog, messagebox
import webbrowser

import customtkinter as ui
import portable_setup as setup
from map_server import _parse_headers, _parse_targets

BG, CARD, TEXT, MUTED, ACCENT = "#0b1322", "#152339", "#eff6ff", "#a9bbd3", "#69e3cd"
LOGS = setup.DATA / "logs"


def label(parent, text, size=14, color=TEXT, bold=False, **options):
    return ui.CTkLabel(parent, text=text, text_color=color, anchor="w",
                       font=("Segoe UI", size, "bold" if bold else "normal"), **options)


def button(parent, title, command, primary=False):
    return ui.CTkButton(parent, text=title, command=command, height=38, width=100,
                        fg_color=ACCENT if primary else "#253954",
                        text_color=BG if primary else TEXT,
                        hover_color="#9af4dc" if primary else "#324d70",
                        font=("Segoe UI", 14, "bold"), corner_radius=9)


class Launcher(ui.CTk):
    def __init__(self):
        super().__init__(fg_color=BG)
        self.title("Kibo Detector  •  Azur Promilia JP")
        self.geometry("690x610")
        self.minsize(630, 585)
        self.protocol("WM_DELETE_WINDOW", self.close)
        self.busy = False
        self.server = None
        self.events = SimpleQueue()
        self.config_data = {}
        self.panel = None
        self.poll_id = None
        try:
            if setup.CONFIG.is_file():
                settings = setup.read(setup.CONFIG)
                if isinstance(settings, dict) and all(isinstance(settings.get(k), str) for k in ("game","runtime")):
                    self.config_data = settings
        except (OSError, ValueError):
            logging.exception("Cannot read settings")
        self.after(100, self.consume)
        if self.config_data and setup.MAPS.is_file():
            try:
                self.dashboard()
                return
            except Exception:
                logging.exception("Startup failed")
        self.wizard()

    def page(self, heading):
        if self.poll_id:
            self.after_cancel(self.poll_id)
            self.poll_id = None
        if self.panel:
            self.panel.destroy()
        self.panel = ui.CTkFrame(self, fg_color="transparent")
        self.panel.pack(fill="both", expand=True, padx=30, pady=22)
        label(self.panel, "AZUR PROMILIA   /   JP                                       KIBO DETECTOR    0.1.0",
              13, ACCENT, True).pack(fill="x")
        label(self.panel, heading, 29, bold=True).pack(fill="x", pady=(0, 15))

    def report_callback_exception(self, exc, value, traceback):
        logging.error("Launcher action failed", exc_info=(exc, value, traceback))
        messagebox.showerror("Kibo Detector", str(value), parent=self)

    def wizard(self, repair=False):
        self.repair_mode = repair
        self.page("Repair setup" if repair else "Settings" if self.config_data else "First-time setup")
        card = ui.CTkFrame(self.panel, fg_color=CARD, corner_radius=14)
        card.pack(fill="x")
        self.game = ui.StringVar(value=self.config_data.get("game") or setup.discover())
        self.runtime = ui.StringVar()
        download = "Download from GitHub (~106 MiB)"
        keep = "Keep current / coordinates only"
        self.art = ui.StringVar(value=keep if self.config_data or repair else download)
        self.auto = ui.BooleanVar(value=self.config_data.get("auto", True))

        def field(title, var, browse):
            label(card, title, 13, MUTED, True).pack(fill="x", padx=18, pady=(6, 0))
            line = ui.CTkFrame(card, fg_color="transparent")
            line.pack(fill="x", padx=18)
            ui.CTkEntry(line, textvariable=var, height=37).pack(side="left", fill="x", expand=True, padx=(0, 10))
            button(line, "Browse", browse).pack(side="right")

        def detect(*_):
            game = Path(self.game.get().strip().strip('"'))
            try:
                linked = setup.existing(game) if setup.valid_game(game) else None
            except Exception:
                logging.exception("Could not detect runtime")
                linked = None
            self.runtime.set(str(linked or setup.RUNTIME))

        def browse_game():
            path = filedialog.askopenfilename(title="Choose the game client", filetypes=[("Azur Promilia JP", setup.CLIENT)])
            if path:
                self.game.set(path)

        def browse_runtime():
            path = filedialog.askdirectory(title="Choose the installed AzurLua folder")
            if path:
                self.runtime.set(path)

        field("Game client    /    AzurPromiliaJP.exe", self.game, browse_game)
        self.game.trace_add("write", detect)
        detect()
        field("AzurLua    /    Existing installation or the default folder for a new install", self.runtime, browse_runtime)
        label(card, "Map artwork    /    Optional", 13, MUTED, True).pack(fill="x", padx=18, pady=(6, 0))
        ui.CTkOptionMenu(card, variable=self.art, height=36, fg_color="#243753",
                         values=[download, keep, "Import local map_textures folder"]).pack(fill="x", padx=18)
        ui.CTkCheckBox(card, text="Open the map automatically on launch", variable=self.auto,
                       font=("Segoe UI", 14)).pack(anchor="w", padx=18, pady=17)
        actions = ui.CTkFrame(self.panel, fg_color="transparent")
        actions.pack(side="bottom", fill="x")
        self.apply_button = button(actions, "Repair" if repair else "Save settings" if self.config_data else "Complete setup",
                                   self.apply_setup, True)
        self.apply_button.pack(side="right")
        button(actions, "Logs", lambda: os.startfile(LOGS)).pack(side="left")
        if self.server:
            button(actions, "Back", lambda: self.dashboard(False) if not self.busy else None).pack(side="left", padx=8)
        instructions = ("Close the game. Repair replaces the detector with the bundled version. Previous files are saved in data/backups."
                        if repair else "Close the game for installation. Setup installs AzurLua if needed and enables Kibo Detector. Start the game through its official launcher afterwards.")
        self.note = label(self.panel, instructions,
                          14, MUTED, wraplength=545, justify="left")
        self.note.pack(fill="x", pady=13)

    def apply_setup(self):
        if self.busy:
            return
        game = Path(self.game.get().strip().strip('"')).resolve()
        root = Path(self.runtime.get().strip().strip('"')).resolve()
        source = None
        if self.art.get().startswith("Download"):
            source = "download"
        elif self.art.get().startswith("Import"):
            path = filedialog.askdirectory(title="Select apc or map_textures")
            if not path:
                return
            source = Path(path)
            if (source / "map_textures").is_dir():
                source /= "map_textures"
        config = {"game": str(game), "runtime": setup.relative(root), "auto": self.auto.get()}
        self.busy = True
        self.apply_button.configure(state="disabled")
        self.note.configure(text="Checking game and runtime…", text_color=ACCENT)

        def work():
            def report(message):
                self.events.put(("progress", message))
            try:
                setup.configure(game, root, report, self.repair_mode)
                report("Preparing maps…")
                config["art"] = setup.prepare_maps(source, report)
                setup.write_json(setup.CONFIG, config)
                logging.info("Setup completed. Artwork %s", config["art"])
                self.events.put(("ready", config))
            except Exception as exc:
                logging.exception("Setup failed")
                self.events.put(("error", str(exc)))

        threading.Thread(target=work, daemon=True).start()

    def consume(self):
        self.after(100, self.consume)
        while not self.events.empty():
            event, value = self.events.get()
            if event == "progress":
                self.note.configure(text=value)
                continue
            self.busy = False
            self.apply_button.configure(state="normal")
            if event == "ready":
                self.config_data = value
                self.dashboard()
            else:
                self.note.configure(text="Setup incomplete. Correct the paths or skip optional artwork and retry.",
                                    text_color="#ffba84")
                messagebox.showerror("Setup incomplete", value, parent=self)

    def dashboard(self, launch=True):
        cfg = self.config_data
        root = setup.ROOT / cfg["runtime"]
        if self.server and self.root_path != root:
            self.stop_server()
        if not self.server:
            self.root_path = root
            self.server = setup.serve(root)
            threading.Thread(target=self.server.serve_forever, daemon=True).start()
        self.url = f"http://127.0.0.1:{self.server.server_port}/map.html"
        self.page("Kibo Detector")
        card = ui.CTkFrame(self.panel, fg_color=CARD, corner_radius=14)
        card.pack(fill="x")
        rows = {}
        for key in ("Game client", "Lua runtime", "Detector module", "Map server", "Map artwork", "Live Kibo"):
            line = ui.CTkFrame(card, fg_color="transparent")
            line.pack(fill="x", padx=20, pady=8)
            label(line, key, 15, MUTED).pack(side="left")
            rows[key] = label(line, "…", 15, ACCENT, True)
            rows[key].pack(side="right")
        rows["Map server"].configure(text=f"Local  ·  {self.server.server_port}")
        rows["Map artwork"].configure(text=cfg.get("art", "Coordinates only"))
        hint = label(self.panel, "", 14, MUTED, wraplength=540, justify="left")
        hint.pack(fill="x", pady=12)
        actions = ui.CTkFrame(self.panel, fg_color="transparent")
        actions.pack(side="bottom", fill="x")
        button(actions, "Settings", self.wizard).pack(side="left")
        button(actions, "Repair", lambda: self.wizard(True)).pack(side="left", padx=8)
        button(actions, "Logs", lambda: os.startfile(LOGS)).pack(side="left")
        button(actions, "Open map", lambda: webbrowser.open(self.url), True).pack(side="right")

        self.game_running = None
        self.checking_game = False

        def check_game():
            try:
                self.game_running = setup.running()
            except Exception:
                self.game_running = None
            finally:
                self.checking_game = False

        def poll():
            self.poll_id = self.after(2000, poll)
            if not self.checking_game:
                self.checking_game = True
                threading.Thread(target=check_game, daemon=True).start()
            state = root / "state" / setup.MOD
            game = Path(cfg["game"])
            try:
                linked = setup.runtime_ok(game, root)
                enabled = linked and setup.module_ok(root)
                active = self.game_running
                rows["Game client"].configure(text="Checking…" if active is None else "Running" if active else "Stopped")
                rows["Detector module"].configure(text="Enabled" if enabled else "Check setup")
            except Exception:
                linked = enabled = active = False
                rows["Game client"].configure(text="Check setup")
                rows["Detector module"].configure(text="Unknown")
            try:
                hb = _parse_headers((state / "heartbeat.txt").read_text("utf-8-sig"))
                fresh = abs(time.time() - float(hb["ts"])) <= 5
                meta, targets = _parse_targets((state / "targets.txt").read_text("utf-8-sig"))
            except (KeyError, ValueError, OSError):
                fresh = False
            connected = fresh and hb.get("state") == "world"
            rows["Lua runtime"].configure(text="Connected" if connected else "Loading" if fresh and hb.get("state") == "loading"
                                           else "Waiting" if linked else "Check setup")
            rows["Live Kibo"].configure(text=str(len(targets)) if connected and meta.get("status") == "valid" else "—")
            hint.configure(text="Use Repair to check your game and AzurLua paths." if not enabled else
                           "Start the game through the official launcher." if not active else
                           "Keep this window open while using the map." if connected else
                           "Enter the game world. If the connection stays offline, close the game and use Repair.")

        poll()
        if launch and cfg.get("auto"):
            webbrowser.open(self.url)

    def stop_server(self):
        if self.server:
            self.server.shutdown()
            self.server.server_close()
            self.server = None

    def close(self):
        if self.busy:
            self.note.configure(text="Please wait until setup finishes.")
            return
        self.stop_server()
        self.destroy()


if __name__ == "__main__":
    try:
        LOGS.mkdir(parents=True, exist_ok=True)
        logging.basicConfig(level=logging.INFO, handlers=[RotatingFileHandler(
            LOGS / "launcher.log", maxBytes=512000, backupCount=2, encoding="utf-8")])
        ui.set_appearance_mode("dark")
        Launcher().mainloop()
    except Exception as exc:
        logging.exception("Startup failed")
        messagebox.showerror("Kibo Detector", f"Extract the entire ZIP to a writable folder.\n\n{exc}")
