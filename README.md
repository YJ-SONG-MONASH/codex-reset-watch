# Codex Reset Watch · Codex 重置提醒

一款常驻 Windows 系统托盘的小工具。单击雷达图标就能查看未来 12、24、48 和 72 小时的重置概率。收到**额外额度重置预告、预告时间变更或重置卡发放消息**时，它会在桌面弹窗。

A Windows tray app for Codex reset forecasts and reset credit announcements. Chinese interface, no OpenAI sign-in required.

**[下载 Windows x64 压缩包](https://github.com/YJ-SONG-MONASH/codex-reset-watch/releases/latest/download/CodexResetWatch-win-x64.zip)**　·　[版本与校验值](https://github.com/YJ-SONG-MONASH/codex-reset-watch/releases)　·　[反馈问题](https://github.com/YJ-SONG-MONASH/codex-reset-watch/issues)　·　[MIT 许可](LICENSE)

<p align="center">
  <img src="docs/panel.png" width="380" alt="详情面板显示预告、24 小时概率圆环及三个时段的分色进度条">
  <img src="docs/notification.png" width="360" alt="桌面弹窗提示发卡消息并提供查看原帖入口">
</p>
<p align="center"><sub>界面由程序使用模拟数据渲染，图中的时间和概率仅作演示。</sub></p>

## 开始使用

1. 下载并解压 `CodexResetWatch-win-x64.zip` 到准备长期保留的文件夹，双击 `CodexResetWatch.exe`。无需管理员权限。在 Windows 11 x64 上测试过。
2. 在任务栏右下角找雷达图标，也可以展开上箭头查看隐藏图标。**单击**打开详情，**右键**选择「测试提醒」预览弹窗。
3. 需要随系统登录启动时，右键勾选「登录时自动启动」。已启用自启时，移动程序前请先取消，移动后再重新勾选。

发布包未做代码签名。可将以下命令的输出与同一版本的 `SHA256SUMS.txt` 对照，也可以从源码自行构建。

```powershell
Get-FileHash .\CodexResetWatch-win-x64.zip -Algorithm SHA256
```

## 怎么看颜色

托盘图标和圆环显示**未来 24 小时内**的累计重置概率。其余三个时段按各自的概率着色。把鼠标移到图标上可直接读到数值。

| 显示 | 概率 |
| --- | --- |
| 🟢 高概率 | ≥ 70% |
| 🟠 中概率 | ≥ 40% 且 < 70% |
| 🔵 低概率 | < 40% |
| ⚪ 灰色 | 数据缺失、过期、来源异常或检查失败 |

分档由本工具设定。**概率升高不会触发弹窗**。高概率也不意味着已经发卡。

## 什么时候会提醒

- 每 10 分钟检查一次，网络异常时自动重试。右键菜单可立即检查，也能回看最近 16 条提醒。
- 首次启动会提示仍有效的预告和近 24 小时的发卡消息。相同预告按来源和时间去重，时间更正与后续发卡会分别提醒。
- 普通定期刷新、尚未明确的暗示和已完成的常规重置不会触发提醒。时间按本机时区显示。
- 退出程序或关机期间不会检查。短暂出现后又被撤回的消息可能遗漏。

## 数据与隐私

消息和概率来自 [gussuri / Codex Reset Observatory](https://github.com/gussuri/codex-reset-observatory) 的[公开中文接口](https://codex.gussuriworks.com/api/current?locale=zh)。感谢上游项目提供的公开数据。此工具独立开发，与 OpenAI 无隶属关系。预测可能有误或延迟，发卡范围请核对原帖，实际到账情况请查看个人账户。

程序不读取 Codex 会话、凭据或个人用量。它向观测站请求公开数据，点击来源链接才会打开浏览器。去重记录、提醒历史和运行日志保存在 `%LOCALAPPDATA%\CodexResetWatch`。反馈问题时请勿公开个人数据或完整日志。

## 从源码构建

使用 Windows x64、PowerShell 和系统自带的 .NET Framework 4.x 编译器。界面采用 WPF 和 Windows Forms 托盘图标，无需安装 NuGet 包。

```powershell
git clone https://github.com/YJ-SONG-MONASH/codex-reset-watch.git
cd codex-reset-watch
.\build.ps1 -Test
.\bin\CodexResetWatch.exe
```

| 命令 | 作用 |
| --- | --- |
| `.\build.ps1 -Test` | 编译程序、运行离线测试，在 `bin` 中生成界面预览 |
| `.\bin\Checks.exe --live` | 可选的联网检查，验证公开接口及重复消息处理 |
| `.\install.ps1 -LoginStartup` | 安装到当前账户，创建开始菜单快捷方式并启用登录自启。省略参数则保留原有自启设置 |
| `.\package.ps1` | 重新编译和测试，生成 `dist` 下的 ZIP 和 SHA-256 校验文件 |

## 更新与卸载

**更新**前请用托盘菜单退出程序。解压版可直接将新版放回原路径，源码安装版可重新构建后运行 `.\install.ps1`。

**卸载**时先取消登录自启并退出，再移除程序和自行创建的快捷方式。通过安装脚本安装的用户还需移除个人开始菜单下的「Codex 重置提醒」。如需清空历史记录，可移除本工具的本地数据目录。

## 许可

本项目代码按 [MIT License](LICENSE) 开源。第三方数据与来源链接归各自的权利人所有。
