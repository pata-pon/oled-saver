using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.InteropServices;

namespace OledSaver.Windows;

public sealed class DisplayEnumerator
{
	private sealed record PathInfo(string GdiDeviceName, string FriendlyName, string MonitorDevicePath, uint OutputTechnology, bool HdrSupported, bool HdrEnabled);

	public IReadOnlyList<DisplayDescriptor> Enumerate()
	{
		List<PathInfo> paths = QueryPaths();
		List<DisplayDescriptor> displays = new List<DisplayDescriptor>();
		NativeMethods.MonitorEnumProc monitorEnumProc = delegate(nint hMonitor, nint hdcMonitor, ref NativeMethods.RECT lprcMonitor, nint dwData)
		{
			NativeMethods.MONITORINFOEX info = new NativeMethods.MONITORINFOEX
			{
				cbSize = Marshal.SizeOf<NativeMethods.MONITORINFOEX>(),
				szDevice = string.Empty
			};
			if (!NativeMethods.GetMonitorInfo(hMonitor, ref info))
			{
				return true;
			}
			PathInfo pathInfo = paths.FirstOrDefault((PathInfo candidate) => string.Equals(candidate.GdiDeviceName, info.szDevice, StringComparison.OrdinalIgnoreCase));
			bool isPrimary = (info.dwFlags & 1) != 0;
			bool hdrSupported = false;
			bool hdrEnabled = false;
			bool isInternal = false;
			uint outputTechnology = 0u;
			string id;
			string name;
			if ((object)pathInfo != null)
			{
				id = ((!string.IsNullOrWhiteSpace(pathInfo.MonitorDevicePath)) ? pathInfo.MonitorDevicePath : ("GDI:" + info.szDevice));
				name = ((!string.IsNullOrWhiteSpace(pathInfo.FriendlyName)) ? pathInfo.FriendlyName : $"Display {displays.Count + 1}");
				outputTechnology = pathInfo.OutputTechnology;
				isInternal = IsInternalTechnology(pathInfo.OutputTechnology);
				hdrSupported = pathInfo.HdrSupported;
				hdrEnabled = pathInfo.HdrEnabled;
			}
			else
			{
				id = "GDI:" + info.szDevice;
				name = $"Display {displays.Count + 1}";
			}
			displays.Add(new DisplayDescriptor(id, name, info.szDevice, hMonitor, info.rcMonitor.Left, info.rcMonitor.Top, info.rcMonitor.Width, info.rcMonitor.Height, isPrimary, isInternal, hdrSupported, hdrEnabled, outputTechnology));
			return true;
		};
		if (!NativeMethods.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, monitorEnumProc, IntPtr.Zero))
		{
			throw new Win32Exception(Marshal.GetLastWin32Error(), "Could not enumerate displays.");
		}
		GC.KeepAlive(monitorEnumProc);
		displays.Sort((DisplayDescriptor a, DisplayDescriptor b) =>
		{
			int num = a.Left.CompareTo(b.Left);
			return (num == 0) ? a.Top.CompareTo(b.Top) : num;
		});
		return displays;
	}

	public IReadOnlyDictionary<string, (bool Supported, bool Enabled)> QueryHdr()
	{
		Dictionary<string, (bool, bool)> dictionary = new Dictionary<string, (bool, bool)>(StringComparer.OrdinalIgnoreCase);
		foreach (PathInfo item in QueryPaths())
		{
			if (!string.IsNullOrWhiteSpace(item.GdiDeviceName))
			{
				dictionary[item.GdiDeviceName] = (item.HdrSupported, item.HdrEnabled);
			}
		}
		return dictionary;
	}

	public DisplayDescriptor? FindByGdiName(string gdiDeviceName)
	{
		return Enumerate().FirstOrDefault((DisplayDescriptor display) => string.Equals(display.GdiDeviceName, gdiDeviceName, StringComparison.OrdinalIgnoreCase));
	}

	private static bool IsInternalTechnology(uint technology)
	{
		switch (technology)
		{
		case 2147483648u:
		case 6u:
		case 11u:
		case 13u:
			return true;
		default:
			return false;
		}
	}

	private static List<PathInfo> QueryPaths()
	{
		for (int i = 0; i < 3; i++)
		{
			if (NativeMethods.GetDisplayConfigBufferSizes(2u, out var numPathArrayElements, out var numModeInfoArrayElements) != 0)
			{
				return new List<PathInfo>();
			}
			NativeMethods.DISPLAYCONFIG_PATH_INFO[] array = new NativeMethods.DISPLAYCONFIG_PATH_INFO[numPathArrayElements];
			NativeMethods.DISPLAYCONFIG_MODE_INFO[] modeInfoArray = new NativeMethods.DISPLAYCONFIG_MODE_INFO[numModeInfoArrayElements];
			switch (NativeMethods.QueryDisplayConfig(2u, ref numPathArrayElements, array, ref numModeInfoArrayElements, modeInfoArray, IntPtr.Zero))
			{
			default:
				return new List<PathInfo>();
			case 0:
			{
				List<PathInfo> list = new List<PathInfo>((int)numPathArrayElements);
				for (int j = 0; j < numPathArrayElements; j++)
				{
					NativeMethods.DISPLAYCONFIG_PATH_INFO path = array[j];
					string gdiDeviceName = ReadSourceName(path);
					string friendlyName = string.Empty;
					string monitorDevicePath = string.Empty;
					NativeMethods.DISPLAYCONFIG_TARGET_DEVICE_NAME deviceInfo = new NativeMethods.DISPLAYCONFIG_TARGET_DEVICE_NAME
					{
						header = new NativeMethods.DISPLAYCONFIG_DEVICE_INFO_HEADER
						{
							type = 2u,
							size = (uint)Marshal.SizeOf<NativeMethods.DISPLAYCONFIG_TARGET_DEVICE_NAME>(),
							adapterId = path.targetInfo.adapterId,
							id = path.targetInfo.id
						},
						monitorFriendlyDeviceName = string.Empty,
						monitorDevicePath = string.Empty
					};
					if (NativeMethods.DisplayConfigGetDeviceInfo(ref deviceInfo) == 0)
					{
						friendlyName = deviceInfo.monitorFriendlyDeviceName ?? string.Empty;
						monitorDevicePath = deviceInfo.monitorDevicePath ?? string.Empty;
					}
					bool hdrSupported = false;
					bool hdrEnabled = false;
					NativeMethods.DISPLAYCONFIG_GET_ADVANCED_COLOR_INFO deviceInfo2 = new NativeMethods.DISPLAYCONFIG_GET_ADVANCED_COLOR_INFO
					{
						header = new NativeMethods.DISPLAYCONFIG_DEVICE_INFO_HEADER
						{
							type = 9u,
							size = (uint)Marshal.SizeOf<NativeMethods.DISPLAYCONFIG_GET_ADVANCED_COLOR_INFO>(),
							adapterId = path.targetInfo.adapterId,
							id = path.targetInfo.id
						}
					};
					if (NativeMethods.DisplayConfigGetDeviceInfo(ref deviceInfo2) == 0)
					{
						hdrSupported = (deviceInfo2.value & 1) != 0;
						hdrEnabled = (deviceInfo2.value & 2) != 0;
					}
					list.Add(new PathInfo(gdiDeviceName, friendlyName, monitorDevicePath, path.targetInfo.outputTechnology, hdrSupported, hdrEnabled));
				}
				return list;
			}
			case 122:
				break;
			}
		}
		return new List<PathInfo>();
	}

	private static string ReadSourceName(NativeMethods.DISPLAYCONFIG_PATH_INFO path)
	{
		NativeMethods.DISPLAYCONFIG_SOURCE_DEVICE_NAME deviceInfo = new NativeMethods.DISPLAYCONFIG_SOURCE_DEVICE_NAME
		{
			header = new NativeMethods.DISPLAYCONFIG_DEVICE_INFO_HEADER
			{
				type = 1u,
				size = (uint)Marshal.SizeOf<NativeMethods.DISPLAYCONFIG_SOURCE_DEVICE_NAME>(),
				adapterId = path.sourceInfo.adapterId,
				id = path.sourceInfo.id
			},
			viewGdiDeviceName = string.Empty
		};
		if (NativeMethods.DisplayConfigGetDeviceInfo(ref deviceInfo) != 0)
		{
			return string.Empty;
		}
		return deviceInfo.viewGdiDeviceName ?? string.Empty;
	}
}
