# CountdownWidget 首次开源发布设计

## 目的

把现有的 Windows 桌面倒计时组件整理成一个适合公开分享、可以复现构建、普通用户也能直接下载运行的 GitHub 项目。这个仓库既展示源码，也通过 GitHub Releases 提供成品，作为用户的第一个公开分享项目。

## 已有材料

- 当前有效源码为单文件 C# WinForms 程序 `CountdownWidget.cs`，三份现有副本的 SHA-256 一致。
- 当前程序使用 Windows Forms、System.Drawing 和少量 Win32/DWM API，无第三方运行库或网络服务。
- 已有 `countdown.ico` 和可运行的 `CountdownWidget.exe`。
- 静态检查未发现密码、令牌、API 密钥、用户名、本机绝对路径或网络地址。
- 现有 EXE 未写入正式的产品名、作者、说明和版本元数据。
- 本机有 .NET Framework 4.8 的 C# 编译器，但没有 `dotnet`、`msbuild` 或 GitHub CLI。

## 目标

- 创建公开仓库 `CountdownWidget`。
- 保留程序轻量、单文件核心源码、无第三方依赖的特点。
- 提供中英双语 README，说明功能、输入格式、使用方法、配置位置、构建方法和限制。
- 提供可复现的 PowerShell 构建脚本。
- 加入正式程序集元数据并生成 `v1.0.0`。
- 通过 GitHub Release 提供可直接下载的 Windows 压缩包与 SHA-256 校验值。
- 提供真实的组件运行截图，不把聊天截图作为产品截图。
- 在公开前完成隐私检查、构建验证和基本功能冒烟测试。

## 非目标

- 本次不制作 MSI/安装向导。
- 不加入自动更新、遥测、联网、云同步或用户账户。
- 不重写为 WPF、WinUI 或跨平台框架。
- 不改变现有倒计时交互和功能逻辑，除发布所需的元数据外不做功能升级。
- 不把用户的本地配置文件、快捷方式或聊天记录放进仓库。

## 不可接受的结果

- 仓库或 Release 泄露本机用户名、绝对路径、令牌或私人记录。
- 只有无法复现的二进制，没有对应源码和构建说明。
- 将未经验证的旧 EXE 直接标记为正式 `v1.0.0`。
- 为绕过 Windows SmartScreen 而使用不透明或不安全的手段。
- 发布后仓库结构和用户指定的本地仓库目录不一致。

## 方案比较

### 方案 A：只发布源码

工作量最小，也最透明，但普通用户必须自己编译，不能满足“下载即用”的分享目标。

### 方案 B：源码仓库 + GitHub Releases（采用）

仓库保存源码、图标、文档和构建脚本；Release 保存经过验证的成品压缩包。兼顾开发者阅读和普通用户使用，适合作为第一个公开项目。

### 方案 C：源码 + 安装程序

用户体验最完整，但会引入安装、卸载、升级、签名和误报处理等额外维护面。本次项目规模不需要。

## 仓库结构

```text
CountdownWidget/
├── src/
│   ├── CountdownWidget.cs
│   └── AssemblyInfo.cs
├── assets/
│   ├── countdown-icon.png
│   ├── countdown.ico
│   └── screenshot.png
├── docs/
│   └── superpowers/
│       ├── specs/2026-12-14-countdown-widget-release-design.md
│       └── plans/2026-12-14-countdown-widget-release.md
├── release/
│   └── README.txt
├── tests/
│   ├── Verify-Source.ps1
│   ├── Verify-Icon.ps1
│   └── Verify-Build.ps1
├── build.ps1
├── package.ps1
├── README.md
├── LICENSE
└── .gitignore
```

构建产生的 `dist/` 不提交到 Git；成品只作为 Release 资产上传。核心源码继续保持 UTF-8 BOM，避免中文注释乱码。

## 构建与版本

