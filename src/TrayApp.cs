using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Timer = System.Windows.Forms.Timer;

namespace AudioSwitcher
{
    internal sealed class TrayApp : ApplicationContext
    {
        private enum HotkeyAction
        {
            None,
            Next,
            Previous,
            Picker
        }

        private readonly AppSettings _settings;
        private readonly Icon _icon;
        private readonly Icon _smallIcon;
        private readonly NotifyIcon _tray;
        private readonly ContextMenuStrip _menu;
        private readonly KeyboardHook _hook;
        private readonly Timer _poll;
        private readonly UiDispatcher _dispatcher;
        private readonly RegisteredWaitHandle _settingsWait;
        private readonly Font _boldFont;

        private List<AudioDevice> _devices = new List<AudioDevice>();
        private string _currentId;
        private string _signature = string.Empty;
        private PickerForm _picker;
        private SettingsForm _settingsForm;
        private bool _menuNeedsRebuild;
        private volatile bool _bluetoothBusy;
        private bool _disposed;

        public TrayApp(EventWaitHandle showSettingsEvent, bool openSettingsOnStart)
        {
            _settings = SettingsStore.Load();
            _dispatcher = new UiDispatcher();

            _icon = LoadIcon(64);
            _smallIcon = LoadIcon(SystemInformation.SmallIconSize.Width);
            ToastForm.AppIcon = _icon;

            _tray = new NotifyIcon
            {
                Icon = _smallIcon,
                Visible = true,
                Text = "音频输出切换器"
            };
            SettingsStore.Log("托盘图标已创建: visible=" + _tray.Visible +
                              " size=" + (_tray.Icon != null ? _tray.Icon.Width + "x" + _tray.Icon.Height : "null"));

            _menu = new ContextMenuStrip
            {
                ShowImageMargin = false,
                ShowCheckMargin = true
            };
            _tray.ContextMenuStrip = _menu;
            _tray.MouseClick += OnTrayMouseClick;
            _menu.Opening += OnMenuOpening;
            _menu.Closed += delegate
            {
                if (_menuNeedsRebuild)
                {
                    _menuNeedsRebuild = false;
                    RebuildMenu();
                }
            };
            _dispatcher.TaskbarCreated += delegate { ReAddTrayIcon(); };

            _boldFont = new Font("Segoe UI", 9F, FontStyle.Bold);

            _hook = new KeyboardHook
            {
                HotkeyMatcher = IsHotkeyCombination
            };
            _hook.HotkeyPressed += OnHotkeyPressed;
            try
            {
                _hook.Install();
            }
            catch (Exception ex)
            {
                SettingsStore.Log("安装热键钩子失败: " + ex);
                MessageBox.Show(
                    "无法注册全局热键：" + ex.Message + Environment.NewLine +
                    "程序仍可从托盘菜单切换设备。",
                    "音频输出切换器",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
            }

            _poll = new Timer { Interval = 3000 };
            _poll.Tick += delegate { RefreshDevices(true); };

            RefreshDevices(true);
            _poll.Start();

            _settingsWait = ThreadPool.RegisterWaitForSingleObject(
                showSettingsEvent,
                delegate { Post(ShowSettings); },
                null,
                Timeout.Infinite,
                false);

            if (openSettingsOnStart)
            {
                Post(ShowSettings);
            }
        }

        private static Icon LoadIcon(int size)
        {
            try
            {
                using (Stream stream = Assembly.GetExecutingAssembly()
                    .GetManifestResourceStream("AudioSwitcher.app.ico"))
                {
                    if (stream != null)
                    {
                        return new Icon(stream, size, size);
                    }
                }
            }
            catch (Exception ex)
            {
                SettingsStore.Log("读取图标失败: " + ex);
            }
            return (Icon)SystemIcons.Application.Clone();
        }

        private void Post(Action action)
        {
            if (_disposed) return;
            _dispatcher.Post(action);
        }

        private void ReAddTrayIcon()
        {
            if (_disposed) return;
            try
            {
                // Explorer restarted (or the taskbar was recreated): the shell
                // forgot our icon, so add it again.
                _tray.Visible = false;
                _tray.Visible = true;
                AudioDevice current = _devices.FirstOrDefault(d => d.IsDefault);
                UpdateTooltip(current);
            }
            catch (Exception ex)
            {
                SettingsStore.Log("重新添加托盘图标失败: " + ex.Message);
            }
        }

        private void OnTrayMouseClick(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                ShowPicker();
            }
        }

