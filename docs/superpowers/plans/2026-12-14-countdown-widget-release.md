# CountdownWidget 首次开源发布 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 把现有 Windows 倒计时组件整理成 `George-hcc-design/CountdownWidget` 公开仓库，并发布带可验证 Windows 成品的 `v1.0.0` GitHub Release。

**Architecture:** 当前工作区作为制作与验证仓库，保留单文件 WinForms 核心源码，增加独立程序集元数据、原创多尺寸图标、PowerShell 构建脚本、验证脚本和中英双语文档。通过临时 GitHub CLI 浏览器授权创建远端并发布，完成后把远端仓库克隆到用户指定的 D 盘 GitHub 目录，作为正式本地副本。

**Tech Stack:** C# WinForms、.NET Framework 4.8 `csc.exe`、PowerShell 5.1、System.Drawing/Pillow（图标导出）、Git、GitHub CLI、GitHub Releases

**Spec:** `docs/superpowers/specs/2026-12-14-countdown-widget-release-design.md`

## Global Constraints

- 目标平台固定为 Windows 10/11 与 .NET Framework 4.8；不引入第三方运行时依赖。
- 核心源码保持 UTF-8 BOM、中文注释和现有功能逻辑不变。
- 仓库名固定为 `CountdownWidget`，所有者固定为 `George-hcc-design`，可见性为 Public。
- 许可证固定为 MIT，年份 2026，版权人使用 `George-hcc-design`。
- 程序与 Release 版本固定为 `1.0.0.0` / `v1.0.0`。
- 不提交旧 EXE、`dist/`、本地配置、快捷方式、聊天记录、令牌或临时发布工具。
- 新图标必须原创：深色圆角底、蓝色环形进度、白色时针/分针，无文字或第三方素材。
- GitHub 仓库创建和 Release 发布是外部写操作，必须在动作发生前向用户展示精确目标并取得最终确认。

## File Structure

- `src/CountdownWidget.cs`：现有应用源码，只做原样迁移。
- `src/AssemblyInfo.cs`：产品名、说明、版本和版权元数据。
- `assets/countdown-icon.png`：原创图标的 1024×1024 可编辑源图。
- `assets/countdown.ico`：包含 16、24、32、48、64、128、256 像素条目的 Windows 图标。
- `assets/screenshot.png`：从最终构建成品截取的隐私安全产品截图。
- `build.ps1`：定位 .NET Framework 4.8 编译器并输出 `dist/CountdownWidget.exe`。
- `package.ps1`：一次构建并生成与 `dist/CountdownWidget.exe` 字节一致的 Release ZIP 和 SHA-256 校验文件。
- `release/README.txt`：随 Release ZIP 发布的中英双语快速使用说明。
- `tests/Verify-Source.ps1`：验证源码编码、敏感信息、许可证和预期文件边界。
- `tests/Verify-Icon.ps1`：验证 PNG 和多分辨率 ICO 的结构与尺寸。
- `tests/Verify-Build.ps1`：从干净输出目录构建并验证 EXE 元数据、图标、启动和包内容。
- `README.md`：中文在前、英文在后的项目介绍和使用/构建说明。
- `LICENSE`：MIT License。
- `.gitignore`：排除构建、临时、日志、工具和本地配置。
- `docs/superpowers/specs/2026-12-14-countdown-widget-release-design.md`：批准的发布设计。
- `docs/superpowers/plans/2026-12-14-countdown-widget-release.md`：本实施计划。

## Review Focus

- 源码含中文且必须保留 UTF-8 BOM：`Verify-Source.ps1` 必须检查 BOM，并由 `Verify-Build.ps1` 从仓库源码成功编译。
- 仓库路径可能包含空格：构建验证必须在带空格的临时副本中执行且成功。
- 系统找不到 .NET Framework 4.8 编译器：`build.ps1` 必须以非零状态退出并给出可操作错误信息。
- 16×16 托盘图标容易不可辨识：`Verify-Icon.ps1` 检查尺寸条目，并要求人工查看 16×16 渲染。
- 发布包可能混入隐私文件或旧二进制：验证脚本必须按允许清单检查 ZIP 内容并扫描绝对路径、用户名、密钥模式。

