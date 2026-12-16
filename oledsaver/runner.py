"""Command execution abstraction: real subprocess, dry-run, or fake (tests)."""
import subprocess


class SubprocessRunner:
    dry_run = False

    def run(self, argv, timeout=30):
        proc = subprocess.run(argv, capture_output=True, text=True, timeout=timeout)
        return proc.returncode, proc.stdout, proc.stderr


class DryRunRunner:
    """Prints commands instead of executing (read-back calls return empty)."""

    dry_run = True

    def __init__(self, inner=None):
        self.inner = inner or SubprocessRunner()
        self.commands = []

    @staticmethod
    def _is_write(argv):
        # brightnessctl writes use a bare "set" argument (not "--set");
        # ddcutil writes use "setvcp". Everything else here is a read.
        if not argv:
            return False
        if "setvcp" in argv:
            return True
        return argv[0] == "brightnessctl" and "set" in argv

    def run(self, argv, timeout=30):
        self.commands.append(list(argv))
        if self._is_write(argv):
            print("[dry-run]", " ".join(argv))
            return 0, "", ""
        # Reads (detect/list/get) still go to the real runner so output is sane.
        return self.inner.run(argv, timeout=timeout)


class FakeRunner:
    """Records every command; serves canned responses keyed by argv prefix."""

    dry_run = False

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
