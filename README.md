# AudioSwitcher · Windows 音频输出切换器

[English](README.en.md) | 中文

一个常驻托盘的 Windows 10/11 小工具：收藏常用的播放设备，用全局热键、托盘菜单或快速选择面板切换默认音频输出。切换时会同时设置 **Console / Multimedia / Communications** 三个默认角色。

- 单 exe，无安装器、无第三方 DLL
- 中文界面
- 未连接的蓝牙收藏会自动尝试连接（例如蓝牙耳机）
- 连续切换时通知卡片原地更新，不排队

[下载最新版](https://github.com/Solaire63124/audio-switcher/releases/latest) ·
[源码](https://github.com/Solaire63124/audio-switcher) ·
[问题反馈](https://github.com/Solaire63124/audio-switcher/issues)

![切换通知](docs/toast.png)

![蓝牙重连演示](docs/demo.gif)

> Windows 11 已测试；Windows 10 1903+ 理论可用。截图中的个人设备名已打码。

## 功能

| 功能 | 说明 |
| --- | --- |
| 收藏设备 | 设置窗口默认列出当前可用的播放设备；勾选「显示未连接 / 已停用的设备」可提前收藏暂时没连的耳机 |
| 循环切换 | 按收藏顺序循环；未连接的蓝牙收藏会参与，切到它时会先尝试连接；未连接的非蓝牙设备会跳过 |
| 快速选择面板 | 紧凑弹窗，列出收藏和全部设备；支持键盘操作 |
| 蓝牙自动重连 | 点击未连接的蓝牙收藏时，查找已配对设备、请求 A2DP/HFP、通过 WinRT 触发连接，成功后切换输出 |
| 通知卡片 | 右下角自绘卡片，连续切换时原地更新；约 2.4 秒后淡出，点击可立即关闭 |
| 托盘菜单 | 切换设备、收藏当前设备、管理收藏、打开设置、开关开机自启 |
| 全局热键 | 可录制 Ctrl/Alt/Win 组合键、F1–F24、媒体键；拒绝单独的字母/Tab/空格等危险组合 |
| 自动刷新 | 设备插拔、蓝牙连接、在系统设置里改默认设备后，菜单和提示会自动更新 |
| 单实例 | 再次运行 exe 会唤起正在运行实例的设置窗口 |
| 开机自启 | 写入当前用户的 `HKCU\...\Run`，启动后隐藏在托盘 |

## 截图

| 设置 | 快速选择 |
| --- | --- |
| ![设置](docs/settings.png) | ![快速选择](docs/picker.png) |

未连接的蓝牙收藏会显示「未连接 · 点击连接」：

![蓝牙收藏重连](docs/picker_bluetooth.png)

按循环热键切到离线蓝牙耳机时，会先显示「正在连接蓝牙设备」：

![循环触发蓝牙连接](docs/cycle_bluetooth.png)

## 安装与运行

### 直接使用

1. 从 [Releases](https://github.com/Solaire63124/audio-switcher/releases/latest) 下载 `AudioSwitcher.exe`。
2. 放到一个普通文件夹，例如 `%LOCALAPPDATA%\Programs\AudioSwitcher` 或桌面。
3. 双击运行。托盘图标可能在右下角的 `^` 里；蓝色喇叭图标。
4. 首次运行（没有配置文件）会自动打开设置：收藏设备、调整顺序、录制热键，保存即可。

不需要管理员权限，也不会安装服务或驱动。

> **不要直接运行 `dist\AudioSwitcher.exe`**：如果 exe 是在受管 / 低完整性工作区里构建的，文件会带 `Mandatory Label\Low`，Windows 会把进程降为 Low，任务栏拒绝它的托盘图标，热键也可能失效。正确做法是从 Releases 下载，或用 `deploy.ps1` 复制到普通目录；详见 FAQ。

### SmartScreen / “Internet 安全设置阻止…”

exe 没有代码签名，首次运行可能提示「Windows 已保护你的电脑」：选择「更多信息 → 仍要运行」。如果提示「Internet 安全设置阻止打开一个或多个文件」，点确定，或右键 exe → 属性 → 勾选「解除锁定」。

## 使用

### 托盘

- **左键**：打开快速选择面板。
- **右键**：菜单里可以切换设备、收藏当前设备、管理收藏、打开设置、开关开机自启。

### 默认热键

| 动作 | 默认组合键 |
| --- | --- |
| 循环下一个收藏 | `Ctrl+Alt+PageDown` |
| 循环上一个收藏 | `Ctrl+Alt+PageUp` |
| 快速选择面板 | `Ctrl+Alt+Home` |

三个动作都可以在设置里重新录制，且不能使用同一个组合键。

### 快速选择面板

`↑` / `↓` 选择，`Enter` 切换，`Space` 收藏 / 取消收藏，`Esc` 关闭。未连接的蓝牙收藏会显示「未连接 · 点击连接」，回车即可尝试连接。

### 收藏与循环

- 收藏按顺序保存；循环热键按这个顺序走。
- 收藏为空时，回退到全部**当前可用**设备之间循环。
- 循环包含未连接的**蓝牙**收藏；切到它时会先尝试连接。未连接的有线/HDMI/虚拟设备不会加入循环（无法自动唤醒）。
- 蓝牙连接期间再次按热键，会提示目标设备正在连接，不会重复发起。

### 蓝牙自动重连

点击未连接的蓝牙收藏（托盘菜单或快速面板）时，程序会：

1. 在 Windows 已配对的蓝牙设备中按名称查找目标；
2. 对 A2DP / HFP 服务发起连接，并调用 WinRT `BluetoothDevice` 触发连接；
3. 最多等待约 30 秒，等音频端点变为可用后设为默认输出；
4. 用通知卡片显示「正在连接蓝牙设备 / 蓝牙已连接」或失败原因。

要求：设备**之前已经配对过**、现在**已开机、在范围内**，且电脑蓝牙已打开。耳机没开或不在范围内时无法凭空连接，程序会提示失败，可在系统「设置 → 蓝牙和其他设备」里手动连接。

### 通知

通知是程序自绘的置顶卡片，不经过 Windows 通知中心：

- 连续快速切换时复用同一张卡片，**原地更新**为最新设备，不会排队；
- 约 2.4 秒后淡出，点击卡片可立即关闭；
- 不受「专注助手 / 通知」开关影响；是否显示由设置里的「切换设备时显示气泡通知」控制。

## 配置

默认路径：

```
%APPDATA%\AudioSwitcher\settings.json
%APPDATA%\AudioSwitcher\app.log
```

如果 exe 同目录已经存在：

```
<exe 目录>\AudioSwitcherData\settings.json
```

则会优先使用这个**便携配置**，不会再看 `%APPDATA%`。如果 `%APPDATA%` 不可写（例如从受限终端启动），程序会自动回退到 exe 同目录的 `AudioSwitcherData\`。设置窗口底部的「打开配置文件夹」会打开实际使用的目录。

收藏优先按设备 ID 匹配；找不到时按名称规范化匹配。蓝牙重连后 Windows 经常会换一个新的端点 ID，如果匹配到新的活动端点，程序会自动更新收藏 ID，不需要重新收藏。

删除 `settings.json` 即可恢复默认设置。

## 系统要求

- Windows 10（1903+）/ Windows 11，x64
- .NET Framework 4.8（Windows 10 1903+ / Windows 11 自带）
- 蓝牙功能需要 Windows 10/11 的 WinRT 蓝牙 API（系统自带）

## 构建

需要：

- Visual Studio 2019/2022/2026 生成工具（提供 Roslyn `csc.exe`）
- .NET Framework 4.0 参考程序集
- **Windows 10/11 SDK**（提供 `Windows.winmd`；蓝牙重连用到 WinRT）
- .NET Framework 4.8 运行时

**不需要** .NET SDK、NuGet 或第三方包。

```powershell
.\build.ps1
# 或双击 build.cmd
```

如果系统禁止运行未签名脚本：

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

构建脚本会自动查找 VS BuildTools 的 WinRT facade 和 `Windows Kits\10\UnionMetadata\...\Windows.winmd`。输出：

```
dist\AudioSwitcher.exe   （约 136 KB 未签名；Release 签名后 146,512 字节 / 约 143 KB，不携带第三方 DLL）
```

### 部署到普通目录（可选）

`dist` 位于受管工作区时，exe 会带 Low 标签，不能直接运行。构建后从普通的资源管理器 / PowerShell（不是 Low 聊天终端）执行：

```powershell
.\deploy.ps1
```

它会把 exe 复制到 `%LOCALAPPDATA%\Programs\AudioSwitcher`、保留已有的 `AudioSwitcherData\settings.json`、创建/刷新桌面快捷方式并启动。也可以手动把 exe（连同可选的 `AudioSwitcherData`）复制到桌面或其他普通文件夹。

### 代码签名

Release 中的 exe 使用**自签名证书**签名。公钥在 [codesign.cer](codesign.cer)，私钥不在仓库里。

- 自签名证书默认不会被 Windows 信任，SmartScreen 仍可能提示；如果愿意信任这个证书，可以把它导入「受信任的根证书颁发机构」和「受信任的发布者」：

```powershell
Import-Certificate -FilePath .\codesign.cer -CertStoreLocation Cert:\CurrentUser\Root
Import-Certificate -FilePath .\codesign.cer -CertStoreLocation Cert:\CurrentUser\TrustedPublisher
```

- 本地重新构建后签名：

```powershell
.\sign.ps1
```

脚本会查找当前用户证书存储中 subject 含 `Solaire63124` 的代码签名证书；也支持 `-Thumbprint` 或 `-PfxPath/-PfxPassword`。没有证书时可创建自签名证书：

```powershell
New-SelfSignedCertificate -Type CodeSigningCert `
  -Subject "CN=Solaire63124 AudioSwitcher, O=Solaire63124" `
  -CertStoreLocation Cert:\CurrentUser\My
```

### GitHub Actions

[`.github/workflows/build.yml`](.github/workflows/build.yml)：

- push `main` / PR：构建并上传 `AudioSwitcher.exe` artifact；
- push `v*` tag：构建；只有配置签名 secrets 时才打包并创建 **draft release**，否则只上传 artifact；
- 配置仓库 secrets `CODESIGN_PFX_BASE64` 和 `CODESIGN_PFX_PASSWORD` 后，CI 会自动签名；不配置则保持未签名，且不会生成 release 资产。

## 项目结构

```
src\Program.cs         入口、单实例、低权限沙箱检测
src\TrayApp.cs         托盘图标、菜单、循环/切换、通知、蓝牙重连调度
src\AudioManager.cs    Core Audio COM 互操作（枚举设备、设置默认设备）
src\KeyboardHook.cs    WH_KEYBOARD_LL 全局热键钩子 / 录制器
src\BluetoothAudio.cs  配对蓝牙查找、A2DP/HFP 服务、WinRT 连接
src\FavoriteDevices.cs 收藏按 ID/名称解析，处理蓝牙端点 ID 变化
src\Integrity.cs       进程与任务栏的完整性级别比较
src\SettingsForm.cs    设置窗口
src\PickerForm.cs      快速选择面板
src\ToastForm.cs       自绘通知卡片（原地更新）
src\AppSettings.cs     配置、JSON 读写、开机自启
app.manifest           DPI / 主题 / 权限清单
assets\app.ico         图标
tools\make_icon.py     图标生成脚本（可选）
tools\make_demo_gif.py 演示 GIF 生成脚本
README.md              中文说明
README.en.md           English README
ROADMAP.md             后续计划
LICENSE                MIT
sign.ps1               代码签名脚本
codesign.cer           自签名证书公钥
.github\workflows\build.yml  CI
```

## 工作原理（简要）

- **设备枚举 / 切换**：Windows Core Audio 的 `IMMDeviceEnumerator` + `IPolicyConfig.SetDefaultEndpoint`，分别设置 Console、Multimedia、Communications 三个角色；通信角色失败会被忽略，只要前两个成功就算成功。
- **热键**：`WH_KEYBOARD_LL` 低级键盘钩子；录制器会显示 Windows 实际收到的 VK/扫描码。
- **蓝牙重连**：Win32 `BluetoothFindFirstDevice` / `BluetoothSetServiceState` 找到已配对设备并请求 A2DP/HFP，再用 WinRT `BluetoothDevice.FromBluetoothAddressAsync` + `GetRfcommServicesAsync` 触发连接；随后轮询音频端点是否变为 Active。
- **通知**：单个可复用的 WinForms 置顶卡片，新的通知只更新文字并重置计时器，因此不会出现系统 balloon 的排队问题。

## 已知限制

- exe 使用自签名证书，不是受信任 CA；SmartScreen 仍可能提示，需要手动信任 `codesign.cer`。
- 没有安装器、自动更新、崩溃上报。
- 没有配置档、逐应用音频路由、音量/静音控制；这些可以配合 SoundSwitch / AudioSwitch / EarTrumpet 使用。
- 蓝牙重连只对**已配对、已开机、在范围内**的设备有效；关机或超出范围的耳机无法连接。
- 循环切到离线蓝牙时最多会等约 30 秒；不想等待可以只用托盘/面板显式点击。
- 界面只有中文。
- 没有自动化测试 / CI；`TrayApp.cs` 较大，仍在迭代。

## 常见问题

**托盘图标不见了？**
- 先点右下角 `^` 看是否在溢出区。
- 如果 exe 带 Low 完整性标签（常见于受管工作区），任务栏会拒绝托盘图标；把 exe 复制到桌面/`%LOCALAPPDATA%` 再运行。
- 如果图标被 Windows 隐藏，可在「设置 → 个性化 → 任务栏 → 其他系统托盘图标」里打开。
- 程序日志在配置目录的 `app.log`。

**按循环热键提示「仅有一个可用设备」，但没有连蓝牙？**
循环会把**未连接的蓝牙收藏**也算进去；只要蓝牙耳机还在收藏里，即使已经离线，它也应出现在循环里并触发连接。若只提示一个设备，说明当前收藏里只有一台可用设备，且没有可尝试的离线蓝牙收藏（或蓝牙收藏已从收藏中移除）。把耳机加入收藏后再试。

**按 Fn+Tab 没反应？**
Fn 通常由键盘固件处理，不会作为普通按键发给 Windows；AutoHotkey、PowerToys 等一般也收不到。录制时如果只显示 `Tab`，说明键盘没有上报 Fn。可以在键盘驱动/宏软件里把 Fn+Tab 映射成 `Ctrl+Alt+PageDown`，或直接用默认组合键。

**提示「Windows 已保护你的电脑」/「Internet 安全设置阻止…」？**
前者是 SmartScreen（exe 是自签名证书，尚未被信任），选「更多信息 → 仍要运行」；如果信任本项目，可按「代码签名」一节的命令导入 `codesign.cer`。后者是附件管理器，点确定，或右键 exe → 属性 → 解除锁定。

**保存设置失败？**
程序先尝试 `%APPDATA%\AudioSwitcher\`；不可写时回退到 exe 同目录的 `AudioSwitcherData\`。设置窗口会显示实际配置目录；如果两处都失败，把弹窗里的错误和 `app.log` 发出来。

**蓝牙连接失败？**
- 确认设备已配对、已开机、在范围内，电脑蓝牙已打开。
- 先用系统「设置 → 蓝牙和其他设备」手动连接一次，确认设备本身正常。
- 看 `app.log` 里的「蓝牙连接请求」和「WinRT 蓝牙」行，会记录匹配到的设备名、地址和 WinRT 结果。

**热键没反应？**
- 组合键可能被其他程序占用；换一个组合键。
- 不要用管理员权限运行本工具（它不需要）；UIPI 会限制低权限进程的钩子。
- 确认托盘进程还在（任务管理器里的 `AudioSwitcher.exe`）。

**为什么通知不是 Windows 原生气泡？**
原生 `ShowBalloonTip` 在 Windows 10/11 上会忽略 timeout，由系统控制显示时长，而且同一时间只排队一个；连续切换时看不到最新状态。因此改为自绘卡片，并在同一张卡片上原地更新。

## Roadmap

见 [ROADMAP.md](ROADMAP.md)。音量/静音、输入/输出切换、配置档和 CLI 还没有实现；当前版本先把单 exe、蓝牙重连、通知和发布链路做稳。

## 同类项目

不是排名，只是几个方向相近的项目：

| 项目 | 特点 | 和本项目的差异 |
| --- | --- | --- |
| [SoundSwitch](https://github.com/Belphemur/SoundSwitch) | C#，GPL-3.0，约 3.6k stars，活跃；托盘、热键、配置档、逐应用规则、CLI、安装包/自动更新 | 更成熟、功能更全；体量大，主要面向当前可用设备，没有强调离线蓝牙自动重连 |
| [AudioSwitch](https://github.com/sirWest/AudioSwitch) | C#/.NET WPF，Apache-2.0，约 1.1k stars；托盘、热键、音量/静音、播放/录音切换 | 音频控制更全面；没有离线蓝牙重连 |
| [Audio Device Switcher](https://github.com/josetr/AudioDeviceSwitcher) | C#，Apache-2.0，约 55 stars；热键循环、离线命令模式 | 和循环切换最接近；没有托盘收藏体系/蓝牙重连 |
| [ToothTray](https://github.com/m2jean/ToothTray) | C++，约 280 stars；托盘快速连接/断开蓝牙音频 | 只解决蓝牙连接，不负责默认输出切换/收藏 |
| [EarTrumpet](https://github.com/File-New-Project/EarTrumpet) | C#/WPF，约 11.6k stars；逐应用音量混合器 | 不是默认输出切换工具，属于互补 |

本项目的差异点是把「收藏 + 循环/面板 + 离线蓝牙重连 + 连续切换不排队通知」放在一个约 143 KB 的自签名单 exe 里，适合自用和轻量修改。ToothTray 只负责“连上蓝牙”，本项目把“连蓝牙 → 切默认输出 → 收藏”串成一个动作。

## 许可

本项目使用 **MIT License**，见 [LICENSE](LICENSE)。可以自由使用、修改、分发，保留版权和许可声明即可。

没有拷贝 SoundSwitch（GPL-3.0）等项目的代码；同类项目仅作功能对比。