- 目标运行环境：Windows 10/11，.NET Framework 4.8。
- `build.ps1` 查找系统自带的 .NET Framework 4.8 `csc.exe`，使用 `winexe`、AnyCPU、Release 优化和现有图标编译。
- `package.ps1` 只构建一次，并把同一份 EXE 写入 `dist/` 和 Release ZIP，同时生成 SHA-256 校验文件。
- `AssemblyInfo.cs` 写入产品名、说明、版权和 `1.0.0.0` 版本。
- 输出为 `dist/CountdownWidget.exe`。
- Release 标签与标题为 `v1.0.0`。
- 发布包命名为 `CountdownWidget-v1.0.0-windows.zip`，包含 EXE、LICENSE 和简短使用说明。
- 同时生成 `SHA256SUMS.txt`。

## 文档与展示

README 先中文、后英文，包含：

- 一句话定位：轻量、置顶可选、托盘驻留的 Windows 桌面倒计时组件。
- 功能列表：绝对时间、相对时长、跨日处理、进度条、托盘菜单、透明度、位置记忆、今日基准。
- 支持的输入示例：`1903`、`18:30`、`45m`、`90s`、`2h` 和完整日期时间。
- 下载与运行步骤。
- 配置文件位于 `%LOCALAPPDATA%\CountdownWidget\`。
- 从源码构建的 PowerShell 命令。
- Windows 平台限制及未签名 EXE 可能出现 SmartScreen 提示的透明说明。
- MIT 许可证说明。

产品截图应由实际运行的 `v1.0.0` 程序生成，画面不包含用户名、桌面私人文件或通知内容。

新图标采用原创的极简倒计时表盘：深色圆角方形底、蓝色环形进度、白色时针/分针，不使用文字、商标或第三方素材。图形需在 16×16 托盘尺寸仍可辨识，并导出包含常用 Windows 尺寸的多分辨率 ICO；仓库同时保留 PNG 源图，按项目 MIT License 公开。

## 许可证与公开身份

- 正式实施的前提是用户确认其有权以 MIT 许可证公开源码和图标；如图标授权不明确，则先替换为可明确授权的新图标。
- 使用 MIT License。
- 版权年份为 2026。
- 仓库归属当前已登录账户 `George-hcc-design`，MIT 版权人与程序集公司/作者信息使用 `George-hcc-design`；不额外公开真实姓名、邮箱或本机用户名。
- 仓库为 Public。
- 推荐仓库描述：`A lightweight desktop countdown widget for Windows. / 轻量 Windows 桌面倒计时组件。`

## 验证

- 对公开文件再次执行敏感信息扫描。
- 从仓库内容运行 `build.ps1`，不得依赖安装目录中的旧 EXE。
- 核对 EXE 的文件版本、产品名、图标和 SHA-256。
- 在隔离的临时配置目录下启动程序，验证进程能正常启动并退出。
- 手动检查输入倒计时、托盘显示/退出、透明度和位置记忆等关键交互。
- 检查压缩包只含预期文件，并从压缩包解压后再次启动。
- 检查 README 链接、截图和构建命令。

## 发布流程

1. 在用户指定的 D 盘 GitHub 目录中创建并验证本地仓库内容。
2. 首次提交仅包含源码、资产、文档、构建脚本和设计文档，不包含 `dist/`。
3. 使用 GitHub 的浏览器授权流程建立命令行认证；不要求用户提供密码或粘贴访问令牌。
4. 在实际创建外部 Public 仓库前展示仓库名称、描述、许可证和将要公开的文件清单，请用户做最终确认。
5. 创建 GitHub 仓库、推送默认分支并检查网页内容。
6. 构建并创建 `v1.0.0` Release，上传 ZIP 和校验文件。
7. 下载或读取远端发布资产进行最终核验。

如需使用便携版 GitHub CLI，它只作为本地发布工具，不进入仓库；下载和授权动作在执行时单独向用户确认。

## 留给实施者的选择

- README 的具体措辞和截图排版可在不改变上述范围的前提下优化。
- 构建脚本可优先选择 64 位或 32 位 `csc.exe`，只要输出保持 AnyCPU 且验证通过。
- 发布压缩包内的简短使用说明可复用 README 的精简内容。
