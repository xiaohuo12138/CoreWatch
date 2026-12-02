# CoreWatch

让桌面上的资源数据，配上一点生动的日常。

CoreWatch 是面向 **Windows 11 x64** 的单文件桌面资源看板，将 CPU、内存、磁盘、网络和 GPU 使用率集中呈现，搭配五个猫娘动画场景与可自定义的快捷工具。支持窗口置顶、背景透明度调节和自动贴边收起。

**本分支版本：3.1.1 灵动岛开发版** · C# / WinForms · .NET Framework 4.x · 单 EXE 交付

## 灵动岛开发版

在系统托盘打开「设置 → 常规设置」，将「显示模式」切换为「灵动岛」，点击保存即可启用。旧配置默认继续使用经典看板。

- 收起时为贴住屏幕顶部中央的黑色小缺口，上沿平直、下方圆角；逻辑尺寸 144×26，仅显示 `HH:mm` 时间，文字比监控数值小一档。
- 鼠标悬浮时轻微渐亮，离开淡出；点击按下轻压、松开平滑回弹，保持贴顶，不做大幅弹跳。反馈结束后停止高频刷新。
- 点击时间缺口平滑展开，显示原有五类资源指标、猫娘场景及快捷工具。鼠标移出立即开始收起；左上圆点可固定展开，右上箭头可主动收起。
- 形变结束后停止过渡计时器；收起或隐藏时暂停场景动画，监控继续按原间隔采样。设置窗口和托盘菜单操作期间暂停自动收起。
- 展开时保持顶部中心锚点；较小工作区整体缩放以容纳全部工具。切回经典看板时恢复原有位置、贴边和透明度偏好。
- 灵动岛采用黑色外壳；经典模式专用的自动贴边和背景透明度控件在岛模式下禁用，但原值保留。

本轮先完成监控与快捷工具的灵动岛交互；媒体、剪贴板、独立顶栏及全屏自动避让尚未加入。下方展示截图来自 3.0.0 经典看板，不代表灵动岛外观。

## 产品展示

### 五个动画场景

海滩休憩、雪地玩雪、花园追蝶、池塘垂钓、星空观星，可以在设置中随时切换。点击截图可查看原图。

| 海滩 · Beach | 雪地 · Snow | 花园 · Garden |
| --- | --- | --- |
| [![海滩场景：沙滩、躺椅与资源监控面板](docs/screenshots/scene-beach.png)](docs/screenshots/scene-beach.png) | [![雪地场景：滚雪球与资源监控面板](docs/screenshots/scene-snow.png)](docs/screenshots/scene-snow.png) | [![花园场景：花草、蝴蝶与资源监控面板](docs/screenshots/scene-garden.png)](docs/screenshots/scene-garden.png) |

| 池塘 · Pond | 星空 · Terrace |
| --- | --- |
| [![池塘场景：湖畔垂钓与资源监控面板](docs/screenshots/scene-pond.png)](docs/screenshots/scene-pond.png) | [![星空场景：望远镜、夜空与资源监控面板](docs/screenshots/scene-starry-sky.png)](docs/screenshots/scene-starry-sky.png) |

> 截图展示的是用户自定义配置，包含额外的工具、图标和字体。程序默认快捷工具为 PowerShell、WSL、计算器和资源管理器；默认面板字体为微软雅黑 UI 加粗。

### 设置界面

场景与窗口行为、快捷工具、面板文字均可独立调整。设置窗口还提供「配置文件」页，用于查看并打开实际配置目录。

| 常规设置 | 快捷工具 | 面板文字 |
| --- | --- | --- |
| [![常规设置：场景、刷新间隔、透明度、置顶与自动贴边](docs/screenshots/settings-general.png)](docs/screenshots/settings-general.png) | [![快捷工具设置：工具排序、目标类型与自定义图标](docs/screenshots/settings-quick-tools.png)](docs/screenshots/settings-quick-tools.png) | [![面板文字设置：字体、字号与加粗](docs/screenshots/settings-panel-text.png)](docs/screenshots/settings-panel-text.png) |

## 主要功能

| 功能 | 说明 |
| --- | --- |
| 资源监控 | CPU 使用率、内存占用、磁盘读写速度、网络下载/上传速度、GPU 使用率 |
| 五个场景 | 海滩、雪地、花园、池塘、星空，各有循环人物动作与互动 |
| 自动贴边 | 靠边后鼠标移出立即收起为 3 像素窄条，鼠标移入展开 |
| 窗口外观 | 支持置顶、0～100% 背景透明度，以及独立的面板字体、字号和加粗设置 |
| 快捷工具 | 每排四个，最多十二个；支持排序、清空、文件夹、网页、系统工具和 EXE |
| 图标定制 | 十个内置图标，也可选择自己的 PNG / ICO；保存后不依赖原图位置 |
| 托盘管理 | 从系统托盘打开设置、隐藏/显示面板或退出程序 |
| 单文件交付 | 场景和内置图标全部嵌入 EXE，无额外 DLL；不写监控日志或历史数据 |

默认每秒采样，也可调整为 2 / 3 / 5 秒。面板隐藏后继续更新资源数据，动画暂停，展开后接续播放。

## 开始使用

### 直接运行

已有构建好的 `CoreWatch.exe` 时，双击即可运行。运行环境为 Windows 11 x64 和系统 .NET Framework 4.x，无需另外安装 .NET SDK、NuGet 或其他第三方运行时。

