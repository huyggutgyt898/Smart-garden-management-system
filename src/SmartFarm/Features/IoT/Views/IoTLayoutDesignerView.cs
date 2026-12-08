using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text.Json;
using System.Windows.Forms;
using SmartFarm.Features.IoT.Models;
using SmartFarm.UI.Controls;
using SmartFarm.UI.Theme;

namespace SmartFarm.Features.IoT.Views;

public sealed class IoTLayoutDesignerView : UserControl
{
    private const int DefaultWidgetWidth = 460;
    private readonly bool canEdit;
    private readonly Panel pageViewport = new();
    private readonly TableLayoutPanel pageStack = new();
    private readonly TableLayoutPanel header = new();
    private readonly FlowLayoutPanel actions = new();
    private readonly TableLayoutPanel workspace = new();
    private readonly CardPanel toolbox = new();
    private readonly CardPanel canvasCard = new();
    private readonly Panel canvas = new();
    private readonly CardPanel propertiesCard = new();
    private readonly AppButton previewButton = new();
    private readonly AppButton saveButton = new();
    private readonly Label statusLabel = new();
    private readonly Label selectedName = new();
    private readonly AppTextBox nameInput = new();
    private readonly NumericUpDown xInput = CreateNumberInput(0, 10000);
    private readonly NumericUpDown yInput = CreateNumberInput(0, 10000);
    private readonly NumericUpDown widthInput = CreateNumberInput(220, 2000);
    private readonly NumericUpDown heightInput = CreateNumberInput(96, 2000);
    private readonly List<DesignerWidget> widgets = new();
    private DesignerWidget? selectedWidget;
    private DesignerWidget? draggedWidget;
    private Point dragStartOnCanvas;
    private Point dragStartLocation;
    private bool syncingProperties;
    private bool previewMode;
    private WorkspaceMode workspaceMode = WorkspaceMode.Unset;
    private HeaderMode headerMode = HeaderMode.Unset;

    public IoTLayoutDesignerView(bool canEdit)
    {
        this.canEdit = canEdit;
        BackColor = AppColors.Background;
        BuildView();
        LoadLayout();
        ConfigureLayout();
        Resize += (_, _) => ConfigureLayout();
    }

    private void BuildView()
    {
        pageViewport.Dock = DockStyle.Fill;
        pageViewport.AutoScroll = true;
        pageViewport.BackColor = AppColors.Background;
        Controls.Add(pageViewport);

        pageStack.Dock = DockStyle.Top;
        pageStack.AutoSize = true;
        pageStack.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        pageStack.ColumnCount = 1;
        pageStack.RowCount = 3;
        pageStack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        pageStack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        pageStack.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
        pageStack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        pageViewport.Controls.Add(pageStack);

        header.AutoSize = true;
        header.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        header.Margin = new Padding(0, 0, 0, 6);
        header.Controls.Add(CreateHeading("Trình thiết kế"), 0, 0);
        pageStack.Controls.Add(header, 0, 0);

        actions.AutoSize = true;
        actions.AutoScroll = true;
        actions.WrapContents = false;
        actions.FlowDirection = FlowDirection.LeftToRight;
        actions.Margin = Padding.Empty;
        previewButton.Text = "Xem trước";
        previewButton.Kind = ButtonKind.Secondary;
        previewButton.Width = 110;
        previewButton.MinimumSize = new Size(110, 40);
        previewButton.Click += (_, _) => TogglePreview();
        saveButton.Text = "Lưu bố cục";
        saveButton.Width = 140;
        saveButton.MinimumSize = new Size(140, 40);
        saveButton.Enabled = canEdit;
        saveButton.Click += (_, _) => SaveLayout();
        actions.Controls.Add(previewButton);
        actions.Controls.Add(saveButton);
        pageStack.Controls.Add(statusLabel, 0, 1);
        statusLabel.AutoSize = false;
        statusLabel.AutoEllipsis = true;
        statusLabel.Dock = DockStyle.Fill;
        statusLabel.Font = AppFonts.Small;
        statusLabel.ForeColor = AppColors.TextMuted;
        statusLabel.TextAlign = ContentAlignment.MiddleLeft;
        statusLabel.Margin = Padding.Empty;

        BuildToolbox();
        BuildCanvas();
        BuildProperties();
        BuildWorkspace();
    }