---

### Task 1: 建立公开仓库基线与源码边界

**Files:**
- Create: `.gitignore`
- Create: `LICENSE`
- Create: `src/CountdownWidget.cs`
- Create: `src/AssemblyInfo.cs`
- Create: `tests/Verify-Source.ps1`
- Modify: `docs/superpowers/specs/2026-12-14-countdown-widget-release-design.md`
- Modify: `docs/superpowers/plans/2026-12-14-countdown-widget-release.md`

**Interfaces:**
- Consumes: 本机现有的私有源码副本；迁移后 SHA-256 应与已检查副本一致。
- Produces: `src/CountdownWidget.cs`、程序集版本 `1.0.0.0`、产品名 `CountdownWidget`、版权人 `George-hcc-design`，供构建与文档任务使用。

- [ ] **Step 1: 写入会失败的源码边界验证**

在 `tests/Verify-Source.ps1` 定义 `Assert-True([bool]$Condition, [string]$Message)`，检查：两个源码文件存在；`CountdownWidget.cs` 以 `EF BB BF` 开头；仓库跟踪候选文件中不存在本机用户绝对路径、私有聊天目录标记、密码/令牌/API key 模式；LICENSE 包含 `MIT License`、`2026` 和 `George-hcc-design`；`src` 不含 EXE。

- [ ] **Step 2: 运行验证并确认失败**

Run: `powershell -NoProfile -ExecutionPolicy Bypass -File tests\Verify-Source.ps1`

Expected: 非零退出，报告缺失的源码或 LICENSE。

- [ ] **Step 3: 原样迁移核心源码并创建元数据**

复制源文件时保持字节内容不变；在 `src/AssemblyInfo.cs` 使用 `System.Reflection` 声明：Title/Product=`CountdownWidget`、Description=`A lightweight desktop countdown widget for Windows`、Company/Copyright=`George-hcc-design`、AssemblyVersion/FileVersion=`1.0.0.0`。

- [ ] **Step 4: 创建 MIT LICENSE 与精确忽略规则**

`.gitignore` 至少排除 `dist/`、`.codex_work/`、`*.log`、`codex.exe_*.log`、`*.user`、`*.suo`、`bin/`、`obj/` 和本地配置文件 `pos.ini`、`day.ini`、`opacity.ini`。

- [ ] **Step 5: 运行源码边界验证**

Run: `powershell -NoProfile -ExecutionPolicy Bypass -File tests\Verify-Source.ps1`

Expected: `PASS: source and repository boundary checks`。

- [ ] **Step 6: 配置提交身份并提交基线**

使用 GitHub 官方公开用户资料中已核对的 numeric user id `368762109`，将本仓库本地 `user.name` 设为 `George-hcc-design`，`user.email` 设为 `368762109+George-hcc-design@users.noreply.github.com`；只暂存本任务文件与已批准的设计/计划，不暂存无关日志。

Run: `git add -- .gitignore LICENSE src tests/Verify-Source.ps1 docs/superpowers/specs/2026-12-14-countdown-widget-release-design.md docs/superpowers/plans/2026-12-14-countdown-widget-release.md; git commit -m "chore: establish open source project baseline"`

Expected: 首个提交成功，`git status --short` 只显示被忽略或无关的工作区内容。

### Task 2: 制作并验证原创图标

**Files:**
- Create: `assets/countdown-icon.png`
- Create: `assets/countdown.ico`
- Create: `tests/Verify-Icon.ps1`

**Interfaces:**
- Consumes: 设计中固定的深色圆角方形、蓝色环形进度、白色时针/分针视觉要求。
- Produces: 1024×1024 PNG 和含 16/24/32/48/64/128/256 尺寸的 ICO，供 `build.ps1` 使用。

- [ ] **Step 1: 写入会失败的图标结构验证**

`tests/Verify-Icon.ps1` 检查 PNG 为 1024×1024、alpha 通道有效；解析 ICO 目录并断言尺寸集合完整、每个条目宽高相等、256 条目按 ICO 的 0 值尺寸规则处理。

- [ ] **Step 2: 运行验证并确认失败**

