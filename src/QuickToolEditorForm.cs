using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

namespace DesktopMonitor
{
    /// <summary>白色统一设置窗口，面板文字与窗口字体独立配置，保存成功后统一应用草稿。</summary>
    internal sealed class QuickToolEditorForm : Form
    {
        private static readonly string[] Types = { "Folder", "Url", "SystemTool", "Executable" };
        private readonly ListView list = new ListView();
        private readonly Label countLabel = new Label();
        private readonly Button addButton = new Button();
        private readonly TextBox nameBox = new TextBox();
        private readonly ComboBox typeBox = new ComboBox();
        private readonly TextBox targetBox = new TextBox();
        private readonly Button browseTarget = new Button();
        private readonly ComboBox systemBox = new ComboBox();
        private readonly TextBox argumentsBox = new TextBox();
        private readonly TextBox workingBox = new TextBox();
        private readonly ComboBox iconMode = new ComboBox();
        private readonly BuiltInIconPicker iconPicker;
        private readonly Button customButton = new Button();
        private readonly Label customPath = new Label();
        private readonly FlowLayoutPanel fields = new FlowLayoutPanel();
        private readonly Label targetTitle = new Label();
        private readonly Panel argumentsField;
        private readonly Panel workingField;
        private readonly ToolIconStore icons;
        private readonly ImageList imageList = new ImageList();
        private readonly List<Bitmap> thumbnails = new List<Bitmap>();
        private readonly Func<List<QuickToolDefinition>, string> save;
        private readonly Func<UserPreferences, string> saveAll;
        private readonly UserPreferences initialPreferences;
        private readonly TabControl settingsTabs = new TabControl();
        private readonly ComboBox refreshSetting = new ComboBox();
        private readonly ComboBox transparencySetting = new ComboBox();
        private readonly ComboBox sceneSetting = new ComboBox();
        // 显示模式与其他常规设置共用草稿，保存成功后才切换窗口。
        private readonly ComboBox displayModeSetting = new ComboBox();
        private readonly CheckBox topmostSetting = new CheckBox();
        private readonly CheckBox autoHideSetting = new CheckBox();
        private readonly ComboBox panelFontSetting = new ComboBox();
        private readonly NumericUpDown panelFontSizeSetting = new NumericUpDown();
        private readonly CheckBox panelFontBoldSetting = new CheckBox();
        private List<QuickToolDefinition> draft;
        private int selected = -1;
        private bool loading;
        private bool rebuilding;
        private bool arrangingFields;
        private bool arrangingActions;
        private readonly Dictionary<Panel, Control> fieldControls = new Dictionary<Panel, Control>();

        internal IList<QuickToolDefinition> Draft { get { return draft.AsReadOnly(); } }

        internal QuickToolEditorForm(IList<QuickToolDefinition> tools, string configurationDirectory,
            Func<List<QuickToolDefinition>, string> save, int selectedIndex,
            UserPreferences preferences = null, Func<UserPreferences, string> saveAll = null, Action openDirectory = null)
        {
            this.save = save;
            this.saveAll = saveAll;
            initialPreferences = preferences ?? new UserPreferences();
            draft = QuickToolDefinition.NormalizeList(tools);
            icons = new ToolIconStore(configurationDirectory);
            iconPicker = new BuiltInIconPicker(icons);
            iconPicker.LayoutMetricsChanged += delegate { ArrangeFields(); };
            iconPicker.SizeChanged += delegate { ArrangeFields(); };
            iconPicker.FontChanged += delegate { ArrangeFields(); };
            Text = "CoreWatch 设置";
            Font = new Font("Noto Sans SC", 9f);
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96, 96);
            // 增加图标网格和预览的可见空间，小屏幕仍在首次显示时按工作区收缩。
            ClientSize = new Size(1080, 900);
            MinimumSize = new Size(860, 560);
            StartPosition = FormStartPosition.CenterScreen;
            ShowInTaskbar = false;
            MaximizeBox = true;
            BackColor = SystemColors.Window;

