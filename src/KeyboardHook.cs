using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace AudioSwitcher
{
    internal sealed class KeyComboEventArgs : EventArgs
    {
        public KeyComboEventArgs(int vk, int scanCode, int modifiers, bool injected)
        {
            Vk = vk;
            ScanCode = scanCode;
            Modifiers = modifiers;
            Injected = injected;
        }

        public int Vk { get; private set; }
        public int ScanCode { get; private set; }
        public int Modifiers { get; private set; }
        public bool Injected { get; private set; }
    }

    /// <summary>
    /// Global low-level keyboard hook. Also used as the hotkey recorder UI,
    /// because Windows only reports what the keyboard firmware forwards.
    /// </summary>
    internal sealed class KeyboardHook : IDisposable
    {
        private const int WH_KEYBOARD_LL = 13;
        private const int WM_KEYDOWN = 0x0100;
        private const int WM_KEYUP = 0x0101;
        private const int WM_SYSKEYDOWN = 0x0104;
        private const int WM_SYSKEYUP = 0x0105;
        private const int LLKHF_INJECTED = 0x10;

        private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UnhookWindowsHookEx(IntPtr hhk);

        [DllImport("user32.dll")]
        private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("kernel32.dll", CharSet = CharSet.Auto)]
        private static extern IntPtr GetModuleHandle(string lpModuleName);

        [DllImport("user32.dll")]
        private static extern short GetKeyState(int nVirtKey);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [StructLayout(LayoutKind.Sequential)]
        private struct KBDLLHOOKSTRUCT
        {
            public uint vkCode;
            public uint scanCode;
            public uint flags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        private readonly LowLevelKeyboardProc _proc;
        private IntPtr _hook;
        private int _modifiersState;
        private readonly HashSet<int> _keysDown = new HashSet<int>();
        private int _blockedKey;
        private IntPtr _captureOwner;
        private bool _disposed;

        public KeyboardHook()
        {
            _proc = HookCallback;
            _modifiersState = ReadModifiersFromSystem();
        }

        /// <summary>When true every key is swallowed and reported through Captured.</summary>
        public volatile bool CaptureMode;

        /// <summary>Returns true when the combination should trigger an action and be swallowed.</summary>
        public Func<int, int, bool> HotkeyMatcher;

        public event EventHandler<KeyComboEventArgs> HotkeyPressed;
        public event EventHandler<KeyComboEventArgs> Captured;

        public void Install()
        {
            if (_hook != IntPtr.Zero) return;
            _hook = SetWindowsHookEx(WH_KEYBOARD_LL, _proc, GetModuleHandle(null), 0);
            if (_hook == IntPtr.Zero)
            {
                throw new Win32Exception(Marshal.GetLastWin32Error(), "安装键盘钩子失败");
            }
        }

        public void BeginCapture(IntPtr owner)
        {
            _keysDown.Clear();
            _modifiersState = 0;
            _blockedKey = 0;
            _captureOwner = owner;
            CaptureMode = true;
        }

        public void EndCapture()
        {
            CaptureMode = false;
            _captureOwner = IntPtr.Zero;
            _keysDown.Clear();
            _modifiersState = ReadModifiersFromSystem();
        }

        private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode < 0)
            {
                return CallNextHookEx(_hook, nCode, wParam, lParam);
            }

            int message = wParam.ToInt32();
            bool isDown = message == WM_KEYDOWN || message == WM_SYSKEYDOWN;
            bool isUp = message == WM_KEYUP || message == WM_SYSKEYUP;
            if (!isDown && !isUp)
            {
                return CallNextHookEx(_hook, nCode, wParam, lParam);
            }

            KBDLLHOOKSTRUCT info = (KBDLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(KBDLLHOOKSTRUCT));
            int vk = (int)info.vkCode;
            int scanCode = (int)info.scanCode;
            bool injected = (info.flags & LLKHF_INJECTED) != 0;

            bool isModifier = HotkeyText.IsModifierKey(vk);
            if (isDown)
            {
                UpdateModifierState(vk, true);
            }

            int modifiers = _modifiersState;
            bool capturing = CaptureMode &&
                             (_captureOwner == IntPtr.Zero || GetForegroundWindow() == _captureOwner);

            if (isDown)
            {
                bool repeat = _keysDown.Contains(vk);
                if (!repeat)
                {
                    _keysDown.Add(vk);
                }

                if (!isModifier && !repeat)
                {
                    if (capturing)
                    {
                        Raise(Captured, vk, scanCode, modifiers, injected);
                        _blockedKey = vk;
                        return (IntPtr)1;
                    }

                    Func<int, int, bool> matcher = HotkeyMatcher;
                    if (matcher != null && matcher(vk, modifiers))
                    {
                        Raise(HotkeyPressed, vk, scanCode, modifiers, injected);
                        _blockedKey = vk;
                        return (IntPtr)1;
                    }
                }
                else if (capturing)
                {
                    // Swallow modifier keys as well while recording.
                    return (IntPtr)1;
                }
            }
            else
            {
                _keysDown.Remove(vk);
                UpdateModifierState(vk, false);

                if (_blockedKey != 0 && vk == _blockedKey)
                {
                    _blockedKey = 0;
                    return (IntPtr)1;
                }
                if (capturing)
                {
                    return (IntPtr)1;
                }
            }

            return CallNextHookEx(_hook, nCode, wParam, lParam);
        }

        private void Raise(EventHandler<KeyComboEventArgs> handler, int vk, int scanCode, int modifiers, bool injected)
        {
            if (handler == null) return;
            try
            {
                handler(this, new KeyComboEventArgs(vk, scanCode, modifiers, injected));
            }
            catch (Exception ex)
            {
                SettingsStore.Log("热键回调异常: " + ex);
            }
        }

        private void UpdateModifierState(int vk, bool down)
        {
            int bit = 0;
            switch (vk)
            {
                case 0xA0: case 0xA1: case 0x10: bit = HotkeyModifiers.Shift; break;
                case 0xA2: case 0xA3: case 0x11: bit = HotkeyModifiers.Control; break;
                case 0xA4: case 0xA5: case 0x12: bit = HotkeyModifiers.Alt; break;
                case 0x5B: case 0x5C: bit = HotkeyModifiers.Win; break;
            }

            if (bit == 0) return;
            if (down) _modifiersState |= bit;
            else _modifiersState &= ~bit;
        }

        private static int ReadModifiersFromSystem()
        {
            int modifiers = 0;
            if ((GetKeyState(0x11) & 0x8000) != 0) modifiers |= HotkeyModifiers.Control;
            if ((GetKeyState(0x12) & 0x8000) != 0) modifiers |= HotkeyModifiers.Alt;
            if ((GetKeyState(0x10) & 0x8000) != 0) modifiers |= HotkeyModifiers.Shift;
            if ((GetKeyState(0x5B) & 0x8000) != 0 || (GetKeyState(0x5C) & 0x8000) != 0) modifiers |= HotkeyModifiers.Win;
            return modifiers;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            CaptureMode = false;
            if (_hook != IntPtr.Zero)
            {
                UnhookWindowsHookEx(_hook);
                _hook = IntPtr.Zero;
            }
        }
    }
}
