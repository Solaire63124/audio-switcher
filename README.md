# AudioSwitcher · 音频输出切换器

一个常驻托盘的 Windows 小工具：从所有播放设备里收藏常用设备，用全局热键循环切换默认音频输出，并在右下角弹出气泡提示。切换的是 Windows 的**默认播放设备**（控制台 / 多媒体 / 通信三个角色一起切换），不需要管理员权限。

> **已安装到**：`%LOCALAPPDATA%\Programs\AudioSwitcher\AudioSwitcher.exe`，桌面快捷方式「音频输出切换器」。
> `E:\myscripts\...\dist` 里的 exe 是构建输出，带 Low 完整性标签，只用于打包/部署，**不要直接运行**（原因见 FAQ）。

![设置界面](docs/settings.png)

## 功能

- **收藏设备**：设置窗口默认只列出**当前可用**的播放设备，双击或点按钮加入收藏；需要提前收藏暂时没连的耳机时，勾选「显示未连接 / 已停用的设备」即可看到 Windows 里的全部端点。
- **循环切换**：按收藏顺序循环；未连接的蓝牙收藏也会参与，切到它时会先尝试连接（未连接的非蓝牙设备会跳过）；收藏为空时在全部可用设备之间循环。
- **蓝牙自动重连**：点击一个当前**未连接的蓝牙收藏**（例如 AirPods Max）时，程序会调用 Windows 蓝牙接口尝试连接已配对的设备；连接成功后自动切换音频输出。要求设备已配对、已开机并在范围内。
- **快速选择面板**：一个紧凑的弹窗，列出收藏和全部设备（未连接的蓝牙收藏会显示「未连接 · 点击连接」），`↑`/`↓` 选择、`Enter` 切换、`Space` 收藏 / 取消收藏、`Esc` 关闭。
- **气泡通知**：右下角自绘卡片，连续切换时**原地更新**为最新设备（不排队），约 2.4 秒后淡出；不依赖系统通知中心 / 专注助手。
- **托盘菜单**：右键托盘图标可以切换设备、收藏当前设备、打开设置、开关开机自启。
- **全局热键**：可录制任意 Windows 能识别的组合键，支持 F1–F24、媒体键等。
- **自动刷新**：设备插拔、蓝牙连接、在系统设置里改默认设备后，菜单和提示会自动更新。
- **单实例**：再次双击 exe 会打开正在运行实例的设置窗口。
- **开机自启**：设置里勾选即可，写入当前用户的 `Run` 项。

![快速选择面板](docs/picker.png)

未连接的蓝牙收藏会显示「未连接 · 点击连接」，回车/点击即可尝试重连：

![蓝牙收藏重连](docs/picker_bluetooth.png)

切换时使用自绘卡片；连续快速切换只更新同一张卡片，不会排队：

![切换气泡](docs/toast.png)

## 快速开始

1. 双击桌面上的「音频输出切换器」快捷方式（或运行 `%LOCALAPPDATA%\Programs\AudioSwitcher\AudioSwitcher.exe`）。**不要运行 `dist\AudioSwitcher.exe`**，那个副本带 Low 标签，Windows 会限制它的托盘图标和热键。
2. 如果托盘图标没看到，打开右下角 `^`；本机已经把图标固定在任务栏显示（蓝色喇叭）。
3. 右键托盘图标可以切换设备 / 打开设置；左键是快速选择面板。
4. 第一次使用（没有配置文件时）会自动打开设置窗口：收藏设备、调整顺序、录制热键，然后保存。

## 默认热键

| 动作 | 默认组合键 |
| --- | --- |
| 循环下一个收藏 | `Ctrl+Alt+PageDown` |
| 循环上一个收藏 | `Ctrl+Alt+PageUp` |
| 快速选择面板 | `Ctrl+Alt+Home` |

全部可以在设置窗口中重新录制；三个动作不能使用同一个组合键。

## 关于 Fn 键（重要）

**Fn 键通常由键盘固件 / 嵌入式控制器处理，不会作为普通按键发送给 Windows。** 因此 `Fn+Tab`、`Fn+F1` 这类组合，普通程序（包括 AutoHotkey、PowerToys 的键盘管理器）一般**都收不到**，本工具也不例外。

本工具的做法是：