            TableLayoutPanel shell = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Padding = new Padding(14) };
            shell.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            shell.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            Controls.Add(shell);
            settingsTabs.Dock = DockStyle.Fill;
            TabPage generalTab = new TabPage("常规设置") { BackColor = SystemColors.Window };
            TabPage toolsTab = new TabPage("快捷工具") { BackColor = SystemColors.Window };
            TabPage fileTab = new TabPage("配置文件") { BackColor = SystemColors.Window };
            TabPage panelTextTab = new TabPage("面板文字") { BackColor = SystemColors.Window };
            settingsTabs.TabPages.AddRange(new[] { generalTab, toolsTab, fileTab, panelTextTab });
            shell.Controls.Add(settingsTabs, 0, 0);
            BuildGeneralPage(generalTab);
            BuildConfigurationPage(fileTab, configurationDirectory, openDirectory);
            BuildPanelTextPage(panelTextTab);
            TableLayoutPanel layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Padding = new Padding(14) };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 35));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 65));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            toolsTab.Controls.Add(layout);
            Panel left = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0, 0, 12, 0) };
            countLabel.Dock = DockStyle.Top;
            countLabel.Height = 30;
            list.Dock = DockStyle.Fill;
            list.View = View.Details;
            list.FullRowSelect = true;
            list.HideSelection = false;
            list.MultiSelect = false;
            list.ShowItemToolTips = true;
            list.AllowDrop = true;
            list.Columns.Add("名称", 158);
            list.Columns.Add("类型", 85);
            list.Resize += delegate
            {
                int available = Math.Max(180, list.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 6);
                int typeWidth = TextRenderer.MeasureText("系统工具", list.Font).Width + 12;
                list.Columns[1].Width = typeWidth;
                list.Columns[0].Width = Math.Max(80, available - typeWidth);
            };
            imageList.ImageSize = new Size(24, 24);
            imageList.ColorDepth = ColorDepth.Depth32Bit;
            list.SmallImageList = imageList;
            TableLayoutPanel actions = new TableLayoutPanel
            {
                Dock = DockStyle.Bottom,
                ColumnCount = 3, RowCount = 2, Padding = new Padding(0, 8, 0, 0), GrowStyle = TableLayoutPanelGrowStyle.FixedSize
            };
            for (int column = 0; column < 3; column++)
            {
                actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / 3));
            }
            actions.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            actions.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            addButton.Text = "新增";
            ConfigureButton(addButton, 70);
            addButton.Dock = DockStyle.Fill;
            addButton.Click += delegate { AddTool(); };
            actions.Controls.Add(addButton, 0, 0);
            AddAction(actions, "删除", delegate { DeleteSelected(); });
            AddAction(actions, "上移", delegate { MoveSelected(-1); });
            AddAction(actions, "下移", delegate { MoveSelected(1); });
            Button restore = AddAction(actions, "恢复默认", delegate { RestoreDefaults(); }, 100);
            actions.SetColumnSpan(restore, 2);
            left.Controls.Add(list);
            left.Controls.Add(countLabel);
            left.Controls.Add(actions);
            actions.Resize += delegate { ArrangeActionButtons(actions); };
            layout.Controls.Add(left, 0, 0);

            fields.Dock = DockStyle.Fill;
            fields.FlowDirection = FlowDirection.TopDown;
            fields.WrapContents = false;
            fields.AutoScroll = true;
            layout.Controls.Add(fields, 1, 0);
            fields.Resize += delegate { ArrangeFields(); };
            nameBox.MaxLength = 100;
            AddField("按钮名称", nameBox);
            typeBox.DropDownStyle = ComboBoxStyle.DropDownList;
            foreach (string type in Types)
            {
                typeBox.Items.Add(QuickToolLauncher.TypeLabel(type));
            }
            AddField("类型", typeBox);
            Panel targetPanel = new Panel { Height = 26 };
            browseTarget.Text = "浏览…";
            browseTarget.Dock = DockStyle.Right;
            browseTarget.Width = 76;
            ConfigureButton(browseTarget, 76);
            targetBox.Dock = DockStyle.Fill;
            systemBox.Dock = DockStyle.Fill;
            systemBox.DropDownStyle = ComboBoxStyle.DropDownList;
            systemBox.Items.AddRange(QuickToolLauncher.SystemToolLabels);
            targetPanel.Controls.Add(targetBox);
            targetPanel.Controls.Add(systemBox);
            targetPanel.Controls.Add(browseTarget);
            AddField("目标", targetPanel, targetTitle);
            argumentsField = AddField("启动参数（可选）", argumentsBox);
            Panel workingPanel = new Panel { Height = 26 };
            Button browseWorking = new Button { Text = "浏览…", Dock = DockStyle.Right, Width = 76 };
            ConfigureButton(browseWorking, 76);
            workingBox.Dock = DockStyle.Fill;
            workingPanel.Controls.Add(workingBox);
            workingPanel.Controls.Add(browseWorking);
            workingField = AddField("起始目录（留空使用程序所在目录）", workingPanel);
            iconMode.DropDownStyle = ComboBoxStyle.DropDownList;
            iconMode.Items.AddRange(new object[] { "内置统一图标", "自定义 PNG / ICO" });
            AddField("图标来源", iconMode);
            AddField("内置图标（点击选择）", iconPicker);
            Panel customPanel = new Panel { Height = 28 };
            customButton.Text = "选择图片…";
            customButton.Dock = DockStyle.Right;
            customButton.Width = 112;
            ConfigureButton(customButton, 112);
            customPath.Dock = DockStyle.Fill;
            customPath.AutoEllipsis = true;
            customPath.TextAlign = ContentAlignment.MiddleLeft;
            customPanel.Controls.Add(customPath);
            customPanel.Controls.Add(customButton);
            AddField("自定义图标（保存时复制到配置目录）", customPanel);
            FlowLayoutPanel footer = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                WrapContents = false, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(0, 8, 0, 8)
            };
            Button cancel = new Button { Text = "取消", Width = 92, DialogResult = DialogResult.Cancel };
            Button saveButton = new Button { Text = "保存", Width = 92 };
            ConfigureButton(cancel, 92);
            ConfigureButton(saveButton, 92);
            footer.Controls.Add(cancel);
            footer.Controls.Add(saveButton);
            shell.Controls.Add(footer, 0, 1);
            CancelButton = cancel;
            AcceptButton = saveButton;
            saveButton.Click += delegate { SaveDraft(); };

            list.SelectedIndexChanged += delegate
            {
                if (!rebuilding && list.SelectedIndices.Count > 0)
                {
                    selected = list.SelectedIndices[0];
                    LoadSelected();
                }
            };
            nameBox.TextChanged += delegate { UpdateDraft(); };
            targetBox.TextChanged += delegate { UpdateDraft(); };
            argumentsBox.TextChanged += delegate { UpdateDraft(); };
            workingBox.TextChanged += delegate { UpdateDraft(); };
            systemBox.SelectedIndexChanged += delegate { UpdateDraft(); };
            typeBox.SelectedIndexChanged += delegate
            {
                if (!loading && selected >= 0)
                {
                    QuickToolDefinition tool = draft[selected];
                    tool.Type = Types[typeBox.SelectedIndex];
                    tool.Target = tool.Type == "SystemTool" ? QuickToolLauncher.SystemToolIds[0] : "";
                    tool.Arguments = "";
                    tool.WorkingDirectory = "";
                    LoadSelected();
                    RefreshSelectedRow();
                }
            };
            iconMode.SelectedIndexChanged += delegate
            {
                if (!loading && selected >= 0)
                {
                    if (iconMode.SelectedIndex == 0)
                    {
                        draft[selected].CustomIcon = null;
                        draft[selected].PendingIconPath = null;
                    }
                    SetFieldVisibility();
                    RefreshImages();
                }
            };
            iconPicker.SelectedIndexChanged += delegate
            {
                if (!loading && selected >= 0)
                {
                    draft[selected].IconId = QuickToolBar.IconIds[iconPicker.SelectedIndex];
                    RefreshImages();
                }
            };
            browseTarget.Click += delegate { BrowseTarget(); };
            browseWorking.Click += delegate
            {
                using (FolderBrowserDialog picker = new FolderBrowserDialog())
                {
                    if (picker.ShowDialog(this) == DialogResult.OK)
                    {
                        workingBox.Text = picker.SelectedPath;
                    }
                }
            };
            customButton.Click += delegate { BrowseIcon(); };
            list.ItemDrag += delegate(object sender, ItemDragEventArgs e)
            {
                try
                {
                    list.DoDragDrop(new DataObject("CoreWatch.ToolIndex", ((ListViewItem)e.Item).Index), DragDropEffects.Move);
                }
                finally
                {
                    list.InsertionMark.Index = -1;
                }
            };
            list.DragOver += delegate(object sender, DragEventArgs e)
            {
                if (!e.Data.GetDataPresent("CoreWatch.ToolIndex"))
                {
                    return;
                }
                e.Effect = DragDropEffects.Move;
                Point point = list.PointToClient(new Point(e.X, e.Y));
                ListViewItem item = list.GetItemAt(point.X, point.Y);
                list.InsertionMark.Index = item == null ? draft.Count - 1 : item.Index;
                list.InsertionMark.AppearsAfterItem = item == null || point.Y > item.Bounds.Top + item.Bounds.Height / 2;
            };
            list.DragDrop += delegate(object sender, DragEventArgs e)
            {
                if (e.Data.GetDataPresent("CoreWatch.ToolIndex"))
                {
                    int from = (int)e.Data.GetData("CoreWatch.ToolIndex");
                    int to = list.InsertionMark.Index + (list.InsertionMark.AppearsAfterItem ? 1 : 0);
                    if (from < to)
                    {
                        to--;
                    }
                    MoveTool(from, Math.Max(0, Math.Min(draft.Count - 1, to)));
                }
                list.InsertionMark.Index = -1;
            };
            Shown += delegate
            {
                Rectangle area = Screen.FromControl(this).WorkingArea;
                Size = new Size(Math.Min(Width, area.Width - 24), Math.Min(Height, area.Height - 24));
                Location = new Point(area.Left + (area.Width - Width) / 2, area.Top + (area.Height - Height) / 2);
                ArrangeFields();
            };
            RebuildList(Math.Max(0, Math.Min(draft.Count - 1, selectedIndex)));
        }

        /// <summary>常规设置作为草稿统一保存，不在选择时修改看板。</summary>
        private void BuildGeneralPage(TabPage page)
        {
            TableLayoutPanel table = CreateSettingsTable(page);
            sceneSetting.DropDownStyle = ComboBoxStyle.DropDownList;
            displayModeSetting.DropDownStyle = ComboBoxStyle.DropDownList;
            displayModeSetting.Items.AddRange(new object[] { "经典看板", "灵动岛" });
            displayModeSetting.SelectedIndex = initialPreferences.DynamicIsland ? 1 : 0;
            foreach (SceneKind option in SceneCatalog.Kinds)
            {
                sceneSetting.Items.Add(SceneCatalog.GetLabel(option));
            }
            SceneKind scene;
            // 场景标识保留历史数值，删除场景后选项索引不能直接当作枚举值。
            int sceneIndex = Enum.TryParse(initialPreferences.Scene, out scene) ? Array.IndexOf(SceneCatalog.Kinds, scene) : -1;
            sceneSetting.SelectedIndex = Math.Max(0, sceneIndex);
            refreshSetting.DropDownStyle = ComboBoxStyle.DropDownList;
            refreshSetting.Items.AddRange(new object[] { "1 秒", "2 秒", "3 秒", "5 秒" });
            refreshSetting.SelectedIndex = Math.Max(0, Array.IndexOf(new[] { 1, 2, 3, 5 }, initialPreferences.RefreshSeconds));
            transparencySetting.DropDownStyle = ComboBoxStyle.DropDownList;
            for (int percent = 0; percent <= 100; percent += 10)
            {
                transparencySetting.Items.Add(percent + "%");
            }
            transparencySetting.SelectedIndex = Math.Max(0, Math.Min(10, initialPreferences.TransparencyPercent / 10));
            topmostSetting.Text = "窗口置顶";
            topmostSetting.AutoSize = true;
            topmostSetting.Checked = initialPreferences.AlwaysOnTop;
            autoHideSetting.Text = "自动贴边";
            autoHideSetting.AutoSize = true;
            autoHideSetting.Checked = initialPreferences.AutoHide;
            displayModeSetting.SelectedIndexChanged += delegate { UpdateDisplayModeControls(); };
            UpdateDisplayModeControls();
            AddSettingsRow(table, "显示模式", displayModeSetting);
            AddSettingsRow(table, "场景选择", sceneSetting);
            AddSettingsRow(table, "刷新间隔", refreshSetting);
            AddSettingsRow(table, "背景透明度", transparencySetting);
            AddSettingsRow(table, "窗口行为", topmostSetting);
            AddSettingsRow(table, "", autoHideSetting);
            AddSettingsRow(table, "说明", new Label
            {
                Text = "灵动岛点击展开，移出收起；左上圆点可固定展开，右上箭头收起。\n灵动岛采用黑色外壳；自动贴边、背景透明度仅用于经典看板。\n监控在隐藏后继续刷新，动画暂停。点击保存后统一生效。",
                AutoSize = true
            });
        }

        /// <summary>禁用经典模式专属控件但保留草稿值，切回经典看板时不会丢失原偏好。</summary>
        private void UpdateDisplayModeControls()
        {
            bool classicMode = displayModeSetting.SelectedIndex == 0;
            autoHideSetting.Enabled = classicMode;
            transparencySetting.Enabled = classicMode;
        }

        /// <summary>仅编辑悬浮面板的字体、基准字号和字重，设置窗口继续使用原 Noto Sans SC。</summary>
        private void BuildPanelTextPage(TabPage page)
        {
            TableLayoutPanel table = CreateSettingsTable(page);
            panelFontSetting.DropDownStyle = ComboBoxStyle.DropDownList;
            panelFontSetting.Items.AddRange(PanelTextStyle.Families);
            string family = PanelTextStyle.ResolveFamily(initialPreferences.PanelFontFamily, initialPreferences.PanelFontBold);
            if (panelFontSetting.Items.IndexOf(family) < 0)
            {
                panelFontSetting.Items.Add(family);
            }
            panelFontSetting.SelectedItem = family;
            panelFontSizeSetting.Minimum = 8;
            panelFontSizeSetting.Maximum = 10.5m;
            panelFontSizeSetting.DecimalPlaces = 1;
            panelFontSizeSetting.Increment = 0.5m;
            panelFontSizeSetting.Value = (decimal)PanelTextStyle.NormalizeSize(initialPreferences.PanelFontSize);
            panelFontBoldSetting.Text = "加粗文字";
            panelFontBoldSetting.AutoSize = true;
            panelFontBoldSetting.Checked = initialPreferences.PanelFontBold;
            AddSettingsRow(table, "面板字体", panelFontSetting);
            AddSettingsRow(table, "监控字号（pt）", panelFontSizeSetting);
            AddSettingsRow(table, "字重", panelFontBoldSetting);
            AddSettingsRow(table, "说明", new Label
            {
                Text = "仅影响悬浮面板，设置窗口字体保持不变。\n字号以监控数值为基准，标签、时间和工具名称保留相对大小。\n点击保存后生效，下次启动自动恢复。",
                AutoSize = true
            });
        }

        private TableLayoutPanel CreateSettingsTable(TabPage page)
        {
            Panel scroller = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
            TableLayoutPanel table = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true,
                ColumnCount = 2, Padding = new Padding(26) };
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Math.Max(145, TextRenderer.MeasureText("自定义图标位置", Font).Width + 16)));
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            scroller.Controls.Add(table);
            page.Controls.Add(scroller);
            return table;
        }

        private static void AddSettingsRow(TableLayoutPanel table, string title, Control control)
        {
            int row = table.RowCount++;
            table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            Label caption = new Label { Text = title, AutoSize = true,
                Anchor = AnchorStyles.Left, Margin = new Padding(0, 8, 12, 18) };
            control.Anchor = control is Button || control is CheckBox ? AnchorStyles.Left : AnchorStyles.Left | AnchorStyles.Right;
            control.Margin = new Padding(0, 5, 0, 18);
            table.Controls.Add(caption, 0, row);
            table.Controls.Add(control, 1, row);
        }

        /// <summary>配置路径与打开目录入口集中在同一页，不在托盘展开额外选项。</summary>
        private void BuildConfigurationPage(TabPage page, string directory, Action openDirectory)
        {
            TableLayoutPanel table = CreateSettingsTable(page);
            AddSettingsRow(table, "配置文件位置", new TextBox
            {
                Text = Path.Combine(directory, "settings.json"), ReadOnly = true
            });
            Button open = new Button { Text = "打开配置目录" };
            ConfigureButton(open, 130);
            open.Anchor = AnchorStyles.Left;
            open.Click += delegate
            {
                if (openDirectory != null)
                {
                    openDirectory();
                }
            };
            AddSettingsRow(table, "", open);
            AddSettingsRow(table, "自定义图标位置", new TextBox
            {
                Text = Path.Combine(directory, "icons"), ReadOnly = true
            });
            AddSettingsRow(table, "说明", new Label
            {
                Text = "设置自动保存到当前用户目录，程序位置可以保持只有一个 EXE。\n迁移个人配置时请同时复制 settings.json 和 icons 文件夹。",
                AutoSize = true
            });
        }

        /// <summary>合并常规页与工具页的草稿，位置由看板应用时按新排数重新计算。</summary>
        internal UserPreferences GetPreferencesDraft()
        {
            return new UserPreferences
            {
                Scene = SceneCatalog.Kinds[Math.Max(0, sceneSetting.SelectedIndex)].ToString(),
                RefreshSeconds = new[] { 1, 2, 3, 5 }[Math.Max(0, refreshSetting.SelectedIndex)],
                TransparencyPercent = Math.Max(0, transparencySetting.SelectedIndex) * 10,
                AlwaysOnTop = topmostSetting.Checked,
                AutoHide = autoHideSetting.Checked,
                DynamicIsland = displayModeSetting.SelectedIndex == 1,
                WindowX = initialPreferences.WindowX,
                WindowY = initialPreferences.WindowY,
                PanelFontFamily = panelFontSetting.SelectedItem.ToString(),
                PanelFontSize = (float)panelFontSizeSetting.Value,
                PanelFontBold = panelFontBoldSetting.Checked,
                QuickTools = QuickToolDefinition.NormalizeList(draft)
            };
        }

        private Panel AddField(string title, Control control, Label label = null)
        {
            Panel panel = new Panel { Width = 500, Height = 60, Margin = new Padding(0, 0, 0, 5) };
            Label caption = label ?? new Label();
            caption.Text = title;
            caption.Font = Font;
            caption.Dock = DockStyle.Top;
            caption.Height = 23;
            control.Dock = DockStyle.Bottom;
            control.Font = Font;
            if (control.Height < 26)
            {
                control.Height = 26;
            }
            panel.Controls.Add(control);
            panel.Controls.Add(caption);
            panel.Tag = caption;
            fieldControls.Add(panel, control);
            fields.Controls.Add(panel);
            return panel;
        }

        /// <summary>由字体和主题计算按钮最小尺寸，避免高 DPI 下默认 23 像素高度裁掉文字。</summary>
        private void ConfigureButton(Button button, int minimumWidth)
        {
            button.Font = Font;
            button.AutoSize = true;
            button.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            button.MinimumSize = new Size(minimumWidth, Math.Max(32, Font.Height + 12));
            button.Padding = new Padding(8, 3, 8, 3);
            button.Margin = new Padding(3);
            button.TextAlign = ContentAlignment.MiddleCenter;
            button.UseVisualStyleBackColor = true;
        }

        private Button AddAction(TableLayoutPanel parent, string text, Action action, int width = 70)
        {
            Button button = new Button { Text = text, Width = width };
            ConfigureButton(button, width);
            button.Dock = DockStyle.Fill;
            button.Click += delegate { action(); };
            int index = parent.Controls.Count;
            parent.Controls.Add(button, index % 3, index / 3);
            return button;
        }

        /// <summary>窄窗口使用两列操作按钮，充足宽度时使用三列，防止最小宽度挤出容器。</summary>
        private void ArrangeActionButtons(TableLayoutPanel actions)
        {
            if (arrangingActions || actions.Controls.Count != 5)
            {
                return;
            }
            int minimumCellWidth = 0;
            int rowHeight = 0;
            for (int index = 0; index < 4; index++)
            {
                Control button = actions.Controls[index];
                minimumCellWidth = Math.Max(minimumCellWidth, button.GetPreferredSize(Size.Empty).Width + button.Margin.Horizontal);
                rowHeight = Math.Max(rowHeight, button.GetPreferredSize(Size.Empty).Height + button.Margin.Vertical);
            }
            Control restore = actions.Controls[4];
            rowHeight = Math.Max(rowHeight, restore.GetPreferredSize(Size.Empty).Height + restore.Margin.Vertical);
            int columns = actions.ClientSize.Width >= minimumCellWidth * 3 ? 3 : 2;
            int preferredHeight = (columns == 3 ? 2 : 3) * rowHeight + actions.Padding.Vertical;
            if (actions.ColumnCount == columns)
            {
                if (actions.Height != preferredHeight)
                {
                    arrangingActions = true;
                    actions.Height = preferredHeight;
                    arrangingActions = false;
                }
                return;
            }
            arrangingActions = true;
            actions.SuspendLayout();
            try
            {
                Control[] buttons = new Control[actions.Controls.Count];
                actions.Controls.CopyTo(buttons, 0);
                actions.Controls.Clear();
                actions.ColumnStyles.Clear();
                actions.RowStyles.Clear();
                actions.ColumnCount = columns;
                actions.RowCount = columns == 3 ? 2 : 3;
                for (int column = 0; column < columns; column++)
                {
                    actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / columns));
                }
                for (int row = 0; row < actions.RowCount; row++)
                {
                    actions.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                }
                for (int index = 0; index < buttons.Length; index++)
                {
                    actions.SetColumnSpan(buttons[index], 1);
                    actions.Controls.Add(buttons[index], index % columns, index / columns);
                }
                actions.SetColumnSpan(buttons[4], 2);
            }
            finally
            {
                actions.ResumeLayout(true);
                actions.Height = preferredHeight;
                if (actions.Parent != null)
                {
                    actions.Parent.PerformLayout();
                }
                arrangingActions = false;
            }
        }

        /// <summary>字段高度遵循实际字体和控件首选高度；浏览行垂直居中，页脚独立自适应。</summary>
        private void ArrangeFields()
        {
            if (arrangingFields)
            {
                return;
            }
            arrangingFields = true;
            try
            {
                int width = Math.Max(280, fields.ClientSize.Width - 26);
                foreach (KeyValuePair<Panel, Control> field in fieldControls)
                {
                    Panel panel = field.Key;
                    Control control = field.Value;
                    Label caption = (Label)panel.Tag;
                    panel.Width = width;
                    int captionHeight = Math.Max(23, TextRenderer.MeasureText(caption.Text, Font,
                        new Size(width, 0), TextFormatFlags.WordBreak).Height + 4);
                    caption.Height = captionHeight;
                    int contentHeight = control == iconPicker ? iconPicker.GetPreferredSize(new Size(width, 0)).Height : control.PreferredSize.Height;
                    Panel row = control as Panel;
                    if (row != null)
                    {
                        contentHeight = 28;
                        foreach (Control child in row.Controls)
                        {
                            child.Font = Font;
                            contentHeight = Math.Max(contentHeight, child.GetPreferredSize(Size.Empty).Height);
                        }
                    }
                    control.Height = contentHeight;
                    panel.Height = captionHeight + contentHeight + 8;
                    if (row != null)
                    {
                        int inputWidth = row.ClientSize.Width;
                        foreach (Control child in row.Controls)
                        {
                            Button button = child as Button;
                            if (button != null && button.Visible)
                            {
                                inputWidth -= button.Width + 8;
                            }
                        }
                        foreach (Control child in row.Controls)
                        {
                            if (child is TextBox || child is ComboBox)
                            {
                                child.Dock = DockStyle.None;
                                child.Anchor = AnchorStyles.Left | AnchorStyles.Right;
                                int height = child.PreferredSize.Height;
                                child.SetBounds(0, Math.Max(0, (contentHeight - height) / 2), Math.Max(40, inputWidth), height);
                            }
                        }
                    }
                }
            }
            finally
            {
                arrangingFields = false;
            }
        }

        internal bool AddTool()
        {
            if (draft.Count >= QuickToolBar.MaximumTools)
            {
                return false;
            }
            draft.Add(new QuickToolDefinition());
            RebuildList(draft.Count - 1);
            nameBox.Focus();
            nameBox.SelectAll();
            return true;
        }

        internal void DeleteSelected()
        {
            if (selected < 0)
            {
                return;
            }
            draft.RemoveAt(selected);
            RebuildList(Math.Min(selected, draft.Count - 1));
        }

        private void MoveSelected(int direction)
        {
            MoveTool(selected, selected + direction);
        }

        internal void MoveTool(int from, int to)
        {
            if (from < 0 || from >= draft.Count || to < 0 || to >= draft.Count || from == to)
            {
                return;
            }
            QuickToolDefinition item = draft[from];
            draft.RemoveAt(from);
            draft.Insert(to, item);
            RebuildList(to);
        }

        internal void RestoreDefaults()
        {
            draft = QuickToolDefinition.CreateDefaults();
            RebuildList(0);
        }

        private void RebuildList(int selection)
        {
            rebuilding = true;
            list.BeginUpdate();
            list.Items.Clear();
            foreach (QuickToolDefinition tool in draft)
            {
                ListViewItem item = new ListViewItem(tool.Name);
                item.SubItems.Add(QuickToolLauncher.TypeLabel(tool.Type));
                item.ToolTipText = tool.Target;
                list.Items.Add(item);
            }
            selected = draft.Count == 0 ? -1 : Math.Max(0, Math.Min(draft.Count - 1, selection));
            if (selected >= 0)
            {
                list.Items[selected].Selected = true;
                list.Items[selected].EnsureVisible();
            }
            list.EndUpdate();
            rebuilding = false;
            countLabel.Text = "快捷按钮（" + draft.Count + " / 12）";
            addButton.Enabled = draft.Count < 12;
            LoadSelected();
            RefreshImages();
        }

        private void LoadSelected()
        {
            loading = true;
            fields.Enabled = selected >= 0;
            if (selected >= 0)
            {
                QuickToolDefinition tool = draft[selected];
                if (Array.IndexOf(Types, tool.Type) < 0)
                {
                    tool.Type = "Folder";
                }
                nameBox.Text = tool.Name;
                typeBox.SelectedIndex = Math.Max(0, Array.IndexOf(Types, tool.Type));
                targetBox.Text = tool.Target;
                systemBox.SelectedIndex = Math.Max(0, Array.IndexOf(QuickToolLauncher.SystemToolIds, tool.Target));
                argumentsBox.Text = tool.Arguments;
                workingBox.Text = tool.WorkingDirectory;
                iconMode.SelectedIndex = string.IsNullOrWhiteSpace(tool.CustomIcon) && string.IsNullOrWhiteSpace(tool.PendingIconPath) ? 0 : 1;
                iconPicker.SelectedIndex = Math.Max(0, Array.IndexOf(QuickToolBar.IconIds, tool.IconId));
                customPath.Text = tool.PendingIconPath ?? tool.CustomIcon ?? "尚未选择图片";
            }
            else
            {
                nameBox.Text = "";
                targetBox.Text = "";
            }
            loading = false;
            SetFieldVisibility();
        }

        private void SetFieldVisibility()
        {
            string type = selected >= 0 ? draft[selected].Type : "Folder";
            bool system = type == "SystemTool";
            systemBox.Visible = system;
            targetBox.Visible = !system;
            browseTarget.Visible = type == "Folder" || type == "Executable";
            targetTitle.Text = type == "Url" ? "网址（完整 HTTP / HTTPS）" : type == "Executable" ? "EXE 程序" : system ? "系统工具" : "目录（支持环境变量）";
            argumentsField.Visible = type == "Executable";
            workingField.Visible = type == "Executable";
            iconPicker.Parent.Visible = iconMode.SelectedIndex == 0;
            customButton.Parent.Parent.Visible = iconMode.SelectedIndex == 1;
            ArrangeFields();
        }

        private void UpdateDraft()
        {
            if (loading || selected < 0)
            {
                return;
            }
            QuickToolDefinition tool = draft[selected];
            tool.Name = nameBox.Text;
            tool.Target = tool.Type == "SystemTool" && systemBox.SelectedIndex >= 0
                ? QuickToolLauncher.SystemToolIds[systemBox.SelectedIndex] : targetBox.Text;
            tool.Arguments = argumentsBox.Text;
            tool.WorkingDirectory = workingBox.Text;
            RefreshSelectedRow();
        }

        private void RefreshSelectedRow()
        {
            if (selected >= 0 && selected < list.Items.Count)
            {
                list.Items[selected].Text = draft[selected].Name;
                list.Items[selected].SubItems[1].Text = QuickToolLauncher.TypeLabel(draft[selected].Type);
                list.Items[selected].ToolTipText = draft[selected].Target;
            }
        }

        private Bitmap RenderIcon(QuickToolDefinition tool)
        {
            Bitmap bitmap = new Bitmap(24, 24);
            bitmap.SetResolution(96, 96);
            using (Graphics graphics = Graphics.FromImage(bitmap))
            {
                graphics.Clear(Color.FromArgb(35, 47, 65));
                graphics.SmoothingMode = SmoothingMode.AntiAlias;
                QuickToolBar.DrawDefinitionIcon(graphics, tool, icons);
            }
            return bitmap;
        }

        private void RefreshImages()
        {
            imageList.Images.Clear();
            foreach (Bitmap old in thumbnails)
            {
                old.Dispose();
            }
            thumbnails.Clear();
            for (int index = 0; index < draft.Count; index++)
            {
                Bitmap icon = RenderIcon(draft[index]);
                thumbnails.Add(icon);
                imageList.Images.Add(icon);
                list.Items[index].ImageIndex = index;
            }
        }

        private void BrowseTarget()
        {
            if (selected < 0)
            {
                return;
            }
            if (draft[selected].Type == "Folder")
            {
                using (FolderBrowserDialog picker = new FolderBrowserDialog())
                {
                    if (picker.ShowDialog(this) == DialogResult.OK)
                    {
                        targetBox.Text = picker.SelectedPath;
                    }
                }
            }
            else
            {
                using (OpenFileDialog picker = new OpenFileDialog { Filter = "EXE 程序|*.exe", CheckFileExists = true })
                {
                    if (picker.ShowDialog(this) == DialogResult.OK)
                    {
                        targetBox.Text = picker.FileName;
                    }
                }
            }
        }

        private void BrowseIcon()
        {
            using (OpenFileDialog picker = new OpenFileDialog { Filter = "图标图片|*.png;*.ico", CheckFileExists = true })
            {
                if (picker.ShowDialog(this) == DialogResult.OK && selected >= 0)
                {
                    QuickToolDefinition candidate = draft[selected].Clone();
                    candidate.PendingIconPath = picker.FileName;
                    if (icons.Get(candidate) == null)
                    {
                        MessageBox.Show(this, "图片无法读取，请选择有效的 PNG 或 ICO。", Text);
                        return;
                    }
                    draft[selected].PendingIconPath = picker.FileName;
                    customPath.Text = picker.FileName;
                    RefreshImages();
                }
            }
        }

        internal bool SaveDraft()
        {
            for (int index = 0; index < draft.Count; index++)
            {
                string error = draft[index].Validate();
                if (error == null && !string.IsNullOrWhiteSpace(draft[index].PendingIconPath) && icons.Get(draft[index]) == null)
                {
                    error = "自定义图片已无法读取，请重新选择。";
                }
                if (error != null)
                {
                    settingsTabs.SelectedIndex = 1;
                    RebuildList(index);
                    MessageBox.Show(this, "第 " + (index + 1) + " 个按钮：" + error, Text);
                    return false;
                }
                if (index == selected && iconMode.SelectedIndex == 1 &&
                    string.IsNullOrWhiteSpace(draft[index].CustomIcon) && string.IsNullOrWhiteSpace(draft[index].PendingIconPath))
                {
                    MessageBox.Show(this, "请选择自定义图片，或改用内置图标。", Text);
                    return false;
                }
            }
            string message = saveAll != null ? saveAll(GetPreferencesDraft()) : save(QuickToolDefinition.NormalizeList(draft));
            if (message != null)
            {
                MessageBox.Show(this, message, Text);
                return false;
            }
            DialogResult = DialogResult.OK;
            Close();
            return true;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                imageList.Dispose();
                foreach (Bitmap image in thumbnails)
                {
                    image.Dispose();
                }
                icons.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