        private void OnMenuOpening(object sender, System.ComponentModel.CancelEventArgs e)
        {
            RefreshDevices(false);
            RebuildMenu();
        }

        private bool IsHotkeyCombination(int vk, int modifiers)
        {
            return MatchAction(vk, modifiers) != HotkeyAction.None;
        }

        private HotkeyAction MatchAction(int vk, int modifiers)
        {
            int mods = modifiers & HotkeyModifiers.Mask;
            if (Matches(_settings.NextHotkey, vk, mods)) return HotkeyAction.Next;
            if (Matches(_settings.PreviousHotkey, vk, mods)) return HotkeyAction.Previous;
            if (Matches(_settings.PickerHotkey, vk, mods)) return HotkeyAction.Picker;
            return HotkeyAction.None;
        }

        private static bool Matches(HotkeyConfig config, int vk, int modifiers)
        {
            return config != null &&
                   config.Vk == vk &&
                   (config.Modifiers & HotkeyModifiers.Mask) == modifiers;
        }

        private void OnHotkeyPressed(object sender, KeyComboEventArgs e)
        {
            HotkeyAction action = MatchAction(e.Vk, e.Modifiers);
            if (action == HotkeyAction.None) return;
            Post(delegate
            {
                switch (action)
                {
                    case HotkeyAction.Next:
                        Cycle(1);
                        break;
                    case HotkeyAction.Previous:
                        Cycle(-1);
                        break;
                    case HotkeyAction.Picker:
                        ShowPicker();
                        break;
                }
            });
        }

        private void RefreshDevices(bool rebuildIfChanged)
        {
            _devices = AudioManager.GetPlaybackDevices(true);
            AudioDevice current = _devices.FirstOrDefault(d => d.IsDefault);
            _currentId = current != null ? current.Id : null;

            string signature = BuildSignature();
            bool changed = !string.Equals(signature, _signature, StringComparison.Ordinal);
            _signature = signature;

            if (changed)
            {
                MigrateFavoriteIds();
            }

            UpdateTooltip(current);

            if (changed && rebuildIfChanged)
            {
                RebuildMenuSafe();
            }
            if (changed && _picker != null && _picker.Visible)
            {
                _picker.UpdateContent(_devices, _settings.Favorites, _currentId);
            }
        }

        private void MigrateFavoriteIds()
        {
            bool changed = false;
            foreach (FavoriteDevice favorite in _settings.Favorites)
            {
                AudioDevice resolved = FavoriteDevices.Resolve(favorite, _devices);
                if (resolved == null) continue;
                if (string.Equals(resolved.Id, favorite.Id, StringComparison.OrdinalIgnoreCase)) continue;
                if (!FavoriteDevices.CanMigrate(favorite, resolved, _devices)) continue;

                favorite.Id = resolved.Id;
                favorite.Name = resolved.Name;
                favorite.Description = resolved.Description;
                changed = true;
                SettingsStore.Log("收藏设备 ID 已更新: " + resolved.Name);
            }
            if (changed)
            {
                SettingsStore.Save(_settings);
            }
        }

        private string BuildSignature()
        {
            var builder = new System.Text.StringBuilder();
            foreach (AudioDevice device in _devices)
            {
                builder.Append(device.Id).Append(device.Active ? "1" : "0").Append('|');
            }
            builder.Append('#').Append(_currentId);
            return builder.ToString();
        }

        private void UpdateTooltip(AudioDevice current)
        {
            AudioDevice device = current ?? _devices.FirstOrDefault(d => d.IsDefault);
            string text = device != null ? "音频输出：" + device.UniqueName : "音频输出：无可用设备";
            if (text.Length > 62)
            {
                text = text.Substring(0, 61) + "…";
            }
            _tray.Text = text;
        }

        /// <summary>
        /// Self-drawn card that updates in place. Windows balloon tips queue and
        /// have a long, system-controlled lifetime, which hides rapid switches.
        /// </summary>
        private void Notify(string title, string text, ToolTipIcon icon)
        {
            try
            {
                if (_disposed) return;
                ToastForm.ShowToast(title, text, icon);
            }
            catch (Exception ex)
            {
                SettingsStore.Log("显示气泡失败: " + ex.Message);
            }
        }

