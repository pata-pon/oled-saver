using System;
using System.Management;
using System.Threading;

namespace OledSaver.Windows;

public sealed class WmiBrightnessChannel : IDisposable
{
    private readonly object _gate = new();
    private readonly string _instanceName;
    private bool _disposed;

    public uint Minimum => 1u;

    public uint Maximum => 100u;

    public uint Baseline { get; }

    public uint LastWritten { get; private set; }

    public string InstanceName => _instanceName;

    private WmiBrightnessChannel(string instanceName, uint current)
    {
        _instanceName = instanceName;
        Baseline = current;
        LastWritten = current;
    }

    public static bool TryOpen(string monitorDevicePath, out WmiBrightnessChannel? channel, out string? error)
    {
        channel = null;
        error = null;
        try
        {
            string hardwareId = HardwareId(monitorDevicePath);
            if (string.IsNullOrWhiteSpace(hardwareId))
            {
                error = "The display path does not contain a monitor hardware id.";
                return false;
            }

            string? matched = null;
            byte current = 0;

            using var searcher = new ManagementObjectSearcher(
                "root\\WMI",
                "SELECT InstanceName, CurrentBrightness FROM WmiMonitorBrightness");
            using ManagementObjectCollection results = searcher.Get();
            foreach (ManagementObject item in results)
            {
                using (item)
                {
                    string instanceName = item["InstanceName"] as string ?? string.Empty;
                    if (!Matches(instanceName, hardwareId))
                    {
                        continue;
                    }

                    matched = instanceName;
                    current = Convert.ToByte(item["CurrentBrightness"] ?? 0);
                    break;
                }
            }

            if (matched == null)
            {
                error = "No WMI brightness instance matched " + hardwareId + ".";
                return false;
            }

            if (current == 0)
            {
                error = "The WMI brightness reading was zero; refusing to dim.";
                return false;
            }

            channel = new WmiBrightnessChannel(matched, current);
            return true;
        }
        catch (Exception ex)
        {
            error = "WMI brightness is unavailable: " + ex.Message;
            return false;
        }
    }

    public bool TryGet(out uint current, out string? error)
    {
        current = 0;
        error = null;
        lock (_gate)
        {
            if (_disposed)
            {
                error = "The WMI channel is already closed.";
                return false;
            }

            try
            {
                using var searcher = new ManagementObjectSearcher(
                    "root\\WMI",
                    "SELECT InstanceName, CurrentBrightness FROM WmiMonitorBrightness");
                using ManagementObjectCollection results = searcher.Get();
                foreach (ManagementObject item in results)
                {
                    using (item)
                    {
                        string instanceName = item["InstanceName"] as string ?? string.Empty;
                        if (!string.Equals(instanceName, _instanceName, StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }

                        current = Convert.ToByte(item["CurrentBrightness"] ?? 0);
                        return true;
                    }
                }

                error = "The WMI brightness instance disappeared.";
                return false;
            }
            catch (Exception ex)
            {
                error = "WMI brightness read failed: " + ex.Message;
                return false;
            }
        }
    }

    public bool TrySet(uint value, out string? error)
    {
        error = null;
        byte target = (byte)Math.Clamp(value, 1u, 100u);
        lock (_gate)
        {
            if (_disposed)
            {
                error = "The WMI channel is already closed.";
                return false;
            }

            try
            {
                bool invoked = false;

                using var searcher = new ManagementObjectSearcher(
                    "root\\WMI",
                    "SELECT InstanceName FROM WmiMonitorBrightnessMethods");
                using ManagementObjectCollection results = searcher.Get();
                foreach (ManagementObject item in results)
                {
                    using (item)
                    {
                        string instanceName = item["InstanceName"] as string ?? string.Empty;
                        if (!string.Equals(instanceName, _instanceName, StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }

                        using ManagementBaseObject parameters = item.GetMethodParameters("WmiSetBrightness");
                        parameters["Timeout"] = 0u;
                        parameters["Brightness"] = target;
                        using ManagementBaseObject? result =
                            item.InvokeMethod("WmiSetBrightness", parameters, null);
                        invoked = result != null;
                        break;
                    }
                }

                if (!invoked)
                {
                    error = "The WMI brightness method instance was not found.";
                    return false;
                }

                Thread.Sleep(80);
                if (!TryGet(out uint current, out string? readError))
                {
                    error = readError;
                    return false;
                }

                if (Math.Abs((long)current - target) > 2)
                {
                    error = $"Brightness readback was {current} instead of {target}.";
                    LastWritten = current;
                    return false;
                }

                LastWritten = current;
                return true;
            }
            catch (Exception ex)
            {
                error = "WMI brightness write failed: " + ex.Message;
                return false;
            }
        }
    }

    public bool IsAtLastWritten(out uint current)
    {
        if (!TryGet(out current, out _))
        {
            return false;
        }

        return Math.Abs((long)current - LastWritten) <= 2;
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _disposed = true;
        }
    }

    private static bool Matches(string instanceName, string hardwareId) =>
        instanceName.Replace('#', '\\')
            .StartsWith("DISPLAY\\" + hardwareId + "\\", StringComparison.OrdinalIgnoreCase);

    private static string HardwareId(string monitorDevicePath)
    {
        int start = monitorDevicePath.IndexOf("DISPLAY#", StringComparison.OrdinalIgnoreCase);
        if (start < 0)
        {
            return string.Empty;
        }

        start += "DISPLAY#".Length;
        int end = monitorDevicePath.IndexOf('#', start);
        return end >= 0 ? monitorDevicePath[start..end] : string.Empty;
    }
}
