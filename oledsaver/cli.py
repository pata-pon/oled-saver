"""OLED Saver Linux CLI.

  oled-saver status [--dry-run]
  oled-saver set <display-id> <extra-dim-percent> [--dry-run]
  oled-saver reset [--dry-run]
  oled-saver run [--interval 30] [--dry-run]     # daemon: schedule/idle engine
  oled-saver gui [--dry-run]                     # quick panel (PySide6)

Settings live in $XDG_CONFIG_HOME/oled-saver/settings.json; `set` writes the
per-display manual dim there (creating the entry if needed) and applies it.
"""
import argparse
import sys
import time
from datetime import datetime

from . import config, displays as disp_mod, engine as engine_mod, idle as idle_mod
from .runner import DryRunRunner, SubprocessRunner


def build_runner(dry_run):
    return DryRunRunner() if dry_run else SubprocessRunner()


def cmd_status(runner):
    settings = config.load_settings()
    found = disp_mod.enumerate_displays(runner)
    if not found:
        print("No displays reported by hyprctl.")
        return 1
    for d in found:
        ds = settings.display_by_id(d.id)
        mode = ds.mode if ds else "auto"
        manual = ds.extra_dim_percent if ds else 0
        backend = None
        from . import backends
        hw = backends.hardware_backend(runner, d)
        if hw is not None:
            backend = hw.get_percent()
        print(f"{d.id}: {d.width}x{d.height} @ ({d.x},{d.y}) scale={d.scale} "
              f"mode={mode} manual_dim={manual}% "
              f"hardware={'yes' if hw else 'no'} "
              f"brightness={backend if backend is not None else 'n/a'}%")
    fg, fs = idle_mod.foreground(runner)
    print(f"foreground: class={fg!r} fullscreen={fs} idle_hint={idle_mod.idle_hint(runner)}")
    return 0


def make_engine(runner):
    settings = config.load_settings()
    found = disp_mod.enumerate_displays(runner)
    eng = engine_mod.Engine(runner, settings, found)
    return eng, settings, found


def report(results):
    for r in results:
        if r.mode == "error":
            print(f"  {r.display_id}: ERROR {r.error}")
        elif r.mode == "overlay":
            print(f"  {r.display_id}: overlay dim {r.extra_dim}%")
        elif r.mode == "hardware":
            print(f"  {r.display_id}: brightness -> {r.brightness}% (extra dim {r.extra_dim}%)")
        else:
            print(f"  {r.display_id}: {r.mode} (extra dim {r.extra_dim}%)")


def cmd_set(runner, display_id, percent):
    settings = config.load_settings()
    ds = settings.display_by_id(display_id)
    if ds is None:
        ds = config.DisplaySettings(id=display_id, name=display_id)
        settings.displays.append(ds)
    ds.extra_dim_percent = max(0, min(100, percent))
    if ds.mode == "auto":
        ds.mode = "auto"
    config.save_settings(settings)

    eng = engine_mod.Engine(runner, settings, disp_mod.enumerate_displays(runner))
    # Only this display gets the manual value; others keep settings as-is.
    results = eng.apply(datetime.now())
    print(f"Set {display_id} manual extra dim to {percent}%.")
    report([r for r in results if r.display_id == display_id])
    return 0


def cmd_reset(runner):
    eng, _settings, _found = make_engine(runner)
    restored = eng.restore_all()
    if restored:
        print(f"Restored original brightness for: {', '.join(sorted(restored))}")
    else:
        print("Nothing to restore (no recovery state).")
    return 0


def cmd_run(runner, interval):
    eng, settings, _found = make_engine(runner)
    recovered = eng.recover_on_start()
    if recovered:
        print(f"Recovered brightness for: {', '.join(sorted(recovered))}", flush=True)
    print(f"OLED Saver engine running (every {interval}s). Ctrl-C to stop and restore.", flush=True)
    try:
        while True:
            fg, fs = idle_mod.foreground(runner)
            idle_active = idle_mod.idle_hint(runner)
            results = eng.apply(datetime.now(), idle_active=idle_active,
                                fg_class=fg, fullscreen=fs)
            changed = [r for r in results if r.mode == "error"]
            for r in changed:
                print(f"  {r.display_id}: ERROR {r.error}", flush=True)
            time.sleep(interval)
    except KeyboardInterrupt:
        print("\nStopping — restoring brightness…")
        eng.restore_all()
    return 0


def main(argv=None):
    parser = argparse.ArgumentParser(prog="oled-saver", description="OLED Saver (Linux)")
    parser.add_argument("--dry-run", action="store_true",
                        help="print hardware commands instead of executing them")
    sub = parser.add_subparsers(dest="command", required=True)
    sub.add_parser("status")
    p_set = sub.add_parser("set")
    p_set.add_argument("display")
    p_set.add_argument("percent", type=int)
    sub.add_parser("reset")
    p_run = sub.add_parser("run")
    p_run.add_argument("--interval", type=int, default=30)
    sub.add_parser("gui")
    args = parser.parse_args(argv)

    runner = build_runner(args.dry_run)
    if args.command == "status":
        return cmd_status(runner)
    if args.command == "set":
        return cmd_set(runner, args.display, args.percent)
    if args.command == "reset":
        return cmd_reset(runner)
    if args.command == "run":
        return cmd_run(runner, args.interval)
    if args.command == "gui":
        from .gui import main as gui_main
        return gui_main(dry_run=args.dry_run)
    return 2


if __name__ == "__main__":
    raise SystemExit(main(sys.argv[1:] if len(sys.argv) > 1 else None))