        private void RebuildMenuSafe()
        {
            if (_menu.Visible)
            {
                _menuNeedsRebuild = true;
                return;
            }
            RebuildMenu();
        }

        private void RebuildMenu()
        {
            if (_disposed) return;

            _menu.Items.Clear();
            AudioDevice current = _devices.FirstOrDefault(d => d.IsDefault) ??
                                  _devices.FirstOrDefault(d => string.Equals(d.Id, _currentId, StringComparison.OrdinalIgnoreCase));

            var header = new ToolStripMenuItem(
                "当前输出：" + (current != null ? current.UniqueName : "未找到"))
            {
                Enabled = false,
                Font = _boldFont
            };
            _menu.Items.Add(header);

            AddMenuItem("循环切换收藏", _settings.NextHotkey.Display, delegate { Cycle(1); });
            AddMenuItem("反向循环", _settings.PreviousHotkey.Display, delegate { Cycle(-1); });
            AddMenuItem("快速选择设备…", _settings.PickerHotkey.Display, delegate { ShowPicker(); });

            _menu.Items.Add(new ToolStripSeparator());

            var favoritesMenu = new ToolStripMenuItem("收藏的设备");
            if (_settings.Favorites.Count == 0)
            {
                favoritesMenu.DropDownItems.Add(new ToolStripMenuItem("（暂无收藏）") { Enabled = false });
            }
            else
            {
                foreach (FavoriteDevice favorite in _settings.Favorites)
                {
                    AudioDevice device = FavoriteDevices.Resolve(favorite, _devices);

                    string text;
                    if (device != null)
                    {
                        text = device.UniqueName;
                        if (!device.Active)
                        {
                            text += device.IsBluetooth ? "（未连接，点击连接）" : "（未连接）";
                        }
                    }
                    else
                    {
                        text = (string.IsNullOrEmpty(favorite.Name) ? favorite.Id : favorite.Name) + "（未找到）";
                    }

                    var item = new ToolStripMenuItem(text)
                    {
                        Checked = device != null && string.Equals(device.Id, _currentId, StringComparison.OrdinalIgnoreCase),
                        Enabled = device != null && (device.Active || device.IsBluetooth)
                    };
                    AudioDevice target = device;
                    item.Click += delegate { SwitchTo(target); };
                    favoritesMenu.DropDownItems.Add(item);
                }
            }
            favoritesMenu.DropDownItems.Add(new ToolStripSeparator());
            favoritesMenu.DropDownItems.Add(new ToolStripMenuItem("管理收藏…", null, delegate { ShowSettings(); }));
            _menu.Items.Add(favoritesMenu);

            var allMenu = new ToolStripMenuItem("所有输出设备");
            List<AudioDevice> activeDevices = _devices.Where(d => d.Active).ToList();
            if (activeDevices.Count == 0)
            {
                allMenu.DropDownItems.Add(new ToolStripMenuItem("（没有可用的输出设备）") { Enabled = false });
            }
            else
            {
                foreach (AudioDevice device in activeDevices)
                {
                    var item = new ToolStripMenuItem(device.UniqueName)
                    {
                        Checked = string.Equals(device.Id, _currentId, StringComparison.OrdinalIgnoreCase)
                    };
                    AudioDevice target = device;
                    item.Click += delegate { SwitchTo(target); };
                    allMenu.DropDownItems.Add(item);
                }
            }
            _menu.Items.Add(allMenu);

            _menu.Items.Add(new ToolStripSeparator());

            bool isFavorite = IsFavorite(current);
            var favoriteToggle = new ToolStripMenuItem(
                isFavorite ? "取消收藏当前设备" : "收藏当前设备")
            {
                Enabled = current != null && current.Active
            };
            favoriteToggle.Click += delegate
            {
                AudioDevice target = _devices.FirstOrDefault(d => d.IsDefault);
                if (target != null) ToggleFavorite(target);
            };
            _menu.Items.Add(favoriteToggle);

            AddMenuItem("设置…", null, delegate { ShowSettings(); });

            var autoStart = new ToolStripMenuItem("开机自动启动")
            {
                Checked = AutoStart.IsEnabled(),
                CheckOnClick = false
            };
            autoStart.Click += delegate
            {
                bool enable = !AutoStart.IsEnabled();
                if (!AutoStart.SetEnabled(enable))
                {
                    Notify("设置失败", "无法写入开机启动项", ToolTipIcon.Warning);
                }
            };
            _menu.Items.Add(autoStart);

            _menu.Items.Add(new ToolStripSeparator());

            var exit = new ToolStripMenuItem("退出");
            exit.Click += delegate { ExitApp(); };
            _menu.Items.Add(exit);
        }

