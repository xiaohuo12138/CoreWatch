# CoreWatch 开发交接

## 灵动岛交互优化 3.1.1

2026-12-02：用户要求尺寸和时间文字更小、增加细微顺滑的悬浮与点击反馈。收起态改为 144×26 逻辑像素，时间复用 `smallFont`，比监控数值小 1pt。`DynamicIsland` 增加独立的反馈计时器，悬浮 160ms 渐亮/淡出、按下 80ms 轻压、松开 160ms 回弹；左右各最多内缩 1.2px、底部最多 0.8px，仍紧贴顶部。反馈不改变窗口边界、不锁住工具；隐藏、切回经典和关闭时停止相关计时器。鼠标捕获丢失会释放按压状态。

本轮只运行 `DynamicIslandTests`，79 项通过，覆盖悬浮反向、松开回弹、静止停表、隐藏清理及原灵动岛行为；其他套件未重跑。详见 `docs/RELEASE-3.1.1.md`。

## 灵动岛开发分支 3.1.0

2026-12-02：`feature/dynamic-island` 新增可切换的灵动岛模式，主线稳定版仍为 3.0.0。收起外观按用户给图实现为屏幕顶部中央的 176×32 逻辑像素缺口，上沿平直、下方圆角，仅显示 HH:mm；不使用悬浮胶囊或 CPU/内存摘要。点击展开原监控、场景与工具，移出立即收起，支持临时固定展开。

新增 `DynamicIsland.cs` 管理形态、计时和绘制，`Overlay.cs` 继续负责采样和工具；`UserPreferences.DynamicIsland` 默认 false，老 JSON 和用户工具、字体保持兼容。岛模式保留经典位置和 AutoHide 偏好，不将岛的动画矩形写入位置配置。设置和菜单打开时暂停收起，隐藏仍采样，收起停止场景动画。小工作区按整体比例缩放，命中坐标同步还原。

本轮不包含媒体、剪贴板、独立顶栏和全屏自动避让。测试及交付说明见 `docs/RELEASE-3.1.0.md`；未改真实用户设置或启动运行实例。

## 当前发布 3.0.0

2026-11-20：按用户要求将程序集版本及文件版本更新为 3.0.0.0，重新构建 EXE，更新源码包并提交到 `git@gitee.com:xiaohu_online/core-watch.git`。功能沿用已确认的 2.23.0。验证范围为构建、EXE 版本/内嵌资源及源码包内容检查；未重跑功能测试或截图。详见 `docs/RELEASE-3.0.0.md`。

以下为 2.23.0 接管时的历史记录；其中的版本、散列和测试结果只对应当时状态。

