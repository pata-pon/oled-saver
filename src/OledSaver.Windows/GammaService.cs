using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using OledSaver.Core.Policy;

namespace OledSaver.Windows;

public sealed class GammaService
{
	private const int RampLength = 768;

	public bool TryRead(string gdiDeviceName, out ushort[] ramp, out string? error)
	{
		ramp = new ushort[768];
		error = null;
		nint num = IntPtr.Zero;
		try
		{
			num = CreateDisplayDc(gdiDeviceName, out error);
			if (num == IntPtr.Zero)
			{
				return false;
			}
			if (!NativeMethods.GetDeviceGammaRamp(num, ramp))
			{
				error = Describe("GetDeviceGammaRamp");
				return false;
			}
			return true;
		}
		catch (Exception ex)
		{
			error = ex.Message;
			return false;
		}
		finally
		{
			if (num != IntPtr.Zero)
			{
				NativeMethods.DeleteDC(num);
			}
		}
	}

	public bool TryProbe(string gdiDeviceName, out ushort[] originalRamp, out bool writable, out string? error)
	{
		writable = false;
		if (!TryRead(gdiDeviceName, out originalRamp, out error))
		{
			return false;
		}
		if (!TryWrite(gdiDeviceName, originalRamp, out string error2))
		{
			error = error2;
			return false;
		}
		writable = true;
		return true;
	}

	public bool TryApply(string gdiDeviceName, ushort[] originalRamp, int extraDimPercent, int colorTemperatureK, out string? error)
	{
		error = null;
		if (originalRamp.Length != 768)
		{
			error = "The captured gamma ramp has an unexpected size.";
			return false;
		}
		double num = DimmingPolicy.GammaFactor(extraDimPercent);
		double num2 = Math.Clamp((6500.0 - (double)colorTemperatureK) / 3800.0, 0.0, 1.0);
		ushort[] array = new ushort[768];
		for (int i = 0; i < array.Length; i++)
		{
			double num3 = (i / 256) switch
			{
				0 => 1.0 + num2 * 0.11, 
				1 => 1.0 - num2 * 0.04, 
				2 => 1.0 - num2 * 0.22, 
				_ => 1.0, 
			};
			double value = Math.Round((double)(int)originalRamp[i] * num3 * num, MidpointRounding.AwayFromZero);
			array[i] = (ushort)Math.Clamp(value, 0.0, 65535.0);
		}
		return TryWrite(gdiDeviceName, array, out error);
	}

	public bool TryRestore(string gdiDeviceName, ushort[] originalRamp, out string? error)
	{
		return TryWrite(gdiDeviceName, originalRamp, out error);
	}

	private static bool TryWrite(string gdiDeviceName, ushort[] ramp, out string? error)
	{
		error = null;
		nint num = IntPtr.Zero;
		try
		{
			num = CreateDisplayDc(gdiDeviceName, out error);
			if (num == IntPtr.Zero)
			{
				return false;
			}
			if (!NativeMethods.SetDeviceGammaRamp(num, ramp))
			{
				error = Describe("SetDeviceGammaRamp");
				return false;
			}
			return true;
		}
		catch (Exception ex)
		{
			error = ex.Message;
			return false;
		}
		finally
		{
			if (num != IntPtr.Zero)
			{
				NativeMethods.DeleteDC(num);
			}
		}
	}

	private static nint CreateDisplayDc(string gdiDeviceName, out string? error)
	{
		error = null;
		nint num = NativeMethods.CreateDC("DISPLAY", gdiDeviceName, null, IntPtr.Zero);
		if (num == IntPtr.Zero)
		{
			num = NativeMethods.CreateDC(null, gdiDeviceName, null, IntPtr.Zero);
		}
		if (num == IntPtr.Zero)
		{
			error = Describe("CreateDC");
		}
		return num;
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