        private void AddMenuItem(string text, string shortcut, EventHandler onClick)
        {
            var item = new ToolStripMenuItem(text);
            if (!string.IsNullOrEmpty(shortcut))
            {
                item.ShortcutKeyDisplayString = shortcut;
            }
            item.Click += onClick;
            _menu.Items.Add(item);
        }

        private void Cycle(int direction)
        {
            RefreshDevices(false);
            List<AudioDevice> active = _devices.Where(d => d.Active).ToList();

            // Include disconnected Bluetooth favorites in the ring: cycling onto
            // one should wake the headset and switch to it, not silently skip it.
            var ring = new List<AudioDevice>();
            foreach (FavoriteDevice favorite in _settings.Favorites)
            {
                AudioDevice device = FavoriteDevices.Resolve(favorite, _devices);
                if (device == null) continue;
                if (!device.Active && !device.IsBluetooth) continue;
                if (ring.Any(d => string.Equals(d.Id, device.Id, StringComparison.OrdinalIgnoreCase))) continue;
                ring.Add(device);
            }
            if (ring.Count == 0)
            {
                ring = active;
            }
            if (ring.Count == 0)
            {
                Notify("没有可用的输出设备", "请先连接耳机、音箱或显示器", ToolTipIcon.Warning);
                return;
            }

            int index = ring.FindIndex(d => string.Equals(d.Id, _currentId, StringComparison.OrdinalIgnoreCase));
            if (ring.Count == 1 && index >= 0 && ring[0].Active)
            {
                Notify("仅有一个可用设备", ring[0].UniqueName, ToolTipIcon.Info);
                return;
            }

            int next;
            if (index < 0)
            {
                next = direction > 0 ? 0 : ring.Count - 1;
            }
            else
            {
                next = ((index + direction) % ring.Count + ring.Count) % ring.Count;
            }
            SwitchTo(ring[next]);
        }

        private void SwitchTo(AudioDevice device)
        {
            if (device == null) return;
            if (!device.Active)
            {
                if (device.IsBluetooth)
                {
                    BeginBluetoothConnect(device);
                    return;
                }
                Notify("设备未连接", device.UniqueName, ToolTipIcon.Warning);
                return;
            }

            string error = AudioManager.SetDefaultDevice(device.Id);
            if (error != null)
            {
                Notify("切换失败", error, ToolTipIcon.Error);
                return;
            }

            _currentId = device.Id;
            foreach (AudioDevice item in _devices)
            {
                item.IsDefault = string.Equals(item.Id, device.Id, StringComparison.OrdinalIgnoreCase);
            }
            UpdateTooltip(device);
            RebuildMenuSafe();

            if (_settings.ShowToast)
            {
                Notify("音频输出已切换", device.UniqueName, ToolTipIcon.Info);
            }
        }

