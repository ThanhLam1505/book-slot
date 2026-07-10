using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows.Forms;

namespace BookSlotManager;

public partial class Form1 : Form
{
    private static readonly Color AppBackground = Color.FromArgb(4, 8, 28);
    private static readonly Color PanelBackground = Color.FromArgb(10, 16, 47);
    private static readonly Color BorderColor = Color.FromArgb(38, 53, 104);
    private static readonly Color TextPrimary = Color.FromArgb(238, 243, 255);
    private static readonly Color TextMuted = Color.FromArgb(151, 163, 204);
    private static readonly Color AccentPink = Color.FromArgb(238, 55, 140);
    private static readonly Color AccentBlue = Color.FromArgb(51, 142, 255);
    private static readonly Color AccentPurple = Color.FromArgb(163, 75, 255);
    private static readonly Color SuccessGreen = Color.FromArgb(53, 255, 116);
    private static readonly Color WarningOrange = Color.FromArgb(255, 167, 38);
    private static readonly Color DangerPink = Color.FromArgb(255, 48, 98);
    private const int CoinsPerHour = 200;

    private readonly List<SlotRecord> slots = new();
    private readonly Dictionary<int, SlotRowControls> rowControls = new();
    private readonly System.Windows.Forms.Timer countdownTimer = new();
    private readonly string dataFilePath = Path.Combine(AppContext.BaseDirectory, "bookslots.json");

    private TableLayoutPanel tableGrid = null!;
    private Panel tableScrollPanel = null!;
    private TextBox searchBox = null!;
    private ComboBox statusFilter = null!;
    private CheckBox selectAllBox = null!;
    private Label selectedCountLabel = null!;
    private AccentButton returnButton = null!;
    private Label returnEmptyLabel = null!;
    private Label returnListLabel = null!;
    private Label returnTotalLabel = null!;
    private Label statActiveUsers = null!;
    private Label statCurrentTime = null!;
    private Label statCoins = null!;

    private int nextId = 1;
    private bool suppressEvents;
    private bool hasUnsavedChanges;
    private DateTime lastSavedAt = DateTime.MinValue;

    public Form1()
    {
        InitializeComponent();
        ConfigureForm();
        LoadSlots();
        BuildLayout();
        RebuildTable();
        RefreshDynamicViews();

        countdownTimer.Interval = 1000;
        countdownTimer.Tick += CountdownTimer_Tick;
        countdownTimer.Start();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        SaveSlots();
        base.OnFormClosing(e);
    }

    private void ConfigureForm()
    {
        AutoScaleMode = AutoScaleMode.Dpi;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        DoubleBuffered = true;
        BackColor = AppBackground;
        ClientSize = new Size(1360, 820);
        MinimumSize = new Size(1120, 690);
        StartPosition = FormStartPosition.CenterScreen;
        Text = "BookSlot Manager";
        Font = new Font("Segoe UI", 10F, FontStyle.Regular, GraphicsUnit.Point);
    }

