import os
import sys
import tempfile
import unittest
from datetime import datetime
from unittest import mock

sys.path.insert(0, os.path.join(os.path.dirname(__file__), ".."))

from oledsaver import backends, config, displays as disp_mod, engine, schedule
from oledsaver.runner import DryRunRunner, FakeRunner

HYPRCTL_JSON = """[{
  "id": 0, "name": "eDP-1", "description": "BOE 0x07B8",
  "width": 1920, "height": 1080, "x": 0, "y": 0, "scale": 1.5,
  "focused": true
}, {
  "id": 1, "name": "HDMI-A-1", "description": "Dell Inc. P2419H",
  "width": 1920, "height": 1080, "x": 1920, "y": 0, "scale": 1.0,
  "focused": false
}]"""

BRIGHTNESS_LIST = """Device 'amdgpu_bl1' of class 'backlight':
\tCurrent brightness: 20971 (32%)
\tMax brightness: 65535
"""

DDC_DETECT = """Display 1
	I2C bus:     /dev/i2c-9
	DRM_connector:     card1-HDMI-A-1
	EDID synopsis:
	      Mfg id:               DEL - Dell
"""


def make_runner(extra=None):
    responses = {
        "hyprctl monitors -j": (0, HYPRCTL_JSON, ""),
        "brightnessctl -l": (0, BRIGHTNESS_LIST, ""),
        "brightnessctl -d amdgpu_bl1 get": (0, "30000\n", ""),
        "brightnessctl -d amdgpu_bl1 max": (0, "65535\n", ""),
        "ddcutil detect": (0, DDC_DETECT, ""),
    }
    if extra:
        responses.update(extra)
    return FakeRunner(responses)


class TestEnumerate(unittest.TestCase):
    def test_enumerate_merges_devices(self):
        ds = disp_mod.enumerate_displays(make_runner())
        self.assertEqual([d.id for d in ds], ["eDP-1", "HDMI-A-1"])
        self.assertEqual(ds[0].backlight_device, "amdgpu_bl1")
        self.assertEqual(ds[1].ddc_bus, 9)
        self.assertTrue(ds[0].focused)


class TestBackends(unittest.TestCase):
    def test_backlight_set(self):
        r = make_runner()
        b = backends.BacklightBackend(r, "amdgpu_bl1")
        self.assertEqual(b.get_percent(), 46)
        b.set_percent(40)
        self.assertIn(["brightnessctl", "-d", "amdgpu_bl1", "set", "40%"],
                      r.commands)

    def test_ddc_set(self):
        r = make_runner()
        b = backends.DdcBackend(r, 9)
        b.set_percent(55)
        self.assertIn(["ddcutil", "--bus", "9", "setvcp", "10", "55"],
                      r.commands)


class TestScheduleMath(unittest.TestCase):
    def test_fixed_window_wrap(self):
        self.assertTrue(schedule.in_fixed_window(23 * 60, 21 * 60, 7 * 60))
        self.assertTrue(schedule.in_fixed_window(3 * 60, 21 * 60, 7 * 60))
        self.assertFalse(schedule.in_fixed_window(12 * 60, 21 * 60, 7 * 60))

    def test_transition_ramp(self):
        # 21:00 start, 15 min transition: 21:00 -> 0, 21:07:30 -> 0.5, 21:15 -> 1
        self.assertEqual(schedule.window_factor(21 * 60, 21 * 60, 7 * 60, 15), 0.0)
        self.assertAlmostEqual(schedule.window_factor(21 * 60 + 7.5, 21 * 60, 7 * 60, 15), 0.5)
        self.assertEqual(schedule.window_factor(22 * 60, 21 * 60, 7 * 60, 15), 1.0)
        # Just past end (07:00): ramping down.
        self.assertEqual(schedule.window_factor(7 * 60, 21 * 60, 7 * 60, 15), 1.0)  # pos==total edge
        self.assertAlmostEqual(schedule.window_factor(7 * 60 + 7.5, 21 * 60, 7 * 60, 15), 0.5)
        self.assertEqual(schedule.window_factor(12 * 60, 21 * 60, 7 * 60, 15), 0.0)

    def test_sunset_approx_london(self):
        # London, 2026-06-21: sunset ~20:21 UTC, sunrise ~03:43 UTC.
        sunset = schedule._sun_event_utc(
            datetime(2026, 6, 21).date(), 51.5074, -0.1278, rising=False)
        sunrise = schedule._sun_event_utc(
            datetime(2026, 6, 21).date(), 51.5074, -0.1278, rising=True)
        self.assertIsNotNone(sunset)
        self.assertLess(abs(sunset - (20 * 60 + 21)), 12)
        self.assertLess(abs(sunrise - (3 * 60 + 43)), 12)


