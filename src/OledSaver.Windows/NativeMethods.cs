using System;
using System.Runtime.InteropServices;

// Interop structures are populated by native APIs and marshalling, not by managed code.
#pragma warning disable CS0649

namespace OledSaver.Windows;

internal static class NativeMethods
{
	public struct RECT
	{
		public int Left;

		public int Top;

		public int Right;

		public int Bottom;

		public readonly int Width => Right - Left;

		public readonly int Height => Bottom - Top;
	}

	[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
	public struct MONITORINFOEX
	{
		public int cbSize;

		public RECT rcMonitor;

		public RECT rcWork;

		public uint dwFlags;

		[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
		public string szDevice;
	}

	public delegate bool MonitorEnumProc(nint hMonitor, nint hdcMonitor, ref RECT lprcMonitor, nint dwData);

	public struct POINT
	{
		public int x;

		public int y;
	}

	[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
	public struct PHYSICAL_MONITOR
	{
		public nint hPhysicalMonitor;

		[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
		public string szPhysicalMonitorDescription;
	}

	public struct LUID
	{
		public uint LowPart;

		public int HighPart;
	}

	public struct DISPLAYCONFIG_RATIONAL
	{
		public uint Numerator;

		public uint Denominator;
	}

	public struct DISPLAYCONFIG_PATH_SOURCE_INFO
	{
		public LUID adapterId;

		public uint id;

		public uint modeInfoIdx;

		public uint statusFlags;
	}

	public struct DISPLAYCONFIG_PATH_TARGET_INFO
	{
		public LUID adapterId;

		public uint id;

		public uint modeInfoIdx;

		public uint outputTechnology;

		public uint rotation;

		public uint scaling;

		public DISPLAYCONFIG_RATIONAL refreshRate;

		public uint scanLineOrdering;

		public int targetAvailable;

		public uint statusFlags;
	}

	public struct DISPLAYCONFIG_PATH_INFO
	{
		public DISPLAYCONFIG_PATH_SOURCE_INFO sourceInfo;

		public DISPLAYCONFIG_PATH_TARGET_INFO targetInfo;

		public uint flags;
	}

	public struct DISPLAYCONFIG_2DREGION
	{
		public uint cx;

		public uint cy;
	}

	public struct DISPLAYCONFIG_VIDEO_SIGNAL_INFO
	{
		public ulong pixelRate;

		public DISPLAYCONFIG_RATIONAL hSyncFreq;

		public DISPLAYCONFIG_RATIONAL vSyncFreq;

		public DISPLAYCONFIG_2DREGION activeSize;

		public DISPLAYCONFIG_2DREGION totalSize;

		public uint additionalSignalInfo;

		public uint scanLineOrdering;
	}

	public struct DISPLAYCONFIG_TARGET_MODE
	{
		public DISPLAYCONFIG_VIDEO_SIGNAL_INFO targetVideoSignalInfo;
	}

	[StructLayout(LayoutKind.Explicit, Size = 64)]
	public struct DISPLAYCONFIG_MODE_INFO
	{
		[FieldOffset(0)]
		public uint infoType;

		[FieldOffset(4)]
		public uint id;

		[FieldOffset(8)]
		public LUID adapterId;

		[FieldOffset(16)]
		public DISPLAYCONFIG_TARGET_MODE targetMode;
	}

	public struct DISPLAYCONFIG_DEVICE_INFO_HEADER
	{
		public uint type;

		public uint size;

		public LUID adapterId;

		public uint id;
	}

	[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
	public struct DISPLAYCONFIG_SOURCE_DEVICE_NAME
	{
		public DISPLAYCONFIG_DEVICE_INFO_HEADER header;

		[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
		public string viewGdiDeviceName;
	}

	[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
	public struct DISPLAYCONFIG_TARGET_DEVICE_NAME
	{
		public DISPLAYCONFIG_DEVICE_INFO_HEADER header;

		public uint flags;

		public uint outputTechnology;

		public ushort edidManufactureId;

		public ushort edidProductCodeId;

		public uint connectorInstance;

		[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
		public string monitorFriendlyDeviceName;

		[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
		public string monitorDevicePath;
	}

	public struct DISPLAYCONFIG_GET_ADVANCED_COLOR_INFO
	{
		public DISPLAYCONFIG_DEVICE_INFO_HEADER header;

		public uint value;

		public uint colorEncoding;

		public uint bitsPerColorChannel;
	}

	public delegate nint WndProcDelegate(nint hWnd, uint msg, nint wParam, nint lParam);

	[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
	public struct WNDCLASSEX
	{
		public uint cbSize;

		public uint style;

		public nint lpfnWndProc;

		public int cbClsExtra;

		public int cbWndExtra;

		public nint hInstance;

		public nint hIcon;

		public nint hCursor;

		public nint hbrBackground;

		public string? lpszMenuName;

		public string lpszClassName;

		public nint hIconSm;
	}

	public struct MSG
	{
		public nint hwnd;

		public uint message;

		public nint wParam;

		public nint lParam;

		public uint time;

		public POINT pt;

		public uint lPrivate;
	}

	public const int ERROR_SUCCESS = 0;

	public const int ERROR_INSUFFICIENT_BUFFER = 122;

	public const uint QDC_ONLY_ACTIVE_PATHS = 2u;

	public const uint MONITORINFOF_PRIMARY = 1u;

	public const uint MDT_EFFECTIVE_DPI = 0u;

	public const int CCHDEVICENAME = 32;

	public const uint DISPLAYCONFIG_DEVICE_INFO_GET_SOURCE_NAME = 1u;

	public const uint DISPLAYCONFIG_DEVICE_INFO_GET_TARGET_NAME = 2u;

	public const uint DISPLAYCONFIG_DEVICE_INFO_GET_ADVANCED_COLOR_INFO = 9u;

	public static readonly nint DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2 = new IntPtr(-4);

	public const byte VCP_BRIGHTNESS = 16;

	public const uint WS_EX_LAYERED = 524288u;

	public const uint WS_EX_TRANSPARENT = 32u;

	public const uint WS_EX_TOPMOST = 8u;

	public const uint WS_EX_TOOLWINDOW = 128u;

	public const uint WS_EX_NOACTIVATE = 134217728u;

	public const uint WS_POPUP = 2147483648u;

	public const int SW_SHOWNOACTIVATE = 4;

	public const int SW_HIDE = 0;

	public const uint LWA_ALPHA = 2u;

	public const uint SWP_NOACTIVATE = 16u;

	public const uint SWP_SHOWWINDOW = 64u;

	public const uint PM_REMOVE = 1u;

	public const int BLACK_BRUSH = 4;

	public const uint WM_ERASEBKGND = 20u;

	public static readonly nint HWND_TOPMOST = new IntPtr(-1);

	[DllImport("user32.dll")]
	[return: MarshalAs(UnmanagedType.Bool)]
	public static extern bool EnumDisplayMonitors(nint hdc, nint lprcClip, MonitorEnumProc lpfnEnum, nint dwData);

	[DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	public static extern bool GetMonitorInfo(nint hMonitor, ref MONITORINFOEX lpmi);

	[DllImport("shcore.dll")]
	public static extern int GetDpiForMonitor(nint hmonitor, uint dpiType, out uint dpiX, out uint dpiY);

	[DllImport("user32.dll")]
	public static extern nint SetProcessDpiAwarenessContext(nint value);

	[DllImport("user32.dll")]
	[return: MarshalAs(UnmanagedType.Bool)]
	public static extern bool GetCursorPos(out POINT point);

	[DllImport("dxva2.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	public static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(nint hMonitor, out uint numberOfPhysicalMonitors);

	[DllImport("dxva2.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	public static extern bool GetPhysicalMonitorsFromHMONITOR(nint hMonitor, uint arraySize, [Out] PHYSICAL_MONITOR[] physicalMonitorArray);

	[DllImport("dxva2.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	public static extern bool DestroyPhysicalMonitor(nint hMonitor);

	[DllImport("dxva2.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	public static extern bool GetMonitorCapabilities(nint hMonitor, out uint capabilities, out uint colorTemperatures);

	[DllImport("dxva2.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	public static extern bool GetMonitorBrightness(nint hMonitor, out uint minimumBrightness, out uint currentBrightness, out uint maximumBrightness);

	[DllImport("dxva2.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	public static extern bool SetMonitorBrightness(nint hMonitor, uint newBrightness);

	[DllImport("dxva2.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	public static extern bool GetVCPFeatureAndVCPFeatureReply(nint hMonitor, byte vcpCode, out uint vcpType, out uint currentValue, out uint maximumValue);

	[DllImport("dxva2.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	public static extern bool SetVCPFeature(nint hMonitor, byte vcpCode, uint newValue);

	[DllImport("gdi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
	public static extern nint CreateDC(string? lpszDriver, string? lpszDevice, string? lpszPort, nint pDevMode);

	[DllImport("gdi32.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	public static extern bool DeleteDC(nint hdc);

	[DllImport("gdi32.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	public static extern bool GetDeviceGammaRamp(nint hdc, [Out] ushort[] lpRamp);

	[DllImport("gdi32.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	public static extern bool SetDeviceGammaRamp(nint hdc, ushort[] lpRamp);

	[DllImport("user32.dll")]
	public static extern int GetDisplayConfigBufferSizes(uint flags, out uint numPathArrayElements, out uint numModeInfoArrayElements);

	[DllImport("user32.dll")]
	public static extern int QueryDisplayConfig(uint flags, ref uint numPathArrayElements, [Out] DISPLAYCONFIG_PATH_INFO[] pathArray, ref uint numModeInfoArrayElements, [Out] DISPLAYCONFIG_MODE_INFO[] modeInfoArray, nint currentTopologyId);

	[DllImport("user32.dll")]
	public static extern int DisplayConfigGetDeviceInfo(ref DISPLAYCONFIG_SOURCE_DEVICE_NAME deviceInfo);

	[DllImport("user32.dll")]
	public static extern int DisplayConfigGetDeviceInfo(ref DISPLAYCONFIG_TARGET_DEVICE_NAME deviceInfo);

	[DllImport("user32.dll")]
	public static extern int DisplayConfigGetDeviceInfo(ref DISPLAYCONFIG_GET_ADVANCED_COLOR_INFO deviceInfo);

	[DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
	public static extern ushort RegisterClassEx(ref WNDCLASSEX lpwcx);

	[DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	public static extern bool UnregisterClass(string lpClassName, nint hInstance);

	[DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
	public static extern nint CreateWindowEx(uint dwExStyle, string lpClassName, string lpWindowName, uint dwStyle, int x, int y, int nWidth, int nHeight, nint hWndParent, nint hMenu, nint hInstance, nint lpParam);

	[DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
	public static extern nint GetModuleHandle(string? lpModuleName);

	[DllImport("user32.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	public static extern bool DestroyWindow(nint hWnd);

	[DllImport("user32.dll")]
	[return: MarshalAs(UnmanagedType.Bool)]
	public static extern bool ShowWindow(nint hWnd, int nCmdShow);

	[DllImport("user32.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	public static extern bool SetLayeredWindowAttributes(nint hwnd, uint crKey, byte bAlpha, uint dwFlags);

	[DllImport("user32.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	public static extern bool GetLayeredWindowAttributes(nint hwnd, out uint pcrKey, out byte pbAlpha, out uint pdwFlags);

	[DllImport("user32.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	public static extern bool SetWindowPos(nint hWnd, nint hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

	[DllImport("user32.dll")]
	public static extern nint DefWindowProc(nint hWnd, uint msg, nint wParam, nint lParam);

	[DllImport("user32.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	public static extern bool InvalidateRect(nint hWnd, nint lpRect, bool bErase);

	[DllImport("user32.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	public static extern bool UpdateWindow(nint hWnd);

	[DllImport("gdi32.dll")]
	public static extern nint GetStockObject(int i);

	[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
	public struct NOTIFYICONDATAW
	{
		public uint cbSize;
		public nint hWnd;
		public uint uID;
		public uint uFlags;
		public uint uCallbackMessage;
		public nint hIcon;
		[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
		public string szTip;
		public uint dwState;
		public uint dwStateMask;
		[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
		public string szInfo;
		public uint uVersion; // union with uTimeout
		[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
		public string szInfoTitle;
		public uint dwInfoFlags;
		public Guid guidItem;
		public nint hBalloonIcon;
	}

	public const uint NIM_ADD = 0;
	public const uint NIM_MODIFY = 1;
	public const uint NIM_DELETE = 2;
	public const uint NIM_SETVERSION = 4;

	public const uint NIF_MESSAGE = 0x00000001;
	public const uint NIF_ICON = 0x00000002;
	public const uint NIF_TIP = 0x00000004;
	public const uint NIF_INFO = 0x00000010;
	public const uint NIF_SHOWTIP = 0x00000080;

	public const uint NIIF_NONE = 0x00000000;
	public const uint NIIF_INFO = 0x00000001;
	public const uint NIIF_WARNING = 0x00000002;
	public const uint NIIF_ERROR = 0x00000003;

	public const uint NOTIFYICON_VERSION_4 = 4;

	public const uint WM_DESTROY = 0x0002;
	public const uint WM_LBUTTONUP = 0x0202;
	public const uint WM_LBUTTONDBLCLK = 0x0203;
	public const uint WM_RBUTTONUP = 0x0205;
	public const uint WM_CONTEXTMENU = 0x007B;

	public const uint NIN_SELECT = 0x0400;
	public const uint NIN_KEYSELECT = 0x0401;
	public const uint NIN_BALLOONUSERCLICK = 0x0405;

	[DllImport("shell32.dll", CharSet = CharSet.Unicode)]
	[return: MarshalAs(UnmanagedType.Bool)]
	public static extern bool Shell_NotifyIcon(uint dwMessage, ref NOTIFYICONDATAW lpData);

	[DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
	public static extern uint RegisterWindowMessage(string lpString);

	[DllImport("user32.dll")]
	[return: MarshalAs(UnmanagedType.Bool)]
	public static extern bool SetForegroundWindow(nint hWnd);
}

#pragma warning restore CS0649