1. 拖动面板普通区域，将它放到合适的位置。
2. 在系统托盘右键 CoreWatch 图标，选择「设置」。
3. 在「常规设置」中选择场景、刷新间隔、背景透明度、窗口置顶和自动贴边。
4. 在「快捷工具」中编辑工具，在「面板文字」中调整字体，点击「保存」统一生效。

所有设置页均先编辑草稿；取消或关闭设置窗口会放弃本次修改。设置窗口打开时暂停自动收起。面板右键不打开设置；已有实例运行时，可从系统托盘显示面板。

背景透明度 **0% 表示背景不透明，100% 表示背景完全透明**。面板基准字号支持 8～10.5pt，步长 0.5pt；调整面板字体不会改变设置窗口字体。

更多操作见 [使用说明](使用说明.md)。

### 从源码构建

仓库保存源码、运行素材和文档；`outputs/` 中的 EXE 与源码 ZIP 不纳入 Git。构建需要 Windows 11 x64、PowerShell 5.1 或 7，以及系统自带的 64 位 .NET Framework C# 编译器：

```text
%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
```

```powershell
git clone https://gitee.com/xiaohu_online/core-watch.git
Set-Location core-watch
.\build.ps1
.\outputs\CoreWatch.exe
```

构建输出为 `outputs\CoreWatch.exe`。项目不依赖 dotnet SDK、NuGet、Node.js 或 Python，构建无需联网。再次构建前，请先退出从该输出路径运行的程序。

生成源码包：

```powershell
.\package.ps1
```

当前输出为 `outputs\CoreWatch-source-3.1.1.zip`。源码包使用允许清单收录文件，排除归档、临时文件、旧程序和个人设置；解压后在工程根目录执行相同脚本即可构建。

## 配置与迁移

| 内容 | 位置与行为 |
| --- | --- |
| 用户设置 | `%LOCALAPPDATA%\CoreWatch\settings.json` |
| 自定义图标 | `%LOCALAPPDATA%\CoreWatch\icons`，随配置一起迁移 |
| PowerShell 工具工作目录 | `%USERPROFILE%\CoreWatch`，点击工具时按需创建 |
| WSL 工具工作目录 | 默认 Linux 发行版的用户主目录，需要本机已配置 WSL |

设置保存在用户目录，EXE 可放在其他位置。迁移自己的快捷工具时，请同时复制 `settings.json` 和同目录 `icons`；分享 EXE 或源码包不会携带个人设置。

## 开发与验证

项目沿用 `DesktopMonitor` 命名空间，使用系统旧版 C# 编译器。参与开发前请阅读 [开发约定](AGENTS.md) 和 [开发交接](HANDOFF.md)，按改动选择相关测试，不默认执行全量检查。

```powershell
# 示例：只运行与设置相关的套件
.\test.ps1 -Name UnifiedSettingsTests,SettingsPersistenceTests
```

| 套件 | 覆盖范围 |
| --- | --- |
| QuickToolConfigurationTests | 工具配置、图标、迁移及选择区布局 |
| UnifiedSettingsTests | 四个设置页、保存/取消、独立面板字体和托盘入口 |
| SettingsPersistenceTests | JSON、字体、非法值回退和位置恢复 |
| BeachAnimationTests | 海滩、雪地、花园时间线和运行状态 |
| QuietScenesTests | 池塘、星空时间线及隐藏采样 |
| EdgeAutoHideTests | 贴边状态和位置恢复 |
| DynamicIslandTests | 贴顶缺口、形变、固定、模式持久化及隐藏采样 |

测试使用 `work\tests` 中的隔离配置，不读写真实用户设置。3.0.0 仅更新版本声明，已检查构建、EXE 版本、21 项内嵌资源和源码包内容，未重跑功能测试。此前 2.23.0 的 160 项工具配置及统一设置检查为历史结果，详见 [2.23.0 发布说明](docs/RELEASE-2.23.0.md)。

### 工程目录

| 路径 | 用途 |
| --- | --- |
| `src/` | 当前 C# / WinForms 实现 |
| `assets/` | 21 项运行资源：程序图标、五套场景、十张工具图标 |
| `tests/` | 七个可单独运行的测试入口 |
| `tools/project.ps1` | 共用编译参数与显式资源清单 |
| `docs/screenshots/` | README 产品展示原图，仅供文档引用，不嵌入 EXE |
| `docs/` | 图标清单、发布说明和历史基线 |
| `outputs/` | 本地 EXE 与源码包，不纳入 Git |
| `work/` | 本地临时验证，不纳入 Git |
| `archive/` | 本地历史资料，不参与构建或源码打包，不纳入 Git |

## 版本说明

3.1.1 在 `feature/dynamic-island` 分支缩小时间缺口并增加细微交互动效，详见 [3.1.1 开发说明](docs/RELEASE-3.1.1.md)。初版说明保留在 [3.1.0 开发说明](docs/RELEASE-3.1.0.md)。

3.0.0 基于已确认的 2.23.0 功能发布，更新程序集版本和文件版本为 `3.0.0.0`。详见 [3.0.0 发布说明](docs/RELEASE-3.0.0.md)；内置工具图标及兼容映射见 [图标说明](docs/ICONS.md)。

## 赞赏支持

如果 CoreWatch 对你有帮助，欢迎自愿扫码打赏，支持后续开发与维护。感谢你的支持！

![微信赞赏码](docs/images/donation-qr.png)
