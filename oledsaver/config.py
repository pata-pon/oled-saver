"""Settings model + JSON storage (XDG_CONFIG_HOME/oled-saver/settings.json).

Mirrors the Windows AppSettings essentials: per-display dimming, schedule,
idle dim, and process profiles.
"""
import json
import os
from dataclasses import asdict, dataclass, field


@dataclass
class DisplaySettings:
    id: str = ""                 # compositor output name (e.g. "eDP-1")
    name: str = ""
    enabled: bool = True
    mode: str = "auto"           # auto|hardware|gamma|overlay|off
    extra_dim_percent: int = 0   # 0-100 manual extra dimming

    @classmethod
    def from_dict(cls, d):
        return cls(
            id=d.get("id", ""), name=d.get("name", ""),
            enabled=bool(d.get("enabled", True)),
            mode=d.get("mode", "auto"),
            extra_dim_percent=int(d.get("extra_dim_percent", 0)),
        )


@dataclass
class ScheduleSettings:
    enabled: bool = False
    mode: str = "fixed"          # fixed|sunset
    start: str = "21:00"         # fixed window start HH:MM
    end: str = "07:00"           # fixed window end HH:MM (may wrap midnight)
    sunset_offset_minutes: int = 0
    sunrise_offset_minutes: int = 0
    latitude: float = 51.5074
    longitude: float = -0.1278
    target_percent: int = 50     # extra dim inside the window
    transition_minutes: int = 15

    @classmethod
    def from_dict(cls, d):
        known = {k: d[k] for k in d if k in cls.__dataclass_fields__}
        return cls(**known)


@dataclass
class IdleDimSettings:
    enabled: bool = False
    idle_minutes: int = 10
    extra_dim_percent: int = 80

    @classmethod
    def from_dict(cls, d):
        known = {k: d[k] for k in d if k in cls.__dataclass_fields__}
        return cls(**known)


@dataclass
class ProcessProfile:
    process_contains: str = ""   # substring match on foreground window class
    action: str = "suspend"      # suspend|force|blackout
    percent: int = 100           # for force/blackout (blackout = 100)
    all_displays: bool = True
    display_id: str = ""

    @classmethod
    def from_dict(cls, d):
        known = {k: d[k] for k in d if k in cls.__dataclass_fields__}
        return cls(**known)


@dataclass
class AppSettings:
    displays: list = field(default_factory=list)
    schedule: ScheduleSettings = field(default_factory=ScheduleSettings)
    idle: IdleDimSettings = field(default_factory=IdleDimSettings)
    profiles: list = field(default_factory=list)
    pause_when_fullscreen: bool = False
    screensaver_enabled: bool = False
    screensaver_idle_minutes: int = 10
    screensaver_pattern: str = "glyph-rain"

    @classmethod
    def from_dict(cls, d):
        return cls(
            displays=[DisplaySettings.from_dict(x) for x in d.get("displays", [])],
            schedule=ScheduleSettings.from_dict(d.get("schedule", {})),
            idle=IdleDimSettings.from_dict(d.get("idle", {})),
            profiles=[ProcessProfile.from_dict(x) for x in d.get("profiles", [])],
            pause_when_fullscreen=bool(d.get("pause_when_fullscreen", False)),
            screensaver_enabled=bool(d.get("screensaver_enabled", False)),
            screensaver_idle_minutes=int(d.get("screensaver_idle_minutes", 10)),
            screensaver_pattern=d.get("screensaver_pattern", "glyph-rain"),
        )

    def to_dict(self):
        return asdict(self)

    def display_by_id(self, display_id):
        for d in self.displays:
            if d.id == display_id:
                return d
        return None


def config_dir():
    base = os.environ.get("XDG_CONFIG_HOME") or os.path.expanduser("~/.config")
    path = os.path.join(base, "oled-saver")
    os.makedirs(path, exist_ok=True)
    return path


def settings_path():
    return os.path.join(config_dir(), "settings.json")


def load_settings():
    try:
        with open(settings_path(), encoding="utf-8") as f:
            return AppSettings.from_dict(json.load(f))
    except (OSError, ValueError):
        return AppSettings()


def save_settings(settings):
    with open(settings_path(), "w", encoding="utf-8") as f:
        json.dump(settings.to_dict(), f, indent=2)