    private void BuildLayout()
    {
        Controls.Clear();

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = AppBackground,
            Padding = new Padding(0),
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 210F));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        Controls.Add(root);

        root.Controls.Add(BuildSidebar(), 0, 0);
        root.Controls.Add(BuildMainArea(), 1, 0);
    }

    private Control BuildSidebar()
    {
        var sidebar = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Color.FromArgb(5, 8, 30),
            Padding = new Padding(16, 18, 14, 18)
        };

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 6,
            BackColor = Color.Transparent
        };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 62));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 62));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 62));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 62));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 62));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        sidebar.Controls.Add(layout);

        var logo = new Label
        {
            Text = "BOOKSLOT",
            Dock = DockStyle.Fill,
            ForeColor = TextPrimary,
            Font = new Font("Segoe UI", 20F, FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft
        };
        layout.Controls.Add(logo, 0, 0);

        layout.Controls.Add(CreateNavButton("Quản lý BookSlot", true), 0, 1);
        layout.Controls.Add(CreateNavButton("Lịch sử", false), 0, 2);
        layout.Controls.Add(CreateNavButton("Cài đặt", false), 0, 3);
        layout.Controls.Add(CreateNavButton("Thống kê", false), 0, 4);
        layout.Controls.Add(new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent }, 0, 5);
        return sidebar;
    }

    private static Button CreateNavButton(string text, bool active)
    {
        return new Button
        {
            Text = text,
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 4, 0, 4),
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(18, 0, 0, 0),
            FlatStyle = FlatStyle.Flat,
            BackColor = active ? Color.FromArgb(25, 25, 80) : Color.FromArgb(8, 12, 38),
            ForeColor = active ? Color.White : TextMuted,
            Font = new Font("Segoe UI", 10F, active ? FontStyle.Bold : FontStyle.Regular)
        }.WithNoBorder();
    }

    private Control BuildMainArea()
    {
        var main = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = AppBackground,
            Padding = new Padding(14, 14, 14, 14)
        };
        main.RowStyles.Add(new RowStyle(SizeType.Absolute, 104));
        main.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        main.RowStyles.Add(new RowStyle(SizeType.Absolute, 150));

        main.Controls.Add(BuildHeader(), 0, 0);
        main.Controls.Add(BuildWorkingArea(), 0, 1);
        main.Controls.Add(BuildStatsArea(), 0, 2);
        return main;
    }

    private Control BuildHeader()
    {
        var header = new CardPanel
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 0, 0, 12),
            Padding = new Padding(22, 14, 22, 14),
            Radius = 12,
            FillColor = Color.FromArgb(16, 19, 61),
            FillColor2 = Color.FromArgb(8, 29, 72),
            BorderColor = Color.FromArgb(26, 47, 102)
        };

        var title = new Label
        {
            Text = "Quản lý BookSlot",
            Dock = DockStyle.Top,
            Height = 36,
            ForeColor = TextPrimary,
            Font = new Font("Segoe UI", 17F, FontStyle.Bold),
            TextAlign = ContentAlignment.BottomLeft
        };
        header.Controls.Add(title);

        var subtitle = new Label
        {
            Text = "Theo dõi thời gian slot, chỉnh giờ, kiểm tra trạng thái và trả slot đã chọn.",
            Dock = DockStyle.Bottom,
            Height = 32,
            ForeColor = TextMuted,
            Font = new Font("Segoe UI", 10F, FontStyle.Regular),
            TextAlign = ContentAlignment.TopLeft
        };
        header.Controls.Add(subtitle);

        return header;
    }

    private Control BuildWorkingArea()
    {
        return BuildTableCard();
    }

    private Control BuildTableCard()
    {
        var card = new CardPanel
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(0),
            Padding = new Padding(12),
            Radius = 12,
            FillColor = PanelBackground,
            FillColor2 = Color.FromArgb(9, 18, 50),
            BorderColor = BorderColor
        };

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            BackColor = Color.Transparent
        };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 62));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
        card.Controls.Add(layout);

        layout.Controls.Add(BuildTableToolbar(), 0, 0);

        tableScrollPanel = new BufferedPanel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            BackColor = Color.FromArgb(7, 13, 40),
            Padding = new Padding(0)
        };
        tableScrollPanel.SizeChanged += (_, _) =>
        {
            UpdateTableGridSize();
        };
        layout.Controls.Add(tableScrollPanel, 0, 1);

        tableGrid = new BufferedTableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = false,
            ColumnCount = 7,
            RowCount = 1,
            CellBorderStyle = TableLayoutPanelCellBorderStyle.Single,
            BackColor = Color.FromArgb(22, 32, 68),
            MinimumSize = new Size(920, 0)
        };
        ConfigureTableColumns(tableGrid);
        tableScrollPanel.Controls.Add(tableGrid);

        layout.Controls.Add(BuildTableFooter(), 0, 2);
        return card;
    }

    private Control BuildTableToolbar()
    {
        var toolbar = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 5,
            RowCount = 1,
            BackColor = Color.Transparent
        };
        toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 230F));
        toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150F));
        toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 116F));
        toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 10F));

        var title = new Label
        {
            Text = "DANH SÁCH BOOKSLOT",
            Dock = DockStyle.Fill,
            ForeColor = Color.FromArgb(245, 96, 227),
            Font = new Font("Segoe UI", 12F, FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft
        };
        toolbar.Controls.Add(title, 0, 0);

        searchBox = new TextBox
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 12, 8, 12),
            BackColor = Color.FromArgb(8, 12, 36),
            ForeColor = TextPrimary,
            BorderStyle = BorderStyle.FixedSingle,
            PlaceholderText = "Tìm tên người dùng..."
        };
        searchBox.TextChanged += (_, _) => RebuildTable();
        toolbar.Controls.Add(searchBox, 1, 0);

        statusFilter = new ComboBox
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 12, 8, 12),
            BackColor = Color.FromArgb(8, 12, 36),
            ForeColor = TextPrimary,
            FlatStyle = FlatStyle.Flat,
            DropDownStyle = ComboBoxStyle.DropDownList
        };
        statusFilter.Items.AddRange(new object[] { "Tất cả", "Đang book", "Sắp hết hạn", "Hết hạn", "Đã trả" });
        statusFilter.SelectedIndex = 0;
        statusFilter.SelectedIndexChanged += (_, _) => RebuildTable();
        toolbar.Controls.Add(statusFilter, 2, 0);

        var addButton = new AccentButton
        {
            Text = "Thêm slot",
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 12, 0, 12),
            Radius = 8,
            StartColor = AccentBlue,
            EndColor = AccentPurple,
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 9F, FontStyle.Bold)
        };
        addButton.Click += (_, _) => AddSlot();
        toolbar.Controls.Add(addButton, 3, 0);

        return toolbar;
    }

    private Control BuildTableFooter()
    {
        var footer = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 4,
            RowCount = 1,
            BackColor = Color.Transparent
        };
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 180F));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 220F));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 194F));

        selectAllBox = new CheckBox
        {
            Text = "Chạy tất cả",
            Dock = DockStyle.Fill,
            ForeColor = TextMuted,
            BackColor = Color.Transparent,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(4, 0, 0, 0)
        };
        selectAllBox.CheckedChanged += (_, _) =>
        {
            if (suppressEvents)
            {
                return;
            }

            foreach (var slot in GetVisibleSlots())
            {
                if (slot.RemainingSeconds > 0 && !slot.IsReturned)
                {
                    slot.IsCounting = selectAllBox.Checked;
                }
            }

            MarkDirty();
            RebuildTable();
            RefreshDynamicViews();
        };
        footer.Controls.Add(selectAllBox, 0, 0);

        selectedCountLabel = new Label
        {
            Text = "Đang chạy: 0",
            Dock = DockStyle.Fill,
            ForeColor = TextMuted,
            TextAlign = ContentAlignment.MiddleLeft
        };
        footer.Controls.Add(selectedCountLabel, 1, 0);

        var saveButton = new AccentButton
        {
            Text = "Lưu dữ liệu",
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 10, 12, 8),
            Radius = 8,
            StartColor = Color.FromArgb(38, 54, 112),
            EndColor = Color.FromArgb(26, 38, 92),
            ForeColor = TextPrimary,
            Font = new Font("Segoe UI", 9F, FontStyle.Bold)
        };
        saveButton.Click += (_, _) => SaveSlots(showMessage: true);
        footer.Controls.Add(saveButton, 2, 0);

        returnButton = new AccentButton
        {
            Text = "Trả slot đã chọn",
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 10, 0, 8),
            Radius = 8,
            StartColor = AccentPink,
            EndColor = Color.FromArgb(182, 30, 136),
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 9F, FontStyle.Bold)
        };
        returnButton.Click += (_, _) => ReturnSelectedSlots();
        footer.Controls.Add(returnButton, 3, 0);

        return footer;
    }

    private Control BuildReturnCard()
    {
        var card = new CardPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(16),
            Radius = 12,
            FillColor = PanelBackground,
            FillColor2 = Color.FromArgb(9, 18, 50),
            BorderColor = BorderColor
        };

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            BackColor = Color.Transparent
        };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
        card.Controls.Add(layout);

        layout.Controls.Add(new Label
        {
            Text = "TRẢ SLOT",
            Dock = DockStyle.Fill,
            ForeColor = Color.FromArgb(168, 129, 255),
            Font = new Font("Segoe UI", 13F, FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft
        }, 0, 0);

        var listBox = new CardPanel
        {
            Dock = DockStyle.Fill,
            Radius = 10,
            FillColor = Color.FromArgb(12, 17, 54),
            FillColor2 = Color.FromArgb(15, 20, 61),
            BorderColor = Color.FromArgb(33, 45, 92),
            Padding = new Padding(16)
        };

        returnEmptyLabel = new Label
        {
            Text = "Chưa có slot nào đang chạy",
            Dock = DockStyle.Top,
            Height = 34,
            ForeColor = TextPrimary,
            Font = new Font("Segoe UI", 10F, FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleCenter
        };
        listBox.Controls.Add(returnEmptyLabel);

        returnListLabel = new Label
        {
            Text = "",
            Dock = DockStyle.Fill,
            ForeColor = TextMuted,
            Font = new Font("Segoe UI", 10F, FontStyle.Regular),
            TextAlign = ContentAlignment.TopLeft,
            Padding = new Padding(0, 42, 0, 0)
        };
        listBox.Controls.Add(returnListLabel);
        layout.Controls.Add(listBox, 0, 1);

        var totalCard = new CardPanel
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 14, 0, 10),
            Radius = 8,
            FillColor = Color.FromArgb(12, 17, 45),
            FillColor2 = Color.FromArgb(14, 20, 56),
            BorderColor = Color.FromArgb(33, 45, 92),
            Padding = new Padding(14)
        };
        totalCard.Controls.Add(new Label
        {
            Text = "Tổng thời gian sẽ trừ",
            Dock = DockStyle.Top,
            Height = 26,
            ForeColor = TextMuted,
            TextAlign = ContentAlignment.MiddleCenter
        });
        returnTotalLabel = new Label
        {
            Text = "00:00:00",
            Dock = DockStyle.Fill,
            ForeColor = DangerPink,
            Font = new Font("Segoe UI", 18F, FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleCenter
        };
        totalCard.Controls.Add(returnTotalLabel);
        layout.Controls.Add(totalCard, 0, 2);

        var confirmButton = new AccentButton
        {
            Text = "Xác nhận trả slot",
            Dock = DockStyle.Fill,
            Radius = 8,
            StartColor = AccentPink,
            EndColor = AccentBlue,
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 10F, FontStyle.Bold)
        };
        confirmButton.Click += (_, _) => ReturnSelectedSlots();
        layout.Controls.Add(confirmButton, 0, 3);

        return card;
    }

    private Control BuildStatsArea()
    {
        var card = new CardPanel
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 14, 0, 0),
            Padding = new Padding(14),
            Radius = 12,
            FillColor = PanelBackground,
            FillColor2 = Color.FromArgb(9, 18, 50),
            BorderColor = BorderColor
        };

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = Color.Transparent
        };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        card.Controls.Add(layout);

        layout.Controls.Add(new Label
        {
            Text = "THỐNG KÊ NHANH",
            Dock = DockStyle.Fill,
            ForeColor = Color.FromArgb(235, 108, 230),
            Font = new Font("Segoe UI", 11F, FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleLeft
        }, 0, 0);

        var stats = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            BackColor = Color.Transparent
        };
        stats.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33F));
        stats.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33F));
        stats.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.34F));

        statActiveUsers = new Label();
        statCurrentTime = new Label();
        statCoins = new Label();
        stats.Controls.Add(CreateStatCard("Tổng người đang book", statActiveUsers), 0, 0);
        stats.Controls.Add(CreateStatCard("Tổng thời gian đang book", statCurrentTime), 1, 0);
        stats.Controls.Add(CreateStatCard("Tổng xu đã sử dụng", statCoins), 2, 0);

        layout.Controls.Add(stats, 0, 1);
        return card;
    }

    private static Control CreateStatCard(string title, Label valueLabel)
    {
        var card = new CardPanel
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 0, 14, 0),
            Radius = 8,
            FillColor = Color.FromArgb(12, 18, 55),
            FillColor2 = Color.FromArgb(14, 24, 62),
            BorderColor = Color.FromArgb(33, 45, 92),
            Padding = new Padding(18, 12, 18, 12)
        };

        card.Controls.Add(new Label
        {
            Text = title,
            Dock = DockStyle.Top,
            Height = 26,
            ForeColor = TextMuted,
            TextAlign = ContentAlignment.MiddleLeft
        });

        valueLabel.Dock = DockStyle.Fill;
        valueLabel.ForeColor = TextPrimary;
        valueLabel.Font = new Font("Segoe UI", 18F, FontStyle.Bold);
        valueLabel.TextAlign = ContentAlignment.MiddleLeft;
        card.Controls.Add(valueLabel);
        return card;
    }

    private static void ConfigureTableColumns(TableLayoutPanel table)
    {
        table.ColumnStyles.Clear();
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 44));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 132));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 178));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 112));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 128));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 58));
    }

    private void UpdateTableGridSize()
    {
        if (tableGrid is null || tableScrollPanel is null)
        {
            return;
        }

        var width = Math.Max(tableGrid.MinimumSize.Width, tableScrollPanel.ClientSize.Width - 2);
        var height = 46 + Math.Max(0, tableGrid.RowCount - 1) * 58 + 2;
        tableGrid.Size = new Size(width, height);
        tableGrid.Invalidate(true);
        tableScrollPanel.Invalidate(true);
    }

    private void RebuildTable()
    {
        if (tableGrid is null)
        {
            return;
        }

        rowControls.Clear();
        tableGrid.SuspendLayout();
        tableGrid.Controls.Clear();
        tableGrid.RowStyles.Clear();
        tableGrid.RowCount = 1;
        ConfigureTableColumns(tableGrid);

        AddHeaderRow();

        var visibleSlots = GetVisibleSlots().ToList();
        for (var i = 0; i < visibleSlots.Count; i++)
        {
            AddSlotRow(visibleSlots[i], i + 1);
        }

        tableGrid.ResumeLayout(true);
        UpdateTableGridSize();
        RefreshDynamicViews();
    }

    private void AddHeaderRow()
    {
        tableGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        AddHeaderCell("#", 0);
        AddHeaderCell("Tên người dùng", 1);
        AddHeaderCell("Thời gian hiện tại", 2);
        AddHeaderCell("Hành động", 3);
        AddHeaderCell("Book bằng xu", 4);
        AddHeaderCell("Trạng thái", 5);
        AddHeaderCell("Đếm", 6);
    }

    private void AddSlotRow(SlotRecord slot, int displayIndex)
    {
        var rowIndex = tableGrid.RowCount++;
        tableGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
        var rowBack = rowIndex % 2 == 0 ? Color.FromArgb(8, 15, 43) : Color.FromArgb(10, 17, 50);

        AddBodyLabel(displayIndex.ToString(), rowIndex, 0, rowBack, TextPrimary, ContentAlignment.MiddleCenter);
        AddBodyLabel(slot.UserName, rowIndex, 1, rowBack, TextPrimary, ContentAlignment.MiddleLeft, true);

        var currentTimeLabel = AddBodyLabel(FormatTime(slot.RemainingSeconds), rowIndex, 2, rowBack, StatusColor(slot), ContentAlignment.MiddleCenter, true);

        var actionPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            BackColor = rowBack,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Padding = new Padding(5, 10, 3, 6)
        };

        var minusButton = CreateSmallActionButton("-", AccentPink, Color.FromArgb(211, 45, 96));
        var adjustBox = new TextBox
        {
            Text = FormatTime(slot.AdjustmentSeconds),
            Width = 74,
            Height = 30,
            Margin = new Padding(4, 3, 4, 0),
            TextAlign = HorizontalAlignment.Center,
            BackColor = Color.FromArgb(28, 27, 30),
            ForeColor = TextPrimary,
            BorderStyle = BorderStyle.FixedSingle
        };
        var plusButton = CreateSmallActionButton("+", AccentBlue, Color.FromArgb(40, 96, 198));

        minusButton.Click += (_, _) => AdjustSlot(slot, adjustBox.Text, -1);
        plusButton.Click += (_, _) => AdjustSlot(slot, adjustBox.Text, 1);
        adjustBox.Leave += (_, _) =>
        {
            if (TryParseDuration(adjustBox.Text, out var seconds) && seconds > 0)
            {
                slot.AdjustmentSeconds = seconds;
                adjustBox.Text = FormatTime(seconds);
                MarkDirty();
            }
            else
            {
                adjustBox.Text = FormatTime(slot.AdjustmentSeconds);
            }
        };

        actionPanel.Controls.Add(minusButton);
        actionPanel.Controls.Add(adjustBox);
        actionPanel.Controls.Add(plusButton);
        tableGrid.Controls.Add(actionPanel, 3, rowIndex);

        var coinBox = new NumericUpDown
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(14, 12, 14, 10),
            Minimum = 0,
            Maximum = 1000000,
            Increment = 50,
            Value = slot.Coins,
            BackColor = Color.FromArgb(26, 20, 65),
            ForeColor = TextPrimary,
            BorderStyle = BorderStyle.FixedSingle,
            TextAlign = HorizontalAlignment.Center
        };
        coinBox.ValueChanged += (_, _) =>
        {
            if (suppressEvents)
            {
                return;
            }

            ApplyCoins(slot, (int)coinBox.Value);
            MarkDirty();
            RefreshDynamicViews();
        };
        tableGrid.Controls.Add(coinBox, 4, rowIndex);

        var statusLabel = AddBodyLabel(StatusText(slot), rowIndex, 5, rowBack, StatusColor(slot), ContentAlignment.MiddleCenter, true);

        var counterBox = new CheckBox
        {
            Dock = DockStyle.Fill,
            Margin = new Padding(0),
            Checked = slot.IsCounting,
            BackColor = rowBack,
            ForeColor = TextPrimary,
            CheckAlign = ContentAlignment.MiddleCenter,
            Enabled = !slot.IsReturned && slot.RemainingSeconds > 0
        };
        counterBox.CheckedChanged += (_, _) =>
        {
            if (suppressEvents)
            {
                return;
            }

            slot.IsCounting = counterBox.Checked && slot.RemainingSeconds > 0 && !slot.IsReturned;
            MarkDirty();
            RefreshDynamicViews();
        };
        tableGrid.Controls.Add(counterBox, 6, rowIndex);

        rowControls[slot.Id] = new SlotRowControls(currentTimeLabel, statusLabel, counterBox, coinBox);
    }

    private static AccentButton CreateSmallActionButton(string text, Color start, Color end)
    {
        return new AccentButton
        {
            Text = text,
            Width = 34,
            Height = 34,
            Margin = new Padding(2, 1, 2, 0),
            Radius = 7,
            StartColor = start,
            EndColor = end,
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 14F, FontStyle.Bold)
        };
    }

    private void AddHeaderCell(string text, int column)
    {
        tableGrid.Controls.Add(new Label
        {
            Text = text,
            Dock = DockStyle.Fill,
            BackColor = Color.FromArgb(17, 24, 60),
            ForeColor = Color.FromArgb(198, 207, 238),
            Font = new Font("Segoe UI", 9F, FontStyle.Regular),
            TextAlign = ContentAlignment.MiddleCenter
        }, column, 0);
    }

    private Label AddBodyLabel(
        string text,
        int row,
        int column,
        Color backColor,
        Color foreColor,
        ContentAlignment alignment,
        bool bold = false)
    {
        var label = new Label
        {
            Text = text,
            Dock = DockStyle.Fill,
            BackColor = backColor,
            ForeColor = foreColor,
            Font = new Font("Segoe UI", 10F, bold ? FontStyle.Bold : FontStyle.Regular),
            TextAlign = alignment,
            Padding = alignment == ContentAlignment.MiddleLeft ? new Padding(12, 0, 4, 0) : new Padding(0),
            AutoEllipsis = true
        };
        tableGrid.Controls.Add(label, column, row);
        return label;
    }

    private IEnumerable<SlotRecord> GetVisibleSlots()
    {
        var query = slots.AsEnumerable();

        var keyword = searchBox?.Text.Trim();
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            query = query.Where(slot => slot.UserName.Contains(keyword, StringComparison.OrdinalIgnoreCase));
        }

        var selectedStatus = statusFilter?.SelectedItem?.ToString();
        if (!string.IsNullOrWhiteSpace(selectedStatus) && selectedStatus != "Tất cả")
        {
            query = query.Where(slot => StatusText(slot) == selectedStatus);
        }

        return query.OrderBy(slot => slot.Id);
    }

    private void CountdownTimer_Tick(object? sender, EventArgs e)
    {
        var changed = false;
        foreach (var slot in slots)
        {
            if (!slot.IsCounting || slot.IsReturned || slot.RemainingSeconds <= 0)
            {
                continue;
            }

            slot.RemainingSeconds--;
            changed = true;
            if (slot.RemainingSeconds == 0)
            {
                slot.IsCounting = false;
            }
        }

        if (!changed)
        {
            return;
        }

        hasUnsavedChanges = true;
        RefreshDynamicViews();
        if ((DateTime.Now - lastSavedAt).TotalSeconds >= 5)
        {
            SaveSlots();
        }
    }

    private void RefreshDynamicViews()
    {
        suppressEvents = true;
        foreach (var slot in slots)
        {
            if (!rowControls.TryGetValue(slot.Id, out var row))
            {
                continue;
            }

            var statusText = StatusText(slot);
            var statusColor = StatusColor(statusText);
            SetLabelText(row.CurrentTime, FormatTime(slot.RemainingSeconds));
            SetControlForeColor(row.CurrentTime, statusColor);
            SetLabelText(row.Status, statusText);
            SetControlForeColor(row.Status, statusColor);

            var counterEnabled = !slot.IsReturned && slot.RemainingSeconds > 0;
            if (row.Counter.Enabled != counterEnabled)
            {
                row.Counter.Enabled = counterEnabled;
            }

            var counterChecked = slot.IsCounting && counterEnabled;
            if (row.Counter.Checked != counterChecked)
            {
                row.Counter.Checked = counterChecked;
            }

            var coinValue = Math.Clamp(slot.Coins, (int)row.Coins.Minimum, (int)row.Coins.Maximum);
            if (row.Coins.Value != coinValue)
            {
                row.Coins.Value = coinValue;
            }
        }

        var visibleSlots = GetVisibleSlots().ToList();
        var selectableVisible = visibleSlots.Where(slot => !slot.IsReturned && slot.RemainingSeconds > 0).ToList();
        var selectAllChecked = selectableVisible.Count > 0 && selectableVisible.All(slot => slot.IsCounting);
        if (selectAllBox.Checked != selectAllChecked)
        {
            selectAllBox.Checked = selectAllChecked;
        }

        var selectAllEnabled = selectableVisible.Count > 0;
        if (selectAllBox.Enabled != selectAllEnabled)
        {
            selectAllBox.Enabled = selectAllEnabled;
        }
        suppressEvents = false;

        var running = slots.Where(slot => slot.IsCounting && !slot.IsReturned && slot.RemainingSeconds > 0).ToList();
        var active = slots.Where(slot => !slot.IsReturned && slot.RemainingSeconds > 0).ToList();

        SetLabelText(selectedCountLabel, $"Đang chạy: {running.Count}");
        if (returnButton.Enabled != (running.Count > 0))
        {
            returnButton.Enabled = running.Count > 0;
        }

        if (returnEmptyLabel is not null && returnListLabel is not null)
        {
            if (running.Count == 0)
            {
                SetLabelText(returnEmptyLabel, "Chưa có slot nào đang chạy");
                SetLabelText(returnListLabel, "Tick ô Đếm ở cuối dòng để thời gian slot bắt đầu giảm. Bỏ tick thì slot đó sẽ dừng đếm.");
            }
            else
            {
                SetLabelText(returnEmptyLabel, $"{running.Count} slot đang chạy");
                var returnListText = string.Join(Environment.NewLine, running.Take(8).Select(slot => $"{slot.UserName} - {FormatTime(slot.RemainingSeconds)}"));
                if (running.Count > 8)
                {
                    returnListText += $"{Environment.NewLine}+ {running.Count - 8} slot khác";
                }

                SetLabelText(returnListLabel, returnListText);
            }
        }

        if (returnTotalLabel is not null)
        {
            SetLabelText(returnTotalLabel, FormatTime(running.Sum(slot => slot.RemainingSeconds)));
        }

        SetLabelText(statActiveUsers, $"{active.Count} người");
        SetLabelText(statCurrentTime, FormatTime(active.Sum(slot => slot.RemainingSeconds)));
        SetLabelText(statCoins, slots.Sum(slot => slot.Coins).ToString("N0"));
    }

    private static void SetLabelText(Label label, string text)
    {
        if (label.Text != text)
        {
            label.Text = text;
        }
    }

    private static void SetControlForeColor(Control control, Color color)
    {
        if (control.ForeColor != color)
        {
            control.ForeColor = color;
        }
    }

    private void AdjustSlot(SlotRecord slot, string adjustmentText, int direction)
    {
        if (!TryParseDuration(adjustmentText, out var seconds) || seconds <= 0)
        {
            MessageBox.Show(this, "Vui lòng nhập thời gian theo dạng HH:mm:ss.", "Thời gian không hợp lệ", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        slot.AdjustmentSeconds = seconds;
        slot.IsReturned = false;
        slot.RemainingSeconds = Math.Max(0, slot.RemainingSeconds + direction * seconds);
        if (slot.RemainingSeconds == 0)
        {
            slot.IsCounting = false;
        }

        MarkDirty();
        RefreshDynamicViews();
    }

    private static void ApplyCoins(SlotRecord slot, int coins)
    {
        var oldOriginalSeconds = Math.Max(0, slot.OriginalSeconds);
        var elapsedSeconds = Math.Max(0, oldOriginalSeconds - Math.Max(0, slot.RemainingSeconds));
        var newOriginalSeconds = SecondsFromCoins(coins);

        slot.Coins = coins;
        slot.OriginalSeconds = newOriginalSeconds;
        slot.RemainingSeconds = Math.Max(0, newOriginalSeconds - elapsedSeconds);

        if (slot.RemainingSeconds == 0)
        {
            slot.IsCounting = false;
        }
    }

    private void AddSlot()
    {
        using var dialog = new SlotEditorForm();
        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        var originalSeconds = SecondsFromCoins(dialog.CoinsValue);
        var slot = new SlotRecord
        {
            Id = nextId++,
            UserName = dialog.UserNameValue,
            OriginalSeconds = originalSeconds,
            RemainingSeconds = originalSeconds,
            AdjustmentSeconds = 15 * 60,
            Coins = dialog.CoinsValue,
            IsCounting = false,
            IsReturned = false
        };

        slots.Add(slot);
        MarkDirty();
        RebuildTable();
        SaveSlots();
    }

    private void ReturnSelectedSlots()
    {
        var running = slots.Where(slot => slot.IsCounting && !slot.IsReturned && slot.RemainingSeconds > 0).ToList();
        if (running.Count == 0)
        {
            MessageBox.Show(this, "Chưa có slot nào đang được tick Đếm.", "Trả slot", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var names = string.Join(", ", running.Select(slot => slot.UserName));
        var confirm = MessageBox.Show(
            this,
            $"Xác nhận trả {running.Count} slot đang chạy?\n\n{names}",
            "Xác nhận trả slot",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question);

        if (confirm != DialogResult.Yes)
        {
            return;
        }

        foreach (var slot in running)
        {
            slot.IsCounting = false;
            slot.IsReturned = true;
            slot.RemainingSeconds = 0;
        }

        MarkDirty();
        RebuildTable();
        SaveSlots();
    }

    private void LoadSlots()
    {
        try
        {
            if (File.Exists(dataFilePath))
            {
                var json = File.ReadAllText(dataFilePath);
                var loaded = JsonSerializer.Deserialize<List<SlotRecord>>(json);
                if (loaded is { Count: > 0 })
                {
                    slots.AddRange(loaded);
                    nextId = slots.Max(slot => slot.Id) + 1;
                    return;
                }
            }
        }
        catch
        {
        }
    }

    private void SaveSlots(bool showMessage = false)
    {
        if (!hasUnsavedChanges && !showMessage)
        {
            return;
        }

        try
        {
            var json = JsonSerializer.Serialize(slots, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(dataFilePath, json);
            hasUnsavedChanges = false;
            lastSavedAt = DateTime.Now;
            if (showMessage)
            {
                MessageBox.Show(this, "Đã lưu dữ liệu.", "Lưu dữ liệu", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }
        catch (Exception ex)
        {
            if (showMessage)
            {
                MessageBox.Show(this, $"Không thể lưu dữ liệu:\n{ex.Message}", "Lỗi lưu dữ liệu", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }

    private void MarkDirty()
    {
        hasUnsavedChanges = true;
    }

    private static string StatusText(SlotRecord slot)
    {
        if (slot.IsReturned)
        {
            return "Đã trả";
        }

        if (slot.RemainingSeconds <= 0)
        {
            return "Hết hạn";
        }

        return slot.RemainingSeconds <= 15 * 60 ? "Sắp hết hạn" : "Đang book";
    }

    private static Color StatusColor(SlotRecord slot)
    {
        return StatusColor(StatusText(slot));
    }

    private static Color StatusColor(string statusText)
    {
        return statusText switch
        {
            "Đang book" => SuccessGreen,
            "Sắp hết hạn" => WarningOrange,
            "Đã trả" => TextMuted,
            _ => DangerPink
        };
    }

    private static bool TryParseDuration(string value, out int seconds)
    {
        seconds = 0;
        var parts = value.Trim().Split(':');
        if (parts.Length != 3)
        {
            return false;
        }

        if (!int.TryParse(parts[0], out var hours) ||
            !int.TryParse(parts[1], out var minutes) ||
            !int.TryParse(parts[2], out var secs) ||
            hours < 0 ||
            minutes is < 0 or > 59 ||
            secs is < 0 or > 59)
        {
            return false;
        }

        seconds = hours * 3600 + minutes * 60 + secs;
        return true;
    }

    private static int SecondsFromCoins(int coins)
    {
        return (int)Math.Round(Math.Max(0, coins) * 3600.0 / CoinsPerHour);
    }

    private static string FormatTime(int totalSeconds)
    {
        totalSeconds = Math.Max(0, totalSeconds);
        var hours = totalSeconds / 3600;
        var minutes = totalSeconds % 3600 / 60;
        var seconds = totalSeconds % 60;
        return $"{hours:00}:{minutes:00}:{seconds:00}";
    }

    private sealed record SlotRowControls(Label CurrentTime, Label Status, CheckBox Counter, NumericUpDown Coins);

}

public sealed class SlotRecord
{
    public int Id { get; set; }
    public string UserName { get; set; } = "";
    public int OriginalSeconds { get; set; }
    public int RemainingSeconds { get; set; }
    public int AdjustmentSeconds { get; set; } = 900;
    public int Coins { get; set; } = 150;
    public bool IsCounting { get; set; }
    public bool IsReturned { get; set; }
}

public sealed class SlotEditorForm : Form
{
    private readonly TextBox nameBox = new();
    private readonly NumericUpDown coinsBox = new();

    public string UserNameValue { get; private set; } = "";
    public int CoinsValue { get; private set; }

    public SlotEditorForm()
    {
        Text = "Thêm slot";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(380, 170);
        BackColor = Color.FromArgb(8, 12, 36);
        ForeColor = Color.White;
        Font = new Font("Segoe UI", 10F);

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 3,
            Padding = new Padding(18),
            BackColor = Color.Transparent
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        Controls.Add(layout);

        AddDialogLabel(layout, "Tên người dùng", 0);
        nameBox.Dock = DockStyle.Fill;
        nameBox.Margin = new Padding(0, 7, 0, 7);
        nameBox.BackColor = Color.FromArgb(15, 23, 64);
        nameBox.ForeColor = Color.White;
        nameBox.BorderStyle = BorderStyle.FixedSingle;
        layout.Controls.Add(nameBox, 1, 0);

        AddDialogLabel(layout, "Book bằng xu", 1);
        coinsBox.Dock = DockStyle.Fill;
        coinsBox.Margin = new Padding(0, 7, 0, 7);
        coinsBox.Minimum = 1;
        coinsBox.Maximum = 1000000;
        coinsBox.Value = 200;
        coinsBox.Increment = 50;
        coinsBox.BackColor = Color.FromArgb(15, 23, 64);
        coinsBox.ForeColor = Color.White;
        coinsBox.TextAlign = HorizontalAlignment.Center;
        layout.Controls.Add(coinsBox, 1, 1);

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            BackColor = Color.Transparent
        };
        var ok = new Button
        {
            Text = "Thêm",
            Width = 90,
            Height = 34,
            BackColor = Color.FromArgb(238, 55, 140),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            DialogResult = DialogResult.None
        }.WithNoBorder();
        ok.Click += (_, _) => Submit();

        var cancel = new Button
        {
            Text = "Hủy",
            Width = 90,
            Height = 34,
            BackColor = Color.FromArgb(34, 43, 80),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            DialogResult = DialogResult.Cancel
        }.WithNoBorder();

        buttons.Controls.Add(ok);
        buttons.Controls.Add(cancel);
        layout.SetColumnSpan(buttons, 2);
        layout.Controls.Add(buttons, 0, 2);

        AcceptButton = ok;
        CancelButton = cancel;
    }

    private static void AddDialogLabel(TableLayoutPanel layout, string text, int row)
    {
        layout.Controls.Add(new Label
        {
            Text = text,
            Dock = DockStyle.Fill,
            ForeColor = Color.FromArgb(198, 207, 238),
            TextAlign = ContentAlignment.MiddleLeft
        }, 0, row);
    }

    private void Submit()
    {
        var userName = nameBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(userName))
        {
            MessageBox.Show(this, "Vui lòng nhập tên người dùng.", "Thiếu tên", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        UserNameValue = userName;
        CoinsValue = (int)coinsBox.Value;
        DialogResult = DialogResult.OK;
        Close();
    }

}

public sealed class CardPanel : Panel
{
    public int Radius { get; set; } = 10;
    public Color FillColor { get; set; } = Color.FromArgb(10, 16, 47);
    public Color FillColor2 { get; set; } = Color.FromArgb(13, 22, 58);
    public Color BorderColor { get; set; } = Color.FromArgb(38, 53, 104);

    public CardPanel()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        BackColor = Color.FromArgb(4, 8, 28);
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.Clear(BackColor);
        using var path = CreateRoundPath(ClientRectangle, Radius);
        using var brush = new LinearGradientBrush(ClientRectangle, FillColor, FillColor2, LinearGradientMode.ForwardDiagonal);
        e.Graphics.FillPath(brush, path);
        using var pen = new Pen(BorderColor);
        e.Graphics.DrawPath(pen, path);
    }

    protected override void OnResize(EventArgs eventargs)
    {
        base.OnResize(eventargs);
        Parent?.Invalidate(Bounds, true);
        Invalidate(true);
    }

    private static GraphicsPath CreateRoundPath(Rectangle rect, int radius)
    {
        var path = new GraphicsPath();
        var diameter = radius * 2;
        var bounds = new Rectangle(rect.X, rect.Y, rect.Width - 1, rect.Height - 1);
        if (diameter <= 0)
        {
            path.AddRectangle(bounds);
            return path;
        }

        path.AddArc(bounds.Left, bounds.Top, diameter, diameter, 180, 90);
        path.AddArc(bounds.Right - diameter, bounds.Top, diameter, diameter, 270, 90);
        path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(bounds.Left, bounds.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
    }
}

public sealed class BufferedPanel : Panel
{
    public BufferedPanel()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
    }
}

public sealed class BufferedTableLayoutPanel : TableLayoutPanel
{
    public BufferedTableLayoutPanel()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
    }
}

public sealed class AccentButton : Button
{
    public Color StartColor { get; set; } = Color.FromArgb(238, 55, 140);
    public Color EndColor { get; set; } = Color.FromArgb(51, 142, 255);
    public int Radius { get; set; } = 8;

    public AccentButton()
    {
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        UseVisualStyleBackColor = false;
        Cursor = Cursors.Hand;
    }

    protected override void OnPaint(PaintEventArgs pevent)
    {
        pevent.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        var disabledStart = Color.FromArgb(36, 44, 72);
        var disabledEnd = Color.FromArgb(27, 34, 58);
        using var path = CreateRoundPath(rect, Radius);
        using var brush = new LinearGradientBrush(rect, Enabled ? StartColor : disabledStart, Enabled ? EndColor : disabledEnd, LinearGradientMode.Horizontal);
        pevent.Graphics.FillPath(brush, path);
        using var pen = new Pen(Color.FromArgb(65, 80, 132));
        pevent.Graphics.DrawPath(pen, path);

        TextRenderer.DrawText(
            pevent.Graphics,
            Text,
            Font,
            rect,
            Enabled ? ForeColor : Color.FromArgb(128, 137, 166),
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
    }

    private static GraphicsPath CreateRoundPath(Rectangle rect, int radius)
    {
        var path = new GraphicsPath();
        var diameter = radius * 2;
        if (diameter <= 0)
        {
            path.AddRectangle(rect);
            return path;
        }

        path.AddArc(rect.Left, rect.Top, diameter, diameter, 180, 90);
        path.AddArc(rect.Right - diameter, rect.Top, diameter, diameter, 270, 90);
        path.AddArc(rect.Right - diameter, rect.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(rect.Left, rect.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
    }
}

public static class ButtonExtensions
{
    public static T WithNoBorder<T>(this T button) where T : Button
    {
        button.FlatAppearance.BorderSize = 0;
        button.UseVisualStyleBackColor = false;
        return button;
    }
}
