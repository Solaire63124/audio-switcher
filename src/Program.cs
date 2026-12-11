using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace AudioSwitcher
{
    internal static class Program
    {
        private const string MutexName = @"Local\AudioSwitcher.SingleInstance";
        private const string ShowSettingsEventName = @"Local\AudioSwitcher.ShowSettings";

        [STAThread]
        private static void Main(string[] args)
        {
            bool createdNew;
            using (var mutex = new Mutex(true, MutexName, out createdNew))
            {
                if (!createdNew)
                {
                    SignalRunningInstance();
                    return;
                }

                Run(args);
            }
        }

        private static void Run(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += delegate (object sender, ThreadExceptionEventArgs e)
            {
                ReportError(e.Exception);
            };
            AppDomain.CurrentDomain.UnhandledException += delegate (object sender, UnhandledExceptionEventArgs e)
            {
                ReportError(e.ExceptionObject as Exception);
            };

            bool firstRun = !File.Exists(SettingsStore.FilePath);
            bool trayOnly = args.Any(a => string.Equals(a, "--tray", StringComparison.OrdinalIgnoreCase));

            SettingsStore.Log("启动: " + Integrity.Describe() + " trayOnly=" + trayOnly);

            // A low-integrity process cannot register a notification icon with the
            // medium-integrity taskbar, and its global hotkeys may be restricted.
            // A file built inside a managed workspace can carry a Low mandatory
            // label, in which case even Explorer/Win+R starts it as Low. Explain
            // that and exit so it cannot block a later normal launch.
            if (Integrity.IsBelowShell())
            {
                SettingsStore.Log("低权限环境，退出；请把 exe 复制到普通文件夹后再运行");
                if (!trayOnly)
                {
                    MessageBox.Show(
                        "当前程序运行在低完整性（Low）环境中，Windows 不会显示托盘图标，热键也可能被限制。程序将退出。\n\n" +
                        "如果你是从资源管理器 / Win+R 启动的，说明这个 exe 文件本身带有 Low 完整性标签（常见于 E:\\myscripts 这类受管工作区）。\n\n" +
                        "请把程序复制到桌面或其他普通文件夹后再运行：\n" +
                        "1. 打开：" + Application.StartupPath + "\n" +
                        "2. 复制 AudioSwitcher.exe（想保留收藏就连同 AudioSwitcherData 文件夹一起复制）\n" +
                        "3. 粘贴到桌面，运行副本\n\n" +
                        "注意用“复制”，不要用“剪切/移动”。",
                        "音频输出切换器",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                }
                return;
            }

            using (var showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowSettingsEventName))
            using (var context = new TrayApp(showEvent, firstRun && !trayOnly))
            {
                Application.Run(context);
            }
        }

        private static void SignalRunningInstance()
        {
            try
            {
                using (EventWaitHandle showEvent = EventWaitHandle.OpenExisting(ShowSettingsEventName))
                {
                    showEvent.Set();
                }
            }
            catch (Exception)
            {
                MessageBox.Show("音频输出切换器已经在运行，请查看系统托盘。",
                    "音频输出切换器", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private static void ReportError(Exception exception)
        {
            try
            {
                SettingsStore.Log("未处理异常: " + (exception != null ? exception.ToString() : "(null)"));
            }
            catch
            {
            }

            MessageBox.Show(
                "程序遇到错误：" + (exception != null ? exception.Message : "未知错误") +
                Environment.NewLine + Environment.NewLine +
                "详细信息已写入：" + SettingsStore.LogPath,
                "音频输出切换器",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }
}
