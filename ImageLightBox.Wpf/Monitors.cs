using System.Runtime.InteropServices;
using System.Windows;

namespace ImageLightBox.Wpf;

/// <summary>A monitor, in physical pixels. The device name, such as \\.\DISPLAY2, is what the settings remember.</summary>
internal sealed record DisplayMonitor(string DeviceName, Int32Rect Bounds, bool IsPrimary);

/// <summary>The monitors attached right now, primary first, then left to right.</summary>
internal static class Monitors
{
    public static IReadOnlyList<DisplayMonitor> All()
    {
        var list = new List<DisplayMonitor>();
        EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (handle, _, _, _) =>
        {
            var info = new MonitorInfoEx { Size = Marshal.SizeOf<MonitorInfoEx>() };
            if (GetMonitorInfo(handle, ref info))
            {
                var r = info.Monitor;
                list.Add(new DisplayMonitor(info.DeviceName, new Int32Rect(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top),
                    (info.Flags & MonitorInfoPrimary) != 0));
            }
            return true;
        }, IntPtr.Zero);
        return [.. list.OrderByDescending(m => m.IsPrimary).ThenBy(m => m.Bounds.X).ThenBy(m => m.Bounds.Y)];
    }

    /// <summary>The remembered monitor, if it is still attached.</summary>
    public static DisplayMonitor? Find(string? deviceName) =>
        deviceName is null ? null : All().FirstOrDefault(m => string.Equals(m.DeviceName, deviceName, StringComparison.OrdinalIgnoreCase));

    private const uint MonitorInfoPrimary = 1;

    private delegate bool MonitorEnumProc(IntPtr monitor, IntPtr hdc, IntPtr rect, IntPtr data);

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left, Top, Right, Bottom;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MonitorInfoEx
    {
        public int Size;
        public Rect Monitor;
        public Rect WorkArea;
        public uint Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string DeviceName;
    }

    [DllImport("user32.dll")]
    private static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr clip, MonitorEnumProc callback, IntPtr data);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfoEx info);
}
