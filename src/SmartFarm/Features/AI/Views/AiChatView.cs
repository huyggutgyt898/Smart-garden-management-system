
using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using SmartFarm.Features.AI.Services;
using System.Threading;
using System.Linq;
namespace SmartFarm.Features.AI.Views
{
    public class AiChatView : UserControl
    {
        private readonly SmartFarmAIClient _aiClient = new();

        private FlowLayoutPanel flpMessages = null!;
        private FlowLayoutPanel flpSuggestions = null!;
        private TextBox txtQuestion = null!;
        private Button btnSend = null!;
        private Button btnNewChat = null!;
        private Label lblStatus = null!;

        private bool _isSending = false;
        private readonly System.Collections.Generic.List<SmartFarmAIClient.ChatTurn> _history = new();
        private int _chatVersion = 0;

        private readonly Color Primary =
            Color.FromArgb(0, 91, 75);

        private readonly Color Accent =
            Color.FromArgb(16, 150, 96);

        private readonly Color Background =
            Color.FromArgb(242, 248, 249);

        public AiChatView()
        {
            BuildUI();
            AddMessage(
                "Xin chào! Tôi là trợ lý AI SmartFarm.\n" +
                "Bạn cần hỗ trợ gì về cây trồng hôm nay?",
                false);
        }

        private CancellationTokenSource? _chatCts;
        private void BuildUI()
        {
            Dock = DockStyle.Fill;
            BackColor = Background;

            // Bố cục tổng thể
            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                Padding = new Padding(15),
                BackColor = Background
            };

            layout.RowStyles.Add(
                new RowStyle(SizeType.Absolute, 70));

            layout.RowStyles.Add(
                new RowStyle(SizeType.Percent, 100));

            layout.RowStyles.Add(
                new RowStyle(SizeType.Absolute, 175));

            Controls.Add(layout);

            // =========================
            // HEADER
            // =========================

            var header = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White
            };

            var lblTitle = new Label
            {
                Text = "TRỢ LÝ AI SMARTFARM",
                Font = new Font(
                    "Segoe UI", 15, FontStyle.Bold),
                ForeColor = Primary,
                AutoSize = true,
                Location = new Point(18, 10)
            };

            lblStatus = new Label
            {
                Text = "● AI sẵn sàng",
                Font = new Font("Segoe UI", 9),
                ForeColor = Accent,
                AutoSize = true,
                Location = new Point(20, 43)
            };

            btnNewChat = new Button
            {
                Text = "+ Cuộc trò chuyện mới",
                Width = 190,
                Height = 36,
                Anchor = AnchorStyles.Top |
                         AnchorStyles.Right,
                FlatStyle = FlatStyle.Flat,
                BackColor = Accent,
                ForeColor = Color.White,
                Font = new Font(
                    "Segoe UI", 9, FontStyle.Bold)
            };

            btnNewChat.FlatAppearance.BorderSize = 0;
            btnNewChat.Click += BtnNewChat_Click;

            header.Controls.Add(lblTitle);
            header.Controls.Add(lblStatus);
            header.Controls.Add(btnNewChat);

            header.Resize += (s, e) =>
            {
                btnNewChat.Location = new Point(
                    Math.Max(0, header.ClientSize.Width
                        - btnNewChat.Width - 15),
                    16);
            };

            layout.Controls.Add(header, 0, 0);

            // =========================
            // KHU VỰC TIN NHẮN
            // =========================

