"""Dimming backends.

Hardware: `brightnessctl` for backlights, `ddcutil` (VCP 0x10) for external
monitors. Gamma: `gammastep` (wlr-gamma-control) when installed — report
unavailable otherwise. Overlay dimming is done by the GUI layer (translucent
windows), so the engine only computes percentages for it.
"""
import shutil


class BackendUnavailable(RuntimeError):
    pass


class BacklightBackend:
    """brightnessctl backlight device."""

    def __init__(self, runner, device):
        self.runner = runner
        self.device = device

    def get_percent(self):
        code, out, _ = self.runner.run(
            ["brightnessctl", "-d", self.device, "get"])
        if code != 0:
            return None
        code, out_max, _ = self.runner.run(
            ["brightnessctl", "-d", self.device, "max"])
        try:
            cur, mx = int(out.strip()), int(out_max.strip())
            return round(cur * 100 / mx) if mx > 0 else None
        except ValueError:
            return None

    def set_percent(self, percent):
        percent = max(1, min(100, int(round(percent))))
        code, _out, err = self.runner.run(
            ["brightnessctl", "-d", self.device, "set", f"{percent}%"])
        if code != 0:
            raise BackendUnavailable(f"brightnessctl failed: {err.strip()}")


class DdcBackend:
    """DDC/CI monitor brightness (VCP 0x10) over an i2c bus."""

    def __init__(self, runner, bus):
        self.runner = runner
        self.bus = bus

    def get_percent(self):
        code, out, _ = self.runner.run(
            ["ddcutil", "--bus", str(self.bus), "getvcp", "10"])
        if code != 0:
            return None
        # Output looks like: VCP code 0x10 (Brightness): current value =  42
        import re
        m = re.search(r"current value\s*=\s*(\d+)", out)
        return int(m.group(1)) if m else None

    def set_percent(self, percent):
        percent = max(0, min(100, int(round(percent))))
        code, _out, err = self.runner.run(
            ["ddcutil", "--bus", str(self.bus), "setvcp", "10", str(percent)])
        if code != 0:
            raise BackendUnavailable(f"ddcutil failed: {err.strip()}")


class GammaBackend:
    """wlr-gamma-control via gammastep: dim by lowering color temperature.

    gammastep is a long-running daemon; this backend manages one process per
    display-agnostic desktop (Wayland gamma is per-output in protocol but
    gammastep applies globally). Kept minimal: start/stop with a fixed temp
    derived from the dim percent. Requires `gammastep` on PATH.
    """

    def __init__(self, runner):
        self.runner = runner
        self.proc = None
        self.exe = shutil.which("gammastep")

    @property
    def available(self):
        return self.exe is not None

    def set_percent(self, percent):
        if not self.available:
            raise BackendUnavailable(
                "Gamma mode needs gammastep (sudo pacman -S gammastep).")
        # Map extra-dim 0-100% to 6500K (off) .. 2500K (deep dim).
        temp = int(6500 - (max(0, min(100, percent)) / 100.0) * 4000)
        if getattr(self.runner, "dry_run", False):
            # gammastep is launched directly (long-running), bypassing the
            # runner -- without this guard --dry-run gamma would really run.
            if percent > 0:
                print("[dry-run]", self.exe, "-O", str(temp))
            else:
                print("[dry-run] gammastep stop")
            return
        if self.proc is not None:
            try:
                self.proc.terminate()
            except Exception:
                pass
            self.proc = None
        if percent > 0:
            import subprocess
            self.proc = subprocess.Popen(
                [self.exe, "-O", str(temp)], stdout=subprocess.DEVNULL,
                stderr=subprocess.DEVNULL)

    def stop(self):
        if self.proc is not None:
            try:
                self.proc.terminate()
            except Exception:
                pass
            self.proc = None


def hardware_backend(runner, display):
    """Preferred hardware backend for a Display, or None."""
    if display.backlight_device:
        return BacklightBackend(runner, display.backlight_device)
    if display.ddc_bus >= 0:
        return DdcBackend(runner, display.ddc_bus)
    return None
