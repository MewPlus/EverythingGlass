# EverythingGlass

在 Windows 桌面按 **Ctrl + Shift + F**，输入文件名，按 **Enter** 打开。浮窗出现在鼠标所在的屏幕上，指针留在原位。

[下载 Windows x64 便携包](https://github.com/MewPlus/EverythingGlass/releases/latest/download/EverythingGlass-win-x64.zip) · [版本与校验值](https://github.com/MewPlus/EverythingGlass/releases/latest) · [Everything 官网](https://www.voidtools.com/downloads/)

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/dark.png">
  <img src="docs/light.png" alt="EverythingGlass 胶囊形搜索框" width="542">
</picture>

EverythingGlass 是独立开发的第三方搜索浮窗。它通过 [Everything 本机 IPC](https://www.voidtools.com/support/everything/sdk/ipc/) 查询已有索引，保留原版窗口。扩展不另建索引，也不向网络发送搜索词。

## 开始使用

1. 在 **Windows 11 x64** 上安装或解压 [Everything 1.4 完整版](https://www.voidtools.com/downloads/)。已有可用的默认实例可以跳过这一步。
2. 下载上方的便携包，解压到自己可写的文件夹，双击 `EverythingGlass.exe`。扩展不要求管理员权限，也不会自动安装 Everything 或修改系统透明效果。
3. 试试输入 `ext:pdf 研究计划`。上下键选择结果，按 **Ctrl + Enter** 在资源管理器中定位文件。

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/results-dark.png">
  <img src="docs/results.png" width="542" alt="搜索研究计划后列出文件名、目录和修改时间，第一项已选中">
</picture>

图中使用示例文件和渐变背景演示两种主题。浮窗按修改时间从新到旧显示最多 150 项。长目录优先显示最后两层，悬停可看完整路径。点击左下角的结果数或按 Ctrl + E 在原版查看全部结果。

右下角依次为复制路径、在资源管理器中定位和打开。输入框为空时，右侧窗口图标可直接打开 Everything。

## 键盘操作

| 快捷键 | 操作 |
| --- | --- |
| Ctrl + Shift + F | 呼出或收起浮窗 |
| ↑ / ↓、Page Up / Page Down | 逐项选择或翻页 |
| Enter / 双击 | 打开选中项 |
| Ctrl + Enter | 在资源管理器中定位 |
| Ctrl + C | 复制完整路径。若选中了搜索词，优先复制所选文字 |
| Ctrl + E | 在 Everything 原版窗口查看全部结果 |
| Ctrl + , | 打开外观与选项，也可点击左侧放大镜 |
| Esc | 收起并清空这次查询 |

**快捷键冲突**　Ctrl + Shift + F 是全局快捷键，会优先于部分编辑器的查找命令。要恢复编辑器快捷键，点击放大镜，选择「退出浮窗」。若另一款程序已注册同一热键，直接启动本程序会提示冲突。

## 按需启动与托盘图标

从 v0.1.1 起，唤起浮窗时会检测 Everything 默认实例。若尚未运行，浮窗立即使用 [`-startup`](https://www.voidtools.com/support/everything/command_line_options/) 在后台启动它，无需先输入。等待索引时可以继续打字，就绪后自动执行最后的查询。重复唤起会复用正在启动的实例。超过 30 秒仍未就绪时，请检查系统授权提示或重新唤起。

- **便携版**可在 `EverythingGlass.exe` 旁创建 UTF-8 文本文件 `everything-path.txt`，只写一行本地完整路径，例如 `D:\Tools\Everything\Everything.exe`。不要加参数。若指定的路径失效，请更新或删除该文件。
- 没有路径文件时，扩展先检查 Windows 系统级启动项中名为 Everything 的标准路径，再检查 Program Files 和 Program Files (x86) 下的 Everything 目录。仅支持本地盘符下名为 `Everything.exe` 的程序。
- **隐藏托盘图标**。扩展不创建通知区图标。按 Ctrl + E 打开原版，在「工具 → 选项 → 界面」中取消「显示托盘图标」，保留「在后台运行」。此项由 Everything 管理，扩展不会改写其配置。
- 如需仅在搜索时运行 Everything，可单独关闭原版的开机启动，并保留扩展的 `--background` 登录启动项。关闭浮窗后，已启动的 Everything 会继续在后台运行。

## 外观与后台运行

- 默认跟随 Windows 应用主题。可单独选浅色或深色，偏好写入程序旁的 `appearance.txt`。玻璃效果取决于系统合成器和透明效果设置。
- 登录自启为可选项。按 Win + R，输入 `shell:startup`，将程序的**快捷方式**放入该目录。在快捷方式的目标路径后追加空格和 `--background` 即可静默启动。
- 要卸载，先退出浮窗，再删除自建的启动快捷方式及解压目录。也可运行 `EverythingGlass.exe --quit` 退出。无需删除 Everything 或其索引。

## 兼容性与排查

本版本在 Windows 11 x64、Everything 1.4.1.1030 完整版上验证。仅连接默认 IPC 实例。若提示未连接，请检查 Everything 主程序是否运行、IPC 是否可用。仅运行 Everything 服务不足以完成查询。Lite 版、命名实例和 1.5 测试版不在本次验证范围内。

「打开原版」优先读取运行实例的位置，找不到时使用上述启动路径。网络共享等非盘符路径请通过原版窗口打开。

## 从源码构建

在 Windows 11 x64 的 64 位 PowerShell 中运行。构建脚本使用系统自带的 .NET Framework 4.8 编译器、WPF 和 WinRT 元数据，无需 NuGet 依赖。

```powershell
.\build.ps1         # 生成 bin\EverythingGlass.exe
.\build.ps1 -Test   # 检查 IPC 报文、引号处理、浮窗加载和主题
.\build.ps1 -Live   # 另向正在运行的 Everything 查询其自身路径
.\build.ps1 -Cold   # 仅在默认实例已退出时使用，实际启动后台实例并验证查询
```

测试不会注册全局快捷键、模拟输入或打开搜索结果。冷启动测试会让 Everything 保持后台运行。发布包未做代码签名，可将 `Get-FileHash .\EverythingGlass-win-x64.zip` 的 SHA-256 与同一 Release 的 `SHA256SUMS.txt` 对照。

## 许可

EverythingGlass 采用 [MIT 许可证](LICENSE)。本项目与 voidtools 无隶属关系，发布包不含 Everything 安装程序、索引或 SDK。Everything 由 voidtools 发布，适用其[官方许可条款](https://www.voidtools.com/License.txt)。