class TestEngine(unittest.TestCase):
    def tearDown(self):
        self.tmp.cleanup()

    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.runner = make_runner()
        self.displays = disp_mod.enumerate_displays(self.runner)
        self.settings = config.AppSettings(
            displays=[
                config.DisplaySettings(id="eDP-1", mode="auto", extra_dim_percent=20),
                config.DisplaySettings(id="HDMI-A-1", mode="auto", extra_dim_percent=0),
            ],
            schedule=config.ScheduleSettings(
                enabled=True, mode="fixed", start="21:00", end="07:00",
                target_percent=50, transition_minutes=0),
            idle=config.IdleDimSettings(enabled=True, idle_minutes=10,
                                        extra_dim_percent=80),
            profiles=[config.ProcessProfile(process_contains="mpv", action="suspend")],
            pause_when_fullscreen=True,
        )
        self.engine = engine.Engine(self.runner, self.settings, self.displays,
                                    state_dir=self.tmp.name)

    def test_manual_dim_applies_hardware(self):
        now = datetime(2026, 12, 16, 14, 0)  # schedule off
        results = self.engine.apply(now)
        by_id = {r.display_id: r for r in results}
        self.assertEqual(by_id["eDP-1"].mode, "hardware")
        self.assertEqual(by_id["eDP-1"].extra_dim, 20)
        self.assertEqual(by_id["eDP-1"].brightness, 80)
        self.assertIn(["brightnessctl", "-d", "amdgpu_bl1", "set", "80%"],
                      self.runner.commands)
        self.assertEqual(by_id["HDMI-A-1"].mode, "hardware")

    def test_schedule_window(self):
        now = datetime(2026, 12, 16, 23, 0)  # inside 21:00-07:00
        results = self.engine.apply(now)
        by_id = {r.display_id: r for r in results}
        self.assertEqual(by_id["eDP-1"].extra_dim, 50)   # max(20 manual, 50 schedule)
        self.assertEqual(by_id["HDMI-A-1"].extra_dim, 50)

    def test_idle_dim(self):
        now = datetime(2026, 12, 16, 14, 0)
        results = self.engine.apply(now, idle_active=True)
        self.assertTrue(all(r.extra_dim == 80 for r in results))

    def test_profile_suspend(self):
        now = datetime(2026, 12, 16, 23, 0)
        results = self.engine.apply(now, fg_class="mpv")
        self.assertTrue(all(r.extra_dim == 0 for r in results))

    def test_fullscreen_pause(self):
        now = datetime(2026, 12, 16, 23, 0)
        results = self.engine.apply(now, fg_class="code", fullscreen=True)
        self.assertTrue(all(r.extra_dim == 0 for r in results))

    def test_no_redundant_commands(self):
        now = datetime(2026, 12, 16, 14, 0)
        self.engine.apply(now)
        n = len(self.runner.commands)
        self.engine.apply(now)
        self.assertEqual(len(self.runner.commands), n)

    def test_recovery_roundtrip(self):
        now = datetime(2026, 12, 16, 14, 0)
        self.engine.apply(now)
        restored = self.engine.restore_all()
        self.assertIn("eDP-1", restored)
        # Original was 30000/65535 ~= 46%.
        self.assertIn(["brightnessctl", "-d", "amdgpu_bl1", "set", "46%"],
                      self.runner.commands)
        self.assertEqual(self.engine.restore_all(), [])

    def test_mode_off(self):
        self.settings.displays[0].mode = "off"
        self.settings.displays[0].extra_dim_percent = 90
        now = datetime(2026, 12, 16, 14, 0)
        results = self.engine.apply(now)
        r0 = [r for r in results if r.display_id == "eDP-1"][0]
        self.assertEqual(r0.mode, "off")
        self.assertNotIn("80%", " ".join(" ".join(c) for c in self.runner.commands
                                         if "amdgpu_bl1" in " ".join(c)))


class TestDryRunRunner(unittest.TestCase):
    def test_writes_never_reach_inner_runner(self):
        inner = FakeRunner({
            "brightnessctl -d amdgpu_bl1 get": (0, "30000\n", ""),
            "brightnessctl -d amdgpu_bl1 max": (0, "65535\n", ""),
        })
        dry = DryRunRunner(inner)
        backends.BacklightBackend(dry, "amdgpu_bl1").set_percent(70)
        backends.DdcBackend(dry, 9).set_percent(50)
        self.assertEqual(inner.commands, [])  # nothing executed
        # Reads still pass through.
        self.assertEqual(backends.BacklightBackend(dry, "amdgpu_bl1").get_percent(), 46)
        self.assertEqual(len(inner.commands), 2)  # get + max

    def test_gamma_never_launches_in_dry_run(self):
        # GammaBackend launches gammastep via Popen outside the runner;
        # dry-run must print instead of starting it for real.
        dry = DryRunRunner(FakeRunner())
        gamma = backends.GammaBackend(dry)
        gamma.exe = "/usr/bin/gammastep"  # pretend it is installed
        with mock.patch("subprocess.Popen") as popen:
            gamma.set_percent(50)
            gamma.set_percent(0)
        popen.assert_not_called()
        self.assertIsNone(gamma.proc)


class TestConfigRoundtrip(unittest.TestCase):
    def test_roundtrip(self):
        with tempfile.TemporaryDirectory() as d:
            with mock.patch.dict(os.environ, {"XDG_CONFIG_HOME": d}):
                s = config.AppSettings(
                    displays=[config.DisplaySettings(id="eDP-1", extra_dim_percent=33)],
                    schedule=config.ScheduleSettings(enabled=True, target_percent=66),
                )
                config.save_settings(s)
                loaded = config.load_settings()
                self.assertEqual(loaded.displays[0].extra_dim_percent, 33)
                self.assertEqual(loaded.schedule.target_percent, 66)


if __name__ == "__main__":
    unittest.main()
