"""Dimming engine: combines manual, schedule, idle and profile inputs into a
per-display extra-dim percent, then applies it through the right backend.

Recovery: before the first hardware change the engine records original
brightness values in recovery.json; `restore_all()` (or a fresh start that
finds the file) puts them back — the counterpart of the Windows recovery
state for gamma/hardware changes after unexpected exits.
"""
import json
import os
from dataclasses import dataclass

from . import backends, schedule as schedule_mod
from .config import config_dir


@dataclass
class ApplyResult:
    display_id: str
    mode: str            # hardware|gamma|overlay|off|error
    extra_dim: int       # 0-100 extra dimming applied
    brightness: int = -1  # resulting hardware brightness %, -1 = n/a
    error: str = ""


class Engine:
    def __init__(self, runner, settings, displays, state_dir=None):
        self.runner = runner
        self.settings = settings
        self.displays = displays  # list[Display] from displays.enumerate_displays
        self.state_dir = state_dir
        self.gamma = backends.GammaBackend(runner)
        self._applied = {}        # display_id -> (mode, extra_dim)
        self._originals = None    # loaded lazily from recovery file

    # ---------- recovery ----------

    def _recovery_path(self):
        base = self.state_dir or config_dir()
        os.makedirs(base, exist_ok=True)
        return os.path.join(base, "recovery.json")

    def _load_originals(self):
        if self._originals is None:
            try:
                with open(self._recovery_path(), encoding="utf-8") as f:
                    self._originals = json.load(f)
            except (OSError, ValueError):
                self._originals = {}
        return self._originals

    def _save_originals(self):
        originals = self._load_originals()
        if originals:
            with open(self._recovery_path(), "w", encoding="utf-8") as f:
                json.dump(originals, f, indent=2)

    def _clear_originals(self):
        self._originals = {}
        try:
            os.unlink(self._recovery_path())
        except OSError:
            pass

    def _record_original(self, display, backend, percent):
        originals = self._load_originals()
        if display.id not in originals and percent is not None:
            if isinstance(backend, backends.BacklightBackend):
                originals[display.id] = {"kind": "backlight",
                                         "device": backend.device,
                                         "percent": percent}
            elif isinstance(backend, backends.DdcBackend):
                originals[display.id] = {"kind": "ddc", "bus": backend.bus,
                                         "percent": percent}
            self._save_originals()

    # ---------- target computation ----------

    def _profile_for(self, fg_class):
        if not fg_class:
            return None
        needle = fg_class.lower()
        for profile in self.settings.profiles:
            if profile.process_contains and profile.process_contains.lower() in needle:
                return profile
        return None

    def target_extra_dim(self, display_id, ds, now, idle_active, fg_class, fullscreen):
        """Effective extra dim percent (0-100) for one display."""
        if ds is not None and not ds.enabled:
            return 0
        candidate = ds.extra_dim_percent if ds else 0

        factor = schedule_mod.schedule_factor(self.settings.schedule, now)
        if factor > 0:
            candidate = max(candidate, round(self.settings.schedule.target_percent * factor))

        idle = self.settings.idle
        if idle_active and idle.enabled:
            candidate = max(candidate, idle.extra_dim_percent)

        profile = self._profile_for(fg_class)
        if profile is not None and (profile.all_displays or profile.display_id == display_id):
            if profile.action == "suspend":
                candidate = 0
            elif profile.action == "blackout":
                candidate = 100
            elif profile.action == "force":
                candidate = max(0, min(100, profile.percent))

        if fullscreen and self.settings.pause_when_fullscreen:
            candidate = 0
        return max(0, min(100, candidate))

    # ---------- apply ----------

    def _resolve_mode(self, display, ds):
        mode = (ds.mode if ds else "auto") or "auto"
        if mode == "off":
            return "off"
        if mode == "hardware":
            return "hardware" if backends.hardware_backend(self.runner, display) else "error"
        if mode == "gamma":
            return "gamma" if self.gamma.available else "error"
        if mode == "overlay":
            return "overlay"
        # auto
        if backends.hardware_backend(self.runner, display):
            return "hardware"
        return "overlay"

    def apply(self, now, idle_active=False, fg_class="", fullscreen=False):
        results = []
        for display in self.displays:
            ds = self.settings.display_by_id(display.id)
            extra = self.target_extra_dim(display.id, ds, now, idle_active,
                                          fg_class, fullscreen)
            mode = self._resolve_mode(display, ds)
            key = (mode, extra)
            if mode == "error":
                why = ("gamma backend unavailable (install gammastep)"
                       if (ds and ds.mode == "gamma")
                       else "no hardware backend for this display")
                results.append(ApplyResult(display.id, "error", extra, error=why))
                continue
            if self._applied.get(display.id) == key:
                results.append(ApplyResult(display.id, mode, extra))
                continue
            try:
                brightness = self._apply_one(display, mode, extra)
            except backends.BackendUnavailable as e:
                results.append(ApplyResult(display.id, "error", extra, error=str(e)))
                continue
            self._applied[display.id] = key
            results.append(ApplyResult(display.id, mode, extra, brightness))
        return results

    def _apply_one(self, display, mode, extra):
        if mode == "off":
            return -1
        if mode == "hardware":
            backend = backends.hardware_backend(self.runner, display)
            current = backend.get_percent()
            self._record_original(display, backend, current)
            target = max(1, 100 - extra)
            backend.set_percent(target)
            return target
        if mode == "gamma":
            self.gamma.set_percent(extra)
            return -1
        # overlay: percent is consumed by the GUI layer; nothing to run here.
        return -1

    def restore_all(self):
        """Put every recorded original brightness back; clear recovery state."""
        originals = dict(self._load_originals())
        for display_id, orig in originals.items():
            try:
                if orig.get("kind") == "backlight":
                    backends.BacklightBackend(self.runner, orig["device"]).set_percent(orig["percent"])
                elif orig.get("kind") == "ddc":
                    backends.DdcBackend(self.runner, orig["bus"]).set_percent(orig["percent"])
            except Exception:
                pass
        self.gamma.stop()
        self._clear_originals()
        self._applied.clear()
        return list(originals.keys())

    def recover_on_start(self):
        """If a previous run died mid-dim, restore and report what was undone."""
        if os.path.exists(self._recovery_path()):
            return self.restore_all()
        return []