Run: `powershell -NoProfile -ExecutionPolicy Bypass -File tests\Verify-Icon.ps1`

Expected: 非零退出，报告图标资产缺失。

- [ ] **Step 3: 使用 imagegen 生成原创 PNG**

按设计生成无文字、无商标、纯图形、中心对称且小尺寸轮廓清晰的 1024×1024 PNG；人工检查其没有第三方标志或多余文字。

- [ ] **Step 4: 导出多尺寸 ICO**

使用 Pillow 从 PNG 生成 `assets/countdown.ico`，包含精确尺寸 `[16,24,32,48,64,128,256]`，不得复用旧 `countdown.ico`。

- [ ] **Step 5: 验证结构与小尺寸可读性**

Run: `powershell -NoProfile -ExecutionPolicy Bypass -File tests\Verify-Icon.ps1`

Expected: `PASS: icon assets and ICO frames`；另将 16×16 与 32×32 渲染放大检查，表盘、蓝环和白色指针仍可区分。

- [ ] **Step 6: 提交图标资产**

Run: `git add -- assets/countdown-icon.png assets/countdown.ico tests/Verify-Icon.ps1; git commit -m "feat: add original countdown icon"`

### Task 3: 实现可复现构建与成品验证

**Files:**
- Create: `build.ps1`
- Create: `tests/Verify-Build.ps1`

**Interfaces:**
- Consumes: `src/CountdownWidget.cs`、`src/AssemblyInfo.cs`、`assets/countdown.ico`。
- Produces: `dist/CountdownWidget.exe`，目标为 AnyCPU Windows GUI 应用，程序集版本与文件版本均为 `1.0.0.0`。

- [ ] **Step 1: 写入会失败的构建验证**

`tests/Verify-Build.ps1` 清空 `dist`，调用 `build.ps1`，断言 EXE 存在；通过 `VersionInfo` 检查 ProductName、FileDescription、CompanyName、FileVersion；通过 `AssemblyName` 检查版本与 MSIL；检查关联图标可提取；启动带 `2m` 参数的进程，等待主窗口出现后正常关闭；复制仓库到名称含空格的临时目录再构建一次。

- [ ] **Step 2: 运行验证并确认失败**

Run: `powershell -NoProfile -ExecutionPolicy Bypass -File tests\Verify-Build.ps1`

Expected: 非零退出，报告 `build.ps1` 缺失。

- [ ] **Step 3: 实现 `build.ps1`**

参数接口：`param([string]$OutputDirectory = (Join-Path $PSScriptRoot 'dist'), [string]$CompilerPath)`。未指定编译器时依次寻找 `Framework64\v4.0.30319\csc.exe` 和 `Framework\v4.0.30319\csc.exe`；找不到时输出明确安装/启用 .NET Framework 4.8 的提示并退出非零。编译参数固定为 `/target:winexe /optimize+ /platform:anycpu /win32icon:<icon> /reference:System.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll`。

- [ ] **Step 4: 运行构建验证**

Run: `powershell -NoProfile -ExecutionPolicy Bypass -File tests\Verify-Build.ps1`

Expected: `PASS: clean build, metadata, icon, launch, and spaced-path build`。

- [ ] **Step 5: 验证缺失编译器的失败路径**

Run: `powershell -NoProfile -ExecutionPolicy Bypass -File build.ps1 -CompilerPath "$env:TEMP\missing-csc.exe"`

Expected: 非零退出，错误明确包含 `C# compiler not found`，且不产生 EXE。

- [ ] **Step 6: 提交构建链**

Run: `git add -- build.ps1 tests/Verify-Build.ps1; git commit -m "build: add reproducible Windows build"`

### Task 4: 编写中英双语文档与真实截图

**Files:**
- Create: `README.md`
- Create: `assets/screenshot.png`
- Modify: `tests/Verify-Source.ps1`

**Interfaces:**
- Consumes: 最终 EXE、版本、输入格式、配置路径和原创图标。
- Produces: GitHub 首页内容与真实、无隐私信息的组件截图。

- [ ] **Step 1: 扩展验证以覆盖 README 与截图**

