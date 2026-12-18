using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace ChimeraBatteryTray
{
    internal static class NativeHid
    {
        public static readonly Guid HidGuid = new Guid("4d1e55b2-f16f-11cf-88cb-001111000030");

        public const int DIGCF_PRESENT = 0x02;
        public const int DIGCF_DEVICEINTERFACE = 0x10;
        public const uint GENERIC_READ = 0x80000000;
        public const uint GENERIC_WRITE = 0x40000000;
        public const uint FILE_SHARE_READ = 0x01;
        public const uint FILE_SHARE_WRITE = 0x02;
        public const uint OPEN_EXISTING = 3;
        public const uint FILE_FLAG_OVERLAPPED = 0x40000000;
        public const uint WAIT_OBJECT_0 = 0;

        [StructLayout(LayoutKind.Sequential)]
        public struct SP_DEVICE_INTERFACE_DATA
        {
            public int cbSize;
            public Guid InterfaceClassGuid;
            public int Flags;
            public IntPtr Reserved;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct HIDD_ATTRIBUTES
        {
            public int Size;
            public ushort VendorID;
            public ushort ProductID;
            public ushort VersionNumber;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct HIDP_CAPS
        {
            public ushort Usage;
            public ushort UsagePage;
            public ushort InputReportByteLength;
            public ushort OutputReportByteLength;
            public ushort FeatureReportByteLength;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 17)]
            public ushort[] Reserved;
            public ushort NumberLinkCollectionNodes;
            public ushort NumberInputButtonCaps;
            public ushort NumberInputValueCaps;
            public ushort NumberInputDataIndices;
            public ushort NumberOutputButtonCaps;
            public ushort NumberOutputValueCaps;
            public ushort NumberOutputDataIndices;
            public ushort NumberFeatureButtonCaps;
            public ushort NumberFeatureValueCaps;
            public ushort NumberFeatureDataIndices;
        }

        [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Auto)]
        public static extern IntPtr SetupDiGetClassDevs(
            ref Guid ClassGuid, IntPtr Enumerator, IntPtr hwndParent, int Flags);

        [DllImport("setupapi.dll", SetLastError = true)]
        public static extern bool SetupDiEnumDeviceInterfaces(
            IntPtr DeviceInfoSet, IntPtr DeviceInfoData, ref Guid InterfaceClassGuid,
            int MemberIndex, ref SP_DEVICE_INTERFACE_DATA DeviceInterfaceData);

        [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Auto)]
        public static extern bool SetupDiGetDeviceInterfaceDetail(
            IntPtr DeviceInfoSet, ref SP_DEVICE_INTERFACE_DATA DeviceInterfaceData,
            IntPtr DeviceInterfaceDetailData, int DeviceInterfaceDetailDataSize,
            out int RequiredSize, IntPtr DeviceInfoData);

        [DllImport("setupapi.dll", SetLastError = true)]
        public static extern bool SetupDiDestroyDeviceInfoList(IntPtr DeviceInfoSet);

        [DllImport("hid.dll", SetLastError = true)]
        public static extern bool HidD_GetAttributes(SafeFileHandle HidDeviceObject, ref HIDD_ATTRIBUTES Attributes);

        [DllImport("hid.dll", SetLastError = true)]
        public static extern bool HidD_GetPreparsedData(SafeFileHandle HidDeviceObject, out IntPtr PreparsedData);

        [DllImport("hid.dll", SetLastError = true)]
        public static extern bool HidD_FreePreparsedData(IntPtr PreparsedData);

        [DllImport("hid.dll", SetLastError = true)]
        public static extern int HidP_GetCaps(IntPtr PreparsedData, out HIDP_CAPS Capabilities);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Auto)]
        public static extern SafeFileHandle CreateFile(
            string lpFileName, uint dwDesiredAccess, uint dwShareMode,
            IntPtr lpSecurityAttributes, uint dwCreationDisposition,
            uint dwFlagsAndAttributes, IntPtr hTemplateFile);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool WriteFile(
            SafeFileHandle hFile, byte[] lpBuffer, uint nNumberOfBytesToWrite,
            out uint lpNumberOfBytesWritten, ref NativeOverlapped lpOverlapped);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool ReadFile(
            SafeFileHandle hFile, byte[] lpBuffer, uint nNumberOfBytesToRead,
            out uint lpNumberOfBytesRead, ref NativeOverlapped lpOverlapped);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool GetOverlappedResult(
            SafeFileHandle hFile, ref NativeOverlapped lpOverlapped,
            out uint lpNumberOfBytesTransferred, bool bWait);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool CancelIo(SafeFileHandle hFile);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool DestroyIcon(IntPtr hIcon);

        public static string FindDevicePath(ushort vid, ushort pid, ushort usagePage, ushort usage)
        {
            Guid guid = HidGuid;
            IntPtr devInfo = SetupDiGetClassDevs(ref guid, IntPtr.Zero, IntPtr.Zero, DIGCF_PRESENT | DIGCF_DEVICEINTERFACE);
            if (devInfo == new IntPtr(-1)) return null;

            try
            {
                var iface = new SP_DEVICE_INTERFACE_DATA();
                iface.cbSize = Marshal.SizeOf(iface);

                for (int i = 0; SetupDiEnumDeviceInterfaces(devInfo, IntPtr.Zero, ref guid, i, ref iface); i++)
                {
                    int reqSize;
                    SetupDiGetDeviceInterfaceDetail(devInfo, ref iface, IntPtr.Zero, 0, out reqSize, IntPtr.Zero);
                    if (reqSize <= 0) continue;

                    IntPtr detailBuf = Marshal.AllocHGlobal(reqSize);
                    try
                    {
                        Marshal.WriteInt32(detailBuf, IntPtr.Size == 8 ? 8 : 4 + Marshal.SystemDefaultCharSize);
                        if (!SetupDiGetDeviceInterfaceDetail(devInfo, ref iface, detailBuf, reqSize, out reqSize, IntPtr.Zero))
                            continue;

                        string path = Marshal.PtrToStringAuto(IntPtr.Add(detailBuf, 4));
                        using (SafeFileHandle h = CreateFile(path, 0, FILE_SHARE_READ | FILE_SHARE_WRITE, IntPtr.Zero, OPEN_EXISTING, 0, IntPtr.Zero))
                        {
                            if (h.IsInvalid) continue;

                            var attrs = new HIDD_ATTRIBUTES();
                            attrs.Size = Marshal.SizeOf(attrs);
                            if (!HidD_GetAttributes(h, ref attrs)) continue;
                            if (attrs.VendorID != vid || attrs.ProductID != pid) continue;

                            IntPtr ppData;
                            if (!HidD_GetPreparsedData(h, out ppData)) continue;
                            try
                            {
                                HIDP_CAPS caps;
                                HidP_GetCaps(ppData, out caps);
                                if (caps.UsagePage == usagePage && caps.Usage == usage)
                                    return path;
                            }
                            finally
                            {
                                HidD_FreePreparsedData(ppData);
                            }
                        }
                    }
                    finally
                    {
                        Marshal.FreeHGlobal(detailBuf);
                    }
                }
            }
            finally
            {
                SetupDiDestroyDeviceInfoList(devInfo);
            }
            return null;
        }

        public static byte[] Query(SafeFileHandle handle, byte[] packet, int timeoutMs = 400)
        {
            using (var writeEvt = new ManualResetEvent(false))
            {
                var ovW = new NativeOverlapped { EventHandle = writeEvt.SafeWaitHandle.DangerousGetHandle() };
                uint written;
                if (!WriteFile(handle, packet, (uint)packet.Length, out written, ref ovW))
                {
                    if (Marshal.GetLastWin32Error() != 997) return null; // ERROR_IO_PENDING
                    if (!writeEvt.WaitOne(timeoutMs))
                    {
                        CancelIo(handle);
                        return null;
                    }
                    if (!GetOverlappedResult(handle, ref ovW, out written, false)) return null;
                }
            }

            byte[] buf = new byte[64];
            using (var readEvt = new ManualResetEvent(false))
            {
                var ovR = new NativeOverlapped { EventHandle = readEvt.SafeWaitHandle.DangerousGetHandle() };
                uint read;
                if (!ReadFile(handle, buf, (uint)buf.Length, out read, ref ovR))
                {
                    if (Marshal.GetLastWin32Error() != 997) return null;
                    if (!readEvt.WaitOne(timeoutMs))
                    {
                        CancelIo(handle);
                        return null;
                    }
                    if (!GetOverlappedResult(handle, ref ovR, out read, false)) return null;
                }
                if (read < 17) return null;
                return buf;
            }
        }
    }

    internal struct MouseStatus
    {
        public bool Connected;
        public bool Awake;
        public int BatteryPercent;
        public bool Charging;
        public int VoltageMv;
        public int PollingRateHz;
        public int Dpi;
    }

    internal sealed class TrayApp : ApplicationContext
    {
        private const ushort VID = 0x3554;
        private const ushort PID = 0xF512;
        private const ushort USAGE_PAGE = 0xFF02;
        private const ushort USAGE = 0x0002;
        private const int POLL_INTERVAL_MS = 30000;
        private const int LOW_BATTERY_THRESHOLD = 15;
        private const string RUN_KEY = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string APP_NAME = "ChimeraBatteryTray";

        private readonly NotifyIcon _tray;
        private readonly ToolStripMenuItem _statusItem;
        private readonly ToolStripMenuItem _detailItem;
        private readonly ToolStripMenuItem _autostartItem;
        private readonly System.Windows.Forms.Timer _timer;

        private MouseStatus _lastGood;
        private bool _hasLastGood;
        private bool _lowNotified;
        private IntPtr _currentIconHandle = IntPtr.Zero;

        public TrayApp()
        {
            _statusItem = new ToolStripMenuItem("Chimera V2: Checking...") { Enabled = false };
            _detailItem = new ToolStripMenuItem("Waiting for mouse...") { Enabled = false };
            var refreshItem = new ToolStripMenuItem("Refresh Now", null, (s, e) => PollNow());
            _autostartItem = new ToolStripMenuItem("Start with Windows", null, ToggleAutostart)
            {
                Checked = IsAutostartEnabled()
            };
            var exitItem = new ToolStripMenuItem("Exit", null, (s, e) => ExitApp());

            var menu = new ContextMenuStrip();
            menu.Items.Add(_statusItem);
            menu.Items.Add(_detailItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(refreshItem);
            menu.Items.Add(_autostartItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(exitItem);

            _tray = new NotifyIcon
            {
                ContextMenuStrip = menu,
                Visible = true,
                Text = "Chimera V2: Checking..."
            };
            _tray.DoubleClick += (s, e) => PollNow();

            _timer = new System.Windows.Forms.Timer { Interval = POLL_INTERVAL_MS };
            _timer.Tick += (s, e) => PollNow();
            _timer.Start();

            PollNow();
        }

        private static byte[] BuildCompxPacket(byte op, byte b2 = 0, byte b3 = 0, byte b4 = 0, byte b5 = 0)
        {
            byte[] pkt = new byte[17];
            pkt[0] = 0x08;
            pkt[1] = op;
            pkt[2] = b2;
            pkt[3] = b3;
            pkt[4] = b4;
            pkt[5] = b5;
            int sum = 0;
            for (int i = 1; i < 16; i++) sum += pkt[i];
            pkt[16] = (byte)((0x4D - sum) & 0xFF);
            return pkt;
        }

        private static int DecodePollingRate(byte val)
        {
            switch (val)
            {
                case 1: return 1000;
                case 2: return 500;
                case 4: return 250;
                case 8: return 125;
                default: return 0;
            }
        }

        private MouseStatus ReadMouse()
        {
            var st = new MouseStatus();
            string path = NativeHid.FindDevicePath(VID, PID, USAGE_PAGE, USAGE);
            if (path == null) return st;

            st.Connected = true;
            using (SafeFileHandle h = NativeHid.CreateFile(
                path,
                NativeHid.GENERIC_READ | NativeHid.GENERIC_WRITE,
                NativeHid.FILE_SHARE_READ | NativeHid.FILE_SHARE_WRITE,
                IntPtr.Zero,
                NativeHid.OPEN_EXISTING,
                NativeHid.FILE_FLAG_OVERLAPPED,
                IntPtr.Zero))
            {
                if (h.IsInvalid) return st;

                // 1. Battery query (op=0x04)
                byte[] bat = NativeHid.Query(h, BuildCompxPacket(0x04));
                if (bat == null || bat[2] != 0x00) return st;

                st.Awake = true;
                st.BatteryPercent = Math.Max(0, Math.Min(100, (int)bat[6]));
                st.Charging = bat[7] != 0;
                st.VoltageMv = (bat[8] << 8) | bat[9];

                // 2. Config header (addr=0x00, len=6): polling rate + active DPI stage
                byte[] cfg = NativeHid.Query(h, BuildCompxPacket(0x08, 0x00, 0x00, 0x00, 0x06));
                if (cfg != null && cfg[2] == 0x00)
                {
                    st.PollingRateHz = DecodePollingRate(cfg[6]);
                    byte stage = cfg[10];
                    if (stage < 8)
                    {
                        byte dpiAddr = (byte)(0x0C + stage * 4);
                        byte[] dpiResp = NativeHid.Query(h, BuildCompxPacket(0x08, 0x00, 0x00, dpiAddr, 0x04));
                        if (dpiResp != null && dpiResp[2] == 0x00)
                        {
                            st.Dpi = (dpiResp[6] + 1) * 50;
                        }
                    }
                }
            }
            return st;
        }

        private void PollNow()
        {
            MouseStatus st = ReadMouse();
            if (st.Awake)
            {
                _lastGood = st;
                _hasLastGood = true;

                if (st.Charging || st.BatteryPercent > LOW_BATTERY_THRESHOLD + 5)
                    _lowNotified = false;

                if (!st.Charging && st.BatteryPercent <= LOW_BATTERY_THRESHOLD && !_lowNotified)
                {
                    _lowNotified = true;
                    _tray.ShowBalloonTip(
                        4000,
                        "Kreo Chimera V2 — Low Battery",
                        string.Format("Battery is at {0}% ({1:0.000} V). Time to plug in USB-C.", st.BatteryPercent, st.VoltageMv / 1000.0),
                        ToolTipIcon.Warning);
                }
            }

            UpdateUi(st);
        }

        private void UpdateUi(MouseStatus st)
        {
            if (!st.Connected)
            {
                _statusItem.Text = "Chimera V2: Dongle not found";
                _detailItem.Text = "Plug in 2.4 GHz receiver";
                _tray.Text = "Chimera V2: Dongle not found";
                SetTrayIcon("--", Color.Gray);
                return;
            }

            MouseStatus show = st.Awake ? st : (_hasLastGood ? _lastGood : st);
            if (!st.Awake && !_hasLastGood)
            {
                _statusItem.Text = "Chimera V2: Asleep";
                _detailItem.Text = "Move mouse to read battery";
                _tray.Text = "Chimera V2: Asleep (move mouse)";
                SetTrayIcon("zz", Color.Gray);
                return;
            }

            string sleepTag = st.Awake ? "" : " (Asleep)";
            string chgTag = show.Charging ? " ⚡" : "";
            _statusItem.Text = string.Format("Chimera V2: {0}%{1}{2} ({3:0.000} V)",
                show.BatteryPercent, chgTag, sleepTag, show.VoltageMv / 1000.0);

            string dpiStr = show.Dpi > 0 ? string.Format("{0} DPI", show.Dpi) : "? DPI";
            string hzStr = show.PollingRateHz > 0 ? string.Format("{0} Hz", show.PollingRateHz) : "? Hz";
            _detailItem.Text = string.Format("{0} • {1}", dpiStr, hzStr);

            // NotifyIcon.Text max length is 63 chars in .NET Framework
            string tip = string.Format("Chimera V2: {0}%{1} ({2:0.00}V)\n{3} | {4}",
                show.BatteryPercent,
                st.Awake ? (show.Charging ? " Chg" : "") : " Sleep",
                show.VoltageMv / 1000.0,
                dpiStr,
                hzStr);
            if (tip.Length > 63) tip = tip.Substring(0, 63);
            _tray.Text = tip;

            Color bg;
            if (!st.Awake) bg = Color.FromArgb(95, 95, 105);
            else if (show.Charging) bg = Color.FromArgb(0, 122, 204);
            else if (show.BatteryPercent <= 15) bg = Color.FromArgb(209, 52, 56);
            else if (show.BatteryPercent <= 30) bg = Color.FromArgb(202, 138, 4);
            else bg = Color.FromArgb(22, 163, 74);

            string label = show.BatteryPercent == 100 ? "FL" : show.BatteryPercent.ToString();
            SetTrayIcon(label, bg);
        }

        private void SetTrayIcon(string text, Color bg)
        {
            using (var bmp = new Bitmap(32, 32))
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                g.Clear(Color.Transparent);

                using (var brush = new SolidBrush(bg))
                using (var path = RoundedRect(new Rectangle(1, 1, 30, 30), 6))
                {
                    g.FillPath(brush, path);
                }

                float fontSize = text.Length >= 3 ? 11f : 14f;
                using (var font = new Font("Segoe UI", fontSize, FontStyle.Bold, GraphicsUnit.Pixel))
                using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                {
                    g.DrawString(text, font, Brushes.White, new RectangleF(0, 0, 32, 32), sf);
                }

                IntPtr newH = bmp.GetHicon();
                Icon newIcon = Icon.FromHandle(newH);
                _tray.Icon = newIcon;
                if (_currentIconHandle != IntPtr.Zero)
                    NativeHid.DestroyIcon(_currentIconHandle);
                _currentIconHandle = newH;
            }
        }

        private static GraphicsPath RoundedRect(Rectangle bounds, int radius)
        {
            int d = radius * 2;
            var path = new GraphicsPath();
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        private static bool IsAutostartEnabled()
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RUN_KEY, false))
            {
                return key != null && key.GetValue(APP_NAME) != null;
            }
        }

        private void ToggleAutostart(object sender, EventArgs e)
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RUN_KEY, true))
            {
                if (key == null) return;
                if (_autostartItem.Checked)
                {
                    key.DeleteValue(APP_NAME, false);
                    _autostartItem.Checked = false;
                }
                else
                {
                    key.SetValue(APP_NAME, "\"" + Application.ExecutablePath + "\"");
                    _autostartItem.Checked = true;
                }
            }
        }

        private void ExitApp()
        {
            _timer.Stop();
            _tray.Visible = false;
            if (_currentIconHandle != IntPtr.Zero)
                NativeHid.DestroyIcon(_currentIconHandle);
            _tray.Dispose();
            Application.Exit();
        }
    }

    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            bool createdNew;
            using (var mutex = new Mutex(true, "ChimeraBatteryTray_SingleInstance", out createdNew))
            {
                if (!createdNew) return;
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new TrayApp());
            }
        }
    }
}
