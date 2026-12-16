"""OLED Saver quick panel (PySide6) + overlay dimming + glyph-rain screensaver.

Hardware dimming goes through the engine (brightnessctl/ddcutil); overlay
mode shows a translucent black window over each output. The tray icon is
optional (pystray when importable) and never blocks the panel.
"""
import random
import sys
from datetime import datetime

from PySide6.QtCore import Qt, QTimer, QTime
from PySide6.QtGui import QColor, QFont, QPainter
from PySide6.QtWidgets import (
    QApplication, QCheckBox, QComboBox, QFormLayout, QHBoxLayout, QLabel,
    QMainWindow, QPushButton, QSlider, QSpinBox, QTimeEdit, QVBoxLayout,
    QWidget,
)

from . import config, displays as disp_mod, engine as engine_mod
from .runner import DryRunRunner, SubprocessRunner

MODES = ["auto", "hardware", "gamma", "overlay", "off"]


class OverlayWindow(QWidget):
    """Fullscreen translucent black window used for overlay dimming."""

    def __init__(self, screen):
        super().__init__(None, Qt.WindowType.FramelessWindowHint
                         | Qt.WindowType.WindowStaysOnTopHint
                         | Qt.WindowType.Tool)
        self.setAttribute(Qt.WidgetAttribute.WA_TransparentForMouseEvents, True)
        self.setAttribute(Qt.WidgetAttribute.WA_ShowWithoutActivating, True)
        self.move(screen.geometry().topLeft())
        self.resize(screen.geometry().size())
        self.setStyleSheet("background-color: black;")
        self.setOpacity(0.0)

    def set_dim_percent(self, percent):
        self.setOpacity(max(0.0, min(1.0, percent / 100.0)))
        self.setVisible(percent > 0)


GLYPHS = "アィウェオカキクケコサシスセソタチツテト0123456789<>/\\|=+*"


class GlyphRain(QWidget):
    """Procedural glyph-rain screensaver (Matrix-style columns)."""

    def __init__(self, screen):
        super().__init__(None, Qt.WindowType.FramelessWindowHint
                         | Qt.WindowType.WindowStaysOnTopHint)
        self.setGeometry(screen.geometry())
        self.setStyleSheet("background-color: black;")
        self.columns = []
        w = self.width()
        step = 22
        for x in range(0, w, step):
            self.columns.append({
                "x": x, "y": random.randint(-400, 0),
                "speed": random.uniform(2.0, 6.0),
                "trail": [random.choice(GLYPHS) for _ in range(random.randint(8, 24))],
            })
        self.timer = QTimer(self)
        self.timer.timeout.connect(self._tick)
        self.timer.start(50)

    def _tick(self):
        for col in self.columns:
            col["y"] += col["speed"]
            if col["y"] - len(col["trail"]) * 22 > self.height():
                col["y"] = random.randint(-300, 0)
                col["trail"] = [random.choice(GLYPHS)
                                for _ in range(random.randint(8, 24))]
        self.update()

    def paintEvent(self, _event):
        painter = QPainter(self)
        painter.setFont(QFont("monospace", 14))
        for col in self.columns:
            for i, ch in enumerate(col["trail"]):
                y = col["y"] + i * 22
                if y < 0 or y > self.height():
                    continue
                fade = 1.0 - (i / max(1, len(col["trail"])))
                shade = int(60 + 180 * fade)
                painter.setPen(QColor(20, shade, 60))
                painter.drawText(int(col["x"]), int(y), ch)

    def keyPressEvent(self, event):
        if event.key() in (Qt.Key.Key_Escape, Qt.Key.Key_Q):
            self.close()

    def mousePressEvent(self, _event):
        self.close()


