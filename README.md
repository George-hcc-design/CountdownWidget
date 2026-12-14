# 倒计时桌面组件

一个轻量、常驻桌面的 Windows 倒计时小组件。输入目标时间或时长并按回车，即可开始倒计时；窗口支持拖动、托盘唤回和三档透明度。

<p align="center">
  <img src="assets/countdown-icon.png" width="128" alt="倒计时桌面组件图标">
</p>

![倒计时桌面组件运行截图](assets/screenshot.png)

## 下载

[下载 v1.0.0 / Download v1.0.0](https://github.com/George-hcc-design/CountdownWidget/releases/latest)

下载 `CountdownWidget-v1.0.0-windows.zip`，解压后运行 `CountdownWidget.exe`。程序无需安装，不会写入注册表。

> 这是个人开源项目，发布文件未购买代码签名证书。Windows SmartScreen 可能显示“Windows 已保护你的电脑”；请确认文件来自本仓库的 Release 页面后，选择“更多信息”→“仍要运行”。

## 功能

- 无边框桌面倒计时，可拖动并记住上次位置
- 支持目标时刻、分钟数、秒、分钟和小时等输入
- 到时闪烁并播放系统提示音
- 关闭按钮隐藏到系统托盘；双击托盘图标可重新显示
- 托盘菜单可切换 100%、75%、50% 三档透明度
- 可修改或重置“今日基准”，让进度条连续反映当天进度
- 单实例运行，再次启动会唤回已有窗口

## 输入示例

| 输入 | 含义 |
| --- | --- |
| `1903` | 今天或明天 19:03 |
| `18:30` | 今天或明天 18:30 |
| `45m` | 45 分钟后 |
| `90s` | 90 秒后 |
| `2h` | 2 小时后 |
| `30` | 30 分钟后 |
| `2026-12-31 23:59` | 指定日期与时间 |

## 配置文件

窗口位置、今日基准和透明度保存在 `%LOCALAPPDATA%\CountdownWidget`。删除其中的 `pos.ini`、`day.ini` 或 `opacity.ini` 可分别重置对应设置。

## 从源码构建

系统需要 Windows 和 .NET Framework 4.8。仓库自带 `build.ps1`，它会优先使用 64 位 .NET Framework C# 编译器，并生成 AnyCPU 的单文件程序：

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
```

输出文件位于 `dist\CountdownWidget.exe`。构建脚本会嵌入本项目的原创图标。

生成可发布的 ZIP 和 SHA-256 校验文件：

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\package.ps1
```

## 许可证

源码采用 [MIT License](LICENSE) 开源。项目图标为本项目原创资产，并随仓库按相同许可证发布。

---

# Countdown Widget

A lightweight Windows desktop countdown widget. Enter a target time or duration and press Enter to start. The borderless window can be dragged, recalled from the system tray, and displayed at three opacity levels.

## Download

[Download v1.0.0](https://github.com/George-hcc-design/CountdownWidget/releases/latest)

Download `CountdownWidget-v1.0.0-windows.zip`, extract it, and run `CountdownWidget.exe`. No installer is required, and the application does not write to the Windows registry.

> This personal open-source release is not code-signed. Windows SmartScreen may display a warning. Confirm that the file came from this repository's Release page, then choose **More info** and **Run anyway**.

## Features

- Borderless, draggable countdown window that remembers its last position
- Target-time and duration inputs
- Flashing window and system sound when the countdown finishes
- Close-to-tray behavior; double-click the tray icon to restore the window
- 100%, 75%, and 50% opacity options from the tray menu
- Editable daily baseline for a continuous progress indicator
- Single-instance behavior that brings the existing window forward

## Input examples

| Input | Meaning |
| --- | --- |
| `1903` | 19:03 today or tomorrow |
| `18:30` | 18:30 today or tomorrow |
| `45m` | 45 minutes from now |
| `90s` | 90 seconds from now |
| `2h` | 2 hours from now |
| `30` | 30 minutes from now |
| `2026-12-31 23:59` | A specific date and time |

## Configuration

Window position, daily baseline, and opacity are stored in `%LOCALAPPDATA%\CountdownWidget`. Remove `pos.ini`, `day.ini`, or `opacity.ini` to reset the corresponding setting.

## Build from source

Windows and .NET Framework 4.8 are required. Run the included `build.ps1` script:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
```

The AnyCPU executable is written to `dist\CountdownWidget.exe` with the original project icon embedded.

To create the release ZIP and its SHA-256 checksum:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\package.ps1
```

## License

The source code and original project icon are available under the [MIT License](LICENSE).
