using System;

namespace OledSaver.Windows;

public sealed class HardwareBrightnessChannel : IDisposable
{
	private readonly DdcChannel? _ddc;

	private readonly WmiBrightnessChannel? _wmi;

	public string Kind { get; }

	public uint Minimum { get; }

	public uint Maximum { get; }

	public uint Baseline { get; }

	public uint LastWritten { get; private set; }

	private HardwareBrightnessChannel(string kind, DdcChannel? ddc, WmiBrightnessChannel? wmi, uint minimum, uint maximum, uint baseline)
	{
		Kind = kind;
		_ddc = ddc;
		_wmi = wmi;
		Minimum = minimum;
		Maximum = maximum;
		Baseline = baseline;
		LastWritten = baseline;
	}

	public static bool TryOpen(DisplayDescriptor display, out HardwareBrightnessChannel? channel, out string? error)
	{
		channel = null;
		error = null;
		if (DdcChannel.TryOpen(display.HMonitor, out DdcChannel channel2, out string error2))
		{
			channel = new HardwareBrightnessChannel("DDC/CI", channel2, null, channel2.Minimum, channel2.Maximum, channel2.Baseline);
			return true;
		}
		if (display.IsInternal)
		{
			if (WmiBrightnessChannel.TryOpen(display.Id, out WmiBrightnessChannel channel3, out string error3))
			{
				channel = new HardwareBrightnessChannel("WMI", null, channel3, 1u, 100u, channel3.Baseline);
				return true;
			}
			error = "DDC/CI: " + error2 + " WMI: " + error3;
			return false;
		}
		error = error2;
		return false;
	}

	public bool TryGet(out uint current, out string? error)
	{
		if (_ddc == null)
		{
			return _wmi.TryGet(out current, out error);
		}
		return _ddc.TryGet(out current, out error);
	}

	public bool TrySet(uint value, out string? error)
	{
		bool flag = ((_ddc != null) ? _ddc.TrySet(value, out error) : _wmi.TrySet(value, out error));
		if (flag)
		{
			LastWritten = _ddc?.LastWritten ?? _wmi.LastWritten;
		}
		return flag;
	}

	public bool TryRestore(out string message)
	{
		message = string.Empty;
		if (!TryGet(out uint current, out string error))
		{
			message = "Could not read the current brightness: " + error;
			return false;
		}
		if (Math.Abs((long)current - (long)LastWritten) > 2)
		{
			message = $"Brightness was changed outside the app ({current}), so it was left alone.";
			return true;
		}
		if (current == Baseline)
		{
			return true;
		}
		if (_ddc != null)
		{
			if (_ddc.TrySet(Baseline, out string error2))
			{
				return true;
			}
			message = "Could not restore the DDC/CI baseline: " + error2;
			return false;
		}
		if (_wmi.TrySet(Baseline, out string error3))
		{
			return true;
		}
		message = "Could not restore the WMI baseline: " + error3;
		return false;
	}

	public void Dispose()
	{
		_ddc?.Dispose();
		_wmi?.Dispose();
	}
}
