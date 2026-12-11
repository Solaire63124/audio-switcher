using System;
using System.Globalization;
using System.Runtime.InteropServices;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.Rfcomm;

namespace AudioSwitcher
{
    /// <summary>
    /// Reconnects a paired Bluetooth audio device by enabling its A2DP / HFP
    /// services on the local radio. Windows does not expose a public "connect
    /// this headset" API, but BluetoothSetServiceState is the same mechanism the
    /// Settings app uses to connect an already-paired device.
    /// </summary>
    internal static class BluetoothAudio
    {
        private const uint BluetoothServiceEnable = 0x00000001;

        private static readonly Guid AudioSinkService = new Guid("0000110B-0000-1000-8000-00805F9B34FB");
        private static readonly Guid HandsfreeService = new Guid("0000111E-0000-1000-8000-00805F9B34FB");

        [StructLayout(LayoutKind.Sequential)]
        private struct SystemTime
        {
            public ushort Year;
            public ushort Month;
            public ushort DayOfWeek;
            public ushort Day;
            public ushort Hour;
            public ushort Minute;
            public ushort Second;
            public ushort Milliseconds;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct BluetoothDeviceInfo
        {
            public int Size;
            public ulong Address;
            public uint ClassOfDevice;
            [MarshalAs(UnmanagedType.Bool)] public bool Connected;
            [MarshalAs(UnmanagedType.Bool)] public bool Remembered;
            [MarshalAs(UnmanagedType.Bool)] public bool Authenticated;
            public SystemTime LastSeen;
            public SystemTime LastUsed;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 248)] public string Name;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct BluetoothFindRadioParams
        {
            public int Size;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct BluetoothDeviceSearchParams
        {
            public int Size;
            [MarshalAs(UnmanagedType.Bool)] public bool ReturnAuthenticated;
            [MarshalAs(UnmanagedType.Bool)] public bool ReturnRemembered;
            [MarshalAs(UnmanagedType.Bool)] public bool ReturnUnknown;
            [MarshalAs(UnmanagedType.Bool)] public bool ReturnConnected;
            [MarshalAs(UnmanagedType.Bool)] public bool IssueInquiry;
            public byte TimeoutMultiplier;
            public IntPtr Radio;
        }

        [DllImport("bthprops.cpl", SetLastError = true)]
        private static extern IntPtr BluetoothFindFirstRadio(ref BluetoothFindRadioParams search, out IntPtr radio);

        [DllImport("bthprops.cpl", SetLastError = true)]
        private static extern bool BluetoothFindRadioClose(IntPtr find);

        [DllImport("bthprops.cpl", SetLastError = true)]
        private static extern IntPtr BluetoothFindFirstDevice(ref BluetoothDeviceSearchParams search, ref BluetoothDeviceInfo info);

        [DllImport("bthprops.cpl", SetLastError = true)]
        private static extern bool BluetoothFindNextDevice(IntPtr find, ref BluetoothDeviceInfo info);

        [DllImport("bthprops.cpl", SetLastError = true)]
        private static extern bool BluetoothFindDeviceClose(IntPtr find);

        [DllImport("bthprops.cpl", SetLastError = true)]
        private static extern uint BluetoothSetServiceState(
            IntPtr radio, ref BluetoothDeviceInfo info, ref Guid service, uint flags);

        [DllImport("kernel32.dll")]
        private static extern bool CloseHandle(IntPtr handle);

        public static bool TryConnect(AudioDevice device, out string error)
        {
            error = null;
            IntPtr findRadio = IntPtr.Zero;
            IntPtr radio = IntPtr.Zero;
            IntPtr findDevice = IntPtr.Zero;
            try
            {
                var radioParams = new BluetoothFindRadioParams
                {
                    Size = Marshal.SizeOf(typeof(BluetoothFindRadioParams))
                };
                findRadio = BluetoothFindFirstRadio(ref radioParams, out radio);
                if (findRadio == IntPtr.Zero || radio == IntPtr.Zero)
                {
                    error = "未找到蓝牙适配器";
                    return false;
                }

                var search = new BluetoothDeviceSearchParams
                {
                    Size = Marshal.SizeOf(typeof(BluetoothDeviceSearchParams)),
                    ReturnAuthenticated = true,
                    ReturnRemembered = true,
                    ReturnUnknown = false,
                    ReturnConnected = true,
                    IssueInquiry = false,
                    TimeoutMultiplier = 0,
                    Radio = radio
                };

                var info = new BluetoothDeviceInfo
                {
                    Size = Marshal.SizeOf(typeof(BluetoothDeviceInfo))
                };
                findDevice = BluetoothFindFirstDevice(ref search, ref info);
                if (findDevice == IntPtr.Zero)
                {
                    error = "没有已配对的蓝牙设备";
                    return false;
                }

                bool found = false;
                BluetoothDeviceInfo match = default(BluetoothDeviceInfo);
                do
                {
                    if (Matches(device, info))
                    {
                        match = info;
                        found = true;
                        break;
                    }
                }
                while (BluetoothFindNextDevice(findDevice, ref info));

                if (!found)
                {
                    error = "没有找到与「" + device.Name + "」配对的蓝牙设备";
                    return false;
                }

                Guid a2dpService = AudioSinkService;
                Guid hfpService = HandsfreeService;

                // BluetoothSetServiceState returns ERROR_INVALID_PARAMETER (87) when
                // the service is already in the requested state, even if the device
                // is disconnected. Toggle it off first, then enable it again.
                BluetoothSetServiceState(radio, ref match, ref a2dpService, 0);
                BluetoothSetServiceState(radio, ref match, ref hfpService, 0);
                System.Threading.Thread.Sleep(200);

                uint a2dp = BluetoothSetServiceState(radio, ref match, ref a2dpService, BluetoothServiceEnable);
                uint hfp = BluetoothSetServiceState(radio, ref match, ref hfpService, BluetoothServiceEnable);

                if (a2dp != 0 && hfp != 0)
                {
                    // Some drivers need a moment after the disable before enabling.
                    System.Threading.Thread.Sleep(400);
                    a2dp = BluetoothSetServiceState(radio, ref match, ref a2dpService, BluetoothServiceEnable);
                    hfp = BluetoothSetServiceState(radio, ref match, ref hfpService, BluetoothServiceEnable);
                }

                string winRtError;
                bool winRtConnected = TryConnectWinRt(match.Address, out winRtError);
                bool serviceRequested = a2dp == 0 || hfp == 0;

                SettingsStore.Log(string.Format(
                    "蓝牙连接请求: endpoint=\"{0}\" -> \"{1}\" addr=0x{2:X12} a2dp={3} hfp={4} winrt={5} winrtError={6}",
                    device.Name, match.Name, match.Address, a2dp, hfp, winRtConnected, winRtError));

                if (serviceRequested || winRtConnected)
                {
                    return true;
                }

                error = string.Format("连接请求失败（A2DP={0}, HFP={1}, WinRT={2}）",
                    a2dp, hfp, string.IsNullOrEmpty(winRtError) ? "失败" : winRtError);
                return false;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                SettingsStore.Log("蓝牙连接异常: " + ex);
                return false;
            }
            finally
            {
                if (findDevice != IntPtr.Zero) BluetoothFindDeviceClose(findDevice);
                if (findRadio != IntPtr.Zero) BluetoothFindRadioClose(findRadio);
                if (radio != IntPtr.Zero) CloseHandle(radio);
            }
        }

        public static bool Disconnect(AudioDevice device, out string error)
        {
            error = null;
            IntPtr findRadio = IntPtr.Zero;
            IntPtr radio = IntPtr.Zero;
            IntPtr findDevice = IntPtr.Zero;
            try
            {
                var radioParams = new BluetoothFindRadioParams
                {
                    Size = Marshal.SizeOf(typeof(BluetoothFindRadioParams))
                };
                findRadio = BluetoothFindFirstRadio(ref radioParams, out radio);
                if (findRadio == IntPtr.Zero || radio == IntPtr.Zero)
                {
                    error = "未找到蓝牙适配器";
                    return false;
                }

                var search = new BluetoothDeviceSearchParams
                {
                    Size = Marshal.SizeOf(typeof(BluetoothDeviceSearchParams)),
                    ReturnAuthenticated = true,
                    ReturnRemembered = true,
                    ReturnUnknown = false,
                    ReturnConnected = true,
                    IssueInquiry = false,
                    TimeoutMultiplier = 0,
                    Radio = radio
                };
                var info = new BluetoothDeviceInfo { Size = Marshal.SizeOf(typeof(BluetoothDeviceInfo)) };
                findDevice = BluetoothFindFirstDevice(ref search, ref info);
                if (findDevice == IntPtr.Zero)
                {
                    error = "没有已配对的蓝牙设备";
                    return false;
                }

                bool found = false;
                BluetoothDeviceInfo match = default(BluetoothDeviceInfo);
                do
                {
                    if (Matches(device, info))
                    {
                        match = info;
                        found = true;
                        break;
                    }
                }
                while (BluetoothFindNextDevice(findDevice, ref info));

                if (!found)
                {
                    error = "没有找到与「" + device.Name + "」配对的蓝牙设备";
                    return false;
                }

                Guid a2dpService = AudioSinkService;
                Guid hfpService = HandsfreeService;
                BluetoothSetServiceState(radio, ref match, ref a2dpService, 0);
                BluetoothSetServiceState(radio, ref match, ref hfpService, 0);
                SettingsStore.Log("蓝牙断开请求: " + match.Name + " addr=0x" + match.Address.ToString("X12"));
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                SettingsStore.Log("蓝牙断开异常: " + ex);
                return false;
            }
            finally
            {
                if (findDevice != IntPtr.Zero) BluetoothFindDeviceClose(findDevice);
                if (findRadio != IntPtr.Zero) BluetoothFindRadioClose(findRadio);
                if (radio != IntPtr.Zero) CloseHandle(radio);
            }
        }

        private static bool TryConnectWinRt(ulong address, out string error)
        {
            error = null;
            try
            {
                var fromTask = BluetoothDevice.FromBluetoothAddressAsync(address).AsTask();
                if (!fromTask.Wait(6000))
                {
                    error = "打开蓝牙设备超时";
                    return false;
                }

                BluetoothDevice device = fromTask.Result;
                if (device == null)
                {
                    error = "无法打开蓝牙设备";
                    return false;
                }

                var servicesTask = device.GetRfcommServicesAsync(BluetoothCacheMode.Uncached).AsTask();
                if (!servicesTask.Wait(10000))
                {
                    error = "连接蓝牙设备超时";
                    return false;
                }

                RfcommDeviceServicesResult result = servicesTask.Result;
                int serviceCount = result.Services != null ? result.Services.Count : 0;
                bool connected = device.ConnectionStatus == BluetoothConnectionStatus.Connected ||
                                 result.Error == BluetoothError.Success;

                SettingsStore.Log("WinRT 蓝牙: " + device.Name +
                                  " status=" + device.ConnectionStatus +
                                  " error=" + result.Error +
                                  " services=" + serviceCount);

                if (!connected)
                {
                    error = "WinRT: " + result.Error;
                }
                return connected;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                SettingsStore.Log("WinRT 蓝牙异常: " + ex);
                return false;
            }
        }

        private static bool Matches(AudioDevice device, BluetoothDeviceInfo info)
        {
            if (!string.IsNullOrEmpty(device.InstanceId))
            {
                ulong address;
                if (TryParseAddress(device.InstanceId, out address))
                {
                    if (address == info.Address || ReverseAddress(address) == info.Address)
                    {
                        return true;
                    }
                }
            }

            string endpoint = Normalize(device.Name + " " + device.Description);
            string bluetooth = Normalize(info.Name);
            if (endpoint.Length == 0 || bluetooth.Length == 0) return false;
            if (endpoint == bluetooth) return true;
            return endpoint.Contains(bluetooth) || bluetooth.Contains(endpoint);
        }

        private static bool TryParseAddress(string instanceId, out ulong address)
        {
            address = 0;
            string[] parts = instanceId.Split(new[] { '\\', '&', '_' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = parts.Length - 1; i >= 0; i--)
            {
                string part = parts[i];
                if (part.Length != 12 || !IsHex(part)) continue;
                if (ulong.TryParse(part, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out address))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool IsHex(string value)
        {
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                bool hex = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
                if (!hex) return false;
            }
            return true;
        }

        private static ulong ReverseAddress(ulong value)
        {
            ulong result = 0;
            for (int i = 0; i < 6; i++)
            {
                result = (result << 8) | ((value >> (8 * i)) & 0xFF);
            }
            return result;
        }

        private static string Normalize(string value)
        {
            if (string.IsNullOrEmpty(value)) return string.Empty;
            string text = value.ToLowerInvariant();
            text = text.Replace("耳机", string.Empty)
                       .Replace("扬声器", string.Empty)
                       .Replace("headphones", string.Empty)
                       .Replace("speakers", string.Empty)
                       .Replace(" - find my", string.Empty)
                       .Replace("find my", string.Empty)
                       .Replace("hands-free", string.Empty)
                       .Replace("handsfree", string.Empty)
                       .Replace("stereo", string.Empty)
                       .Replace("(", string.Empty)
                       .Replace(")", string.Empty)
                       .Replace("-", string.Empty)
                       .Replace(" ", string.Empty)
                       .Replace("·", string.Empty)
                       .Replace("_", string.Empty);
            return text;
        }
    }
}
