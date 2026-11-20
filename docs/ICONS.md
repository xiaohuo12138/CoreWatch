# 内置工具图标（2.23.0）

当前只使用用户指定目录 `C:\Users\zuoch\Desktop\内置图标` 中的十张 PNG，原样复制到 `assets/tool-icons` 并校验 SHA256。运行时全部从 EXE 内嵌资源读取，不依赖桌面原目录，不解压或写入文件。

选择区固定 **两行、每行五个**，顺序如下；图标 32 逻辑像素、间距 6 像素，随 DPI 缩放。格宽按设置区域平均分配，长名称省略时可悬停查看。

| 行 | PNG | IconId / 资源后缀 |
| --- | --- | --- |
| 1 | powershell.png | PowerShell |
| 1 | wsl.png | Wsl |
| 1 | calculator.png | Calculator |
| 1 | explorer.png | Explorer |
| 1 | folder.png | Workspace |
| 2 | browser.png | Browser |
| 2 | settings.png | SystemSettings |
| 2 | notepad.png | Notepad |
| 2 | task-manager.png | TaskManager |
| 2 | shortcut.png | Shortcut |

资源前缀为 `CoreWatch.Tool.`，`tools/project.ps1` 显式维护映射。十个图标加上原有程序图标与五套场景，共二十一项运行资源。IconIds 的显示顺序独立于枚举值，历史数值留空，不复用已删除身份。

链接、截图、Codex PNG 和重复“应用”选项已移除。旧配置 Link → Browser，Codex/CodexHome → Workspace，Application/Screenshot → Shortcut，只更换图案引用，保留目标、顺序、按钮 Id 和自定义图片。旧成品放在 `archive/removed-tool-icons/2.23.0`，不参与构建或源码打包。

主面板仍每排四个工具，图标 40×40；本次两行五列仅用于设置中的图标选择区。默认工具仍为 PowerShell、WSL、计算器、资源管理器。