class Panel(QMainWindow):
    def __init__(self, runner):
        super().__init__()
        self.setWindowTitle("OLED Saver")
        self.resize(520, 560)
        self.runner = runner
        self.settings = config.load_settings()
        self.found = disp_mod.enumerate_displays(runner)
        self.engine = engine_mod.Engine(runner, self.settings, self.found)
        recovered = self.engine.recover_on_start()
        self.overlays = {}   # display_id -> OverlayWindow
        self.screensaver = None
        self._display_rows = {}

        root = QWidget()
        layout = QVBoxLayout(root)
        self.setCentralWidget(root)

        title = QLabel("<b>OLED Saver — per-display dimming</b>")
        layout.addWidget(title)
        if recovered:
            layout.addWidget(QLabel(
                f"Recovered brightness for: {', '.join(sorted(recovered))}"))
        if not self.found:
            layout.addWidget(QLabel("No displays reported by hyprctl."))
        for d in self.found:
            layout.addLayout(self._display_row(d))

        form = QFormLayout()
        self.sched_enabled = QCheckBox("Enabled")
        self.sched_enabled.setChecked(self.settings.schedule.enabled)
        form.addRow("Schedule", self.sched_enabled)
        self.sched_start = QTimeEdit(QTime.fromString(self.settings.schedule.start, "HH:mm"))
        self.sched_end = QTimeEdit(QTime.fromString(self.settings.schedule.end, "HH:mm"))
        hl = QHBoxLayout()
        hl.addWidget(self.sched_start); hl.addWidget(QLabel("→")); hl.addWidget(self.sched_end)
        form.addRow("Window", hl)
        self.sched_target = QSlider(Qt.Orientation.Horizontal)
        self.sched_target.setRange(0, 100)
        self.sched_target.setValue(self.settings.schedule.target_percent)
        form.addRow("Schedule dim %", self.sched_target)
        self.idle_enabled = QCheckBox("Enabled")
        self.idle_enabled.setChecked(self.settings.idle.enabled)
        form.addRow("Idle dim", self.idle_enabled)
        self.idle_minutes = QSpinBox()
        self.idle_minutes.setRange(1, 240)
        self.idle_minutes.setValue(self.settings.idle.idle_minutes)
        form.addRow("Idle after (min)", self.idle_minutes)
        self.idle_percent = QSlider(Qt.Orientation.Horizontal)
        self.idle_percent.setRange(0, 100)
        self.idle_percent.setValue(self.settings.idle.extra_dim_percent)
        form.addRow("Idle dim %", self.idle_percent)
        layout.addLayout(form)

        buttons = QHBoxLayout()
        self.apply_btn = QPushButton("Apply")
        self.reset_btn = QPushButton("Reset all dimming")
        self.saver_btn = QPushButton("▶ Screensaver (glyph rain)")
        self.apply_btn.clicked.connect(self._apply)
        self.reset_btn.clicked.connect(self._reset)
        self.saver_btn.clicked.connect(self._start_screensaver)
        buttons.addWidget(self.apply_btn)
        buttons.addWidget(self.reset_btn)
        buttons.addWidget(self.saver_btn)
        layout.addLayout(buttons)

        self.status = QLabel("")
        layout.addWidget(self.status)
        layout.addStretch()

    def _display_row(self, display):
        ds = self.settings.display_by_id(display.id)
        if ds is None:
            ds = config.DisplaySettings(id=display.id, name=display.id)
            self.settings.displays.append(ds)
        row = QHBoxLayout()
        row.addWidget(QLabel(f"<b>{display.id}</b>"))
        mode_combo = QComboBox()
        mode_combo.addItems(MODES)
        mode_combo.setCurrentText(ds.mode)
        row.addWidget(mode_combo)
        slider = QSlider(Qt.Orientation.Horizontal)
        slider.setRange(0, 100)
        slider.setValue(ds.extra_dim_percent)
        pct_label = QLabel(f"{ds.extra_dim_percent}%")
        slider.valueChanged.connect(lambda v: pct_label.setText(f"{v}%"))
        row.addWidget(slider, stretch=1)
        row.addWidget(pct_label)
        self._display_rows[display.id] = (mode_combo, slider)
        return row

    def _collect_settings(self):
        for display_id, (mode_combo, slider) in self._display_rows.items():
            ds = self.settings.display_by_id(display_id)
            ds.mode = mode_combo.currentText()
            ds.extra_dim_percent = slider.value()
        s = self.settings.schedule
        s.enabled = self.sched_enabled.isChecked()
        s.start = self.sched_start.time().toString("HH:mm")
        s.end = self.sched_end.time().toString("HH:mm")
        s.target_percent = self.sched_target.value()
        i = self.settings.idle
        i.enabled = self.idle_enabled.isChecked()
        i.idle_minutes = self.idle_minutes.value()
        i.extra_dim_percent = self.idle_percent.value()

    def _apply(self):
        self._collect_settings()
        config.save_settings(self.settings)
        results = self.engine.apply(datetime.now())
        self._update_overlays(results)
        parts = []
        for r in results:
            if r.mode == "error":
                parts.append(f"{r.display_id}: {r.error}")
            elif r.mode == "hardware":
                parts.append(f"{r.display_id}: {r.brightness}%")
            elif r.mode == "overlay":
                parts.append(f"{r.display_id}: overlay {r.extra_dim}%")
            else:
                parts.append(f"{r.display_id}: {r.mode}")
        self.status.setText("Applied — " + "; ".join(parts))

    def _update_overlays(self, results):
        screens = {s.name(): s for s in QApplication.screens()}
        for r in results:
            if r.mode != "overlay":
                old = self.overlays.get(r.display_id)
                if old is not None:
                    old.set_dim_percent(0)
                    old.hide()
                continue
            win = self.overlays.get(r.display_id)
            if win is None:
                screen = screens.get(r.display_id) or QApplication.primaryScreen()
                win = OverlayWindow(screen)
                self.overlays[r.display_id] = win
            win.set_dim_percent(r.extra_dim)

    def _reset(self):
        restored = self.engine.restore_all()
        for win in self.overlays.values():
            win.set_dim_percent(0)
            win.hide()
        self.status.setText(
            f"Reset done" + (f" (restored {', '.join(sorted(restored))})" if restored else ""))

    def _start_screensaver(self):
        screen = QApplication.primaryScreen()
        self.screensaver = GlyphRain(screen)
        self.screensaver.show()

    def closeEvent(self, event):
        self._collect_settings()
        config.save_settings(self.settings)
        super().closeEvent(event)


def main(argv=None, dry_run=False):
    app = QApplication(argv if argv is not None else sys.argv)
    runner = DryRunRunner() if dry_run else SubprocessRunner()
    panel = Panel(runner)
    panel.show()
    return app.exec()


if __name__ == "__main__":
    raise SystemExit(main())