        /// <summary>
        /// A Bluetooth favorite that is currently disconnected: ask Windows to
        /// reconnect the paired headset, wait for its audio endpoint to become
        /// active, then switch to it. Runs off the UI thread because Bluetooth
        /// connection can take several seconds.
        /// </summary>
        private void BeginBluetoothConnect(AudioDevice device)
        {
            if (_bluetoothBusy)
            {
                Notify("正在连接蓝牙设备", device.UniqueName + " · 请稍候…", ToolTipIcon.Info);
                return;
            }

            _bluetoothBusy = true;
            string id = device.Id;
            string displayName = device.UniqueName;
            string endpointName = device.Name;
            string endpointDescription = device.Description;
            string instanceId = device.InstanceId;

            if (_settings.ShowToast)
            {
                Notify("正在连接蓝牙设备", displayName, ToolTipIcon.Info);
            }

            ThreadPool.QueueUserWorkItem(delegate
            {
                string error = null;
                try
                {
                    var target = new AudioDevice
                    {
                        Id = id,
                        Name = endpointName,
                        Description = endpointDescription,
                        InstanceId = instanceId,
                        IsBluetooth = true
                    };

                    if (!BluetoothAudio.TryConnect(target, out error))
                    {
                        Post(delegate { BluetoothConnectFailed(displayName, error); });
                        return;
                    }

                    string wanted = FavoriteDevices.Normalize(endpointName);
                    AudioDevice active = null;
                    for (int i = 0; i < 37; i++)
                    {
                        Thread.Sleep(800);
                        try
                        {
                            List<AudioDevice> list = AudioManager.GetPlaybackDevices(true);
                            active = list
                                .Where(d => d.Active &&
                                            (string.Equals(d.Id, id, StringComparison.OrdinalIgnoreCase) ||
                                             (wanted.Length > 0 && string.Equals(FavoriteDevices.Normalize(d.Name), wanted, StringComparison.Ordinal))))
                                .OrderByDescending(d => d.Name.IndexOf("Hands-Free", StringComparison.OrdinalIgnoreCase) < 0)
                                .FirstOrDefault();
                        }
                        catch (Exception ex)
                        {
                            SettingsStore.Log("等待蓝牙音频端点失败: " + ex.Message);
                        }
                        if (active != null) break;
                    }

                    if (active == null)
                    {
                        error = "连接超时：请确认耳机已开机、在范围内，或在系统设置中手动连接。";
                        Post(delegate { BluetoothConnectFailed(displayName, error); });
                        return;
                    }

                    string switchError = AudioManager.SetDefaultDevice(active.Id);
                    if (switchError != null)
                    {
                        Post(delegate { BluetoothConnectFailed(displayName, switchError); });
                        return;
                    }

                    Post(delegate { BluetoothConnectFinished(active, displayName); });
                }
                catch (Exception ex)
                {
                    SettingsStore.Log("蓝牙连接线程异常: " + ex);
                    Post(delegate { BluetoothConnectFailed(displayName, ex.Message); });
                }
            });
        }

        private void BluetoothConnectFinished(AudioDevice active, string displayName)
        {
            _bluetoothBusy = false;
            _currentId = active.Id;
            foreach (AudioDevice item in _devices)
            {
                item.IsDefault = string.Equals(item.Id, active.Id, StringComparison.OrdinalIgnoreCase);
            }
            UpdateTooltip(active);
            RefreshDevices(true);
            RebuildMenuSafe();

            if (_settings.ShowToast)
            {
                Notify("蓝牙已连接", displayName + " · 音频输出已切换", ToolTipIcon.Info);
            }
        }

        private void BluetoothConnectFailed(string displayName, string error)
        {
            _bluetoothBusy = false;
            RefreshDevices(true);
            Notify("无法连接蓝牙设备",
                (string.IsNullOrEmpty(error) ? "请确认设备已开机并在范围内，或在系统设置中手动连接。" : error),
                ToolTipIcon.Warning);
        }

        private void ShowPicker()
        {
            RefreshDevices(false);
            if (_picker == null || _picker.IsDisposed)
            {
                _picker = new PickerForm();
                _picker.DeviceChosen += SwitchTo;
                _picker.FavoriteToggleRequested += ToggleFavorite;
            }
            _picker.UpdateContent(_devices, _settings.Favorites, _currentId);
            _picker.ShowAtTray();
        }

        private bool IsFavorite(AudioDevice device)
        {
            if (device == null) return false;
            return _settings.Favorites.Any(delegate (FavoriteDevice f)
            {
                if (string.Equals(f.Id, device.Id, StringComparison.OrdinalIgnoreCase)) return true;
                AudioDevice resolved = FavoriteDevices.Resolve(f, _devices);
                return resolved != null &&
                       string.Equals(resolved.Id, device.Id, StringComparison.OrdinalIgnoreCase);
            });
        }

        private void ToggleFavorite(AudioDevice device)
        {
            if (device == null) return;
            FavoriteDevice existing = _settings.Favorites.FirstOrDefault(delegate (FavoriteDevice f)
            {
                if (string.Equals(f.Id, device.Id, StringComparison.OrdinalIgnoreCase)) return true;
                AudioDevice resolved = FavoriteDevices.Resolve(f, _devices);
                return resolved != null &&
                       string.Equals(resolved.Id, device.Id, StringComparison.OrdinalIgnoreCase);
            });
            if (existing != null)
            {
                _settings.Favorites.Remove(existing);
                SettingsStore.Log("收藏变更: 移除 " + device.UniqueName);
            }
            else
            {
                _settings.Favorites.Add(new FavoriteDevice
                {
                    Id = device.Id,
                    Name = device.Name,
                    Description = device.Description
                });
                SettingsStore.Log("收藏变更: 添加 " + device.UniqueName);
            }
            SettingsStore.Save(_settings);
            RebuildMenuSafe();
            if (_picker != null && _picker.Visible)
            {
                _picker.UpdateContent(_devices, _settings.Favorites, _currentId);
            }
        }

