using System;
using OledSaver.Core.Models;

namespace OledSaver.Core.Services;

public interface IHotkeyService : IDisposable
{
	HotkeySettings Settings { get; }

	string Status { get; }

	event EventHandler? Changed;

	event EventHandler<HotkeyAction>? ActionTriggered;

	bool TryApply(HotkeySettings settings, out string? error);
}