- 录制热键时显示 Windows 实际收到的按键、虚拟键码和扫描码。若你按下 `Fn+Tab` 时只录到 `Tab`，说明你的键盘没有把 `Fn` 上报给系统 —— 这不是本工具的 bug，软件层无法绕过。
- 如果键盘固件确实把 `Fn+Tab` 映射成了一个特殊键（有些机械键盘会发送厂商自定义键 / 媒体键），录制器会直接显示那个键，按原样保存即可。
- 出于安全考虑，**不允许把单独的 `Tab`、字母、空格等绑定为热键**，否则会劫持正常输入。想用 Fn+Tab 的效果，可以：
  1. 在键盘厂商的驱动 / 宏软件里把 `Fn+Tab` 映射成 `Ctrl+Alt+PageDown`（或任意本工具支持组合键）；
  2. 或直接习惯使用 `Ctrl+Alt+PageDown` / `Ctrl+Alt+PageUp`；
  3. 或用键盘的改键软件把某个不常用的键改成一个专用的组合键。

## 蓝牙自动重连

在托盘菜单的「收藏的设备」或快速选择面板里点击一个**未连接的蓝牙收藏**（例如 AirPods Max），程序会：

1. 按名称找到 Windows 里已配对的蓝牙设备；
2. 对 A2DP / HFP 服务发起连接请求，并调用 WinRT `BluetoothDevice` 触发连接；
3. 最多等待约 30 秒，等音频端点变为可用后把它设为默认输出；
4. 用自绘卡片显示「正在连接蓝牙设备 / 蓝牙已连接」或失败原因。

要求：设备**之前已经配对过**、现在**已开机、在范围内**，且电脑蓝牙已打开。耳机没开或不在范围内时无法凭空连接，程序会提示失败，可在系统「设置 → 蓝牙和其他设备」里手动连接。

循环热键也会包含未连接的蓝牙收藏：切到它时会先尝试连接，连接成功后切换；如果耳机没开、不在范围内，会提示失败并停留在当前设备。未连接的非蓝牙设备不会加入循环。

按循环热键切到离线的 AirPods Max 时，会先出现「正在连接蓝牙设备」卡片：

![循环触发蓝牙连接](docs/cycle_bluetooth.png)

## 配置文件

