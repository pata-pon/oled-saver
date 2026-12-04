# Comparable Software & Design Inspiration

Research snapshot for **OLED Saver** (Windows 11, .NET 10 WPF, tray-first, no-admin, no-telemetry, portable).  
**Scope:** comparable brightness/care tools and display-care patterns relevant to a passive tray utility.  
**Method:** web research via official sites, project repos/docs, Microsoft Support, and Wikipedia on 2026-12-03. Facts below are attributed to sources; items labeled **Suggestion** are my own recommendations for this app.

## Executive Summary

- **Tray UX is the main battleground.** Twinkle Tray, Monitorian, and Lunar show that fast per-display control, clear monitor identity, hotkeys, and command-line/automation hooks matter as much as the dimming engine.
- **DDC/CI is powerful but fragile.** Comparable tools invest heavily in detection fallbacks, monitor capability probing, retries, and user-facing diagnostics because cables, docks, monitor firmware, and VCP quirks break naive implementations.
- **Software dimming is a necessary safety net, not a replacement.** Overlay/gamma dimming reaches below hardware minimum and works when DDC/CI is unavailable, but it has tradeoffs (color/gamma changes, no power savings, video/compositor edge cases) that must be explained clearly.
- **OLED care is mostly behavioral and subtle.** Pixel shift, logo/luminance management, pixel refresh, and static-element hiding are proven mitigation patterns; they reduce risk but do not eliminate burn-in. The best UX is quiet, configurable, and recoverable.
- **Trust is a feature for passive utilities.** Portable/no-admin/no-network positioning is a strength. The next trust steps are visible restore/safety guarantees, clear permissions/capabilities, signed releases, and optional offline-friendly update checks.

## Comparison