            flpMessages = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoScroll = true,
                BackColor = Color.White,
                Padding = new Padding(15)
            };

            flpMessages.Resize += (s, e) =>
            {
                ResizeMessages();
            };

            layout.Controls.Add(flpMessages, 0, 1);

            // =========================
            // KHU VỰC NHẬP CÂU HỎI
            // =========================

            var bottom = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                ColumnCount = 1,
                RowCount = 3,
                Padding = new Padding(12)
            };

            bottom.RowStyles.Add(
                new RowStyle(SizeType.Absolute, 25));

            bottom.RowStyles.Add(
                new RowStyle(SizeType.Absolute, 45));

            bottom.RowStyles.Add(
                new RowStyle(SizeType.Percent, 100));

            layout.Controls.Add(bottom, 0, 2);

            var lblSuggestions = new Label
            {
                Text = "5 chức năng AI SmartFarm (bấm để phân tích ngay dữ liệu nhà kính):",
                Font = new Font(
                    "Segoe UI", 9, FontStyle.Bold),
                ForeColor = Primary,
                Dock = DockStyle.Fill
            };

            bottom.Controls.Add(lblSuggestions, 0, 0);

            flpSuggestions = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                WrapContents = false,
                AutoScroll = true
            };

            AddFeatureButton(
                "🌿 Quản lý nhà kính",
                "Phân tích nhiệt độ, độ ẩm không khí, độ ẩm đất và ánh sáng hiện tại của nhà kính, đánh giá chỉ số ngoài ngưỡng và đề xuất cách tối ưu môi trường.",
                Data.Repositories.AiRequestRepository.FunctionIrrigation);
            AddFeatureButton(
                "🌱 Quản lý cây trồng",
                "Theo dõi tình hình sinh trưởng dựa trên nhật ký sinh trưởng và mùa vụ hiện tại, đánh giá sức khỏe cây trồng và cảnh báo sớm dấu hiệu bất thường hoặc sâu bệnh.",
                Data.Repositories.AiRequestRepository.FunctionDiseaseDiagnosis);
            AddFeatureButton(
                "📡 Thiết bị & cảm biến",
                "Kiểm tra tình trạng kết nối thiết bị, cảm biến và cảnh báo chưa xử lý; phát hiện thiết bị ngoại tuyến hoặc số đo bất thường cần xử lý ngay.",
                Data.Repositories.AiRequestRepository.FunctionIrrigation);
            AddFeatureButton(
                "📋 Quản lý công việc",
                "Tổng hợp các công việc chưa hoàn thành, sắp xếp theo mức độ ưu tiên theo hạn hoàn thành và đề xuất phân công cho các kỹ thuật viên hiện có.",
                Data.Repositories.AiRequestRepository.FunctionSeasonAdvice);
            AddFeatureButton(
                "🌾 Mùa vụ & thu hoạch",
                "Phân tích tiến độ mùa vụ, chi phí đã phát sinh theo từng hạng mục, sản lượng thu hoạch và dự báo năng suất/thời gian thu hoạch dự kiến.",
                Data.Repositories.AiRequestRepository.FunctionYieldForecast);

            bottom.Controls.Add(flpSuggestions, 0, 1);

            var inputPanel = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1
            };

            inputPanel.ColumnStyles.Add(
                new ColumnStyle(SizeType.Percent, 100));

            inputPanel.ColumnStyles.Add(
                new ColumnStyle(SizeType.Absolute, 105));

            txtQuestion = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ScrollBars = ScrollBars.Vertical,
                Font = new Font("Segoe UI", 10),
                BorderStyle = BorderStyle.FixedSingle,
                Margin = new Padding(0, 4, 8, 4)
            };

            txtQuestion.KeyDown += TxtQuestion_KeyDown;

            btnSend = new Button
            {
                Text = "➤ Gửi",
                Dock = DockStyle.Fill,
                BackColor = Accent,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font(
                    "Segoe UI", 10, FontStyle.Bold),
                Margin = new Padding(0, 4, 0, 4)
            };

            btnSend.FlatAppearance.BorderSize = 0;

            btnSend.Click += async (s, e) =>
            {
                if (_isSending)
                {
                    StopAnswer();
                }
                else
                {
                    await SendQuestionAsync();
                }
            };

            inputPanel.Controls.Add(txtQuestion, 0, 0);
            inputPanel.Controls.Add(btnSend, 1, 0);

            bottom.Controls.Add(inputPanel, 0, 2);
        }

        // =========================
        // 5 CHỨC NĂNG AI CHUYÊN BIỆT
        // =========================

        private void AddFeatureButton(string title, string prompt, string functionType)
        {
            var button = new Button
            {
                Text = title,
                AutoSize = true,
                Height = 32,
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(232, 246, 237),
                ForeColor = Primary,
                Font = new Font("Segoe UI", 9, FontStyle.Bold),
                Margin = new Padding(0, 0, 8, 4),
                Cursor = Cursors.Hand
            };

            button.FlatAppearance.BorderColor = Color.FromArgb(180, 220, 198);

            button.Click += async (s, e) =>
            {
                if (_isSending)
                    return;

                txtQuestion.Text = prompt;
                await SendQuestionAsync(functionType);
            };

            flpSuggestions.Controls.Add(button);
        }

        // =========================
        // HIỂN THỊ TIN NHẮN
        // =========================

        private void AddMessage(string content, bool isUser)
        {
            int width = Math.Max(
                240,
                flpMessages.ClientSize.Width - 50);

            var container = new Panel
            {
                Width = width,
                Height = 60,
                Margin = new Padding(0, 5, 0, 10),
                BackColor = Color.White,
                Tag = isUser
            };

            int bubbleWidth = isUser
                ? Math.Min(650, Math.Max(180, (int)(width * 0.65)))
                : Math.Min(920, Math.Max(260, (int)(width * 0.85)));

            Color bubbleColor = isUser
                ? Accent
                : Color.FromArgb(235, 245, 239);

            Color textColor = isUser
                ? Color.White
                : Color.FromArgb(30, 52, 43);

            int innerWidth = Math.Max(160, bubbleWidth - 28);

            var bubblePanel = new FlowLayoutPanel
            {
                Width = bubbleWidth,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                BackColor = bubbleColor,
                Padding = new Padding(14, 10, 14, 12),
                MinimumSize = new Size(bubbleWidth, 44),
                MaximumSize = new Size(bubbleWidth, 0),
                Location = new Point(
                    isUser ? Math.Max(0, width - bubbleWidth) : 0,
                    0)
            };

            bubblePanel.SizeChanged += (_, _) =>
            {
                int h = Math.Max(44, bubblePanel.Height + 6);
                if (container.Height != h)
                    container.Height = h;
            };

            if (isUser)
            {
                AddTextBlock(bubblePanel, content ?? string.Empty, true, innerWidth, bubbleColor, textColor);
            }
            else
            {
                foreach (var block in ParseMessageBlocks(content ?? string.Empty))
                {
                    if (block.TableRows != null)
                        AddTableBlock(bubblePanel, block.TableRows, innerWidth, textColor);
                    else if (!string.IsNullOrWhiteSpace(block.Text))
                        AddTextBlock(bubblePanel, block.Text, false, innerWidth, bubbleColor, textColor);
                }
            }

            container.Controls.Add(bubblePanel);
            flpMessages.Controls.Add(container);
            container.Height = Math.Max(48, bubblePanel.PreferredSize.Height + 6);

            flpMessages.ScrollControlIntoView(container);
        }

        private void AddTextBlock(
            FlowLayoutPanel parent, string text, bool isUser, int innerWidth,
            Color bubbleColor, Color textColor)
        {
            var rtb = new RichTextBox
            {
                Width = innerWidth,
                Height = 28,
                ReadOnly = true,
                BorderStyle = BorderStyle.None,
                BackColor = bubbleColor,
                ForeColor = textColor,
                Font = new Font("Segoe UI", 10f),
                ScrollBars = RichTextBoxScrollBars.None,
                DetectUrls = true,
                WordWrap = true,
                TabStop = false,
                Margin = new Padding(0, 2, 0, 4)
            };

            rtb.ContentsResized += (_, e) =>
            {
                int target = Math.Max(24, e.NewRectangle.Height + 8);
                if (rtb.Height != target)
                    rtb.Height = target;
            };

            AppendFormattedMessage(rtb, text, isUser, textColor);

            Size measured = TextRenderer.MeasureText(
                rtb.Text,
                rtb.Font,
                new Size(Math.Max(50, innerWidth - 4), 100000),
                TextFormatFlags.WordBreak);
            rtb.Height = Math.Max(26, measured.Height + 10);

            parent.Controls.Add(rtb);
        }

        private void AddTableBlock(
            FlowLayoutPanel parent, System.Collections.Generic.List<string[]> rows,
            int innerWidth, Color textColor)
        {
            if (rows.Count == 0) return;

            int colCount = rows[0].Length;
            foreach (var r in rows)
                if (r.Length > colCount) colCount = r.Length;
            if (colCount == 0) return;

            var table = new TableLayoutPanel
            {
                Width = innerWidth,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = colCount,
                RowCount = rows.Count,
                CellBorderStyle = TableLayoutPanelCellBorderStyle.Single,
                BackColor = Color.White,
                Margin = new Padding(0, 6, 0, 8),
                MinimumSize = new Size(innerWidth, 0),
                MaximumSize = new Size(innerWidth, 0)
            };

            float pct = 100f / colCount;
            for (int c = 0; c < colCount; c++)
                table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, pct));

            int cellMaxTextWidth = Math.Max(50, (innerWidth / colCount) - 16);

            for (int r = 0; r < rows.Count; r++)
            {
                table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                bool isHeader = r == 0;
                Color rowBack = isHeader
                    ? Color.FromArgb(215, 236, 224)
                    : (r % 2 == 1 ? Color.White : Color.FromArgb(245, 250, 247));

                for (int c = 0; c < colCount; c++)
                {
                    string cellText = c < rows[r].Length ? rows[r][c] : string.Empty;
                    cellText = cellText.Replace("**", "").Replace("`", "").Trim();

                    var cellLabel = new Label
                    {
                        Text = cellText,
                        AutoSize = true,
                        MaximumSize = new Size(cellMaxTextWidth, 0),
                        Dock = DockStyle.Fill,
                        BackColor = rowBack,
                        ForeColor = isHeader ? Primary : textColor,
                        Font = new Font("Segoe UI", 9.5f, isHeader ? FontStyle.Bold : FontStyle.Regular),
                        Padding = new Padding(6, 5, 6, 5),
                        Margin = new Padding(0)
                    };

                    table.Controls.Add(cellLabel, c, r);
                }
            }

            parent.Controls.Add(table);
        }

        private sealed record MessageBlock(string? Text, System.Collections.Generic.List<string[]>? TableRows);

        private static System.Collections.Generic.List<MessageBlock> ParseMessageBlocks(string content)
        {
            var blocks = new System.Collections.Generic.List<MessageBlock>();
            string normalized = content.Replace("\r\n", "\n").Replace("\r", "\n");
            string[] lines = normalized.Split('\n');

            var textBuf = new System.Text.StringBuilder();
            int i = 0;
            while (i < lines.Length)
            {
                if (IsTableRow(lines[i]))
                {
                    int start = i;
                    var tableLines = new System.Collections.Generic.List<string>();
                    while (i < lines.Length && IsTableRow(lines[i]))
                    {
                        tableLines.Add(lines[i]);
                        i++;
                    }

                    // Chỉ coi là bảng thật nếu có ít nhất 2 dòng và có dòng phân cách |---|
                    if (tableLines.Count >= 2 && tableLines.Any(IsTableSeparator))
                    {
                        if (textBuf.Length > 0)
                        {
                            blocks.Add(new MessageBlock(textBuf.ToString().Trim(), null));
                            textBuf.Clear();
                        }

                        var parsedRows = new System.Collections.Generic.List<string[]>();
                        foreach (string tl in tableLines)
                        {
                            if (IsTableSeparator(tl)) continue;
                            parsedRows.Add(SplitTableCells(tl));
                        }
                        if (parsedRows.Count > 0)
                            blocks.Add(new MessageBlock(null, parsedRows));
                        continue;
                    }

                    // Không phải bảng: trả về text bình thường
                    for (int k = start; k < i; k++)
                        textBuf.AppendLine(lines[k]);
                    continue;
                }

                textBuf.AppendLine(lines[i]);
                i++;
            }

            if (textBuf.Length > 0)
                blocks.Add(new MessageBlock(textBuf.ToString().Trim(), null));

            return blocks;
        }

        private static bool IsTableRow(string line)
        {
            string t = line.Trim();
            return t.StartsWith('|') && t.EndsWith('|') && t.Length >= 3;
        }

        private static bool IsTableSeparator(string line)
        {
            string t = line.Trim().Trim('|');
            if (string.IsNullOrWhiteSpace(t)) return false;
            foreach (char ch in t)
            {
                if (ch != '-' && ch != ':' && ch != '|' && ch != ' ')
                    return false;
            }
            return t.Contains('-');
        }

        private static string[] SplitTableCells(string line)
        {
            string trimmed = line.Trim();
            if (trimmed.StartsWith('|')) trimmed = trimmed[1..];
            if (trimmed.EndsWith('|')) trimmed = trimmed[..^1];
            string[] parts = trimmed.Split('|');
            for (int i = 0; i < parts.Length; i++)
                parts[i] = parts[i].Trim();
            return parts;
        }

        private void AppendFormattedMessage(
            RichTextBox rtb, string content, bool isUser, Color defaultColor)
        {
            string normalized = content
                .Replace("\r\n", "\n")
                .Replace("\r", "\n")
                .Trim();

            using var regularFont = new Font("Segoe UI", 10f, FontStyle.Regular);
            using var boldFont = new Font("Segoe UI", 10f, FontStyle.Bold);
            using var headingFont = new Font("Segoe UI", 11f, FontStyle.Bold);

            if (isUser)
            {
                rtb.SelectionFont = regularFont;
                rtb.SelectionColor = defaultColor;
                rtb.AppendText(normalized);
                rtb.Select(0, 0);
                return;
            }

            string[] lines = normalized.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                if (i > 0)
                    rtb.AppendText("\n");

                string line = lines[i];
                string trimmed = line.TrimStart();

                // Đường kẻ ngang Markdown
                if (trimmed == "---" || trimmed == "***")
                {
                    rtb.SelectionFont = regularFont;
                    rtb.SelectionColor = Color.FromArgb(140, 175, 158);
                    rtb.AppendText("────────────────────────────────");
                    continue;
                }

                // Tiêu đề # / ## / ### / ####
                int headingHashes = 0;
                while (headingHashes < trimmed.Length && trimmed[headingHashes] == '#')
                    headingHashes++;

                if (headingHashes is >= 1 and <= 6 &&
                    headingHashes < trimmed.Length &&
                    trimmed[headingHashes] == ' ')
                {
                    string headingText = trimmed[(headingHashes + 1)..].Replace("**", "");
                    rtb.SelectionFont = headingFont;
                    rtb.SelectionColor = Primary;
                    rtb.AppendText(headingText);
                    continue;
                }

                // Gạch đầu dòng - hoặc *
                if (trimmed.StartsWith("- ", StringComparison.Ordinal) ||
                    trimmed.StartsWith("* ", StringComparison.Ordinal))
                {
                    int indent = line.Length - trimmed.Length;
                    string prefix = indent >= 2 ? "    ◦ " : "  • ";
                    rtb.SelectionFont = regularFont;
                    rtb.SelectionColor = Primary;
                    rtb.AppendText(prefix);
                    AppendInlineBold(rtb, trimmed[2..], regularFont, boldFont, defaultColor);
                    continue;
                }

                AppendInlineBold(rtb, line, regularFont, boldFont, defaultColor);
            }

            rtb.Select(0, 0);
        }

        private static void AppendInlineBold(
            RichTextBox rtb, string text, Font regularFont, Font boldFont, Color color)
        {
            int idx = 0;
            while (idx < text.Length)
            {
                int start = text.IndexOf("**", idx, StringComparison.Ordinal);
                if (start < 0)
                {
                    rtb.SelectionFont = regularFont;
                    rtb.SelectionColor = color;
                    rtb.AppendText(text[idx..].Replace("`", ""));
                    break;
                }

                if (start > idx)
                {
                    rtb.SelectionFont = regularFont;
                    rtb.SelectionColor = color;
                    rtb.AppendText(text[idx..start].Replace("`", ""));
                }

                int end = text.IndexOf("**", start + 2, StringComparison.Ordinal);
                if (end < 0)
                {
                    rtb.SelectionFont = regularFont;
                    rtb.SelectionColor = color;
                    rtb.AppendText(text[start..].Replace("`", ""));
                    break;
                }

                rtb.SelectionFont = boldFont;
                rtb.SelectionColor = color;
                rtb.AppendText(text[(start + 2)..end].Replace("`", ""));
                idx = end + 2;
            }
        }

        private void ResizeMessages()
        {
            int width = Math.Max(
                240,
                flpMessages.ClientSize.Width - 50);

            foreach (Control control
                in flpMessages.Controls)
            {
                control.Width = width;

                if (control.Controls.Count == 0)
                    continue;

                Control bubble = control.Controls[0];
                bool isUser = control.Tag is true || bubble.BackColor == Accent;

                int bubbleWidth = isUser
                    ? Math.Min(650, Math.Max(180, (int)(width * 0.65)))
                    : Math.Min(920, Math.Max(260, (int)(width * 0.85)));

                bubble.MinimumSize = new Size(bubbleWidth, 44);
                bubble.MaximumSize = new Size(bubbleWidth, 0);
                bubble.Width = bubbleWidth;
                bubble.Left = isUser
                    ? Math.Max(0, width - bubble.Width)
                    : 0;

                int innerWidth = Math.Max(160, bubbleWidth - 28);
                foreach (Control child in bubble.Controls)
                {
                    if (child is RichTextBox rtb)
                        rtb.Width = innerWidth;
                    else if (child is TableLayoutPanel tbl)
                    {
                        tbl.MinimumSize = new Size(innerWidth, 0);
                        tbl.MaximumSize = new Size(innerWidth, 0);
                        tbl.Width = innerWidth;
                    }
                }
            }
        }

        // =========================
        // GỬI CÂU HỎI ĐẾN AI
        // =========================


        private async Task SendQuestionAsync(string? explicitFunctionType = null)
        {
            if (_isSending)
                return;

            string question = txtQuestion.Text.Trim();

            if (string.IsNullOrWhiteSpace(question))
            {
                MessageBox.Show(
                    "Vui lòng nhập câu hỏi!",
                    "Thông báo",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);

                return;
            }

            _isSending = true;
            using var busy = SmartFarm.Core.Common.AppBusyIndicator.Begin("Đang chờ trợ lý AI trả lời...");

            _chatCts = new CancellationTokenSource();

            CancellationToken token = _chatCts.Token;

            btnNewChat.Enabled = false;

            UpdateSendButton(true);

            AddMessage(question, true);

            txtQuestion.Clear();

            try
            {
                string? farmContext = await AiHistoryService
                    .GetFarmContextAsync(token);

                string answer = await _aiClient.ChatAsync(
                    question,
                    _history.ToArray(),
                    farmContext,
                    token);

                token.ThrowIfCancellationRequested();

                if (IsDisposed)
                    return;

                if (!string.IsNullOrWhiteSpace(answer))
                {
                    _history.Add(new SmartFarmAIClient.ChatTurn("user", question));
                    _history.Add(new SmartFarmAIClient.ChatTurn("assistant", answer));
                    await AiHistoryService.LogChatAsync(question, answer, explicitFunctionType);
                }

                AddMessage(
                    string.IsNullOrWhiteSpace(answer)
                        ? "AI chưa trả về nội dung."
                        : answer,
                    false);
            }
            catch (OperationCanceledException)
                when (token.IsCancellationRequested)
            {
                if (!IsDisposed)
                {
                    AddMessage(
                        "Đã dừng yêu cầu trả lời.",
                        false);
                }
            }
            catch (Exception ex)
            {
                await AiHistoryService.LogChatAsync(
                    question,
                    "Lỗi kết nối AI: " + ex.Message,
                    explicitFunctionType);

                if (!IsDisposed)
                {
                    AddMessage(
                        "Không thể nhận câu trả lời từ AI.",
                        false);

                    MessageBox.Show(
                        ex.Message,
                        "Lỗi kết nối AI",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Error);
                }
            }
            finally
            {
                _chatCts?.Dispose();
                _chatCts = null;

                _isSending = false;

                if (!IsDisposed)
                {
                    UpdateSendButton(false);

                    btnSend.Enabled = true;
                    btnNewChat.Enabled = true;
                }
            }
        }


        private void UpdateSendButton(bool isSending)
        {
            if (isSending)
            {
                btnSend.Text = "■ Dừng";

                btnSend.BackColor =
                    Color.FromArgb(220, 53, 69);

                lblStatus.Text = "● AI đang trả lời...";
            }
            else
            {
                btnSend.Text = "➤ Gửi";

                btnSend.BackColor = Accent;

                lblStatus.Text = "● AI sẵn sàng";
            }
        }


        private void StopAnswer()
        {
            if (!_isSending || _chatCts == null)
                return;

            if (_chatCts.IsCancellationRequested)
                return;

            _chatCts.Cancel();

            btnSend.Enabled = false;
            lblStatus.Text = "● Đang dừng yêu cầu...";
        }

        // Enter gửi, Shift + Enter xuống dòng
        private async void TxtQuestion_KeyDown(
    object? sender,
    KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter && !e.Shift)
            {
                e.SuppressKeyPress = true;

                if (!_isSending)
                {
                    await SendQuestionAsync();
                }
            }
        }

        // =========================
        // CUỘC TRÒ CHUYỆN MỚI
        // =========================

        private void BtnNewChat_Click(
            object? sender,
            EventArgs e)
        {
            if (_isSending)
                return;

            _chatVersion++;
            _history.Clear();

            flpMessages.Controls.Clear();
            txtQuestion.Clear();

            lblStatus.Text = "● AI sẵn sàng";

            AddMessage(
                "Xin chào! Tôi là trợ lý AI SmartFarm.\n" +
                "Hãy đặt câu hỏi về cây trồng.",
                false);

            txtQuestion.Focus();
        }
    }
}
