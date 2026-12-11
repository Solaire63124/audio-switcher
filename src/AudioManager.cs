using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace AudioSwitcher
{
    internal enum EDataFlow
    {
        Render = 0,
        Capture = 1,
        All = 2
    }

    internal enum ERole
    {
        Console = 0,
        Multimedia = 1,
        Communications = 2
    }

    [Flags]
    internal enum AudioDeviceState
    {
        Active = 0x1,
        Disabled = 0x2,
        NotPresent = 0x4,
        Unplugged = 0x8,
        All = 0xF
    }

    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    internal struct PROPERTYKEY
    {
        public Guid fmtid;
        public int pid;
    }

    [StructLayout(LayoutKind.Explicit)]
    internal struct PROPVARIANT
    {
        [FieldOffset(0)] public ushort vt;
        [FieldOffset(2)] public ushort wReserved1;
        [FieldOffset(4)] public ushort wReserved2;
        [FieldOffset(6)] public ushort wReserved3;
        [FieldOffset(8)] public IntPtr pointerValue;
        [FieldOffset(8)] public int intValue;
        [FieldOffset(8)] public long longValue;
        // PROPVARIANT is 24 bytes on 64-bit Windows (16 bytes of payload); keeping
        // the full size avoids native code writing past the managed struct.
        [FieldOffset(16)] public long padding;
    }

    public sealed class AudioDevice
    {
        private string _uniqueName;

        public string Id { get; internal set; }
        public string Name { get; internal set; }
        public string Description { get; internal set; }
        public bool Active { get; internal set; }
        public bool IsDefault { get; internal set; }
        public bool IsBluetooth { get; internal set; }
        public string InstanceId { get; internal set; }

        /// <summary>DisplayName, made unique with an index when several devices share a name.</summary>
        public string UniqueName
        {
            get { return string.IsNullOrEmpty(_uniqueName) ? DisplayName : _uniqueName; }
            internal set { _uniqueName = value; }
        }

        /// <summary>Name shown in menus, e.g. "扬声器 · Realtek(R) Audio".</summary>
        public string DisplayName
        {
            get
            {
                if (string.IsNullOrWhiteSpace(Description) ||
                    string.Equals(Name, Description, StringComparison.OrdinalIgnoreCase) ||
                    Name.IndexOf(Description, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    Description.IndexOf(Name, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return Name;
                }
                return Name + " · " + Description;
            }
        }

        public override string ToString()
        {
            return UniqueName;
        }
    }

    [ComImport]
    [Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    internal class MMDeviceEnumeratorComObject
    {
    }

    [ComImport]
    [Guid("A95664D2-9614-4F35-A746-DE8DB63617E6")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(EDataFlow dataFlow, int dwStateMask, out IMMDeviceCollection devices);
        [PreserveSig] int GetDefaultAudioEndpoint(EDataFlow dataFlow, ERole role, out IMMDevice endpoint);
        [PreserveSig] int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice device);
        [PreserveSig] int RegisterEndpointNotificationCallback(IntPtr client);
        [PreserveSig] int UnregisterEndpointNotificationCallback(IntPtr client);
    }

    [ComImport]
    [Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IMMDeviceCollection
    {
        [PreserveSig] int GetCount(out int count);
        [PreserveSig] int Item(int index, out IMMDevice device);
    }

    [ComImport]
    [Guid("D666063F-1587-4E43-81F1-B948E807363F")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IMMDevice
    {
        [PreserveSig] int Activate(ref Guid iid, int clsCtx, IntPtr activationParams, [MarshalAs(UnmanagedType.IUnknown)] out object iface);
        [PreserveSig] int OpenPropertyStore(int stgmAccess, out IPropertyStore properties);
        [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
        [PreserveSig] int GetState(out int state);
    }

    [ComImport]
    [Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IPropertyStore
    {
        [PreserveSig] int GetCount(out int count);
        [PreserveSig] int GetAt(int index, out PROPERTYKEY key);
        [PreserveSig] int GetValue(ref PROPERTYKEY key, ref PROPVARIANT value);
        [PreserveSig] int SetValue(ref PROPERTYKEY key, ref PROPVARIANT value);
        [PreserveSig] int Commit();
    }

    // Undocumented, but stable since Windows 7 and still working on Windows 10/11.
    // Defined with the exact vtable order; only SetDefaultEndpoint is ever called.
    [ComImport]
    [Guid("F8679F50-850A-41CF-9C72-430F290290C8")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IPolicyConfig
    {
        [PreserveSig] int GetMixFormat([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, out IntPtr ppFormat);
        [PreserveSig] int GetDeviceFormat([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, [MarshalAs(UnmanagedType.Bool)] bool bDefault, out IntPtr ppFormat);
        [PreserveSig] int ResetDeviceFormat([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName);
        [PreserveSig] int SetDeviceFormat([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, IntPtr pEndpointFormat, IntPtr mixFormat);
        [PreserveSig] int GetProcessingPeriod([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, [MarshalAs(UnmanagedType.Bool)] bool bDefault, out long pmftDefaultPeriod, out long pmftMinimumPeriod);
        [PreserveSig] int SetProcessingPeriod([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, ref long pmftPeriod);
        [PreserveSig] int GetShareMode([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, out int pMode);
        [PreserveSig] int SetShareMode([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, int mode);
        [PreserveSig] int GetPropertyValue([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, [MarshalAs(UnmanagedType.Bool)] bool bFxStore, ref PROPERTYKEY key, out PROPVARIANT pv);
        [PreserveSig] int SetPropertyValue([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, [MarshalAs(UnmanagedType.Bool)] bool bFxStore, ref PROPERTYKEY key, ref PROPVARIANT pv);
        [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, ERole role);
        [PreserveSig] int SetEndpointVisibility([MarshalAs(UnmanagedType.LPWStr)] string pszDeviceName, [MarshalAs(UnmanagedType.Bool)] bool bVisible);
    }

    [ComImport]
    [Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9")]
    internal class CPolicyConfigClient
    {
    }

    public static class AudioManager
    {
        private const int STGM_READ = 0;
        private const ushort VT_LPWSTR = 31;
        private const ushort VT_BSTR = 8;

        private static readonly PROPERTYKEY PKEY_Device_FriendlyName =
            new PROPERTYKEY { fmtid = new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"), pid = 14 };

        private static readonly PROPERTYKEY PKEY_Device_DeviceDesc =
            new PROPERTYKEY { fmtid = new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"), pid = 2 };

        private static readonly PROPERTYKEY PKEY_Device_EnumeratorName =
            new PROPERTYKEY { fmtid = new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"), pid = 24 };

        private static readonly PROPERTYKEY PKEY_Device_InstanceId =
            new PROPERTYKEY { fmtid = new Guid("78C34FC8-104A-4ACA-9EA4-524D52996E57"), pid = 256 };

        [DllImport("ole32.dll")]
        private static extern int PropVariantClear(ref PROPVARIANT pvar);

        /// <summary>Returns all render (playback) endpoints, default device marked.</summary>
        public static List<AudioDevice> GetPlaybackDevices(bool includeInactive)
        {
            var result = new List<AudioDevice>();
            IMMDeviceEnumerator enumerator = null;
            IMMDeviceCollection collection = null;
            try
            {
                enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();

                int mask = includeInactive ? (int)AudioDeviceState.All : (int)AudioDeviceState.Active;
                if (enumerator.EnumAudioEndpoints(EDataFlow.Render, mask, out collection) != 0 || collection == null)
                {
                    return result;
                }

                string defaultId = TryGetDefaultId(enumerator);

                int count;
                if (collection.GetCount(out count) != 0)
                {
                    return result;
                }

                for (int i = 0; i < count; i++)
                {
                    IMMDevice device = null;
                    try
                    {
                        if (collection.Item(i, out device) != 0 || device == null)
                        {
                            continue;
                        }

                        AudioDevice item = ReadDevice(device);
                        if (item != null)
                        {
                            item.IsDefault = !string.IsNullOrEmpty(defaultId) &&
                                             string.Equals(item.Id, defaultId, StringComparison.OrdinalIgnoreCase);
                            result.Add(item);
                        }
                    }
                    catch (Exception ex)
                    {
                        SettingsStore.Log("读取音频设备失败: " + ex.Message);
                    }
                    finally
                    {
                        if (device != null)
                        {
                            Marshal.ReleaseComObject(device);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                SettingsStore.Log("枚举音频设备失败: " + ex);
            }
            finally
            {
                if (collection != null)
                {
                    Marshal.ReleaseComObject(collection);
                }
                if (enumerator != null)
                {
                    Marshal.ReleaseComObject(enumerator);
                }
            }

            result.Sort(delegate (AudioDevice a, AudioDevice b)
            {
                if (a.Active != b.Active) return a.Active ? -1 : 1;
                int byName = string.Compare(a.DisplayName, b.DisplayName, StringComparison.CurrentCultureIgnoreCase);
                if (byName != 0) return byName;
                return string.CompareOrdinal(a.Id, b.Id);
            });

            AssignUniqueNames(result);
            return result;
        }

        private static void AssignUniqueNames(List<AudioDevice> devices)
        {
            var totals = new Dictionary<string, int>(StringComparer.CurrentCultureIgnoreCase);
            foreach (AudioDevice device in devices)
            {
                string key = device.DisplayName;
                int count;
                totals.TryGetValue(key, out count);
                totals[key] = count + 1;
            }

            var seen = new Dictionary<string, int>(StringComparer.CurrentCultureIgnoreCase);
            foreach (AudioDevice device in devices)
            {
                string key = device.DisplayName;
                int total;
                totals.TryGetValue(key, out total);
                if (total <= 1)
                {
                    device.UniqueName = key;
                    continue;
                }

                int index;
                seen.TryGetValue(key, out index);
                index++;
                seen[key] = index;
                device.UniqueName = key + " (" + index + ")";
            }
        }

        public static AudioDevice GetDefaultDevice()
        {
            foreach (AudioDevice device in GetPlaybackDevices(false))
            {
                if (device.IsDefault)
                {
                    return device;
                }
            }
            return null;
        }

        /// <summary>
        /// Sets the device as default for Console, Multimedia and Communications.
        /// Returns null on success, otherwise a human readable error message.
        /// </summary>
        public static string SetDefaultDevice(string deviceId)
        {
            if (string.IsNullOrEmpty(deviceId))
            {
                return "设备 ID 为空";
            }

            object clientObject = null;
            try
            {
                clientObject = new CPolicyConfigClient();
                var policy = (IPolicyConfig)clientObject;

                int multimediaHr = 0;
                int consoleHr = 0;
                int communicationsHr = 0;

                consoleHr = policy.SetDefaultEndpoint(deviceId, ERole.Console);
                multimediaHr = policy.SetDefaultEndpoint(deviceId, ERole.Multimedia);
                // Some drivers/dongles return an error for the communications role; ignore it.
                communicationsHr = policy.SetDefaultEndpoint(deviceId, ERole.Communications);

                if (multimediaHr != 0 && consoleHr != 0)
                {
                    return string.Format("切换失败 (HRESULT 0x{0:X8})", unchecked((uint)multimediaHr));
                }
                return null;
            }
            catch (Exception ex)
            {
                return ex.Message;
            }
            finally
            {
                if (clientObject != null && Marshal.IsComObject(clientObject))
                {
                    Marshal.ReleaseComObject(clientObject);
                }
            }
        }

        private static string TryGetDefaultId(IMMDeviceEnumerator enumerator)
        {
            try
            {
                IMMDevice device;
                if (enumerator.GetDefaultAudioEndpoint(EDataFlow.Render, ERole.Multimedia, out device) != 0 || device == null)
                {
                    return null;
                }
                string id;
                int hr = device.GetId(out id);
                Marshal.ReleaseComObject(device);
                return hr == 0 ? id : null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static AudioDevice ReadDevice(IMMDevice device)
        {
            string id;
            if (device.GetId(out id) != 0 || string.IsNullOrEmpty(id))
            {
                return null;
            }

            int state;
            device.GetState(out state);

            string name = null;
            string description = null;
            string enumeratorName = null;
            string instanceId = null;
            IPropertyStore store;
            if (device.OpenPropertyStore(STGM_READ, out store) == 0 && store != null)
            {
                name = ReadString(store, PKEY_Device_FriendlyName);
                description = ReadString(store, PKEY_Device_DeviceDesc);
                enumeratorName = ReadString(store, PKEY_Device_EnumeratorName);
                instanceId = ReadString(store, PKEY_Device_InstanceId);
                Marshal.ReleaseComObject(store);
            }

            if (string.IsNullOrWhiteSpace(name))
            {
                name = string.IsNullOrWhiteSpace(description) ? "未命名设备" : description;
            }

            return new AudioDevice
            {
                Id = id,
                Name = name.Trim(),
                Description = (description ?? string.Empty).Trim(),
                Active = (state & (int)AudioDeviceState.Active) != 0,
                IsBluetooth = IsBluetoothEndpoint(enumeratorName, instanceId, description),
                InstanceId = instanceId ?? string.Empty
            };
        }

        private static bool IsBluetoothEndpoint(string enumeratorName, string instanceId, string description)
        {
            string text = (enumeratorName ?? string.Empty) + "|" +
                          (instanceId ?? string.Empty) + "|" +
                          (description ?? string.Empty);
            return text.IndexOf("BTHENUM", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   text.IndexOf("BTHLE", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   text.IndexOf("Bluetooth", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static string ReadString(IPropertyStore store, PROPERTYKEY key)
        {
            var value = new PROPVARIANT();
            int hr;
            try
            {
                hr = store.GetValue(ref key, ref value);
            }
            catch (Exception ex)
            {
                SettingsStore.Log("读取设备属性失败: " + ex.Message);
                return null;
            }

            if (hr != 0)
            {
                return null;
            }

            try
            {
                if (value.vt == VT_LPWSTR && value.pointerValue != IntPtr.Zero)
                {
                    return Marshal.PtrToStringUni(value.pointerValue);
                }
                if (value.vt == VT_BSTR && value.pointerValue != IntPtr.Zero)
                {
                    return Marshal.PtrToStringBSTR(value.pointerValue);
                }
                return null;
            }
            finally
            {
                try
                {
                    PropVariantClear(ref value);
                }
                catch (Exception ex)
                {
                    SettingsStore.Log("释放设备属性失败: " + ex.Message);
                }
            }
        }
    }
}
