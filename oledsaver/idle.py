"""Foreground window + idle detection via hyprctl / logind."""
import json
import os


def foreground(runner):
    """Return (window_class, is_fullscreen) for the active Hyprland window."""
    code, out, _ = runner.run(["hyprctl", "activewindow", "-j"])
    if code == 0 and out.strip():
        try:
            data = json.loads(out)
            return data.get("class", "") or "", bool(data.get("fullscreen"))
        except ValueError:
            pass
    return "", False


def idle_hint(runner):
    """logind IdleHint for our session (updated by hypridle/systemd)."""
    session = os.environ.get("XDG_SESSION_ID", "")
    argv = ["loginctl", "show-session"]
    if session:
        argv.append(session)
    argv += ["-p", "IdleHint", "--value"]
    code, out, _ = runner.run(argv)
    return code == 0 and out.strip() == "yes"