    private void BuildToolbox()
    {
        toolbox.Padding = new Padding(14);
        toolbox.Margin = new Padding(0, 0, 10, 0);
        var body = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true,
            BackColor = AppColors.Card,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };
        body.Controls.Add(CreatePaletteButton("Thêm LED xanh", "LedGreen"));
        body.Controls.Add(CreatePaletteButton("Thêm LED đỏ", "LedRed"));
        body.Controls.Add(CreatePaletteButton("Thêm máy bơm", "Pump"));
        body.Controls.Add(CreatePaletteButton("Thêm cảm biến", "Sensor"));
        body.Controls.Add(new Label
        {
            AutoSize = true,
            MaximumSize = new Size(160, 0),
            Text = "Bấm để thêm control; kéo tay cầm trên canvas để di chuyển.",
            Font = AppFonts.Small,
            ForeColor = AppColors.TextMuted,
            Margin = new Padding(0, 10, 0, 0)
        });
        AddCardContents(toolbox, "Control", body);
    }

    private AppButton CreatePaletteButton(string text, string kind)
    {
        var button = new AppButton
        {
            Text = text,
            Kind = ButtonKind.Secondary,
            Width = 140,
            MinimumSize = new Size(140, 40),
            Enabled = canEdit,
            Margin = new Padding(0, 0, 0, 8)
        };
        button.Click += (_, _) => AddWidget(IoTLayoutStore.CreateEntry(kind), null, true);
        return button;
    }

    private void BuildCanvas()
    {
        canvasCard.Padding = new Padding(14);
        canvasCard.Margin = new Padding(0, 0, 10, 0);
        canvasCard.MinimumSize = new Size(280, 400);
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = AppColors.Card,
            Margin = Padding.Empty
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.Controls.Add(new Label
        {
            Text = "Bố cục vườn A",
            Dock = DockStyle.Fill,
            Font = AppFonts.CardTitle,
            ForeColor = AppColors.TextPrimary,
            TextAlign = ContentAlignment.MiddleLeft
        }, 0, 0);
        canvas.Dock = DockStyle.Fill;
        canvas.AutoScroll = true;
        canvas.BackColor = AppColors.Background;
        canvas.Resize += (_, _) => UpdateCanvasExtent();
        layout.Controls.Add(canvas, 0, 1);
        canvasCard.Controls.Add(layout);
    }

    private void BuildProperties()
    {
        propertiesCard.Padding = new Padding(14);
        propertiesCard.MinimumSize = new Size(220, 260);

        var fields = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true,
            BackColor = AppColors.Card,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };
        selectedName.AutoSize = true;
        selectedName.Text = "Chưa chọn control";
        selectedName.Font = AppFonts.CardTitle;
        selectedName.ForeColor = AppColors.TextPrimary;
        selectedName.Margin = new Padding(0, 0, 0, 14);
        fields.Controls.Add(selectedName);

        nameInput.Dock = DockStyle.Top;
        nameInput.Height = 36;
        nameInput.TextChanged += (_, _) => ApplyName();
        fields.Controls.Add(CreateTextField("Tên control", nameInput));

        ConfigureNumberInput(xInput);
        ConfigureNumberInput(yInput);
        ConfigureNumberInput(widthInput);
        ConfigureNumberInput(heightInput);
        xInput.ValueChanged += (_, _) => ApplyBounds();
        yInput.ValueChanged += (_, _) => ApplyBounds();
        widthInput.ValueChanged += (_, _) => ApplyBounds();
        heightInput.ValueChanged += (_, _) => ApplyBounds();
        fields.Controls.Add(CreateNumberPair("Vị trí", "X", xInput, "Y", yInput));
        fields.Controls.Add(CreateNumberPair("Kích thước", "Rộng", widthInput, "Cao", heightInput));

        var hint = new Label
        {
            AutoSize = true,
            MaximumSize = new Size(220, 0),
            Text = canEdit
                ? "Có thể kéo control trực tiếp trên canvas hoặc chỉnh vị trí tại đây."
                : "Bạn chỉ có quyền xem bố cục này.",
            Font = AppFonts.Small,
            ForeColor = AppColors.TextMuted,
            Margin = new Padding(0, 6, 0, 0)
        };
        fields.Controls.Add(hint);
        AddCardContents(propertiesCard, "Thuộc tính", fields);
        SetPropertyInputsEnabled(false);
    }

    private void BuildWorkspace()
    {
        workspace.Dock = DockStyle.Top;
        workspace.BackColor = AppColors.Background;
        workspace.Margin = Padding.Empty;
        pageStack.Controls.Add(workspace, 0, 2);
        pageViewport.Resize += (_, _) =>
        {
            int width = Math.Max(1, pageViewport.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 4);
            pageStack.Width = width;
            ConfigureLayout(width);
        };
    }

    private void ConfigureLayout(int? requestedWidth = null)
    {
        int width = requestedWidth ?? Math.Max(1, ClientSize.Width);
        ConfigureHeader(width);
        WorkspaceMode nextMode = previewMode
            ? WorkspaceMode.Preview
            : width < 640 ? WorkspaceMode.Narrow
            : width < 1080 ? WorkspaceMode.Compact
            : WorkspaceMode.Wide;
        if (nextMode == workspaceMode) return;
        workspaceMode = nextMode;

        workspace.SuspendLayout();
        workspace.Controls.Clear();
        workspace.ColumnStyles.Clear();
        workspace.RowStyles.Clear();
        workspace.ColumnCount = 1;

        if (nextMode == WorkspaceMode.Preview)
        {
            workspace.RowCount = 1;
            workspace.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            workspace.Height = 540;
            canvasCard.Margin = Padding.Empty;
            workspace.Controls.Add(canvasCard, 0, 0);
        }
        else if (nextMode == WorkspaceMode.Wide)
        {
            workspace.ColumnCount = 3;
            workspace.RowCount = 1;
            workspace.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 180));
            workspace.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            workspace.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 270));
            workspace.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            workspace.Height = 520;
            toolbox.Margin = new Padding(0, 0, 10, 0);
            canvasCard.Margin = new Padding(0, 0, 10, 0);
            propertiesCard.Margin = Padding.Empty;
            workspace.Controls.Add(toolbox, 0, 0);
            workspace.Controls.Add(canvasCard, 1, 0);
            workspace.Controls.Add(propertiesCard, 2, 0);
        }
        else if (nextMode == WorkspaceMode.Compact)
        {
            workspace.ColumnCount = 2;
            workspace.RowCount = 2;
            workspace.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 170));
            workspace.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            workspace.RowStyles.Add(new RowStyle(SizeType.Absolute, 440));
            workspace.RowStyles.Add(new RowStyle(SizeType.Absolute, 280));
            workspace.Height = 734;
            toolbox.Margin = new Padding(0, 0, 10, 0);
            canvasCard.Margin = Padding.Empty;
            propertiesCard.Margin = Padding.Empty;
            workspace.Controls.Add(toolbox, 0, 0);
            workspace.Controls.Add(canvasCard, 1, 0);
            workspace.Controls.Add(propertiesCard, 0, 1);
            workspace.SetColumnSpan(propertiesCard, 2);
        }
        else
        {
            workspace.RowCount = 3;
            workspace.RowStyles.Add(new RowStyle(SizeType.Absolute, 190));
            workspace.RowStyles.Add(new RowStyle(SizeType.Absolute, 460));
            workspace.RowStyles.Add(new RowStyle(SizeType.Absolute, 290));
            workspace.Height = 956;
            toolbox.Margin = Padding.Empty;
            canvasCard.Margin = Padding.Empty;
            propertiesCard.Margin = Padding.Empty;
            workspace.Controls.Add(toolbox, 0, 0);
            workspace.Controls.Add(canvasCard, 0, 1);
            workspace.Controls.Add(propertiesCard, 0, 2);
        }

        workspace.ResumeLayout(true);
        UpdateCanvasExtent();
    }

    private void ConfigureHeader(int width)
    {
        HeaderMode nextMode = width < 620 ? HeaderMode.Stacked : HeaderMode.Inline;
        if (nextMode == headerMode) return;
        headerMode = nextMode;
        header.SuspendLayout();
        header.Controls.Clear();
        header.ColumnStyles.Clear();
        header.RowStyles.Clear();
        if (nextMode == HeaderMode.Inline)
        {
            header.ColumnCount = 2;
            header.RowCount = 1;
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            header.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
            actions.FlowDirection = FlowDirection.RightToLeft;
            previewButton.Width = 110;
            previewButton.MinimumSize = new Size(110, 40);
            saveButton.Width = 140;
            saveButton.MinimumSize = new Size(140, 40);
            header.Controls.Add(CreateHeading("Trình thiết kế"), 0, 0);
            header.Controls.Add(actions, 1, 0);
        }
        else
        {
            header.ColumnCount = 1;
            header.RowCount = 2;
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            header.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
            header.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
            actions.FlowDirection = FlowDirection.LeftToRight;
            previewButton.Width = 100;
            previewButton.MinimumSize = new Size(100, 40);
            saveButton.Width = 120;
            saveButton.MinimumSize = new Size(120, 40);
            header.Controls.Add(CreateHeading("Trình thiết kế"), 0, 0);
            header.Controls.Add(actions, 0, 1);
        }
        header.ResumeLayout(true);
    }

    private static Label CreateHeading(string text) => new()
    {
        AutoSize = true,
        Text = text,
        Font = AppFonts.CardTitle,
        ForeColor = AppColors.TextPrimary,
        TextAlign = ContentAlignment.MiddleLeft,
        Margin = Padding.Empty
    };

    private static void AddCardContents(CardPanel card, string title, Control body)
    {
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            BackColor = AppColors.Card,
            Margin = Padding.Empty
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.Controls.Add(new Label
        {
            Text = title,
            Dock = DockStyle.Fill,
            Font = AppFonts.CardTitle,
            ForeColor = AppColors.TextPrimary,
            TextAlign = ContentAlignment.MiddleLeft
        }, 0, 0);
        body.Dock = DockStyle.Fill;
        layout.Controls.Add(body, 0, 1);
        card.Controls.Add(layout);
    }

    private static Control CreateTextField(string title, Control input)
    {
        var field = new TableLayoutPanel
        {
            Width = 220,
            Height = 64,
            ColumnCount = 1,
            RowCount = 2,
            Margin = new Padding(0, 0, 0, 8)
        };
        field.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        field.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
        field.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        field.Controls.Add(new Label
        {
            Text = title,
            Dock = DockStyle.Fill,
            Font = AppFonts.Small,
            ForeColor = AppColors.TextSecondary
        }, 0, 0);
        input.Dock = DockStyle.Fill;
        field.Controls.Add(input, 0, 1);
        return field;
    }

    private static Control CreateNumberPair(
        string title,
        string firstLabel,
        NumericUpDown first,
        string secondLabel,
        NumericUpDown second)
    {
        var pair = new TableLayoutPanel
        {
            Width = 220,
            Height = 76,
            ColumnCount = 2,
            RowCount = 2,
            Margin = new Padding(0, 0, 0, 8)
        };
        pair.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        pair.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        pair.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
        pair.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        pair.Controls.Add(new Label
        {
            Text = title + " · " + firstLabel,
            Dock = DockStyle.Fill,
            Font = AppFonts.Small,
            ForeColor = AppColors.TextSecondary
        }, 0, 0);
        pair.Controls.Add(new Label
        {
            Text = secondLabel,
            Dock = DockStyle.Fill,
            Font = AppFonts.Small,
            ForeColor = AppColors.TextSecondary
        }, 1, 0);
        first.Dock = DockStyle.Fill;
        second.Dock = DockStyle.Fill;
        first.Margin = new Padding(0, 0, 6, 0);
        second.Margin = Padding.Empty;
        pair.Controls.Add(first, 0, 1);
        pair.Controls.Add(second, 1, 1);
        return pair;
    }

    private static NumericUpDown CreateNumberInput(int minimum, int maximum) => new()
    {
        Minimum = minimum,
        Maximum = maximum,
        Increment = 4,
        Font = AppFonts.Body,
        BackColor = AppColors.Card,
        ForeColor = AppColors.TextPrimary,
        ThousandsSeparator = false
    };

    private static void ConfigureNumberInput(NumericUpDown input)
    {
        input.Enabled = false;
        input.Height = 36;
    }

    private void LoadLayout()
    {
        IReadOnlyList<IoTLayoutItem> entries;
        try
        {
            entries = IoTLayoutStore.Load(LayoutFilePath);
            statusLabel.Text = File.Exists(LayoutFilePath) ? "Đã tải bố cục đã lưu." : "Bố cục mẫu · chưa lưu.";
            statusLabel.ForeColor = AppColors.TextMuted;
        }
        catch (IOException exception)
        {
            entries = IoTLayoutStore.CreateDefaultLayout();
            SetStatus("Không đọc được bố cục đã lưu: " + exception.Message, AppColors.Error);
        }
        catch (UnauthorizedAccessException exception)
        {
            entries = IoTLayoutStore.CreateDefaultLayout();
            SetStatus("Không có quyền đọc bố cục đã lưu: " + exception.Message, AppColors.Error);
        }
        catch (JsonException exception)
        {
            entries = IoTLayoutStore.CreateDefaultLayout();
            SetStatus("Bố cục đã lưu không hợp lệ: " + exception.Message, AppColors.Error);
        }

        foreach (IoTLayoutItem entry in entries)
            AddWidget(entry, null, false);
        if (widgets.Count > 0) SelectWidget(widgets[0]);
    }

    private void SaveLayout()
    {
        var entries = new List<IoTLayoutItem>(widgets.Count);
        foreach (DesignerWidget widget in widgets)
        {
            entries.Add(new IoTLayoutItem(widget.Kind, widget.TitleLabel.Text, widget.Left, widget.Top, widget.Width, widget.Height));
        }

        try
        {
            IoTLayoutStore.Save(LayoutFilePath, entries);
            SetStatus("Đã lưu bố cục trên máy này.", AppColors.TextSecondary);
        }
        catch (IOException exception)
        {
            SetStatus("Không lưu được bố cục: " + exception.Message, AppColors.Error);
        }
        catch (UnauthorizedAccessException exception)
        {
            SetStatus("Không có quyền lưu bố cục: " + exception.Message, AppColors.Error);
        }
        catch (JsonException exception)
        {
            SetStatus("Bố cục không hợp lệ, chưa lưu: " + exception.Message, AppColors.Error);
        }
    }

    private void SetStatus(string text, Color color)
    {
        statusLabel.Text = text;
        statusLabel.ForeColor = color;
    }

    private static string LayoutFilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "SmartFarm",
        "iot-layout.json");

    private void AddWidget(IoTLayoutItem entry, Point? location, bool select)
    {
        if (!canEdit && select) return;
        Point widgetLocation = location ?? NextWidgetLocation();
        widgetLocation = new Point(Math.Clamp(widgetLocation.X, 0, 10000), Math.Clamp(widgetLocation.Y, 0, 10000));
        var widget = new DesignerWidget(entry, canEdit)
        {
            Location = widgetLocation,
            Size = new Size(entry.Width, entry.Height)
        };
        widget.TitleLabel.Click += (_, _) => SelectWidget(widget);
        widget.DragHandle.MouseDown += (_, e) => BeginMove(widget, e);
        widget.DragHandle.MouseMove += (_, e) => MoveWidget(widget, e);
        widget.DragHandle.MouseUp += (_, _) => EndMove(widget);
        canvas.Controls.Add(widget);
        widgets.Add(widget);
        if (select) SelectWidget(widget);
        UpdateCanvasExtent();
        if (select) SetStatus("Có thay đổi chưa lưu.", AppColors.TextMuted);
    }

    private Point NextWidgetLocation()
    {
        int bottom = 20;
        foreach (DesignerWidget widget in widgets)
            bottom = Math.Max(bottom, widget.Bottom + 16);
        return new Point(20, bottom);
    }

    private void BeginMove(DesignerWidget widget, MouseEventArgs e)
    {
        if (!canEdit || previewMode || e.Button != MouseButtons.Left) return;
        SelectWidget(widget);
        draggedWidget = widget;
        dragStartOnCanvas = canvas.PointToClient(widget.DragHandle.PointToScreen(e.Location));
        dragStartLocation = widget.Location;
        widget.DragHandle.Capture = true;
    }

    private void MoveWidget(DesignerWidget widget, MouseEventArgs e)
    {
        if (!canEdit || previewMode || !ReferenceEquals(draggedWidget, widget) ||
            !widget.DragHandle.Capture || (Control.MouseButtons & MouseButtons.Left) == 0)
            return;

        Point current = canvas.PointToClient(widget.DragHandle.PointToScreen(e.Location));
        int left = Math.Clamp(dragStartLocation.X + current.X - dragStartOnCanvas.X, 0, 10000);
        int top = Math.Clamp(dragStartLocation.Y + current.Y - dragStartOnCanvas.Y, 0, 10000);
        widget.Location = new Point(left, top);
        UpdateCanvasExtent();
    }

    private void EndMove(DesignerWidget widget)
    {
        if (!ReferenceEquals(draggedWidget, widget)) return;
        widget.DragHandle.Capture = false;
        draggedWidget = null;
        RefreshProperties();
        SetStatus("Có thay đổi chưa lưu.", AppColors.TextMuted);
    }

    private void SelectWidget(DesignerWidget widget)
    {
        if (previewMode) return;
        if (selectedWidget is not null) selectedWidget.SetSelected(false);
        selectedWidget = widget;
        selectedWidget.SetSelected(true);
        RefreshProperties();
    }

    private void RefreshProperties()
    {
        syncingProperties = true;
        bool hasSelection = selectedWidget is not null;
        selectedName.Text = hasSelection
            ? "Thuộc tính · " + selectedWidget!.TitleLabel.Text
            : "Chưa chọn control";
        nameInput.Text = selectedWidget?.TitleLabel.Text ?? string.Empty;
        if (selectedWidget is not null)
        {
            xInput.Value = Math.Min(xInput.Maximum, selectedWidget.Left);
            yInput.Value = Math.Min(yInput.Maximum, selectedWidget.Top);
            widthInput.Value = Math.Min(widthInput.Maximum, selectedWidget.Width);
            heightInput.Value = Math.Min(heightInput.Maximum, selectedWidget.Height);
        }
        SetPropertyInputsEnabled(canEdit && hasSelection);
        syncingProperties = false;
    }

    private void SetPropertyInputsEnabled(bool enabled)
    {
        nameInput.Enabled = enabled;
        xInput.Enabled = enabled;
        yInput.Enabled = enabled;
        widthInput.Enabled = enabled;
        heightInput.Enabled = enabled;
    }

    private void ApplyName()
    {
        if (syncingProperties || selectedWidget is null || !canEdit) return;
        string title = nameInput.Text.Trim();
        if (title.Length == 0) return;
        selectedWidget.TitleLabel.Text = title;
        selectedName.Text = "Thuộc tính · " + title;
        SetStatus("Có thay đổi chưa lưu.", AppColors.TextMuted);
    }

    private void ApplyBounds()
    {
        if (syncingProperties || selectedWidget is null || !canEdit) return;
        selectedWidget.Location = new Point((int)xInput.Value, (int)yInput.Value);
        selectedWidget.Size = new Size((int)widthInput.Value, (int)heightInput.Value);
        UpdateCanvasExtent();
        SetStatus("Có thay đổi chưa lưu.", AppColors.TextMuted);
    }

    private void UpdateCanvasExtent()
    {
        if (canvas.IsDisposed) return;
        int right = canvas.ClientSize.Width;
        int bottom = canvas.ClientSize.Height;
        foreach (DesignerWidget widget in widgets)
        {
            right = Math.Max(right, widget.Right + 20);
            bottom = Math.Max(bottom, widget.Bottom + 20);
        }
        canvas.AutoScrollMinSize = new Size(right, bottom);
    }

    private void TogglePreview()
    {
        previewMode = !previewMode;
        previewButton.Text = previewMode ? "Thoát xem trước" : "Xem trước";
        ConfigureLayout();
        SetStatus(previewMode
            ? "Xem trước · control trên canvas vẫn là control WinForms."
            : "Đã quay lại chế độ thiết kế.",
            AppColors.TextMuted);
    }

    private enum WorkspaceMode { Unset, Wide, Compact, Narrow, Preview }
    private enum HeaderMode { Unset, Inline, Stacked }

    private sealed class DesignerWidget : CardPanel
    {
    public DesignerWidget(IoTLayoutItem entry, bool canEdit)
        {
            Kind = entry.Kind;
            Padding = new Padding(10);
            Margin = Padding.Empty;
            MinimumSize = new Size(220, 96);
            var content = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                BackColor = AppColors.Card,
                Margin = Padding.Empty
            };
            content.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            content.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
            content.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            var titleRow = new Panel { Dock = DockStyle.Fill, BackColor = AppColors.Card };
            var indicator = new Label
            {
                Text = "●",
                Dock = DockStyle.Left,
                Width = 22,
                Font = AppFonts.Body,
                ForeColor = Kind == "LedRed" ? AppColors.Error : AppColors.Primary,
                TextAlign = ContentAlignment.MiddleLeft
            };
            TitleLabel = new Label
            {
                Text = entry.Title,
                Dock = DockStyle.Fill,
                Font = AppFonts.CardTitle,
                ForeColor = AppColors.TextPrimary,
                TextAlign = ContentAlignment.MiddleLeft
            };
            DragHandle = new Label
            {
                Text = canEdit ? "Di chuyển" : "Bố cục",
                Dock = DockStyle.Right,
                Width = 76,
                Font = AppFonts.Small,
                ForeColor = AppColors.TextMuted,
                Cursor = canEdit ? Cursors.SizeAll : Cursors.Default,
                TextAlign = ContentAlignment.MiddleRight
            };
            titleRow.Controls.Add(TitleLabel);
            titleRow.Controls.Add(DragHandle);
            titleRow.Controls.Add(indicator);
            content.Controls.Add(titleRow, 0, 0);
            content.Controls.Add(BuildBody(entry, canEdit), 0, 1);
            Controls.Add(content);
            SetSelected(false);
        }

        public string Kind { get; }
        public Label TitleLabel { get; }
        public Label DragHandle { get; }

        public void SetSelected(bool selected)
        {
            BackColor = selected ? AppColors.Highlight : AppColors.Card;
            Invalidate();
        }

        private Control BuildBody(IoTLayoutItem entry, bool canEdit)
        {
            if (entry.Kind is "LedGreen" or "LedRed")
            {
                var details = new TableLayoutPanel
                {
                    Dock = DockStyle.Fill,
                    ColumnCount = 2,
                    RowCount = 2,
                    BackColor = AppColors.Card,
                    Margin = Padding.Empty
                };
                details.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                details.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 124));
                details.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
                details.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
                details.Controls.Add(new Label
                {
                    Text = "Đèn điều khiển theo trạng thái",
                    Dock = DockStyle.Fill,
                    Font = AppFonts.Small,
                    ForeColor = AppColors.TextMuted,
                    TextAlign = ContentAlignment.MiddleLeft
                }, 0, 0);
                var activeColor = entry.Kind == "LedRed" ? AppColors.Error : AppColors.Primary;
                var toggle = CreateWidgetToggle(entry.Kind == "LedGreen", canEdit, entry.Title, activeColor);
                details.Controls.Add(toggle, 1, 0);

                var schedule = new FlowLayoutPanel
                {
                    Dock = DockStyle.Fill,
                    FlowDirection = FlowDirection.LeftToRight,
                    WrapContents = true,
                    BackColor = AppColors.Card,
                    Margin = Padding.Empty
                };
                var scheduled = new CheckBox
                {
                    Text = "Theo lịch",
                    Checked = true,
                    AutoSize = true,
                    Enabled = canEdit,
                    Font = AppFonts.Small,
                    ForeColor = AppColors.TextSecondary,
                    Margin = new Padding(0, 8, 8, 0)
                };
                var start = CreateTimeInput(18);
                var end = CreateTimeInput(entry.Kind == "LedGreen" ? 22 : 20);
                start.Enabled = canEdit;
                end.Enabled = canEdit;
                scheduled.CheckedChanged += (_, _) =>
                {
                    start.Enabled = canEdit && scheduled.Checked;
                    end.Enabled = canEdit && scheduled.Checked;
                };
                schedule.Controls.Add(scheduled);
                schedule.Controls.Add(new Label
                {
                    AutoSize = true,
                    Text = "Từ",
                    Font = AppFonts.Small,
                    ForeColor = AppColors.TextMuted,
                    Margin = new Padding(0, 8, 4, 0)
                });
                schedule.Controls.Add(start);
                schedule.Controls.Add(new Label
                {
                    AutoSize = true,
                    Text = "Đến",
                    Font = AppFonts.Small,
                    ForeColor = AppColors.TextMuted,
                    Margin = new Padding(0, 8, 4, 0)
                });
                schedule.Controls.Add(end);
                details.Controls.Add(schedule, 0, 1);
                details.SetColumnSpan(schedule, 2);
                return details;
            }

            var row = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                BackColor = AppColors.Card,
                Margin = Padding.Empty
            };
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 124));
            if (entry.Kind == "Pump")
            {
                row.Controls.Add(new Label
                {
                    Text = "Điều khiển thủ công",
                    Dock = DockStyle.Fill,
                    Font = AppFonts.Small,
                    ForeColor = AppColors.TextMuted,
                    TextAlign = ContentAlignment.MiddleLeft
                }, 0, 0);
                row.Controls.Add(CreateWidgetToggle(false, canEdit, entry.Title, AppColors.Primary), 1, 0);
            }
            else
            {
                row.Controls.Add(new Label
                {
                    Text = "42% · Độ ẩm đất",
                    Dock = DockStyle.Fill,
                    Font = AppFonts.Body,
                    ForeColor = AppColors.TextSecondary,
                    TextAlign = ContentAlignment.MiddleLeft
                }, 0, 0);
            }
            return row;
        }

        private static ToggleSwitch CreateWidgetToggle(bool isChecked, bool canEdit, string title, Color activeColor) => new()
        {
            AccessibleName = title,
            Checked = isChecked,
            Enabled = canEdit,
            ActiveColor = activeColor,
            Width = 112,
            Height = 40,
            MinimumSize = new Size(112, 40),
            Margin = Padding.Empty,
            Anchor = AnchorStyles.Right
        };

        private static DateTimePicker CreateTimeInput(int hour) => new()
        {
            Format = DateTimePickerFormat.Custom,
            CustomFormat = "HH:mm",
            ShowUpDown = true,
            Value = DateTime.Today.AddHours(hour),
            Width = 76,
            Height = 30,
            Font = AppFonts.Small,
            Margin = new Padding(0, 4, 8, 0)
        };
    }
}
