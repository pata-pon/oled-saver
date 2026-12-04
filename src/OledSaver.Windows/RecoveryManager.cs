using System;
using System.Collections.Generic;
using System.Linq;
using OledSaver.Core.Logging;
using OledSaver.Core.Models;
using OledSaver.Core.Storage;

namespace OledSaver.Windows;

public sealed class RecoveryManager
{
	private readonly object _gate = new object();

	private readonly RecoveryStore _store;

	private readonly GammaService _gamma;

	private readonly DisplayEnumerator _enumerator;

	private RecoveryState _state;

	public bool HasPendingState => !_state.IsEmpty;

	public RecoveryManager(GammaService gamma, DisplayEnumerator enumerator, RecoveryStore? store = null)
	{
		_gamma = gamma;
		_enumerator = enumerator;
		_store = store ?? new RecoveryStore();
		_state = _store.Load(out string warning) ?? new RecoveryState();
		if (!string.IsNullOrWhiteSpace(warning))
		{
			AppLog.Error(warning);
		}
	}

	public IReadOnlyList<string> RestorePending()
	{
		lock (_gate)
		{
			List<string> list = new List<string>();
			if (_state.IsEmpty)
			{
				return list;
			}
			List<GammaRecovery> list2 = new List<GammaRecovery>();
			foreach (GammaRecovery item in _state.Gamma)
			{
				ushort[] ramp = item.Ramp;
				if (ramp == null || ramp.Length != 768)
				{
					list2.Add(item);
					list.Add("Recovery skipped for " + item.GdiDeviceName + ": ramp is invalid.");
					continue;
				}
				DisplayDescriptor displayDescriptor = _enumerator.FindByGdiName(item.GdiDeviceName);
				if ((object)displayDescriptor == null)
				{
					list.Add("Recovery skipped for " + item.GdiDeviceName + ": display is not connected.");
					continue;
				}
				if (_gamma.TryRestore(item.GdiDeviceName, item.Ramp, out string error))
				{
					list.Add("Gamma restored on " + displayDescriptor.Name + ".");
					continue;
				}
				list2.Add(item);
				list.Add("Gamma restore failed on " + displayDescriptor.Name + ": " + error);
			}
			List<HardwareRecovery> list3 = new List<HardwareRecovery>();
			foreach (HardwareRecovery item2 in _state.Hardware)
			{
				DisplayDescriptor displayDescriptor2 = _enumerator.FindByGdiName(item2.GdiDeviceName);
				if ((object)displayDescriptor2 == null)
				{
					list.Add("Recovery skipped for " + item2.GdiDeviceName + ": display is not connected.");
					continue;
				}
				if (!HardwareBrightnessChannel.TryOpen(displayDescriptor2, out HardwareBrightnessChannel channel, out string error2))
				{
					list3.Add(item2);
					list.Add("Hardware restore failed on " + displayDescriptor2.Name + ": " + error2);
					continue;
				}
				using (channel)
				{
					string error4;
					if (!channel.TryGet(out uint current3, out string error3))
					{
						list3.Add(item2);
						list.Add("Hardware restore failed on " + displayDescriptor2.Name + ": " + error3);
					}
					else if (Math.Abs((long)current3 - (long)item2.LastWritten) > 2)
					{
						list.Add("Hardware brightness on " + displayDescriptor2.Name + " changed outside the app; left alone.");
					}
					else if (channel.TrySet(item2.Baseline, out error4))
					{
						list.Add("Hardware brightness restored on " + displayDescriptor2.Name + ".");
					}
					else
					{
						list3.Add(item2);
						list.Add("Hardware restore failed on " + displayDescriptor2.Name + ": " + error4);
					}
				}
			}
			_state.Gamma = list2;
			_state.Hardware = list3;
			Save();
			foreach (string item3 in list)
			{
				AppLog.Info(item3);
			}
			return list;
		}
	}

	public bool RegisterGamma(string displayId, string gdiDeviceName, ushort[] ramp)
	{
		lock (_gate)
		{
			_state.Gamma.RemoveAll((GammaRecovery entry) => string.Equals(entry.DisplayId, displayId, StringComparison.OrdinalIgnoreCase));
			_state.Gamma.Add(new GammaRecovery
			{
				DisplayId = displayId,
				GdiDeviceName = gdiDeviceName,
				Ramp = ramp.ToArray()
			});
			return true;
		}
	}

	public void RegisterHardware(string displayId, string gdiDeviceName, uint baseline, uint intended)
	{
		lock (_gate)
		{
			HardwareRecovery hardwareRecovery = _state.Hardware.FirstOrDefault((HardwareRecovery entry) => string.Equals(entry.DisplayId, displayId, StringComparison.OrdinalIgnoreCase));
			if (hardwareRecovery == null)
			{
				_state.Hardware.Add(new HardwareRecovery
				{
					DisplayId = displayId,
					GdiDeviceName = gdiDeviceName,
					Baseline = baseline,
					LastWritten = intended
				});
			}
			else
			{
				hardwareRecovery.GdiDeviceName = gdiDeviceName;
				hardwareRecovery.Baseline = baseline;
				hardwareRecovery.LastWritten = intended;
			}
		}
	}

	public void RemoveGamma(string displayId)
	{
		lock (_gate)
		{
			_state.Gamma.RemoveAll((GammaRecovery entry) => string.Equals(entry.DisplayId, displayId, StringComparison.OrdinalIgnoreCase));
		}
	}

	public void RemoveHardware(string displayId)
	{
		lock (_gate)
		{
			_state.Hardware.RemoveAll((HardwareRecovery entry) => string.Equals(entry.DisplayId, displayId, StringComparison.OrdinalIgnoreCase));
		}
	}

	public void RemoveDisplay(string displayId)
	{
		RemoveGamma(displayId);
		RemoveHardware(displayId);
	}

	public bool Save()
	{
		lock (_gate)
		{
			_state.SchemaVersion = 1;
			if (_state.IsEmpty)
			{
				_store.Delete();
				return true;
			}
			try
			{
				_store.Save(_state);
				return true;
			}
			catch (Exception exception)
			{
				AppLog.Error("Could not write recovery file", exception);
				return false;
			}
		}
	}

	public void Clear()
	{
		lock (_gate)
		{
			_state = new RecoveryState();
			_store.Delete();
		}
	}
}
