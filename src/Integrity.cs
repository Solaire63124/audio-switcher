using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace AudioSwitcher
{
    /// <summary>
    /// Compares our process integrity level with the taskbar's. A process running
    /// in a low-integrity sandbox cannot register a notification icon with a
    /// medium-integrity Explorer (UIPI), which is a common reason for a "missing"
    /// tray icon when the app is launched from a terminal/agent.
    /// </summary>
    internal static class Integrity
    {
        private const int TokenIntegrityLevel = 25;
        private const uint ProcessQueryLimitedInformation = 0x1000;
        private const uint TokenQuery = 0x0008;

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindow(string className, string windowName);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool OpenProcessToken(IntPtr process, uint access, out IntPtr token);

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool GetTokenInformation(IntPtr token, int infoClass, IntPtr info, int length, out int returnLength);

        [DllImport("kernel32.dll")]
        private static extern bool CloseHandle(IntPtr handle);

        public static bool IsBelowShell()
        {
            int own = GetLevel((uint)Process.GetCurrentProcess().Id);
            uint shellPid = GetShellPid();
            int shell = shellPid != 0 ? GetLevel(shellPid) : -1;
            return own > 0 && shell > 0 && own < shell;
        }

        public static string Describe()
        {
            int own = GetLevel((uint)Process.GetCurrentProcess().Id);
            uint shellPid = GetShellPid();
            int shell = shellPid != 0 ? GetLevel(shellPid) : -1;
            return "integrity=" + LevelName(own) + "/shell=" + LevelName(shell);
        }

        private static uint GetShellPid()
        {
            IntPtr tray = FindWindow("Shell_TrayWnd", null);
            if (tray == IntPtr.Zero) return 0;
            uint pid;
            GetWindowThreadProcessId(tray, out pid);
            return pid;
        }

        private static int GetLevel(uint pid)
        {
            if (pid == 0) return -1;
            IntPtr process = OpenProcess(ProcessQueryLimitedInformation, false, pid);
            if (process == IntPtr.Zero) return -2;

            IntPtr token = IntPtr.Zero;
            try
            {
                if (!OpenProcessToken(process, TokenQuery, out token)) return -3;

                IntPtr buffer = Marshal.AllocHGlobal(256);
                try
                {
                    int returnLength;
                    if (!GetTokenInformation(token, TokenIntegrityLevel, buffer, 256, out returnLength))
                    {
                        return -4;
                    }

                    IntPtr sid = Marshal.ReadIntPtr(buffer);
                    if (sid == IntPtr.Zero) return -5;

                    byte subAuthorityCount = Marshal.ReadByte(sid, 1);
                    if (subAuthorityCount == 0) return -6;
                    int offset = 8 + (subAuthorityCount - 1) * 4;
                    return Marshal.ReadInt32(sid, offset);
                }
                finally
                {
                    Marshal.FreeHGlobal(buffer);
                }
            }
            finally
            {
                if (token != IntPtr.Zero) CloseHandle(token);
                CloseHandle(process);
            }
        }

        private static string LevelName(int rid)
        {
            if (rid >= 0x4000) return "System";
            if (rid >= 0x3000) return "High";
            if (rid >= 0x2000) return "Medium";
            if (rid >= 0x1000) return "Low";
            if (rid > 0) return "Untrusted";
            return "Unknown";
        }
    }
}