交接日期：2026-11-20。用户已确认 **2.23.0** 可作为当前稳定基线。后续由 [开发者](codex://threads/01a1f81e-314e-71f1-abb8-d9244d1b7382) 负责。主目录 **`D:\codex\CoreWatch`**；先读 AGENTS.md、README.md，再按需求阅读源码。

## 接手状态

本次只整理目录和说明，没有改业务代码、测试、素材、编译脚本或 EXE。50 个源码/测试/素材/构建相关文件与用户确认的原 2.23.0 源码包逐项 SHA256 一致，EXE 散列也保持一致，基线在 `docs/BASELINE-2.23.0.json`。

outputs 只保留当前 CoreWatch.exe 和更新交接文档后的 CoreWatch-source-2.23.0.zip，work 已清空。200 个旧包、测试缓存、修改前副本、临时预览和旧说明移入 `archive/handoff-2.23.0`，逐文件验证散列；归档不进入构建或源码 ZIP。

当前没有另外承诺而未实现的功能需求。请先阅读并确认接管，等待用户后续需求；不要为了接手主动增加功能、重跑全量测试或改启动项。

## 架构与命令

- `Program.cs`：WinForms 单实例入口，互斥体 `Local\CodexDesktopMonitor`。测试通过独立 `/main` 入口运行，不经过产品互斥体。
- `Overlay.cs`：主看板、托盘、采样/动画调度、统一设置生效、面板文字与缓存。
- `Sensors.cs`：PDH/Win32 采样和句柄释放；只采 CPU、内存、磁盘读写、网络、GPU，不采专用/共享显存。
- `LayeredSurface.cs`、`EdgeAutoHide.cs`：逐像素 Alpha、拖动与贴边状态。主窗手工 DPI 缩放，manifest 为 system-aware，不能再叠加自动缩放。
- `SceneCatalog.cs`、三个 `*CatgirlAnimation.cs`：场景工厂与五个故事时间线。
- `SettingsStore.cs`、`PanelTextStyle.cs`：设置规范化、原子写入、面板字体与安全字号。
- `QuickToolDefinition.cs`、`QuickToolLauncher.cs`：按钮模型、旧配置迁移、验证与目标启动。
- `QuickToolBar.cs`、`ToolIconStore.cs`：四列工具区、图标绘制、内嵌/自定义图片缓存。
- `QuickToolEditorForm.cs`、`BuiltInIconPicker.cs`：四页统一设置、固定 2×5 图标网格。

```powershell
Set-Location 'D:\codex\CoreWatch'
.\build.ps1
.\test.ps1 -Name QuickToolConfigurationTests
.\package.ps1
```

使用系统 Framework64 的旧 csc，无额外 DLL、SDK 或 NuGet。只修改相关模块；注释用简洁中文。测试按需求选择，不默认 `-All`，默认不截图。

## 用户已确认的界面

- 主面板紧凑、微圆角、深色透明背景，指标清晰偏白。不要恢复右上角关闭按钮、实时状态文字、额外内存提示或显存行。
- 顶部动画全宽无框。时间单行 `MM/dd HH:mm:ss ddd`，右上角无底框；白天深蓝、星空浅色，避免云朵干扰。
- 默认每秒采样，隐藏仍更新数据；动画 25FPS，可见时才运行，隐藏冻结相位，展开继续。
- 自动贴边鼠标移出立即收起，不等待一秒；3 像素黑色窄条、透明度 20%。编辑设置期间暂停收起。
- 设置入口只在托盘；面板任何区域右键都不打开设置。托盘只有设置、隐藏/显示、退出。
- 设置白色原生控件、Noto Sans SC 9pt；初始客户区 1080×900、最小 860×560，可缩放/最大化，首次显示按工作区限制。页脚保存/取消固定可见。
- 四页索引依次为常规设置 0、快捷工具 1、配置文件 2、面板文字 3。工具页不再有按钮预览或下方两行操作提示，不要加回。

## 快捷工具与图标

默认四项顺序为 PowerShell、WSL、计算器、资源管理器。主面板每排四个，最多三排十二个，允许清空；图标 40×40，整项点击区 62×62、间距 8，名称在下方，没有额外底框。看板逻辑宽 300，工具区 Top=251、左距 14，1/2/3 排窗口高 324/394/464；排数变化保持贴边锚点和工作区可见性。

**图标选择区与主面板列数不同**：设置里固定两行、每行五个，32 像素图标、6 像素间距随 DPI 缩放，白色背景、浅蓝选中态。首次获得真实 DPI、字体/尺寸变化时必须重新安排完整行高，不能删掉相应事件，否则首次打开或小窗口会裁切。鼠标、方向键和 Home/End 都更新草稿，上下键跨五项，长名称有悬停提示。

当前只保留用户 `C:\Users\zuoch\Desktop\内置图标` 提供的十张 PNG。实际成品已在 assets/tool-icons，外部路径不是运行/构建依赖。顺序、标识和资源名见 docs/ICONS.md。加上程序图标和五套场景，共 21 项内嵌资源，由 tools/project.ps1 显式列出。

旧图标引用 Link → Browser，Codex/CodexHome → Workspace，Application/Screenshot → Shortcut；只换图案，保留目标、顺序、Id 和自定义图片。不恢复旧图标/重复应用选项，也不恢复默认 Codex 或微信入口。旧默认系统设置项迁移资源管理器；未改动的旧默认资源管理器 Workspace 图案升级 Explorer，用户自定义图片不替换。

按钮稳定 Id 与顺序分开处理。类型为 Folder、Url、SystemTool、Executable。网页只允许 HTTP/HTTPS；EXE 参数原样传递，起始目录留空使用 EXE 目录，不额外套 shell。环境变量点击时展开，暂时离线目标不应因编辑而丢失。编辑和保存不执行目标。

自定义 PNG/ICO 保存时转为 128×128 PNG，内容 SHA256 去重，保存在 AppData 的 icons，相对路径入 JSON。原图移动不影响按钮；坏图回退，不自动删除历史用户图标。内置图标直接读取 EXE 并按需缓存，不写盘。

## 配置和字体边界

用户明确接受配置位于 `%LOCALAPPDATA%\CoreWatch\settings.json`，本机 `C:\Users\zuoch\AppData\Local\CoreWatch\settings.json`，并非 EXE 同目录。用户图标在旁边 icons；PowerShell 按需创建并进入 `%USERPROFILE%\CoreWatch`，WSL 进入默认 Linux 用户主目录。这些用户目录不是源码，不能随整理移动或装入包中。

UserPreferences 字段：Scene、TransparencyPercent、RefreshSeconds、AlwaysOnTop、AutoHide、WindowX、WindowY、QuickTools、PanelFontFamily、PanelFontSize、PanelFontBold。工具列表缺失补默认，明确空数组保留。透明度 0～100 的十整数档，0 为背景不透明；刷新只允许 1/2/3/5 秒。配置先写同目录临时文件再替换，只有变更、拖动完成和退出时按需保存，不写日志或监控历史。

面板默认微软雅黑 UI 加粗，数值基准 9pt；标签/时钟/工具名称各减 0.5/1/2pt。基准允许 8～10.5pt，0.5 递增。设置窗口始终 Noto Sans SC 9pt，**不能再一起改字体**。字体缺失/不支持字重时回退，非法字号规整。字体组仅样式变化时重建并释放旧 Font；CapturePreferences 和 GetPreferencesDraft 必须保留三个字体字段，单改快捷工具不能重置字体。

字体、工具和常规设置都先编辑草稿，保存成功后才统一应用；失败/取消不改变运行状态。透明分层窗使用灰度 AntiAliasGridFit，时钟在动画帧中也显式设置，避免默认锯齿或 ClearType 彩边。

## 场景与原图

现有场景：海滩 Beach=0、雪地 Snow=1、花园 Garden=2、池塘 Pond=3、星空 Terrace=5。书房 Study/4 已删除，旧配置回退海滩，数值 4 不复用。设置选项索引必须通过 SceneCatalog.Kinds 映射，不能强转枚举。

海滩约 20.2 秒循环：铲沙、走向躺椅、休息喝饮料、起身返回。其他约 24 秒：雪地滚雪球/玩雪；花园追蝴蝶/蹲下看花；池塘甩竿/等待/收线/放生；星空调望远镜/观星/流星许愿/坐下休息。人物与交互目标共用时间线，保持循环和动作交界连续。只加载当前场景图，切换不重建采样器。

背景 816×270；人物图 768×512 RGBA，6 列×4 行、24 格，每格 128。原整格缩为 112×112 放在 (8,11)，脚部锚点约 120、世界基线 y94。不要逐姿势按包围盒居中，容易抖动。世界区域 (14,8,272,90) 映射为头部 (0,0,300,104)，外部约 6 像素圆角裁切。

原图在 archive/session-work/scene-art、story-art，以及 archive/history/历史素材。最新图标生成原图/提示词移到 archive/handoff-2.23.0/work/tool-icon-generation。旧修改脚本常带硬编码路径，不能直接运行；提取素材先改路径。构建只用 assets 成品。

## 验证与发布

2.23.0 已运行 QuickToolConfigurationTests 135 项和 UnifiedSettingsTests 25 项，共 160。之前相关记录：SettingsPersistenceTests 28、BeachAnimationTests 86、QuietScenesTests 25、EdgeAutoHideTests 23。它们不是本次整理重跑的结果。

本次整理只做 50 个文件与已确认源码包的散列比对、归档前后散列、EXE 版本/散列、源码 ZIP 内容校验，未改业务逻辑，未重跑功能测试或截图。

主交付位置为本工程 outputs。旧会话 `C:\Users\zuoch\Documents\Codex\2026-11-19\windows\outputs` 留有此前版本化下载/启动文件，不是开发目录；当前 2.23.0 EXE 可与本工程 EXE 用 SHA256 对照。不要擅自改用户启动项、配置或强制终止运行程序。后续按用户新需求开发即可。
