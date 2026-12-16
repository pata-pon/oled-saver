"""Command execution abstraction: real subprocess, dry-run, or fake (tests)."""
import subprocess


class SubprocessRunner:
    def run(self, argv, timeout=30):
        proc = subprocess.run(argv, capture_output=True, text=True, timeout=timeout)
        return proc.returncode, proc.stdout, proc.stderr


class DryRunRunner:
    """Prints commands instead of executing (read-back calls return empty)."""

    def __init__(self, inner=None):
        self.inner = inner or SubprocessRunner()
        self.commands = []

    def run(self, argv, timeout=30):
        self.commands.append(list(argv))
        print("[dry-run]", " ".join(argv))
        # Reads (detect/list) still go to the real runner so output is sane.
        if argv and argv[0] in ("hyprctl", "brightnessctl", "ddcutil", "loginctl"):
            if "--set" not in " ".join(argv) and "setvcp" not in argv:
                return self.inner.run(argv, timeout=timeout)
        return 0, "", ""


class FakeRunner:
    """Records every command; serves canned responses keyed by argv prefix."""

    def __init__(self, responses=None):
        self.commands = []
        self.responses = responses or {}

    def run(self, argv, timeout=30):
        self.commands.append(list(argv))
        key = " ".join(argv)
        for prefix, resp in self.responses.items():
            if key.startswith(prefix):
                return resp
        return 0, "", ""

    def matching(self, needle):
        return [c for c in self.commands if needle in " ".join(c)]
