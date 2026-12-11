using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace AudioSwitcher
{
    internal sealed class SettingsForm : Form
    {
        private enum HotkeyKind
        {
            None,
            Next,
            Previous,
            Picker
        }

        private readonly KeyboardHook _hook;
        private readonly AppSettings _working;
        private readonly List<AudioDevice> _devices = new List<AudioDevice>();
        private readonly Dictionary<string, AudioDevice> _byId =
            new Dictionary<string, AudioDevice>(StringComparer.OrdinalIgnoreCase);
        private readonly List<FavoriteDevice> _favoriteOrder = new List<FavoriteDevice>();

        private readonly Font _titleFont = new Font("Segoe UI", 15.5F, FontStyle.Bold);
        private readonly Font _subtitleFont = new Font("Segoe UI", 9F);
        private readonly Font _bannerFont = new Font("Segoe UI", 8.5F);
        private readonly Font _smallFont = new Font("Segoe UI", 8F);

        private readonly ListBox _allDevices = new ListBox();
        private readonly ListBox _favorites = new ListBox();
        private readonly CheckBox _showInactiveCheck = new CheckBox();
        private readonly Button _addButton = new Button();
        private readonly Button _removeButton = new Button();
        private readonly Button _upButton = new Button();
        private readonly Button _downButton = new Button();

        private readonly TextBox _nextBox = new TextBox();
        private readonly TextBox _previousBox = new TextBox();
        private readonly TextBox _pickerBox = new TextBox();
        private readonly Button _nextRecord = new Button();
        private readonly Button _previousRecord = new Button();
        private readonly Button _pickerRecord = new Button();
        private readonly Label _status = new Label();

        private readonly CheckBox _toastCheck = new CheckBox();
        private readonly CheckBox _autoStartCheck = new CheckBox();
        private readonly LinkLabel _configLink = new LinkLabel();

        private readonly Timer _captureTimeout = new Timer { Interval = 15000 };

        private HotkeyKind _recording = HotkeyKind.None;
        private TextBox _recordingBox;
        private Button _recordingButton;
        private List<AudioDevice> _allShown = new List<AudioDevice>();

        public SettingsForm(AppSettings settings, KeyboardHook hook, Icon icon)
        {
            _working = settings.Clone();
            _hook = hook;

            Text = "音频输出切换器 · 设置";
            Icon = icon;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = true;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(640, 662);
            BackColor = Color.FromArgb(247, 248, 250);
            Font = new Font("Segoe UI", 9F);
            AutoScaleMode = AutoScaleMode.None;
            KeyPreview = true;

            BuildLayout();

            _hook.Captured += OnKeyCaptured;
            _captureTimeout.Tick += delegate
            {
                if (_recording != HotkeyKind.None)
                {
                    CancelRecording("录制超时，已取消。");
                }
            };

            LoadDevices();
            RefreshHotkeyBoxes();
            _toastCheck.Checked = _working.ShowToast;
            _autoStartCheck.Checked = AutoStart.IsEnabled();
            _status.Text = "收藏顺序就是 Fn+Tab 的循环顺序。";
        }

        public AppSettings Result
        {
            get { return _working; }
        }

        private void BuildLayout()
        {
            var title = new Label
            {
                Text = "音频输出切换器",
                Font = _titleFont,
                ForeColor = Color.FromArgb(17, 24, 39),
                Location = new Point(18, 14),
                Size = new Size(400, 32),
                AutoSize = false
            };
            Controls.Add(title);

            var subtitle = new Label
            {
                Text = "从全部输出设备中收藏常用设备，用全局热键或托盘菜单快速切换默认输出。",
                Font = _subtitleFont,
                ForeColor = Color.FromArgb(107, 114, 128),
                Location = new Point(20, 47),
                Size = new Size(600, 20),
                AutoSize = false
            };
            Controls.Add(subtitle);

            var banner = new Label
            {
                Text = "提示：Fn 键由键盘固件处理，Windows 通常收不到。录制热键时若按下 Fn+Tab 只显示 Tab，说明该键盘不支持软件级 Fn 组合；可改用 Ctrl/Alt/Win 组合，或用键盘厂商工具重新映射。",
                Font = _bannerFont,
                ForeColor = Color.FromArgb(146, 90, 6),
                BackColor = Color.FromArgb(255, 247, 232),
                BorderStyle = BorderStyle.FixedSingle,
                TextAlign = ContentAlignment.MiddleLeft,
                Location = new Point(16, 72),
                Size = new Size(608, 40),
                Padding = new Padding(8, 2, 8, 2),
                AutoSize = false
            };
            Controls.Add(banner);

            var deviceGroup = new GroupBox
            {
                Text = "设备与收藏",
                Location = new Point(16, 120),
                Size = new Size(608, 250),
                ForeColor = Color.FromArgb(55, 65, 81)
            };
            Controls.Add(deviceGroup);

            deviceGroup.Controls.Add(new Label
            {
                Text = "所有输出设备",
                ForeColor = Color.FromArgb(55, 65, 81),
                Location = new Point(14, 22),
                Size = new Size(280, 18)
            });
            deviceGroup.Controls.Add(new Label
            {
                Text = "双击可加入收藏",
                Font = _smallFont,
                ForeColor = Color.FromArgb(140, 146, 158),
                Location = new Point(14, 40),
                Size = new Size(280, 16)
            });

            _allDevices.Location = new Point(14, 58);
            _allDevices.Size = new Size(280, 126);
            _allDevices.IntegralHeight = false;
            _allDevices.DoubleClick += delegate { AddSelectedDevice(); };
            deviceGroup.Controls.Add(_allDevices);

            _showInactiveCheck.Text = "显示未连接 / 已停用的设备";
            _showInactiveCheck.Font = _smallFont;
            _showInactiveCheck.ForeColor = Color.FromArgb(110, 116, 128);
            _showInactiveCheck.Location = new Point(14, 188);
            _showInactiveCheck.Size = new Size(280, 22);
            _showInactiveCheck.CheckedChanged += delegate
            {
                RefreshAllDevices();
            };
            deviceGroup.Controls.Add(_showInactiveCheck);

            _addButton.Text = "☆ 收藏所选设备 →";
            _addButton.Location = new Point(14, 212);
            _addButton.Size = new Size(280, 30);
            _addButton.Click += delegate { AddSelectedDevice(); };
            deviceGroup.Controls.Add(_addButton);

            deviceGroup.Controls.Add(new Label
            {
                Text = "收藏设备（循环顺序）",
                ForeColor = Color.FromArgb(55, 65, 81),
                Location = new Point(320, 22),
                Size = new Size(274, 18)
            });
            deviceGroup.Controls.Add(new Label
            {
                Text = "↑ / ↓ 调整顺序",
                Font = _smallFont,
                ForeColor = Color.FromArgb(140, 146, 158),
                Location = new Point(320, 40),
                Size = new Size(274, 16)
            });

            _favorites.Location = new Point(320, 58);
            _favorites.Size = new Size(274, 148);
            _favorites.IntegralHeight = false;
            _favorites.SelectedIndexChanged += delegate { UpdateFavoriteButtons(); };
            deviceGroup.Controls.Add(_favorites);

            _upButton.Text = "↑";
            _upButton.Location = new Point(320, 212);
            _upButton.Size = new Size(40, 30);
            _upButton.Click += delegate { MoveFavorite(-1); };
            deviceGroup.Controls.Add(_upButton);

            _downButton.Text = "↓";
            _downButton.Location = new Point(364, 212);
            _downButton.Size = new Size(40, 30);
            _downButton.Click += delegate { MoveFavorite(1); };
            deviceGroup.Controls.Add(_downButton);

            _removeButton.Text = "移除";
            _removeButton.Location = new Point(410, 212);
            _removeButton.Size = new Size(72, 30);
            _removeButton.Click += delegate { RemoveFavorite(); };
            deviceGroup.Controls.Add(_removeButton);

            var hotkeyGroup = new GroupBox
            {
                Text = "全局热键",
                Location = new Point(16, 380),
                Size = new Size(608, 148),
                ForeColor = Color.FromArgb(55, 65, 81)
            };
            Controls.Add(hotkeyGroup);

            BuildHotkeyRow(hotkeyGroup, 26, "循环下一个", _nextBox, _nextRecord, HotkeyKind.Next);
            BuildHotkeyRow(hotkeyGroup, 58, "循环上一个", _previousBox, _previousRecord, HotkeyKind.Previous);
            BuildHotkeyRow(hotkeyGroup, 90, "快速选择面板", _pickerBox, _pickerRecord, HotkeyKind.Picker);

            _status.Location = new Point(14, 121);
            _status.Size = new Size(580, 20);
            _status.Font = _smallFont;
            _status.ForeColor = Color.FromArgb(120, 126, 138);
            _status.AutoSize = false;
            _status.AutoEllipsis = true;
            hotkeyGroup.Controls.Add(_status);

            var otherGroup = new GroupBox
            {
                Text = "其他",
                Location = new Point(16, 538),
                Size = new Size(608, 70),
                ForeColor = Color.FromArgb(55, 65, 81)
            };
            Controls.Add(otherGroup);

            _toastCheck.Text = "切换设备时显示气泡通知";
            _toastCheck.Location = new Point(16, 27);
            _toastCheck.Size = new Size(240, 22);
            otherGroup.Controls.Add(_toastCheck);

            _autoStartCheck.Text = "开机自动启动（启动后隐藏在托盘）";
            _autoStartCheck.Location = new Point(300, 27);
            _autoStartCheck.Size = new Size(300, 22);
            otherGroup.Controls.Add(_autoStartCheck);

            _configLink.Text = "打开配置文件夹";
            _configLink.Location = new Point(18, 624);
            _configLink.Size = new Size(150, 22);
            _configLink.LinkBehavior = LinkBehavior.HoverUnderline;
            _configLink.LinkClicked += delegate { OpenConfigFolder(); };
            Controls.Add(_configLink);

            var version = new Label
            {
                Text = "v1.0",
                Font = _smallFont,
                ForeColor = Color.FromArgb(160, 166, 176),
                Location = new Point(170, 626),
                Size = new Size(60, 18)
            };
            Controls.Add(version);

            var save = new Button
            {
                Text = "保存",
                Location = new Point(436, 618),
                Size = new Size(88, 32),
                DialogResult = DialogResult.None
            };
            save.Click += delegate { TrySave(); };
            Controls.Add(save);
            AcceptButton = save;

            var cancel = new Button
            {
                Text = "取消",
                Location = new Point(532, 618),
                Size = new Size(88, 32),
                DialogResult = DialogResult.Cancel
            };
            Controls.Add(cancel);
            CancelButton = cancel;
        }

        private void BuildHotkeyRow(GroupBox parent, int top, string label, TextBox box, Button button, HotkeyKind kind)
        {
            parent.Controls.Add(new Label
            {
                Text = label,
                Location = new Point(16, top + 3),
                Size = new Size(92, 20)
            });

            box.Location = new Point(112, top);
            box.Size = new Size(180, 24);
            box.ReadOnly = true;
            box.BackColor = Color.White;
            box.TextAlign = HorizontalAlignment.Center;
            parent.Controls.Add(box);

            button.Text = "录制";
            button.Location = new Point(300, top - 2);
            button.Size = new Size(70, 27);
            button.Click += delegate { StartRecording(kind, box, button); };
            parent.Controls.Add(button);
        }

        private void LoadDevices()
        {
            _devices.Clear();
            _devices.AddRange(AudioManager.GetPlaybackDevices(true));
            _byId.Clear();
            foreach (AudioDevice device in _devices)
            {
                _byId[device.Id] = device;
            }

            RefreshAllDevices();
            RefreshFavorites();
        }

        private void RefreshAllDevices()
        {
            IEnumerable<AudioDevice> source = _showInactiveCheck.Checked
                ? _devices
                : _devices.Where(d => d.Active);

            _allShown = source
                .OrderByDescending(d => d.Active)
                .ThenBy(d => d.UniqueName, StringComparer.CurrentCultureIgnoreCase)
                .ToList();

            _allDevices.BeginUpdate();
            _allDevices.Items.Clear();
            foreach (AudioDevice device in _allShown)
            {
                string text = device.UniqueName;
                if (device.IsDefault) text = "✓ " + text;
                else text = "   " + text;
                if (!device.Active) text += "（未连接）";
                _allDevices.Items.Add(text);
            }
            _allDevices.EndUpdate();
        }

        private void RefreshFavorites()
        {
            int selected = _favorites.SelectedIndex;
            _favorites.BeginUpdate();
            _favorites.Items.Clear();
            foreach (FavoriteDevice favorite in _working.Favorites)
            {
                AudioDevice device = FavoriteDevices.Resolve(favorite, _devices);
                string text;
                if (device != null)
                {
                    text = "★  " + device.UniqueName;
                    if (!device.Active) text += "（未连接）";
                }
                else
                {
                    text = "☆  " + (string.IsNullOrEmpty(favorite.Name) ? favorite.Id : favorite.Name) + "（设备未找到）";
                }
                _favorites.Items.Add(text);
            }
            _favorites.EndUpdate();

            if (_favorites.Items.Count > 0)
            {
                _favorites.SelectedIndex = Math.Min(Math.Max(selected, 0), _favorites.Items.Count - 1);
            }
            UpdateFavoriteButtons();
        }

        private void UpdateFavoriteButtons()
        {
            bool hasSelection = _favorites.SelectedIndex >= 0;
            _removeButton.Enabled = hasSelection;
            _upButton.Enabled = hasSelection && _favorites.SelectedIndex > 0;
            _downButton.Enabled = hasSelection && _favorites.SelectedIndex < _favorites.Items.Count - 1;
        }

        private void AddSelectedDevice()
        {
            int index = _allDevices.SelectedIndex;
            if (index < 0 || index >= _allShown.Count)
            {
                return;
            }

            AudioDevice device = _allShown[index];
            FavoriteDevice existing = _working.Favorites.FirstOrDefault(delegate (FavoriteDevice f)
            {
                if (string.Equals(f.Id, device.Id, StringComparison.OrdinalIgnoreCase)) return true;
                AudioDevice resolved = FavoriteDevices.Resolve(f, _devices);
                return resolved != null &&
                       string.Equals(resolved.Id, device.Id, StringComparison.OrdinalIgnoreCase);
            });
            if (existing != null)
            {
                _favorites.SelectedIndex = _working.Favorites.IndexOf(existing);
                _status.Text = "该设备已在收藏中。";
                return;
            }

            _working.Favorites.Add(new FavoriteDevice
            {
                Id = device.Id,
                Name = device.Name,
                Description = device.Description
            });
            RefreshFavorites();
            _favorites.SelectedIndex = _working.Favorites.Count - 1;
            _status.Text = "已加入收藏：" + device.UniqueName;
        }

        private void RemoveFavorite()
        {
            int index = _favorites.SelectedIndex;
            if (index < 0) return;
            _working.Favorites.RemoveAt(index);
            RefreshFavorites();
            _status.Text = "已从收藏中移除。";
        }

        private void MoveFavorite(int delta)
        {
            int index = _favorites.SelectedIndex;
            int target = index + delta;
            if (index < 0 || target < 0 || target >= _working.Favorites.Count) return;

            FavoriteDevice item = _working.Favorites[index];
            _working.Favorites.RemoveAt(index);
            _working.Favorites.Insert(target, item);
            RefreshFavorites();
            _favorites.SelectedIndex = target;
        }

        private void RefreshHotkeyBoxes()
        {
            _nextBox.Text = _working.NextHotkey.Display;
            _previousBox.Text = _working.PreviousHotkey.Display;
            _pickerBox.Text = _working.PickerHotkey.Display;
        }

        private void StartRecording(HotkeyKind kind, TextBox box, Button button)
        {
            if (_recording != HotkeyKind.None)
            {
                CancelRecording(null);
            }

            _recording = kind;
            _recordingBox = box;
            _recordingButton = button;
            box.Text = string.Empty;
            button.Text = "按键…";
            _status.Text = "正在录制：请按下组合键（Esc 取消）";
            _hook.BeginCapture(Handle);
            _captureTimeout.Start();
        }

        private void OnKeyCaptured(object sender, KeyComboEventArgs e)
        {
            if (_recording == HotkeyKind.None) return;

            int vk = e.Vk;
            int modifiers = e.Modifiers & HotkeyModifiers.Mask;

            if (vk == 0x1B && modifiers == 0)
            {
                CancelRecording("已取消录制。");
                return;
            }

            if (HotkeyText.IsModifierKey(vk))
            {
                return;
            }

            if (vk == (int)Keys.Tab && modifiers == 0)
            {
                _status.Text = "只收到 Tab：Fn 未被系统上报，无法绑定 Fn+Tab。请改用 Ctrl/Alt 组合，或映射键盘。";
                return;
            }

            string keyName = HotkeyText.KeyName(vk);
            string combo = HotkeyText.Format(vk, modifiers);

            if (!HotkeyText.IsSafeHotkey(vk, modifiers))
            {
                _status.Text = string.Format(
                    "“{0}”会抢占正常输入（例如 Tab/字母键），请加 Ctrl/Alt/Win 或换用 F 键。",
                    keyName);
                return;
            }

            if (HotkeyText.IsReservedByWindows(vk, modifiers))
            {
                _status.Text = string.Format("“{0}”已被 Windows 占用，请换一个组合。", combo);
                return;
            }

            if (IsDuplicate(vk, modifiers, _recording))
            {
                _status.Text = string.Format("“{0}”已用于其他动作，请换一个组合。", combo);
                return;
            }

            HotkeyConfig config = GetConfig(_recording);
            config.Vk = vk;
            config.Modifiers = modifiers;
            config.ScanCode = e.ScanCode;
            config.RefreshDisplay();

            _status.Text = string.Format("已录制：{0}（虚拟键 0x{1:X2}，扫描码 0x{2:X2}）", config.Display, vk, e.ScanCode);
            StopRecording();
        }

        private bool IsDuplicate(int vk, int modifiers, HotkeyKind kind)
        {
            foreach (HotkeyKind other in new[] { HotkeyKind.Next, HotkeyKind.Previous, HotkeyKind.Picker })
            {
                if (other == kind) continue;
                HotkeyConfig config = GetConfig(other);
                if (config != null && config.Vk == vk && (config.Modifiers & HotkeyModifiers.Mask) == modifiers)
                {
                    return true;
                }
            }
            return false;
        }

        private HotkeyConfig GetConfig(HotkeyKind kind)
        {
            switch (kind)
            {
                case HotkeyKind.Next: return _working.NextHotkey;
                case HotkeyKind.Previous: return _working.PreviousHotkey;
                case HotkeyKind.Picker: return _working.PickerHotkey;
                default: return null;
            }
        }

        private void StopRecording()
        {
            _captureTimeout.Stop();
            _hook.EndCapture();
            if (_recordingButton != null)
            {
                _recordingButton.Text = "录制";
            }
            _recording = HotkeyKind.None;
            _recordingBox = null;
            _recordingButton = null;
            RefreshHotkeyBoxes();
        }

        private void CancelRecording(string message)
        {
            StopRecording();
            if (message != null)
            {
                _status.Text = message;
            }
        }

        private void TrySave()
        {
            foreach (HotkeyKind kind in new[] { HotkeyKind.Next, HotkeyKind.Previous, HotkeyKind.Picker })
            {
                HotkeyConfig config = GetConfig(kind);
                if (config == null || config.Vk == 0)
                {
                    MessageBox.Show(this, "请先为每个动作录制热键。", "热键未设置", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
            }

            if (_recording != HotkeyKind.None)
            {
                CancelRecording(null);
            }

            _working.ShowToast = _toastCheck.Checked;

            if (AutoStart.IsEnabled() != _autoStartCheck.Checked)
            {
                if (!AutoStart.SetEnabled(_autoStartCheck.Checked))
                {
                    MessageBox.Show(this, "写入开机启动项失败，请检查权限。", "提示",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }

            DialogResult = DialogResult.OK;
            Close();
        }

        private void OpenConfigFolder()
        {
            try
            {
                Directory.CreateDirectory(SettingsStore.DirectoryPath);
                Process.Start("explorer.exe", "\"" + SettingsStore.DirectoryPath + "\"");
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "无法打开文件夹", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            if (_recording != HotkeyKind.None)
            {
                CancelRecording("窗口失去焦点，已取消录制。");
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (_recording != HotkeyKind.None)
            {
                CancelRecording(null);
            }
            base.OnFormClosing(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _hook.Captured -= OnKeyCaptured;
                _captureTimeout.Dispose();
                _titleFont.Dispose();
                _subtitleFont.Dispose();
                _bannerFont.Dispose();
                _smallFont.Dispose();
                _allDevices.Dispose();
                _favorites.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
