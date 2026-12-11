using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace AudioSwitcher
{
    internal static class HotkeyModifiers
    {
        public const int Alt = 1;
        public const int Control = 2;
        public const int Shift = 4;
        public const int Win = 8;
        public const int Mask = Alt | Control | Shift | Win;
    }

    public sealed class HotkeyConfig
    {
        public int Vk { get; set; }
        public int Modifiers { get; set; }
        public int ScanCode { get; set; }
        public string Display { get; set; }

        public HotkeyConfig Clone()
        {
            return new HotkeyConfig
            {
                Vk = Vk,
                Modifiers = Modifiers,
                ScanCode = ScanCode,
                Display = Display
            };
        }

        public void RefreshDisplay()
        {
            Display = HotkeyText.Format(Vk, Modifiers);
        }
    }

    public sealed class FavoriteDevice
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string Description { get; set; }
    }

    public sealed class AppSettings
    {
        public List<FavoriteDevice> Favorites { get; set; }
        public HotkeyConfig NextHotkey { get; set; }
        public HotkeyConfig PreviousHotkey { get; set; }
        public HotkeyConfig PickerHotkey { get; set; }
        public bool ShowToast { get; set; }
        public bool HasSeenFnHint { get; set; }

        public AppSettings()
        {
            Favorites = new List<FavoriteDevice>();
            ShowToast = true;
        }

        public static AppSettings CreateDefault()
        {
            return new AppSettings
            {
                Favorites = new List<FavoriteDevice>(),
                NextHotkey = new HotkeyConfig
                {
                    Vk = (int)Keys.PageDown,
                    Modifiers = HotkeyModifiers.Control | HotkeyModifiers.Alt
                },
                PreviousHotkey = new HotkeyConfig
                {
                    Vk = (int)Keys.PageUp,
                    Modifiers = HotkeyModifiers.Control | HotkeyModifiers.Alt
                },
                PickerHotkey = new HotkeyConfig
                {
                    Vk = (int)Keys.Home,
                    Modifiers = HotkeyModifiers.Control | HotkeyModifiers.Alt
                },
                ShowToast = true,
                HasSeenFnHint = false
            };
        }

        public void Normalize()
        {
            if (Favorites == null) Favorites = new List<FavoriteDevice>();
            Favorites.RemoveAll(f => f == null || string.IsNullOrEmpty(f.Id));

            if (NextHotkey == null) NextHotkey = CreateDefault().NextHotkey;
            if (PreviousHotkey == null) PreviousHotkey = CreateDefault().PreviousHotkey;
            if (PickerHotkey == null) PickerHotkey = CreateDefault().PickerHotkey;

            NextHotkey.RefreshDisplay();
            PreviousHotkey.RefreshDisplay();
            PickerHotkey.RefreshDisplay();
        }

        public AppSettings Clone()
        {
            var copy = new AppSettings
            {
                ShowToast = ShowToast,
                HasSeenFnHint = HasSeenFnHint,
                Favorites = new List<FavoriteDevice>(),
                NextHotkey = NextHotkey != null ? NextHotkey.Clone() : null,
                PreviousHotkey = PreviousHotkey != null ? PreviousHotkey.Clone() : null,
                PickerHotkey = PickerHotkey != null ? PickerHotkey.Clone() : null
            };
            foreach (FavoriteDevice favorite in Favorites)
            {
                copy.Favorites.Add(new FavoriteDevice
                {
                    Id = favorite.Id,
                    Name = favorite.Name,
                    Description = favorite.Description
                });
            }
            return copy;
        }

        public void CopyFrom(AppSettings other)
        {
            Favorites = new List<FavoriteDevice>();
            foreach (FavoriteDevice favorite in other.Favorites)
            {
                Favorites.Add(new FavoriteDevice
                {
                    Id = favorite.Id,
                    Name = favorite.Name,
                    Description = favorite.Description
                });
            }
            NextHotkey = other.NextHotkey.Clone();
            PreviousHotkey = other.PreviousHotkey.Clone();
            PickerHotkey = other.PickerHotkey.Clone();
            ShowToast = other.ShowToast;
            HasSeenFnHint = other.HasSeenFnHint;
        }
    }

    internal static class HotkeyText
    {
        public static string Format(int vk, int modifiers)
        {
            var builder = new StringBuilder();
            if ((modifiers & HotkeyModifiers.Control) != 0) builder.Append("Ctrl+");
            if ((modifiers & HotkeyModifiers.Alt) != 0) builder.Append("Alt+");
            if ((modifiers & HotkeyModifiers.Shift) != 0) builder.Append("Shift+");
            if ((modifiers & HotkeyModifiers.Win) != 0) builder.Append("Win+");
            builder.Append(KeyName(vk));
            return builder.ToString();
        }

        public static string KeyName(int vk)
        {
            switch (vk)
            {
                case 0x08: return "Backspace";
                case 0x09: return "Tab";
                case 0x0D: return "Enter";
                case 0x13: return "Pause";
                case 0x14: return "CapsLock";
                case 0x1B: return "Esc";
                case 0x20: return "Space";
                case 0x21: return "PageUp";
                case 0x22: return "PageDown";
                case 0x23: return "End";
                case 0x24: return "Home";
                case 0x25: return "Left";
                case 0x26: return "Up";
                case 0x27: return "Right";
                case 0x28: return "Down";
                case 0x2C: return "PrintScreen";
                case 0x2D: return "Insert";
                case 0x2E: return "Delete";
                case 0x5B: return "Win";
                case 0x5C: return "Win";
                case 0x5D: return "Menu";
                case 0x90: return "NumLock";
                case 0x91: return "ScrollLock";
                case 0xA0: return "Shift";
                case 0xA1: return "Shift";
                case 0xA2: return "Ctrl";
                case 0xA3: return "Ctrl";
                case 0xA4: return "Alt";
                case 0xA5: return "Alt";
                case 0xA6: return "BrowserBack";
                case 0xA7: return "BrowserForward";
                case 0xA8: return "BrowserRefresh";
                case 0xA9: return "BrowserStop";
                case 0xAA: return "BrowserSearch";
                case 0xAB: return "BrowserFavorites";
                case 0xAC: return "BrowserHome";
                case 0xAD: return "Mute";
                case 0xAE: return "VolumeDown";
                case 0xAF: return "VolumeUp";
                case 0xB0: return "NextTrack";
                case 0xB1: return "PrevTrack";
                case 0xB2: return "StopMedia";
                case 0xB3: return "PlayPause";
                case 0xB4: return "LaunchMail";
                case 0xB5: return "MediaSelect";
                case 0xB6: return "LaunchApp1";
                case 0xB7: return "LaunchApp2";
            }

            if (vk >= 0x30 && vk <= 0x39) return ((char)vk).ToString();
            if (vk >= 0x41 && vk <= 0x5A) return ((char)vk).ToString();
            if (vk >= 0x60 && vk <= 0x69) return "Num" + (vk - 0x60);
            if (vk >= 0x6A && vk <= 0x6F) return "Num" + (char)('*' + (vk - 0x6A));
            if (vk >= 0x70 && vk <= 0x87) return "F" + (vk - 0x6F);

            Keys key = (Keys)vk;
            string name = key.ToString();
            if (name.StartsWith("Oem", StringComparison.Ordinal))
            {
                switch (vk)
                {
                    case 0xBA: return ";";
                    case 0xBB: return "=";
                    case 0xBC: return ",";
                    case 0xBD: return "-";
                    case 0xBE: return ".";
                    case 0xBF: return "/";
                    case 0xC0: return "`";
                    case 0xDB: return "[";
                    case 0xDC: return "\\";
                    case 0xDD: return "]";
                    case 0xDE: return "'";
                }
            }
            return name;
        }

        public static bool IsModifierKey(int vk)
        {
            switch (vk)
            {
                case 0x10: case 0x11: case 0x12:
                case 0x5B: case 0x5C:
                case 0xA0: case 0xA1: case 0xA2: case 0xA3: case 0xA4: case 0xA5:
                    return true;
            }
            return false;
        }

        /// <summary>
        /// True when the combination is unlikely to break normal typing.
        /// Bare Tab, letters, space, etc. are rejected on purpose.
        /// </summary>
        public static bool IsSafeHotkey(int vk, int modifiers)
        {
            if (vk == 0 || IsModifierKey(vk)) return false;

            if ((modifiers & (HotkeyModifiers.Control | HotkeyModifiers.Alt | HotkeyModifiers.Win)) != 0)
            {
                return true;
            }

            if (vk >= 0x70 && vk <= 0x87) return true; // F1..F24
            if (vk >= 0xAD && vk <= 0xB7) return true; // media keys

            return false;
        }

        public static bool IsReservedByWindows(int vk, int modifiers)
        {
            bool ctrl = (modifiers & HotkeyModifiers.Control) != 0;
            bool alt = (modifiers & HotkeyModifiers.Alt) != 0;
            bool shift = (modifiers & HotkeyModifiers.Shift) != 0;
            bool win = (modifiers & HotkeyModifiers.Win) != 0;

            if (alt && !ctrl && !win && !shift && vk == 0x09) return true; // Alt+Tab
            if (ctrl && alt && vk == 0x09) return true;                    // Ctrl+Alt+Tab
            if (win && !ctrl && !alt && vk == 0x09) return true;           // Win+Tab
            if (win && !ctrl && !alt && !shift && vk == 0x4C) return true; // Win+L
            if (ctrl && !alt && !win && vk == 0x1B) return true;           // Ctrl+Esc
            if (alt && !ctrl && !win && vk == 0x73) return true;           // Alt+F4
            return false;
        }
    }

    internal static class SettingsStore
    {
        private static string _directory = ResolveDirectory();

        public static string DirectoryPath
        {
            get { return _directory; }
        }

        public static string FilePath
        {
            get { return Path.Combine(_directory, "settings.json"); }
        }

        public static string LogPath
        {
            get { return Path.Combine(_directory, "app.log"); }
        }

        public static string LastError { get; private set; }

        private static string PortableDirectory
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "AudioSwitcherData"); }
        }

        private static string ResolveDirectory()
        {
            // Undocumented escape hatch used for testing / portable copies.
            string custom = Environment.GetEnvironmentVariable("AUDIOSWITCHER_DATA");
            if (!string.IsNullOrWhiteSpace(custom))
            {
                return custom;
            }

            string appData = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "AudioSwitcher");
            string portable = PortableDirectory;

            // Once a portable settings file exists, keep using it so the config
            // does not depend on how the process was launched.
            if (File.Exists(Path.Combine(portable, "settings.json")))
            {
                return portable;
            }

            if (CanWrite(appData))
            {
                return appData;
            }

            // %APPDATA% can be blocked when the program is started from a
            // sandboxed terminal or a locked-down profile. Fall back to a
            // folder next to the exe, which is normally writable.
            if (CanWrite(portable))
            {
                TryCopy(
                    Path.Combine(appData, "settings.json"),
                    Path.Combine(portable, "settings.json"));
                return portable;
            }

            return appData;
        }

        private static bool CanWrite(string directory)
        {
            try
            {
                Directory.CreateDirectory(directory);
                string probe = Path.Combine(directory, ".write-test");
                File.WriteAllText(probe, "ok");
                File.Delete(probe);
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static void TryCopy(string source, string destination)
        {
            try
            {
                if (File.Exists(source) && !File.Exists(destination))
                {
                    File.Copy(source, destination);
                }
            }
            catch
            {
                // Best effort only.
            }
        }

        public static AppSettings Load()
        {
            try
            {
                if (!File.Exists(FilePath))
                {
                    AppSettings defaults = AppSettings.CreateDefault();
                    defaults.Normalize();
                    return defaults;
                }

                string json = File.ReadAllText(FilePath, Encoding.UTF8);
                var serializer = new JavaScriptSerializer { MaxJsonLength = 4 * 1024 * 1024 };
                AppSettings settings = serializer.Deserialize<AppSettings>(json);
                if (settings == null)
                {
                    AppSettings defaults = AppSettings.CreateDefault();
                    defaults.Normalize();
                    return defaults;
                }
                settings.Normalize();
                return settings;
            }
            catch (Exception ex)
            {
                Log("读取设置失败: " + ex);
                AppSettings defaults = AppSettings.CreateDefault();
                defaults.Normalize();
                return defaults;
            }
        }

        public static bool Save(AppSettings settings)
        {
            LastError = null;
            try
            {
                WriteTo(_directory, settings);
                return true;
            }
            catch (Exception ex)
            {
                LastError = ex.Message;

                string portable = PortableDirectory;
                if (!string.Equals(_directory, portable, StringComparison.OrdinalIgnoreCase))
                {
                    try
                    {
                        WriteTo(portable, settings);
                        _directory = portable;
                        LastError = null;
                        return true;
                    }
                    catch (Exception fallbackError)
                    {
                        LastError = fallbackError.Message;
                        Log("保存设置失败（含程序目录回退）: " + fallbackError);
                        return false;
                    }
                }

                Log("保存设置失败: " + ex);
                return false;
            }
        }

        private static void WriteTo(string directory, AppSettings settings)
        {
            Directory.CreateDirectory(directory);
            var serializer = new JavaScriptSerializer();
            string json = serializer.Serialize(settings);

            // Write directly: File.Replace can be denied on some machines and
            // the settings file is tiny, so an in-place overwrite is safe enough.
            string path = Path.Combine(directory, "settings.json");
            File.WriteAllText(path, json, new UTF8Encoding(false));
            string temp = path + ".tmp";
            if (File.Exists(temp))
            {
                File.Delete(temp);
            }
        }

        public static void Log(string message)
        {
            string line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + message + Environment.NewLine;
            if (TryAppend(_directory, line))
            {
                return;
            }

            string portable = PortableDirectory;
            if (!string.Equals(_directory, portable, StringComparison.OrdinalIgnoreCase) &&
                TryAppend(portable, line))
            {
                _directory = portable;
            }
        }

        private static bool TryAppend(string directory, string line)
        {
            try
            {
                Directory.CreateDirectory(directory);
                File.AppendAllText(
                    Path.Combine(directory, "app.log"), line, new UTF8Encoding(false));
                return true;
            }
            catch
            {
                return false;
            }
        }
    }

    internal static class AutoStart
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ValueName = "AudioSwitcher";

        public static bool IsEnabled()
        {
            try
            {
                using (Microsoft.Win32.RegistryKey key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey))
                {
                    if (key == null) return false;
                    return key.GetValue(ValueName) != null;
                }
            }
            catch
            {
                return false;
            }
        }

        public static bool SetEnabled(bool enabled)
        {
            try
            {
                using (Microsoft.Win32.RegistryKey key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (key == null) return false;
                    if (enabled)
                    {
                        string exe = Application.ExecutablePath;
                        key.SetValue(ValueName, "\"" + exe + "\" --tray");
                    }
                    else
                    {
                        key.DeleteValue(ValueName, false);
                    }
                }
                return true;
            }
            catch (Exception ex)
            {
                SettingsStore.Log("设置开机自启失败: " + ex);
                return false;
            }
        }
    }
}