增加断言：README 同时包含中文和英文标题、`v1.0.0` 下载链接占位所需的最终 URL、输入示例 `1903`/`18:30`/`45m`/`90s`/`2h`、`%LOCALAPPDATA%\CountdownWidget`、`build.ps1`、MIT、SmartScreen 说明；截图为 PNG 且不为空。

- [ ] **Step 2: 运行验证并确认失败**

Run: `powershell -NoProfile -ExecutionPolicy Bypass -File tests\Verify-Source.ps1`

Expected: 非零退出，报告 README 或截图缺失。

- [ ] **Step 3: 从最终构建生成产品截图**

启动 `dist/CountdownWidget.exe 2m`，把窗口置于干净纯色背景，只截取组件窗口；截图不得包含用户名、桌面文件、通知、任务栏或其他应用。

- [ ] **Step 4: 编写 README**

中文在前、英文在后；包含项目定位、功能、截图、下载、输入格式、托盘与透明度、配置文件、源码构建、系统要求、未签名 SmartScreen 说明、许可证。Release URL 固定使用 `https://github.com/George-hcc-design/CountdownWidget/releases/latest`。

- [ ] **Step 5: 运行文档与隐私验证**

Run: `powershell -NoProfile -ExecutionPolicy Bypass -File tests\Verify-Source.ps1`

Expected: `PASS: source and repository boundary checks`；人工查看截图确认无隐私内容。

- [ ] **Step 6: 提交文档**

Run: `git add -- README.md assets/screenshot.png tests/Verify-Source.ps1; git commit -m "docs: add bilingual project guide"`

### Task 5: 生成并验证 v1.0.0 发布包

**Files:**
- Create: `package.ps1`
- Create: `release/README.txt`
- Create (ignored): `dist/CountdownWidget.exe`
- Create (ignored): `dist/README.txt`
- Create (ignored): `dist/CountdownWidget-v1.0.0-windows.zip`
- Create (ignored): `dist/SHA256SUMS.txt`
- Modify: `tests/Verify-Build.ps1`
- Modify: `tests/Verify-Source.ps1`

**Interfaces:**
- Consumes: Task 3 的 EXE、根目录 LICENSE、README 中的最小使用说明。
- Produces: Release 资产 `CountdownWidget-v1.0.0-windows.zip` 和 `SHA256SUMS.txt`。

- [ ] **Step 1: 扩展发布包验证并确认失败**

验证 ZIP 精确包含 `CountdownWidget.exe`、`LICENSE`、`README.txt`；不含源码之外的绝对路径、配置、日志或临时文件；`SHA256SUMS.txt` 中 ZIP 的哈希与重新计算值一致；解压后的 EXE 元数据与 Task 3 一致。

Run: `powershell -NoProfile -ExecutionPolicy Bypass -File tests\Verify-Build.ps1 -VerifyPackage`

Expected: 非零退出，报告发布包缺失。

- [ ] **Step 2: 生成干净发布包**

运行 `package.ps1`，在安全的临时目录中只构建一次；把同一份 EXE 复制到 `dist/` 和新的临时打包目录，并加入 LICENSE 与受版本控制的双语 `release/README.txt`；使用 `Compress-Archive` 生成固定文件名 ZIP；计算 SHA-256 并写入 `dist/SHA256SUMS.txt`。

- [ ] **Step 3: 运行完整包验证**

Run: `powershell -NoProfile -ExecutionPolicy Bypass -File tests\Verify-Build.ps1 -VerifyPackage`

Expected: `PASS: build and release package`。

- [ ] **Step 4: 运行全套验证并检查 Git 状态**

Run: `powershell -NoProfile -ExecutionPolicy Bypass -File tests\Verify-Source.ps1; powershell -NoProfile -ExecutionPolicy Bypass -File tests\Verify-Icon.ps1; powershell -NoProfile -ExecutionPolicy Bypass -File tests\Verify-Build.ps1 -VerifyPackage; git status --short`

Expected: 三套验证全通过；`dist/` 不出现在 Git 状态中。

- [ ] **Step 5: 提交验证更新**

Run: `git add -- tests/Verify-Build.ps1; git commit -m "test: verify release package contents"`

