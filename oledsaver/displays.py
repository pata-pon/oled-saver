"""Display enumeration on Linux.

Outputs come from the compositor (`hyprctl monitors -j`, falling back to a
plain text parse); controllable brightness devices come from `brightnessctl`
(backlights) and `ddcutil detect` (DDC/CI buses). Everything is read through
the injected runner so tests can serve canned output.
"""
import json
import re
from dataclasses import dataclass


@dataclass
class Display:
    id: str                      # output name, e.g. "eDP-1" / "HDMI-A-1"
    description: str = ""
    width: int = 0
    height: int = 0
    x: int = 0
    y: int = 0
    scale: float = 1.0
    backlight_device: str = ""   # brightnessctl device name, if any
    ddc_bus: int = -1            # /dev/i2c-N bus number, if DDC-controllable
    focused: bool = False

    @property
    def hardware_capable(self):
        return bool(self.backlight_device) or self.ddc_bus >= 0


def _hyprctl_displays(runner):
    code, out, _ = runner.run(["hyprctl", "monitors", "-j"])
    displays = []
    if code == 0 and out.strip():
        try:
            for m in json.loads(out):
                displays.append(Display(
                    id=m.get("name", ""),
                    description=m.get("description", ""),
                    width=int(m.get("width", 0)), height=int(m.get("height", 0)),
                    x=int(m.get("x", 0)), y=int(m.get("y", 0)),
                    scale=float(m.get("scale", 1.0)),
                    focused=bool(m.get("focused", False)),
                ))
            if displays:
                return displays
        except ValueError:
            pass
    # Fallback: human-readable `hyprctl monitors` blocks.
    code, out, _ = runner.run(["hyprctl", "monitors"])
    current = None
    for line in out.splitlines():
        m = re.match(r"Monitor (\S+) \(ID \d+\):", line)
        if m:
            current = Display(id=m.group(1))
            displays.append(current)
            continue
        if current is None:
            continue
        m = re.search(r"(\d+)x(\d+)@[\d.]+ at (-?\d+)x(-?\d+)", line)
        if m:
            current.width, current.height = int(m.group(1)), int(m.group(2))
            current.x, current.y = int(m.group(3)), int(m.group(4))
    return displays


def _backlight_devices(runner):
    code, out, _ = runner.run(["brightnessctl", "-l"])
    devices = []
    if code != 0:
        return devices
    for line in out.splitlines():
        m = re.search(r"Device '([^']+)' of class 'backlight'", line)
        if m:
            devices.append(m.group(1))
    return devices


def _ddc_buses(runner):
    """Map DRM connector name -> i2c bus, from `ddcutil detect`."""
    code, out, _ = runner.run(["ddcutil", "detect"])
    mapping = {}
    if code != 0:
        return mapping
    bus = -1
    for line in out.splitlines():
        m = re.search(r"I2C bus:\s+/dev/i2c-(\d+)", line)
        if m:
            bus = int(m.group(1))
            continue
        m = re.search(r"DRM_connector:\s+(?:card\d+-)?(\S+)", line)
        if m and bus >= 0:
            mapping[m.group(1)] = bus
    return mapping


def enumerate_displays(runner):
    displays = _hyprctl_displays(runner)
    backlights = _backlight_devices(runner)
    ddc = _ddc_buses(runner)
    for d in displays:
        # A laptop internal panel is normally the (single) backlight device.
        if d.id.startswith("eDP") and backlights:
            d.backlight_device = backlights[0]
        suffix = d.id.split("-", 1)[-1] if "-" in d.id else d.id
        if suffix in ddc:
            d.ddc_bus = ddc[suffix]
        elif d.id in ddc:
            d.ddc_bus = ddc[d.id]
    return displays