        private void ShowSettings()
        {
            if (_disposed) return;
            if (_settingsForm != null && !_settingsForm.IsDisposed)
            {
                _settingsForm.Activate();
                return;
            }

            var form = new SettingsForm(_settings, _hook, _icon);
            _settingsForm = form;
            try
            {
                if (form.ShowDialog() == DialogResult.OK)
                {
                    _settings.CopyFrom(form.Result);
                    _settings.Normalize();
                    if (!SettingsStore.Save(_settings))
                    {
                        MessageBox.Show(
                            "保存设置失败：" + (SettingsStore.LastError ?? "未知错误") +
                            Environment.NewLine + Environment.NewLine +
                            "日志：" + SettingsStore.LogPath + Environment.NewLine +
                            "如果程序是从聊天窗口或终端启动的，请关闭它，改从资源管理器双击 exe 再试。",
                            "音频输出切换器", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                    RebuildMenuSafe();
                    Notify("设置已保存", "新的热键和收藏已生效", ToolTipIcon.Info);
                }
            }
            catch (Exception ex)
            {
                SettingsStore.Log("设置窗口异常: " + ex);
                MessageBox.Show(ex.Message, "设置窗口出错", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                _settingsForm = null;
                form.Dispose();
            }
        }

        private void ExitApp()
        {
            _tray.Visible = false;
            ExitThread();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && !_disposed)
            {
                _disposed = true;
                _poll.Stop();
                _poll.Dispose();
                if (_settingsWait != null)
                {
                    _settingsWait.Unregister(null);
                }
                _hook.Dispose();
                _dispatcher.DestroyHandle();
                if (_picker != null)
                {
                    _picker.Close();
                    _picker.Dispose();
                }
                if (_settingsForm != null)
                {
                    _settingsForm.Close();
                    _settingsForm.Dispose();
                }
                ToastForm.DisposeInstance();
                _tray.Visible = false;
                _tray.Dispose();
                _menu.Dispose();
                _boldFont.Dispose();
                _icon.Dispose();
                _smallIcon.Dispose();
            }
            base.Dispose(disposing);
        }

        /// <summary>Hidden message window that runs queued actions on the UI thread.</summary>
        private sealed class UiDispatcher : NativeWindow
        {
            private const int WmDispatch = 0x8000 + 1;

            [DllImport("user32.dll", SetLastError = true)]
            private static extern bool PostMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

            [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
            private static extern int RegisterWindowMessage(string message);

            private static readonly int TaskbarCreatedMessage = RegisterWindowMessage("TaskbarCreated");

            private readonly Queue<Action> _queue = new Queue<Action>();

            public event EventHandler TaskbarCreated;

            public UiDispatcher()
            {
                CreateHandle(new CreateParams
                {
                    Caption = "AudioSwitcher.Dispatcher",
                    X = -32000,
                    Y = -32000,
                    Width = 1,
                    Height = 1
                });
            }

            public void Post(Action action)
            {
                lock (_queue)
                {
                    _queue.Enqueue(action);
                }
                if (!PostMessage(Handle, WmDispatch, IntPtr.Zero, IntPtr.Zero))
                {
                    SettingsStore.Log("PostMessage 失败: " + Marshal.GetLastWin32Error());
                }
            }

            protected override void WndProc(ref Message m)
            {
                if (m.Msg == WmDispatch)
                {
                    while (true)
                    {
                        Action action;
                        lock (_queue)
                        {
                            if (_queue.Count == 0) break;
                            action = _queue.Dequeue();
                        }
                        try
                        {
                            action();
                        }
                        catch (Exception ex)
                        {
                            SettingsStore.Log("UI 队列任务异常: " + ex);
                        }
                    }
                    return;
                }

                if (m.Msg == TaskbarCreatedMessage)
                {
                    try
                    {
                        EventHandler handler = TaskbarCreated;
                        if (handler != null) handler(this, EventArgs.Empty);
                    }
                    catch (Exception ex)
                    {
                        SettingsStore.Log("任务栏重建处理失败: " + ex.Message);
                    }
                    return;
                }

                base.WndProc(ref m);
            }
        }
    }
}
