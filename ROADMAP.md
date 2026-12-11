# Roadmap

当前版本：`v1.1.x`（自签名、MIT、英文 README、GitHub Actions）。

## 近期

- [ ] **音量 / 静音**：通过 `IAudioEndpointVolume` 增加当前设备音量与静音控制（托盘/热键）。
- [ ] **输入 / 输出切换**：枚举 `EDataFlow.Capture`，支持麦克风/输入设备，并同时设置默认录音角色。
- [ ] **配置档（Profiles）**：保存“播放 + 录音 + 音量”的组合，一键切换。
- [ ] **CLI**：给脚本/Stream Deck 用的 `--list`、`--set`、`--next`、`--prev`；WinExe 需要 `AttachConsole`。
- [ ] **测试 / CI 增强**：Core Audio 层单元测试、签名构建、自动发布正式版（非 draft）。
- [ ] **代码签名**：把自签名证书换成受信任的代码签名证书（或 Azure Trusted Signing）。
- [ ] **拆分 `TrayApp.cs`**：托盘菜单 / 切换逻辑 / 蓝牙协调器分开，便于维护。

## 已完成

- [x] MIT LICENSE
- [x] 英文 README (`README.en.md`)
- [x] 演示 GIF (`docs/demo.gif`)
- [x] GitHub Actions：push/PR 构建、配置签名 secrets 后 tag 创建 draft release
- [x] 自签名 `sign.ps1` + 公开证书 `codesign.cer`
- [x] 与 ToothTray / SoundSwitch / AudioSwitch 的对比