### Task 6: 创建 GitHub 仓库、发布 Release 并建立 D 盘副本

**Files:**
- Create (temporary, ignored): `.codex_work/gh/`
- Create (temporary, ignored): `.codex_work/release-notes-v1.0.0.md`
- External create: `https://github.com/George-hcc-design/CountdownWidget`
- External create: GitHub Release `v1.0.0`
- Local create: 用户指定的 D 盘 GitHub 目录中的 `CountdownWidget` 子目录

**Interfaces:**
- Consumes: 干净的 `main` 分支、发布 ZIP 与 `SHA256SUMS.txt`。
- Produces: 公开仓库、公开 Release、与远端一致的 D 盘本地克隆。

- [ ] **Step 1: 展示最终公开清单并取得动作时确认**

向用户展示：账户 `George-hcc-design`、仓库 `CountdownWidget`、Public、MIT、描述、将推送的跟踪文件、Release 标签 `v1.0.0`、两个发布资产。未收到明确确认前不得创建远端或上传。

- [ ] **Step 2: 准备官方便携版 GitHub CLI**

从 GitHub CLI 官方 Release 下载 Windows x64 便携包到 `.codex_work/gh/`，验证来源、校验和与 `gh --version`；不得把工具加入 Git。

- [ ] **Step 3: 使用浏览器设备流程做临时认证**

运行 `gh auth login --hostname github.com --git-protocol https --web`，由用户在已登录浏览器中确认设备授权；验证 `gh auth status` 的账户精确为 `George-hcc-design`。不得读取浏览器 cookie 或要求用户发送密码/令牌。

- [ ] **Step 4: 完成 Git 历史与默认分支**

若计划文档在执行中更新，先提交这些更新；运行 `git branch -M main`，确认 `git status --short` 干净且 `git ls-files` 只含公开清单。

- [ ] **Step 5: 创建并推送公开仓库**

Run: `gh repo create George-hcc-design/CountdownWidget --public --source . --remote origin --push --description "A lightweight desktop countdown widget for Windows. / 轻量 Windows 桌面倒计时组件。"`

Expected: 远端 URL 精确为 `https://github.com/George-hcc-design/CountdownWidget`，默认分支 `main`，README、LICENSE、源码、图标、截图、构建和测试文件可见。

- [ ] **Step 6: 创建 v1.0.0 Release**

编写双语发布说明，说明 Windows 10/11、.NET Framework 4.8、输入示例和未签名 SmartScreen 提示。

Run: `git tag -a v1.0.0 -m "CountdownWidget v1.0.0"; git push origin v1.0.0`

Expected: 远端标签 `v1.0.0` 指向已验证的 `main` 提交。

Run: `gh release create v1.0.0 dist/CountdownWidget-v1.0.0-windows.zip dist/SHA256SUMS.txt --repo George-hcc-design/CountdownWidget --title "CountdownWidget v1.0.0" --notes-file .codex_work/release-notes-v1.0.0.md --verify-tag`

Expected: Release Published，两个资产名称和大小正确。

- [ ] **Step 7: 远端回读验证**

Run: `gh repo view George-hcc-design/CountdownWidget --json nameWithOwner,visibility,defaultBranchRef,url; gh release view v1.0.0 --repo George-hcc-design/CountdownWidget --json tagName,isDraft,isPrerelease,url,assets`

Expected: `PUBLIC`、`main`、`v1.0.0`、非草稿、非预发布、两个资产均存在；从远端下载 ZIP 后重新核对 SHA-256。

- [ ] **Step 8: 克隆正式 D 盘副本**

先确认用户指定的 D 盘目标目录中不存在 `CountdownWidget` 子目录；存在时停止并请用户决定，不覆盖。随后从公开远端克隆到该位置，并运行三套验证（Release 包验证可使用已下载资产）。

- [ ] **Step 9: 清理临时认证并打开交付页面**

运行 `gh auth logout --hostname github.com --user George-hcc-design` 清除本次临时授权；确认 `.codex_work/` 未被跟踪。将 GitHub 仓库和 Release 页面在浏览器中打开给用户。
