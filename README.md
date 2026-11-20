# CoreWatch 3.0.0

Windows 11 x64 单文件桌面资源看板：CPU、内存、磁盘读写、网络和 GPU 使用率，五个猫娘场景、自动贴边、可配置快捷工具。

3.0.0 按用户要求更新版本号并重新构建，功能沿用已确认的 2.23.0 基线。开发主目录为 **`D:\codex\CoreWatch`**，后续开发交给 [开发者](codex://threads/01a1f81e-314e-71f1-abb8-d9244d1b7382)。先读 `AGENTS.md` 和 `HANDOFF.md`，以当前源码为准。

## 快速开始

需要 Windows 11 x64、PowerShell 5.1 或 7，以及系统 .NET Framework 4.x 编译器 `%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe`。不依赖 dotnet SDK、NuGet、Node.js、Python 或联网；源码兼容系统旧 C# 编译器。

```powershell
Set-Location 'D:\codex\CoreWatch'
.\build.ps1
# 按改动选择套件，不默认全量运行：
.\test.ps1 -Name QuickToolConfigurationTests
.\package.ps1
```

源码包解压到其他位置后，直接在包含本 README 的根目录执行脚本即可。再次构建前应退出本输出路径下正在运行的程序。

## 当前目录

| 路径 | 用途 |
| --- | --- |
| `src/` | 当前 C# 实现，架构说明见 HANDOFF.md |
| `assets/` | 当前必需 21 项资源：程序图标、五套场景背景/动作图、十张工具 PNG |
| `tests/` | 六个可单独运行的 C# 检查入口 |
| `tools/project.ps1` | 系统编译参数及显式资源清单，构建和测试共用 |
| `app.manifest` | 系统兼容、权限与 DPI 声明 |
| `build.ps1` | 生成 `outputs\CoreWatch.exe` |
| `test.ps1` | 编译和运行指定套件，临时文件只放 `work\tests` |
| `package.ps1` | 生成 `outputs\CoreWatch-source-3.0.0.zip` |
| `AGENTS.md` | 必须遵循的开发与验证约定 |
| `HANDOFF.md` | 当前功能、设计决策、兼容规则、交接事项 |
| `使用说明.md` | 面向使用者的操作说明 |
| `docs/ICONS.md` | 当前十个图标及配置/资源标识 |
| `docs/RELEASE-3.0.0.md` | 当前版本变更和实际验证 |
| `docs/RELEASE-2.23.0.md` | 已确认基线的变更和历史验证 |
| `docs/BASELINE-2.23.0.json` | 已确认版本代码、素材、构建脚本和 EXE 的 SHA256 基线 |
| `outputs/` | 只保留当前 EXE 和源码包 |
| `work/` | 当前为空，供后续局部检查使用 |
| `archive/` | 本地历史资料，详见其 README；不参与构建或源码打包 |

资源内嵌 EXE，不需要桌面原图目录。源码包排除归档、临时文件、旧程序和个人设置。

## 验证范围

```powershell
.\test.ps1 -Name UnifiedSettingsTests,SettingsPersistenceTests
# 只有明确需要完整回归时才使用：
.\test.ps1 -All
```

| 套件 | 覆盖 | 最近记录断言数 |
| --- | --- | ---: |
| QuickToolConfigurationTests | 工具配置、图标资源/缓存/迁移、2×5 选择网格、设置布局 | 135 |
| UnifiedSettingsTests | 四个设置页、保存/取消、独立面板字体与托盘入口 | 25 |
| SettingsPersistenceTests | JSON、字体、非法值回退、位置恢复 | 28 |
| BeachAnimationTests | 海滩/雪地/花园时间线、布局与运行状态 | 86 |
| QuietScenesTests | 池塘/星空时间线、绘制和隐藏采样 | 25 |
| EdgeAutoHideTests | 贴边状态与恢复位置 | 23 |

3.0.0 仅更新版本声明，验证范围为构建、EXE 版本/内嵌资源及源码包内容检查，未重跑功能测试。2.23.0 实际运行了工具配置 135 项、统一设置 25 项，共 160 项；其余为此前相关版本的记录，不代表 3.0.0 重新运行。

## 用户文件与运行

- 配置：`%LOCALAPPDATA%\CoreWatch\settings.json`；本机为 `C:\Users\zuoch\AppData\Local\CoreWatch\settings.json`。
- 自定义图标：配置目录的 `icons`，使用托管 PNG 和相对路径。
- PowerShell 工作目录：`%USERPROFILE%\CoreWatch`，仅点击工具时按需创建，**不是源码目录**。
- 不写监控日志或历史数据；不在监控采样、动画帧中保存设置。
- 默认每秒采样，隐藏后继续采样、暂停动画。托盘统一管理设置、隐藏/显示和退出。
- 主面板字体独立配置，默认微软雅黑 UI 加粗；设置窗口保持 Noto Sans SC。
- 当前 EXE 和源码包均在本项目 outputs。旧会话输出目录只作为先前下载/启动入口，不是开发目录。

分享源码不带个人配置。迁移自己的快捷工具时另行复制 `settings.json` 和同目录 `icons`。