| Tool | Platform | Core strength | Notable UX/patterns | Relevance to OLED Saver |
|---|---|---|---|---|
| [Twinkle Tray](https://twinkletray.com/) / [GitHub](https://github.com/xanderfrangos/twinkle-tray) | Windows | Multi-monitor DDC/CI brightness tray flyout | Tray sliders, monitor normalization/calibration points, hotkeys, CLI, schedules/idle/app profiles, VCP actions, SDR/HDR handling, gamma fallback in beta | Strong reference for tray IA, per-monitor identity, automation, and fallback messaging. |
| [Monitorian](https://github.com/emoacht/Monitorian) | Windows | Lightweight DDC/CI + internal display brightness | Simple slider UI, monitor renaming, unison control, command-line/add-on hotkeys, probe/capability logs, explicit DDC/CI troubleshooting | Good model for minimalism, diagnostics, and honest hardware-limit communication. |
| [ClickMonitorDDC](https://clickmonitorddc.bplaced.net/) / [guide](https://clickmonitorddc.net/) | Windows | Power-user DDC/CI control | Tray sliders, hotkeys, command-line args, input/volume/power/VCP, scheduled commands, portable | Useful for advanced/power-user surface; warns against exposing dangerous VCP controls casually. |
| [DimScreen](https://dimscreen.net/) / [Dimmer](https://www.nelsonpires.com/software/dimmer) | Windows | Simple overlay dimming below minimum | Tiny portable tray tool, fixed opacity steps/hotkeys (DimScreen); per-monitor sliders (Dimmer); no backlight/power savings | Validates overlay as accessibility/comfort fallback; shows limits to disclose clearly. |
| [Iris](https://iristech.co/) | Windows/macOS/Linux | Eye-care automation and color/brightness control | Day/night presets, manual color temp/brightness, PWM-free brightness method, overlay mode, per-app pause, timers/reminders | Relevant for schedule/reminder UX and health framing; caution: broad feature set can feel complex. |
| [f.lux](https://justgetflux.com/) | Windows/macOS/Linux | Automatic color temperature by time/location | Set location/lighting type, automatic warm shift, simple "set and forget" onboarding | Reference for low-friction schedule onboarding and clear mental model. |
| [SunsetScreen](https://www.skytopia.com/software/sunsetscreen/) | Windows | Manual sunset/sunrise color control | Precise sunrise/sunset times, color temp/HSB, gradual transition, tray-resident, reset/presets | Useful for precise schedule controls and reversible presets. |
| [Windows 11 Night light / Display / HDR calibration](https://support.microsoft.com/en-us/windows/set-your-display-for-night-time-in-windows-18fe903a-e0a1-8326-4c68-fd23d7aaf136) | Windows | OS-native baseline | Night light schedule/strength, brightness/content-adaptive brightness, color profiles, HDR calibration app | Baseline expectations; OLED Saver should complement, not fight, OS settings. |
| [OLED burn-in mitigation (Wikipedia summary)](https://en.wikipedia.org/wiki/Screen_burn-in) / TV OEM patterns | TVs/monitors/phones | Panel-care techniques | Pixel shift/orbit, pixel refresh/compensation cycles, logo luminance detection/dimming, screensavers, static-element movement | Directly relevant to panel-care, static care, and screensaver behavior. |
| [BetterDisplay](https://github.com/waydabber/BetterDisplay) | macOS | Advanced display management | DDC/brightness/color, dummy/virtual displays, presets, CLI/Shortcuts integration, layout protection, detailed diagnostics | Inspiration for power features and diagnostics; scope is far beyond a passive Windows utility. |
| [Lunar](https://lunar.fyi/) | macOS | Adaptive brightness/control for external displays | DDC + Apple-native control, sync/sensor/location/clock modes, sub-zero dimming, BlackOut, CLI/Shortcuts, DDC fallback via network/Pi | Strong reference for mode naming, fallback strategies, and explicit capability boundaries. |

## Prioritized Recommendations for OLED Saver

### P0 - Parity / Correctness

| Priority | Recommendation | Why | Evidence/Pattern |
|---|---|---|---|
| P0 | **Make dimming mode/state unmistakable per display.** Show whether a display is using Hardware/DDC, Gamma, or Overlay; show current effective dim level and reason (manual, schedule, idle, care). | Prevents "hidden state" and support confusion. | Twinkle Tray/Monitorian expose monitor-specific controls and detection state; Lunar labels control method/fallbacks. **Suggestion:** add compact status badges in tray and settings. |
| P0 | **Harden DDC/CI detection and recovery.** Probe capabilities, cache per-monitor identity, retry transient failures, and recover after sleep/wake/display reconnect. | DDC/CI is unreliable across docks/cables/firmware. | Monitorian docs detail detection failures and probe logs; Twinkle Tray wiki/release notes emphasize retries, detection methods, wake/reconnect handling. |
| P0 | **Guarantee safe restore on exit/crash/update.** On startup, detect stale dim/overlay/gamma state and offer/perform restore; keep a "panic restore" hotkey. | Passive utilities must never leave users stuck in dim/dark state. | Overlay/gamma tools inherently modify perceived output; ClickMonitorDDC/Twinkle Tray control hardware values. **Suggestion:** persist "last known good" and apply watchdog restore. |
| P0 | **Clarify limits of each dimming method.** Document that overlay/gamma does not reduce backlight power and may affect color/video; DDC/CI changes hardware but may not support below-minimum or all monitors. | Sets correct expectations and avoids false safety claims. | DimScreen explicitly states overlay/power/video limits; Twinkle Tray distinguishes DDC/CI vs gamma. |

### P1 - High-Value Polish

| Priority | Recommendation | Why | Evidence/Pattern |
|---|---|---|---|
| P1 | **Improve tray menu information architecture.** Quick actions: global dim, per-display sliders, active profile, pause/resume care, screensaver now, settings, panic restore/exit. | Tray-first app lives or dies by menu clarity. | Twinkle Tray flyout; Monitorian simple sliders; Lunar menu bar controls. **Suggestion:** keep advanced actions behind a secondary menu. |
| P1 | **Add actionable OSD/hotkey feedback.** When hotkeys change dim/profile/care, show a small transient OSD with display name, mode, and new value. | Confirms action without opening UI; accessibility win. | Twinkle Tray CLI/overlay options and hotkey culture; Windows brightness OSD expectations. |
| P1 | **Schedule preview and "what will happen next".** Show next transition, current rule source, and a 24h preview/timeline for schedule + idle dim. | Schedules become confusing when layered. | f.lux/SunsetScreen make time-based behavior central; Twinkle Tray has time adjustments. |
| P1 | **Session/care insights, local only.** Provide lightweight local stats: time dimmed, care events, screensaver activations, static-care nudges. No telemetry. | Makes OLED-care value visible without cloud. | **Suggestion:** store locally, exportable/clearable; avoid health claims. |
| P1 | **Onboarding and capability check.** First-run: detect displays, test DDC/CI, explain fallback, suggest safe profile. | Reduces early failure and mistrust. | Monitorian detection guidance; Twinkle Tray troubleshooting; DimScreen limits. |
| P1 | **Accessibility pass.** Keyboard-navigable tray/settings, screen-reader labels, high-contrast theme, non-color status indicators, scalable UI text. | Tray utilities are used frequently; accessibility broadens trust. | Windows-native UX baseline; minimal tools benefit from predictable keyboard flow. |

### P2 - Later / Differentiators

| Priority | Recommendation | Why | Evidence/Pattern |
|---|---|---|---|
| P2 | **Profiles and context rules.** Optional profiles for presentation/movie/work; manual or app-triggered only if implemented carefully. | Power users want fast context switching. | Twinkle Tray app profiles; Iris per-app pause; Lunar presets/Shortcuts. **Suggestion:** keep rules explicit and visible. |
| P2 | **Advanced diagnostics/export.** "Copy diagnostics" with monitor IDs, capabilities, DDC/CI results, dimming mode, last errors. | Speeds support for flaky monitor setups. | Monitorian probe/operation logs; BetterDisplay diagnostics depth. |
| P2 | **Packaging/trust improvements.** Code signing, reproducible publish metadata/checksum, optional offline update check (user-initiated, no background telemetry). | Smart App Control/reputation and enterprise trust. | REBUILD notes already flag code signing; portable/no-network stance should be preserved. |

## Technical Patterns Worth Borrowing

- **DDC/CI capability probing and fallback chain:** detect VCP support, cache capabilities, retry transient failures, and fall back from DDC/CI to WMI/internal/gamma/overlay as appropriate. *Seen in:* Twinkle Tray, Monitorian, Lunar.
- **Gamma safety rails:** clamp ranges, avoid abrupt large gamma jumps, restore original ramp on exit/crash, and separate "dim below minimum" from normal brightness. *Seen in:* Twinkle Tray gamma beta; DimScreen overlay tradeoffs.
- **Per-monitor DPI/layout awareness:** treat each display as an independent surface for overlay windows, OSD placement, and hit-testing. *Seen in:* multi-monitor behavior in Twinkle Tray/Lunar/Windows display model.
- **Idle/schedule composition:** define precedence when idle dim, schedule, manual override, and care mode overlap; show the winning rule. *Seen in:* Twinkle Tray time/idle/app rules; f.lux/SunsetScreen scheduling.
- **Multi-display screensaver/care coordination:** run per-display overlays or coordinated canvases; ensure input/hotkey escape works; never block restore. *Seen in:* screen burn-in mitigation patterns; OLED TV pixel shift/screensaver behavior.
- **Crash recovery/persistence:** persist pre-change display state, write small transactional settings, and restore on next launch if previous session ended dirty. *Suggestion:* especially important for gamma ramps and fullscreen overlays.

## Anti-Patterns to Avoid

- **Aggressive dimming or scare messaging.** Burn-in mitigation is probabilistic; avoid claiming prevention/guarantees. Wikipedia and OEM guidance frame mitigation as reducing risk.
- **Confusing overlapping modes.** Manual, schedule, idle, profile, and care modes need clear precedence and visible state.
- **Hidden state.** Never change brightness/care behavior without an indicator, log, or easy undo.
- **Dangerous advanced controls by default.** Raw VCP/power commands can make displays unresponsive; keep behind advanced/confirmed UI. ClickMonitorDDC/Twinkle Tray docs warn about power/VCP risks.
- **Network dependency or telemetry in core flow.** f.lux/SunsetScreen have had online-adjacent features in specific contexts, but OLED Saver's no-network/no-admin posture is a differentiator; keep update checks optional and user-initiated.
- **Admin/UAC prompts for routine use.** Passive tray utilities should run in user context; installer/signing/update tasks should be separate.

## References

- Twinkle Tray: <https://twinkletray.com/>  
- Twinkle Tray GitHub: <https://github.com/xanderfrangos/twinkle-tray>  
- Twinkle Tray releases: <https://github.com/xanderfrangos/twinkle-tray/releases>  
- Monitorian GitHub: <https://github.com/emoacht/Monitorian>  
- Monitorian command docs: <https://github.com/emoacht/Monitorian/blob/master/docs/COMMANDS.md>  
- ClickMonitorDDC: <https://clickmonitorddc.bplaced.net/>  
- ClickMonitorDDC guide: <https://clickmonitorddc.net/>  
- DimScreen: <https://dimscreen.net/>  
- Dimmer by Nelson Pires: <https://www.nelsonpires.com/software/dimmer>  
- Iris: <https://iristech.co/>  
- Iris features: <https://iristech.app/products/iris/features/features/>  
- f.lux: <https://justgetflux.com/>  
- f.lux FAQ: <https://justgetflux.com/faq.html>  
- SunsetScreen: <https://www.skytopia.com/software/sunsetscreen/>  
- Windows Night light/display settings: <https://support.microsoft.com/en-us/windows/set-your-display-for-night-time-in-windows-18fe903a-e0a1-8326-4c68-fd23d7aaf136>  
- Windows HDR calibration app: <https://support.microsoft.com/en-us/windows/calibrate-your-hdr-display-using-the-windows-hdr-calibration-app-f30f96f9-6b63-4d2f-9f8f-5a6d7a4f1a47>  
- Screen burn-in (overview): <https://en.wikipedia.org/wiki/Screen_burn-in>  
- BetterDisplay: <https://github.com/waydabber/BetterDisplay>  
- Lunar: <https://lunar.fyi/>  
- Local context: `README.md`, `docs/REBUILD.md`