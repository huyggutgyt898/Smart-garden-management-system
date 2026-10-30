
using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using SmartFarm.Features.AI.Services;
using System.Threading;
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
                Text = "Câu hỏi gợi ý:",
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

            AddSuggestion("Tại sao lá cây bị vàng?");
            AddSuggestion("Cách phòng trừ sâu bệnh?");
            AddSuggestion("Nhiệt độ phù hợp cho cà chua?");
            AddSuggestion("Khi nào nên tưới nước?");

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
        // CÂU HỎI GỢI Ý
        // =========================

        private void AddSuggestion(string question)
        {
            var button = new Button
            {
                Text = question,
                AutoSize = true,
                Height = 32,
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(
                    232, 246, 237),
                ForeColor = Primary,
                Font = new Font("Segoe UI", 9),
                Margin = new Padding(0, 0, 8, 4)
            };

            button.FlatAppearance.BorderColor =
                Color.FromArgb(200, 225, 210);

            button.Click += (s, e) =>
            {
                txtQuestion.Text = question;
                txtQuestion.Focus();
                txtQuestion.SelectionStart =
                    txtQuestion.Text.Length;
            };

            flpSuggestions.Controls.Add(button);
        }

        // =========================
        // HIỂN THỊ TIN NHẮN
        // =========================

        private void AddMessage(string content, bool isUser)
        {
            int width = Math.Max(
                200,
                flpMessages.ClientSize.Width - 50);

            var container = new Panel
            {
                Width = width,
                Height = 60,
                Margin = new Padding(0, 5, 0, 10),
                BackColor = Color.White
            };

            int bubbleWidth = Math.Min(
                650,
                Math.Max(150, width - 20));

            var message = new Label
            {
                Text = content,
                Font = new Font("Segoe UI", 10),
                ForeColor = isUser
                    ? Color.White
                    : Color.FromArgb(35, 60, 50),
                BackColor = isUser
                    ? Accent
                    : Color.FromArgb(235, 245, 239),
                Padding = new Padding(12),
                AutoSize = false
            };

            Size textSize = TextRenderer.MeasureText(
                content,
                message.Font,
                new Size(
                    Math.Max(50, bubbleWidth - 24),
                    100000),
                TextFormatFlags.WordBreak);

            message.Size = new Size(
                bubbleWidth,
                Math.Max(48, textSize.Height + 30));

            container.Height = message.Height + 5;

            message.Location = new Point(
                isUser
                    ? Math.Max(0, width - bubbleWidth)
                    : 0,
                0);

            container.Controls.Add(message);
            flpMessages.Controls.Add(container);

            flpMessages.ScrollControlIntoView(container);
        }

        private void ResizeMessages()
        {
            int width = Math.Max(
                200,
                flpMessages.ClientSize.Width - 50);

            foreach (Control control
                in flpMessages.Controls)
            {
                control.Width = width;

                if (control.Controls.Count == 0)
                    continue;

                Control bubble = control.Controls[0];

                if (bubble.BackColor == Accent)
                {
                    bubble.Left = Math.Max(
                        0,
                        width - bubble.Width);
                }
            }
        }

        // =========================
        // GỬI CÂU HỎI ĐẾN AI
        // =========================


        private async Task SendQuestionAsync()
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

            _chatCts = new CancellationTokenSource();

            CancellationToken token = _chatCts.Token;

            btnNewChat.Enabled = false;

            UpdateSendButton(true);

            AddMessage(question, true);

            txtQuestion.Clear();

            try
            {
                string answer = await _aiClient.ChatAsync(
                    question,
                    token);

                token.ThrowIfCancellationRequested();

                if (IsDisposed)
                    return;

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