优先使用 `%APPDATA%\AudioSwitcher\settings.json`（UTF-8 JSON），保存收藏设备、热键、是否显示通知等。如果该目录不可写（例如从受限终端 / 聊天窗口启动，或配置文件被安全软件锁定），程序会自动改用 **exe 同目录的 `AudioSwitcherData\`**（便携模式）；设置窗口底部的「打开配置文件夹」会打开实际使用的目录。删除 `settings.json` 即可恢复默认设置，日志为同目录的 `app.log`。

收藏优先按设备 ID 匹配，找不到时按名称模糊匹配——蓝牙重连后 Windows 经常会换一个新的端点 ID，匹配到新的活动端点时会自动更新收藏 ID，不需要重新收藏。

## 系统要求

- Windows 10 / 11（x64 或 ARM64 的 x64 模拟）
- .NET Framework 4.8（Windows 10 1903+ / Windows 11 自带）

## 构建

需要 Visual Studio 2019/2022 的生成工具（提供 Roslyn `csc.exe`）和 **Windows 10/11 SDK**（提供 `Windows.winmd`，蓝牙重连用到 WinRT），**不需要** .NET SDK 或 NuGet：

```powershell
.\build.ps1
# 或双击 build.cmd
```

构建脚本会自动查找 VS BuildTools 的 WinRT facade 和 `Windows Kits\10\UnionMetadata\...\Windows.winmd`。

如果系统禁止运行未签名脚本，直接双击 `build.cmd`（内部已带 `-ExecutionPolicy Bypass`），或以管理员身份运行：

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

输出：`dist\AudioSwitcher.exe`（约 130 KB，无外部依赖）。

**部署到可用位置**（重要）：`dist` 位于 `E:\myscripts` 工作区，exe 会带 Low 完整性标签，不能直接运行。构建后从普通的资源管理器 / PowerShell（不是 Low 聊天终端）执行：

```powershell
.\deploy.ps1
```

它会把 exe 复制到 `%LOCALAPPDATA%\Programs\AudioSwitcher`、保留已有的 `AudioSwitcherData\settings.json`、创建/刷新桌面快捷方式并启动。之后都用桌面快捷方式或该目录下的 exe。

源码结构：

```
src\Program.cs        入口、单实例、低权限沙箱检测
src\TrayApp.cs        托盘图标、菜单、循环/切换逻辑、自绘通知、蓝牙重连调度
src\AudioManager.cs   Core Audio COM 互操作（枚举设备、切换默认设备）
src\KeyboardHook.cs   WH_KEYBOARD_LL 全局热键钩子 / 录制器
src\BluetoothAudio.cs 蓝牙已配对设备查找、A2DP/HFP 服务、WinRT 连接
src\FavoriteDevices.cs 收藏按 ID/名称解析，处理蓝牙端点 ID 变化
src\Integrity.cs      进程与任务栏的完整性级别比较
src\SettingsForm.cs   设置窗口
src\PickerForm.cs     快速选择面板
src\AppSettings.cs    配置、JSON 读写、开机自启
app.manifest          DPI / 主题 / 权限清单
assets\app.ico        图标
tools\make_icon.py    图标生成脚本（可选）
```

## 常见问题

**为什么设备列表里有很多「未连接」的设备？**
Windows 会为显卡的每个 HDMI / DP 接口、每副配对过的蓝牙耳机、每个虚拟声卡都保留音频端点，哪怕当前并没有插上。这些是系统里真实存在但当前不可用的端点。设置窗口默认只显示**可用**设备；需要提前收藏某副没连上的耳机时，勾选「显示未连接 / 已停用的设备」，收藏后它在未连接期间会显示「未连接」，循环切换时会自动跳过。

**打开时提示“Internet 安全设置阻止打开一个或多个文件”？**
这是 Windows 的“附件管理器”对来自 Internet / 压缩包的文件的提示，不是音频切换器的错误。点「确定」即可继续，或右键该文件 → 属性 → 勾选「解除锁定」→ 确定。已安装副本在 `%LOCALAPPDATA%\Programs\AudioSwitcher`，部署脚本会调用 `Unblock-File`，正常不会再弹。

**为什么不能直接运行 `dist` 里的 exe？**
如果 exe 放在 `E:\myscripts` 这类受管工作区里，DSH 会继承 `Mandatory Label\Low` 标签；Windows 会把带 Low 标签的 exe 作为 Low 进程运行，任务栏（Medium）会拒绝它的托盘图标，热键也可能受限——即使从 Explorer / Win+R 启动也一样。程序检测到这种情况会提示并退出。

正确做法：使用已安装的 `%LOCALAPPDATA%\Programs\AudioSwitcher\AudioSwitcher.exe` / 桌面快捷方式；重新构建后用 `deploy.ps1` 复制出去，不要直接跑 `dist`。复制到桌面/其他普通文件夹也是可行的（新文件继承 Medium 标签），但要复制而不是剪切。

**保存设置时报错？**
程序会先写 `%APPDATA%\AudioSwitcher\`；如果该目录不可写，会自动改用 exe 同目录的 `AudioSwitcherData\`。如果两个位置都失败，弹窗会显示具体错误和日志路径。已安装副本用的是 `%LOCALAPPDATA%\Programs\AudioSwitcher\AudioSwitcherData\settings.json`。

**热键没反应？**
- 组合键可能被其他程序占用（例如输入法、游戏、远程桌面工具）。换一个组合键试试。
- 如果程序以管理员权限运行，而其他窗口权限更高，Windows 的 UIPI 会限制钩子；本工具不需要管理员权限，建议普通权限运行。
- 检查托盘图标是否还在运行（任务管理器里应有 `AudioSwitcher.exe`）。

**切换失败？**
- 目标设备必须处于「已启用 / 已连接」状态；未连接设备会在菜单里显示「未连接」并禁用。
- 某些虚拟声卡 / 蓝牙耳机驱动会拒绝切换「通信」角色，程序会忽略该角色的错误，只要控制台/多媒体角色成功就算成功。

**没有气泡？**
- 设置里确认勾选了「切换设备时显示气泡通知」。
- 气泡是程序自绘的置顶卡片，不经过系统通知中心，所以不受「专注助手 / 通知」开关影响；连续切换会原地更新，不会排队。
- 卡片约 2.4 秒后淡出，点击卡片可以立即关闭。

**开机自启没生效？**
- 设置里勾选后保存，会写入 `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`；部分安全软件会拦截，请放行。
- 任务管理器的「启动」页里也可以看到并启用它。

## 许可

仅限个人使用；按现状提供，切换音频设备属于系统级操作，请自行评估风险。
