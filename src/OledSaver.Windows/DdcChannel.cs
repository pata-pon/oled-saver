using System;
using System.ComponentModel;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

namespace OledSaver.Windows;

public sealed class DdcChannel : IDisposable
{
	private readonly object _gate = new object();

	private readonly nint[] _physicalMonitors;

	private readonly nint _handle;

	private bool _disposed;

	public uint Minimum { get; }

	public uint Maximum { get; }

	public uint Baseline { get; }

	public uint LastWritten { get; private set; }

	private DdcChannel(nint handle, nint[] physicalMonitors, uint minimum, uint maximum, uint current)
	{
		_handle = handle;
		_physicalMonitors = physicalMonitors;
		Minimum = minimum;
		Maximum = maximum;
		Baseline = current;
		LastWritten = current;
	}

	public static bool TryOpen(nint hMonitor, out DdcChannel? channel, out string? error)
	{
		channel = null;
		error = null;
		nint[] array = Array.Empty<nint>();
		try
		{
			if (!NativeMethods.GetNumberOfPhysicalMonitorsFromHMONITOR(hMonitor, out var numberOfPhysicalMonitors))
			{
				error = Describe("GetNumberOfPhysicalMonitorsFromHMONITOR");
				return false;
			}
			if (numberOfPhysicalMonitors == 0)
			{
				error = "Windows reported no physical monitor for this display.";
				return false;
			}
			NativeMethods.PHYSICAL_MONITOR[] array2 = new NativeMethods.PHYSICAL_MONITOR[numberOfPhysicalMonitors];
			if (!NativeMethods.GetPhysicalMonitorsFromHMONITOR(hMonitor, numberOfPhysicalMonitors, array2))
			{
				error = Describe("GetPhysicalMonitorsFromHMONITOR");
				return false;
			}
			array = array2.Select((NativeMethods.PHYSICAL_MONITOR item) => item.hPhysicalMonitor).ToArray();
			nint num = array[0];
			if (NativeMethods.GetMonitorBrightness(num, out var minimumBrightness, out var currentBrightness, out var maximumBrightness))
			{
				channel = new DdcChannel(num, array, minimumBrightness, maximumBrightness, currentBrightness);
				return true;
			}
			if (!NativeMethods.GetVCPFeatureAndVCPFeatureReply(num, 16, out var _, out currentBrightness, out maximumBrightness))
			{
				error = Describe("GetMonitorBrightness / VCP 0x10 read");
				return false;
			}
			channel = new DdcChannel(num, array, 1u, maximumBrightness, currentBrightness);
			return true;
		}
		catch (Exception ex)
		{
			error = ex.Message;
			return false;
		}
		finally
		{
			if (channel == null && array.Length != 0)
			{
				nint[] array3 = array;
				for (int num2 = 0; num2 < array3.Length; num2++)
				{
					NativeMethods.DestroyPhysicalMonitor(array3[num2]);
				}
			}
		}
	}

	public bool TryGet(out uint current, out string? error)
	{
		current = 0u;
		error = null;
		lock (_gate)
		{
			if (_disposed)
			{
				error = "The DDC channel is already closed.";
				return false;
			}
			if (NativeMethods.GetMonitorBrightness(_handle, out var minimumBrightness, out current, out var maximumBrightness))
			{
				return true;
			}
			if (NativeMethods.GetVCPFeatureAndVCPFeatureReply(_handle, 16, out maximumBrightness, out current, out minimumBrightness))
			{
				return true;
			}
			error = Describe("Brightness read");
			return false;
		}
	}

	public bool TrySet(uint value, out string? error)
	{
		error = null;
		uint num = Math.Clamp(value, Math.Max(1u, Minimum), Math.Max(Minimum, Maximum));
		lock (_gate)
		{
			if (_disposed)
			{
				error = "The DDC channel is already closed.";
				return false;
			}
			bool flag = NativeMethods.SetMonitorBrightness(_handle, num);
			if (!flag)
			{
				flag = NativeMethods.SetVCPFeature(_handle, 16, num);
			}
			if (!flag)
			{
				error = Describe("Brightness write");
				return false;
			}
			Thread.Sleep(40);
			if (NativeMethods.GetMonitorBrightness(_handle, out var _, out var currentBrightness, out var _))
			{
				if (Math.Abs((long)currentBrightness - (long)num) <= 2)
				{
					LastWritten = currentBrightness;
					return true;
				}
				error = $"Brightness readback was {currentBrightness} instead of {num}.";
				LastWritten = currentBrightness;
				return false;
			}
			LastWritten = num;
			return true;
		}
	}

	public bool IsAtLastWritten(out uint current)
	{
		if (!TryGet(out current, out string _))
		{
			return false;
		}
		return Math.Abs((long)current - (long)LastWritten) <= 2;
	}

	public void Dispose()
	{
		lock (_gate)
		{
			if (!_disposed)
			{
				_disposed = true;
				nint[] physicalMonitors = _physicalMonitors;
				for (int i = 0; i < physicalMonitors.Length; i++)
				{
					NativeMethods.DestroyPhysicalMonitor(physicalMonitors[i]);
				}
			}
		}
	}

	private static string Describe(string operation)
	{
		int lastWin32Error = Marshal.GetLastWin32Error();
		if (lastWin32Error != 0)
		{
			return $"{operation} failed: {new Win32Exception(lastWin32Error).Message} ({lastWin32Error})";
		}
		return operation + " failed.";
	}
}
