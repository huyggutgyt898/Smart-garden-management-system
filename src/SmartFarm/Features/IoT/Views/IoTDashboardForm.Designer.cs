#nullable disable
namespace SmartFarm.Features.IoT.Views
{
partial class IoTDashboardForm
{
    private System.ComponentModel.IContainer components = null;

    protected override void Dispose(bool disposing)
    {
        if (disposing && (components != null))
        {
            components.Dispose();
        }
        base.Dispose(disposing);
    }

    private void InitializeComponent()
    {
        this.lblTitle = new System.Windows.Forms.Label();
        this.lblSubtitle = new System.Windows.Forms.Label();
        this.lblNotice = new System.Windows.Forms.Label();
        this.pnlSoilCard = new SmartFarm.UI.Controls.CardPanel();
        this.lblSoilTitle = new System.Windows.Forms.Label();
        this.lblSoilSubtitle = new System.Windows.Forms.Label();
        this.lblSoilStatus = new System.Windows.Forms.Label();
        this.tglSoilSensor = new SmartFarm.UI.Controls.ToggleSwitch();
        this.lblSoilValue = new System.Windows.Forms.Label();
        this.lblSoilUpdated = new System.Windows.Forms.Label();
        this.chartSoil = new SmartFarm.UI.Controls.SimpleLineChart();
        this.pnlLightCard = new SmartFarm.UI.Controls.CardPanel();
        this.lblLightTitle = new System.Windows.Forms.Label();
        this.lblLightSubtitle = new System.Windows.Forms.Label();
        this.lblLightValue = new System.Windows.Forms.Label();
        this.lblLightStatus = new System.Windows.Forms.Label();
        this.tglLightSensor = new SmartFarm.UI.Controls.ToggleSwitch();
        this.pnlAirCard = new SmartFarm.UI.Controls.CardPanel();
        this.lblAirTitle = new System.Windows.Forms.Label();
        this.lblAirSubtitle = new System.Windows.Forms.Label();
        this.lblAirStatus = new System.Windows.Forms.Label();
        this.tglAirSensor = new SmartFarm.UI.Controls.ToggleSwitch();
        this.lblTempTitle = new System.Windows.Forms.Label();
        this.lblTempValue = new System.Windows.Forms.Label();
        this.lblHumidTitle = new System.Windows.Forms.Label();
        this.lblHumidValue = new System.Windows.Forms.Label();
        this.chartAir = new SmartFarm.UI.Controls.SimpleLineChart();
        this.lblLegendTemp = new System.Windows.Forms.Label();
        this.lblLegendHumid = new System.Windows.Forms.Label();
        this.pnlLedCard = new SmartFarm.UI.Controls.CardPanel();
        this.lblLedTitle = new System.Windows.Forms.Label();
        this.lblLedSubtitle = new System.Windows.Forms.Label();
        this.lblLedGreenDot = new System.Windows.Forms.Label();
        this.lblLedGreenName = new System.Windows.Forms.Label();
        this.lblLedGreenStatus = new System.Windows.Forms.Label();
        this.tglLedGreen = new SmartFarm.UI.Controls.ToggleSwitch();
        this.chkLedGreenSchedule = new System.Windows.Forms.CheckBox();
        this.lblLedGreenFrom = new System.Windows.Forms.Label();
        this.dtpLedGreenStart = new System.Windows.Forms.DateTimePicker();
        this.lblLedGreenTo = new System.Windows.Forms.Label();
        this.dtpLedGreenEnd = new System.Windows.Forms.DateTimePicker();
        this.lblLedRedDot = new System.Windows.Forms.Label();
        this.lblLedRedName = new System.Windows.Forms.Label();
        this.lblLedRedStatus = new System.Windows.Forms.Label();
        this.tglLedRed = new SmartFarm.UI.Controls.ToggleSwitch();
        this.chkLedRedSchedule = new System.Windows.Forms.CheckBox();
        this.lblLedRedFrom = new System.Windows.Forms.Label();
        this.dtpLedRedStart = new System.Windows.Forms.DateTimePicker();
        this.lblLedRedTo = new System.Windows.Forms.Label();
        this.dtpLedRedEnd = new System.Windows.Forms.DateTimePicker();
        this.pnlDeviceCard = new SmartFarm.UI.Controls.CardPanel();
        this.lblDeviceTitle = new System.Windows.Forms.Label();
        this.lblDeviceSubtitle = new System.Windows.Forms.Label();
        this.lblPumpName = new System.Windows.Forms.Label();
        this.lblPumpStatus = new System.Windows.Forms.Label();
        this.tglPump = new SmartFarm.UI.Controls.ToggleSwitch();
        this.lblBuzzerName = new System.Windows.Forms.Label();
        this.lblBuzzerStatus = new System.Windows.Forms.Label();
        this.tglBuzzer = new SmartFarm.UI.Controls.ToggleSwitch();
        this.lblAlertRule = new System.Windows.Forms.Label();
        this.cboAlertSensor = new System.Windows.Forms.ComboBox();
        this.cboAlertDirection = new System.Windows.Forms.ComboBox();
        this.nudAlertThreshold = new System.Windows.Forms.NumericUpDown();
        this.lblAlertUnit = new System.Windows.Forms.Label();
        this.pnlCameraCard = new SmartFarm.UI.Controls.CardPanel();
        this.lblCameraTitle = new System.Windows.Forms.Label();
        this.lblCameraSubtitle = new System.Windows.Forms.Label();
        this.picCamera = new System.Windows.Forms.PictureBox();
        this.pnlSoilCard.SuspendLayout();
        this.pnlLightCard.SuspendLayout();
        this.pnlAirCard.SuspendLayout();
        this.pnlLedCard.SuspendLayout();
        this.pnlDeviceCard.SuspendLayout();
        ((System.ComponentModel.ISupportInitialize)(this.nudAlertThreshold)).BeginInit();
        this.pnlCameraCard.SuspendLayout();
        ((System.ComponentModel.ISupportInitialize)(this.picCamera)).BeginInit();
        this.SuspendLayout();
        //
        // lblTitle
        //
        this.lblTitle.AutoSize = true;
        this.lblTitle.Font = new System.Drawing.Font("Segoe UI", 20F, System.Drawing.FontStyle.Bold);
        this.lblTitle.ForeColor = System.Drawing.Color.FromArgb(6, 62, 52);
        this.lblTitle.Location = new System.Drawing.Point(24, 18);
        this.lblTitle.Name = "lblTitle";
        this.lblTitle.Size = new System.Drawing.Size(264, 37);
        this.lblTitle.TabIndex = 0;
        this.lblTitle.Text = "Thiết bị & cảm biến";
        //
        // lblSubtitle
        //
        this.lblSubtitle.AutoSize = true;
        this.lblSubtitle.Font = new System.Drawing.Font("Segoe UI", 10F);
        this.lblSubtitle.ForeColor = System.Drawing.Color.FromArgb(102, 116, 102);
        this.lblSubtitle.Location = new System.Drawing.Point(26, 60);
        this.lblSubtitle.Name = "lblSubtitle";
        this.lblSubtitle.Size = new System.Drawing.Size(526, 19);
        this.lblSubtitle.TabIndex = 1;
        this.lblSubtitle.Text = "Theo dõi môi trường và điều khiển thiết bị trong vườn. Dữ liệu minh họa; chưa kết nối IoT.";
        //
        // lblNotice
        //
        this.lblNotice.BackColor = System.Drawing.Color.FromArgb(231, 247, 236);
        this.lblNotice.Font = new System.Drawing.Font("Segoe UI", 9F);
        this.lblNotice.ForeColor = System.Drawing.Color.FromArgb(20, 92, 78);
        this.lblNotice.Location = new System.Drawing.Point(24, 90);
        this.lblNotice.Name = "lblNotice";
        this.lblNotice.Padding = new System.Windows.Forms.Padding(12, 0, 12, 0);
        this.lblNotice.Size = new System.Drawing.Size(1168, 34);
        this.lblNotice.TabIndex = 2;
        this.lblNotice.Text = "Bản xem trước · Nút điều khiển chỉ đổi trạng thái trên giao diện, chưa tác động thiết bị thật.";
        this.lblNotice.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
        //
        // pnlSoilCard
        //
        this.pnlSoilCard.BackColor = System.Drawing.Color.White;
        this.pnlSoilCard.Controls.Add(this.chartSoil);
        this.pnlSoilCard.Controls.Add(this.lblSoilUpdated);
        this.pnlSoilCard.Controls.Add(this.lblSoilValue);
        this.pnlSoilCard.Controls.Add(this.tglSoilSensor);
        this.pnlSoilCard.Controls.Add(this.lblSoilStatus);
        this.pnlSoilCard.Controls.Add(this.lblSoilSubtitle);
        this.pnlSoilCard.Controls.Add(this.lblSoilTitle);
        this.pnlSoilCard.Location = new System.Drawing.Point(24, 138);
        this.pnlSoilCard.Name = "pnlSoilCard";
        this.pnlSoilCard.Padding = new System.Windows.Forms.Padding(14);
        this.pnlSoilCard.Size = new System.Drawing.Size(680, 454);
        this.pnlSoilCard.TabIndex = 3;
        //
        // lblSoilTitle
        //
        this.lblSoilTitle.Font = new System.Drawing.Font("Segoe UI", 11F, System.Drawing.FontStyle.Bold);
        this.lblSoilTitle.ForeColor = System.Drawing.Color.FromArgb(6, 62, 52);
        this.lblSoilTitle.Location = new System.Drawing.Point(18, 14);
        this.lblSoilTitle.Name = "lblSoilTitle";
        this.lblSoilTitle.Size = new System.Drawing.Size(420, 28);
        this.lblSoilTitle.TabIndex = 0;
        this.lblSoilTitle.Text = "Độ ẩm đất";
        this.lblSoilTitle.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
        //
        // lblSoilSubtitle
        //
        this.lblSoilSubtitle.Font = new System.Drawing.Font("Segoe UI", 9F);
        this.lblSoilSubtitle.ForeColor = System.Drawing.Color.FromArgb(102, 116, 102);
        this.lblSoilSubtitle.Location = new System.Drawing.Point(18, 42);
        this.lblSoilSubtitle.Name = "lblSoilSubtitle";
        this.lblSoilSubtitle.Size = new System.Drawing.Size(420, 22);
        this.lblSoilSubtitle.TabIndex = 1;
        this.lblSoilSubtitle.Text = "ĐA-01 · Luống A1";
        this.lblSoilSubtitle.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
        //
        // lblSoilStatus
        //
        this.lblSoilStatus.Font = new System.Drawing.Font("Segoe UI", 9F);
        this.lblSoilStatus.ForeColor = System.Drawing.Color.FromArgb(63, 196, 59);
        this.lblSoilStatus.Location = new System.Drawing.Point(340, 78);
        this.lblSoilStatus.Name = "lblSoilStatus";
        this.lblSoilStatus.Size = new System.Drawing.Size(200, 24);
        this.lblSoilStatus.TabIndex = 2;
        this.lblSoilStatus.Text = "●  Đang hoạt động";
        this.lblSoilStatus.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
        //
        // tglSoilSensor
        //
        this.tglSoilSensor.AccessibleName = "Cảm biến độ ẩm đất";
        this.tglSoilSensor.ActiveColor = System.Drawing.Color.FromArgb(22, 159, 86);
        this.tglSoilSensor.Appearance = System.Windows.Forms.Appearance.Button;
        this.tglSoilSensor.BackColor = System.Drawing.Color.FromArgb(22, 159, 86);
        this.tglSoilSensor.Checked = true;
        this.tglSoilSensor.CheckState = System.Windows.Forms.CheckState.Checked;
        this.tglSoilSensor.FlatAppearance.BorderColor = System.Drawing.Color.FromArgb(22, 159, 86);
        this.tglSoilSensor.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
        this.tglSoilSensor.ForeColor = System.Drawing.Color.White;
        this.tglSoilSensor.Location = new System.Drawing.Point(550, 70);
        this.tglSoilSensor.Name = "tglSoilSensor";
        this.tglSoilSensor.Size = new System.Drawing.Size(112, 40);
        this.tglSoilSensor.TabIndex = 3;
        this.tglSoilSensor.Text = "Bật";
        this.tglSoilSensor.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
        //
        // lblSoilValue
        //
        this.lblSoilValue.Font = new System.Drawing.Font("Segoe UI", 11F, System.Drawing.FontStyle.Bold);
        this.lblSoilValue.ForeColor = System.Drawing.Color.FromArgb(6, 62, 52);
        this.lblSoilValue.Location = new System.Drawing.Point(18, 122);
        this.lblSoilValue.Name = "lblSoilValue";
        this.lblSoilValue.Size = new System.Drawing.Size(340, 32);
        this.lblSoilValue.TabIndex = 4;
        this.lblSoilValue.Text = "34%  ·  Ngưỡng 30–65%";
        this.lblSoilValue.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
        //
        // lblSoilUpdated
        //
        this.lblSoilUpdated.Font = new System.Drawing.Font("Segoe UI", 9F);
        this.lblSoilUpdated.ForeColor = System.Drawing.Color.FromArgb(102, 116, 102);
        this.lblSoilUpdated.Location = new System.Drawing.Point(364, 120);
        this.lblSoilUpdated.Name = "lblSoilUpdated";
        this.lblSoilUpdated.Size = new System.Drawing.Size(298, 36);
        this.lblSoilUpdated.TabIndex = 5;
        this.lblSoilUpdated.Text = "Trong ngưỡng cho phép\r\nCập nhật 10:42";
        this.lblSoilUpdated.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
        //
        // chartSoil
        //
        this.chartSoil.BackColor = System.Drawing.Color.White;
        this.chartSoil.LineColor = System.Drawing.Color.FromArgb(22, 159, 86);
        this.chartSoil.Location = new System.Drawing.Point(18, 166);
        this.chartSoil.Name = "chartSoil";
        this.chartSoil.SecondaryLineColor = System.Drawing.Color.FromArgb(74, 144, 226);
        this.chartSoil.Size = new System.Drawing.Size(644, 270);
        this.chartSoil.TabIndex = 6;
        //
        // pnlLightCard
        //
        this.pnlLightCard.BackColor = System.Drawing.Color.White;
        this.pnlLightCard.Controls.Add(this.tglLightSensor);
        this.pnlLightCard.Controls.Add(this.lblLightStatus);
        this.pnlLightCard.Controls.Add(this.lblLightValue);
        this.pnlLightCard.Controls.Add(this.lblLightSubtitle);
        this.pnlLightCard.Controls.Add(this.lblLightTitle);
        this.pnlLightCard.Location = new System.Drawing.Point(720, 138);
        this.pnlLightCard.Name = "pnlLightCard";
        this.pnlLightCard.Padding = new System.Windows.Forms.Padding(14);
        this.pnlLightCard.Size = new System.Drawing.Size(472, 136);
        this.pnlLightCard.TabIndex = 4;
        //
        // lblLightTitle
        //
        this.lblLightTitle.Font = new System.Drawing.Font("Segoe UI", 11F, System.Drawing.FontStyle.Bold);
        this.lblLightTitle.ForeColor = System.Drawing.Color.FromArgb(6, 62, 52);
        this.lblLightTitle.Location = new System.Drawing.Point(18, 14);
        this.lblLightTitle.Name = "lblLightTitle";
        this.lblLightTitle.Size = new System.Drawing.Size(436, 28);
        this.lblLightTitle.TabIndex = 0;
        this.lblLightTitle.Text = "Cảm biến ánh sáng";
        this.lblLightTitle.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
        //
        // lblLightSubtitle
        //
        this.lblLightSubtitle.Font = new System.Drawing.Font("Segoe UI", 9F);
        this.lblLightSubtitle.ForeColor = System.Drawing.Color.FromArgb(102, 116, 102);
        this.lblLightSubtitle.Location = new System.Drawing.Point(18, 42);
        this.lblLightSubtitle.Name = "lblLightSubtitle";
        this.lblLightSubtitle.Size = new System.Drawing.Size(436, 22);
        this.lblLightSubtitle.TabIndex = 1;
        this.lblLightSubtitle.Text = "AS-02 · Khu trồng A";
        this.lblLightSubtitle.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
        //
        // lblLightValue
        //
        this.lblLightValue.Font = new System.Drawing.Font("Segoe UI", 11F, System.Drawing.FontStyle.Bold);
        this.lblLightValue.ForeColor = System.Drawing.Color.FromArgb(22, 159, 86);
        this.lblLightValue.Location = new System.Drawing.Point(18, 72);
        this.lblLightValue.Name = "lblLightValue";
        this.lblLightValue.Size = new System.Drawing.Size(240, 32);
        this.lblLightValue.TabIndex = 2;
        this.lblLightValue.Text = "--";
        this.lblLightValue.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
        //
        // lblLightStatus
        //
        this.lblLightStatus.Font = new System.Drawing.Font("Segoe UI", 9F);
        this.lblLightStatus.ForeColor = System.Drawing.Color.FromArgb(102, 116, 102);
        this.lblLightStatus.Location = new System.Drawing.Point(18, 104);
        this.lblLightStatus.Name = "lblLightStatus";
        this.lblLightStatus.Size = new System.Drawing.Size(310, 22);
        this.lblLightStatus.TabIndex = 3;
        this.lblLightStatus.Text = "●  Đang bật";
        this.lblLightStatus.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
        //
        // tglLightSensor
        //
        this.tglLightSensor.AccessibleName = "Cảm biến ánh sáng";
        this.tglLightSensor.ActiveColor = System.Drawing.Color.FromArgb(22, 159, 86);
        this.tglLightSensor.Appearance = System.Windows.Forms.Appearance.Button;
        this.tglLightSensor.BackColor = System.Drawing.Color.FromArgb(22, 159, 86);
        this.tglLightSensor.Checked = true;
        this.tglLightSensor.CheckState = System.Windows.Forms.CheckState.Checked;
        this.tglLightSensor.FlatAppearance.BorderColor = System.Drawing.Color.FromArgb(22, 159, 86);
        this.tglLightSensor.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
        this.tglLightSensor.ForeColor = System.Drawing.Color.White;
        this.tglLightSensor.Location = new System.Drawing.Point(342, 70);
        this.tglLightSensor.Name = "tglLightSensor";
        this.tglLightSensor.Size = new System.Drawing.Size(112, 40);
        this.tglLightSensor.TabIndex = 4;
        this.tglLightSensor.Text = "Bật";
        this.tglLightSensor.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
        //
        // pnlAirCard
        //
        this.pnlAirCard.BackColor = System.Drawing.Color.White;
        this.pnlAirCard.Controls.Add(this.lblLegendHumid);
        this.pnlAirCard.Controls.Add(this.lblLegendTemp);
        this.pnlAirCard.Controls.Add(this.chartAir);
        this.pnlAirCard.Controls.Add(this.lblHumidValue);
        this.pnlAirCard.Controls.Add(this.lblHumidTitle);
        this.pnlAirCard.Controls.Add(this.lblTempValue);
        this.pnlAirCard.Controls.Add(this.lblTempTitle);
        this.pnlAirCard.Controls.Add(this.tglAirSensor);
        this.pnlAirCard.Controls.Add(this.lblAirStatus);
        this.pnlAirCard.Controls.Add(this.lblAirSubtitle);
        this.pnlAirCard.Controls.Add(this.lblAirTitle);
        this.pnlAirCard.Location = new System.Drawing.Point(720, 288);
        this.pnlAirCard.Name = "pnlAirCard";
        this.pnlAirCard.Padding = new System.Windows.Forms.Padding(14);
        this.pnlAirCard.Size = new System.Drawing.Size(472, 304);
        this.pnlAirCard.TabIndex = 5;
        //
        // lblAirTitle
        //
        this.lblAirTitle.Font = new System.Drawing.Font("Segoe UI", 11F, System.Drawing.FontStyle.Bold);
        this.lblAirTitle.ForeColor = System.Drawing.Color.FromArgb(6, 62, 52);
        this.lblAirTitle.Location = new System.Drawing.Point(18, 14);
        this.lblAirTitle.Name = "lblAirTitle";
        this.lblAirTitle.Size = new System.Drawing.Size(436, 28);
        this.lblAirTitle.TabIndex = 0;
        this.lblAirTitle.Text = "Nhiệt độ & độ ẩm không khí";
        this.lblAirTitle.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
        //
        // lblAirSubtitle
        //
        this.lblAirSubtitle.Font = new System.Drawing.Font("Segoe UI", 9F);
        this.lblAirSubtitle.ForeColor = System.Drawing.Color.FromArgb(102, 116, 102);
        this.lblAirSubtitle.Location = new System.Drawing.Point(18, 42);
        this.lblAirSubtitle.Name = "lblAirSubtitle";
        this.lblAirSubtitle.Size = new System.Drawing.Size(436, 22);
        this.lblAirSubtitle.TabIndex = 1;
        this.lblAirSubtitle.Text = "KK-03 · Nhà kính A";
        this.lblAirSubtitle.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
        //
        // lblAirStatus
        //
        this.lblAirStatus.Font = new System.Drawing.Font("Segoe UI", 9F);
        this.lblAirStatus.ForeColor = System.Drawing.Color.FromArgb(63, 196, 59);
        this.lblAirStatus.Location = new System.Drawing.Point(140, 78);
        this.lblAirStatus.Name = "lblAirStatus";
        this.lblAirStatus.Size = new System.Drawing.Size(192, 24);
        this.lblAirStatus.TabIndex = 2;
        this.lblAirStatus.Text = "●  Đang hoạt động";
        this.lblAirStatus.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
        //
        // tglAirSensor
        //
        this.tglAirSensor.AccessibleName = "Cảm biến nhiệt độ và độ ẩm không khí";
        this.tglAirSensor.ActiveColor = System.Drawing.Color.FromArgb(22, 159, 86);
        this.tglAirSensor.Appearance = System.Windows.Forms.Appearance.Button;
        this.tglAirSensor.BackColor = System.Drawing.Color.FromArgb(22, 159, 86);
        this.tglAirSensor.Checked = true;
        this.tglAirSensor.CheckState = System.Windows.Forms.CheckState.Checked;
        this.tglAirSensor.FlatAppearance.BorderColor = System.Drawing.Color.FromArgb(22, 159, 86);
        this.tglAirSensor.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
        this.tglAirSensor.ForeColor = System.Drawing.Color.White;
        this.tglAirSensor.Location = new System.Drawing.Point(342, 70);
        this.tglAirSensor.Name = "tglAirSensor";
        this.tglAirSensor.Size = new System.Drawing.Size(112, 40);
        this.tglAirSensor.TabIndex = 3;
        this.tglAirSensor.Text = "Bật";
        this.tglAirSensor.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
        //
        // lblTempTitle
        //
        this.lblTempTitle.Font = new System.Drawing.Font("Segoe UI", 9F);
        this.lblTempTitle.ForeColor = System.Drawing.Color.FromArgb(102, 116, 102);
        this.lblTempTitle.Location = new System.Drawing.Point(18, 116);
        this.lblTempTitle.Name = "lblTempTitle";
        this.lblTempTitle.Size = new System.Drawing.Size(180, 20);
        this.lblTempTitle.TabIndex = 4;
        this.lblTempTitle.Text = "Nhiệt độ";
        //
        // lblTempValue
        //
        this.lblTempValue.Font = new System.Drawing.Font("Segoe UI", 11F, System.Drawing.FontStyle.Bold);
        this.lblTempValue.ForeColor = System.Drawing.Color.FromArgb(6, 62, 52);
        this.lblTempValue.Location = new System.Drawing.Point(18, 138);
        this.lblTempValue.Name = "lblTempValue";
        this.lblTempValue.Size = new System.Drawing.Size(180, 26);
        this.lblTempValue.TabIndex = 5;
        this.lblTempValue.Text = "28,4°C";
        //
        // lblHumidTitle
        //
        this.lblHumidTitle.Font = new System.Drawing.Font("Segoe UI", 9F);
        this.lblHumidTitle.ForeColor = System.Drawing.Color.FromArgb(102, 116, 102);
        this.lblHumidTitle.Location = new System.Drawing.Point(240, 116);
        this.lblHumidTitle.Name = "lblHumidTitle";
        this.lblHumidTitle.Size = new System.Drawing.Size(180, 20);
        this.lblHumidTitle.TabIndex = 6;
        this.lblHumidTitle.Text = "Độ ẩm";
        //
        // lblHumidValue
        //
        this.lblHumidValue.Font = new System.Drawing.Font("Segoe UI", 11F, System.Drawing.FontStyle.Bold);
        this.lblHumidValue.ForeColor = System.Drawing.Color.FromArgb(6, 62, 52);
        this.lblHumidValue.Location = new System.Drawing.Point(240, 138);
        this.lblHumidValue.Name = "lblHumidValue";
        this.lblHumidValue.Size = new System.Drawing.Size(180, 26);
        this.lblHumidValue.TabIndex = 7;
        this.lblHumidValue.Text = "68%";
        //
        // chartAir
        //
        this.chartAir.BackColor = System.Drawing.Color.White;
        this.chartAir.LineColor = System.Drawing.Color.FromArgb(22, 159, 86);
        this.chartAir.Location = new System.Drawing.Point(18, 172);
        this.chartAir.Name = "chartAir";
        this.chartAir.SecondaryLineColor = System.Drawing.Color.FromArgb(74, 144, 226);
        this.chartAir.Size = new System.Drawing.Size(436, 92);
        this.chartAir.TabIndex = 8;
        //
        // lblLegendTemp
        //
        this.lblLegendTemp.AutoSize = true;
        this.lblLegendTemp.Font = new System.Drawing.Font("Segoe UI", 9F);
        this.lblLegendTemp.ForeColor = System.Drawing.Color.FromArgb(22, 159, 86);
        this.lblLegendTemp.Location = new System.Drawing.Point(18, 270);
        this.lblLegendTemp.Name = "lblLegendTemp";
        this.lblLegendTemp.Size = new System.Drawing.Size(70, 15);
        this.lblLegendTemp.TabIndex = 9;
        this.lblLegendTemp.Text = "● Nhiệt độ";
        //
        // lblLegendHumid
        //
        this.lblLegendHumid.AutoSize = true;
        this.lblLegendHumid.Font = new System.Drawing.Font("Segoe UI", 9F);
        this.lblLegendHumid.ForeColor = System.Drawing.Color.FromArgb(74, 144, 226);
        this.lblLegendHumid.Location = new System.Drawing.Point(110, 270);
        this.lblLegendHumid.Name = "lblLegendHumid";
        this.lblLegendHumid.Size = new System.Drawing.Size(58, 15);
        this.lblLegendHumid.TabIndex = 10;
        this.lblLegendHumid.Text = "● Độ ẩm";
        //
        // pnlLedCard
        //
        this.pnlLedCard.BackColor = System.Drawing.Color.White;
        this.pnlLedCard.Controls.Add(this.dtpLedRedEnd);
        this.pnlLedCard.Controls.Add(this.lblLedRedTo);
        this.pnlLedCard.Controls.Add(this.dtpLedRedStart);
        this.pnlLedCard.Controls.Add(this.lblLedRedFrom);
        this.pnlLedCard.Controls.Add(this.chkLedRedSchedule);
        this.pnlLedCard.Controls.Add(this.tglLedRed);
        this.pnlLedCard.Controls.Add(this.lblLedRedStatus);
        this.pnlLedCard.Controls.Add(this.lblLedRedName);
        this.pnlLedCard.Controls.Add(this.lblLedRedDot);
        this.pnlLedCard.Controls.Add(this.dtpLedGreenEnd);
        this.pnlLedCard.Controls.Add(this.lblLedGreenTo);
        this.pnlLedCard.Controls.Add(this.dtpLedGreenStart);
        this.pnlLedCard.Controls.Add(this.lblLedGreenFrom);
        this.pnlLedCard.Controls.Add(this.chkLedGreenSchedule);
        this.pnlLedCard.Controls.Add(this.tglLedGreen);
        this.pnlLedCard.Controls.Add(this.lblLedGreenStatus);
        this.pnlLedCard.Controls.Add(this.lblLedGreenName);
        this.pnlLedCard.Controls.Add(this.lblLedGreenDot);
        this.pnlLedCard.Controls.Add(this.lblLedSubtitle);
        this.pnlLedCard.Controls.Add(this.lblLedTitle);
        this.pnlLedCard.Location = new System.Drawing.Point(24, 608);
        this.pnlLedCard.Name = "pnlLedCard";
        this.pnlLedCard.Padding = new System.Windows.Forms.Padding(14);
        this.pnlLedCard.Size = new System.Drawing.Size(680, 316);
        this.pnlLedCard.TabIndex = 6;
        //
        // lblLedTitle
        //
        this.lblLedTitle.Font = new System.Drawing.Font("Segoe UI", 11F, System.Drawing.FontStyle.Bold);
        this.lblLedTitle.ForeColor = System.Drawing.Color.FromArgb(6, 62, 52);
        this.lblLedTitle.Location = new System.Drawing.Point(18, 14);
        this.lblLedTitle.Name = "lblLedTitle";
        this.lblLedTitle.Size = new System.Drawing.Size(644, 28);
        this.lblLedTitle.TabIndex = 0;
        this.lblLedTitle.Text = "Đèn LED";
        this.lblLedTitle.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
        //
        // lblLedSubtitle
        //
        this.lblLedSubtitle.Font = new System.Drawing.Font("Segoe UI", 9F);
        this.lblLedSubtitle.ForeColor = System.Drawing.Color.FromArgb(102, 116, 102);
        this.lblLedSubtitle.Location = new System.Drawing.Point(18, 42);
        this.lblLedSubtitle.Name = "lblLedSubtitle";
        this.lblLedSubtitle.Size = new System.Drawing.Size(644, 22);
        this.lblLedSubtitle.TabIndex = 1;
        this.lblLedSubtitle.Text = "Bật/tắt thủ công hoặc thiết lập lịch hoạt động.";
        this.lblLedSubtitle.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
        //
        // lblLedGreenDot
        //
        this.lblLedGreenDot.Font = new System.Drawing.Font("Segoe UI", 13F, System.Drawing.FontStyle.Bold);
        this.lblLedGreenDot.ForeColor = System.Drawing.Color.FromArgb(22, 159, 86);
        this.lblLedGreenDot.Location = new System.Drawing.Point(18, 80);
        this.lblLedGreenDot.Name = "lblLedGreenDot";
        this.lblLedGreenDot.Size = new System.Drawing.Size(24, 28);
        this.lblLedGreenDot.TabIndex = 2;
        this.lblLedGreenDot.Text = "●";
        this.lblLedGreenDot.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
        //
        // lblLedGreenName
        //
        this.lblLedGreenName.Font = new System.Drawing.Font("Segoe UI", 11F, System.Drawing.FontStyle.Bold);
        this.lblLedGreenName.ForeColor = System.Drawing.Color.FromArgb(6, 62, 52);
        this.lblLedGreenName.Location = new System.Drawing.Point(46, 80);
        this.lblLedGreenName.Name = "lblLedGreenName";
        this.lblLedGreenName.Size = new System.Drawing.Size(420, 26);
        this.lblLedGreenName.TabIndex = 3;
        this.lblLedGreenName.Text = "Đèn LED xanh";
        this.lblLedGreenName.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
        //
        // lblLedGreenStatus
        //
        this.lblLedGreenStatus.Font = new System.Drawing.Font("Segoe UI", 9F);
        this.lblLedGreenStatus.ForeColor = System.Drawing.Color.FromArgb(20, 92, 78);
        this.lblLedGreenStatus.Location = new System.Drawing.Point(46, 108);
        this.lblLedGreenStatus.Name = "lblLedGreenStatus";
        this.lblLedGreenStatus.Size = new System.Drawing.Size(480, 22);
        this.lblLedGreenStatus.TabIndex = 4;
        this.lblLedGreenStatus.Text = "Đang bật · Theo lịch · 18:00–22:00";
        this.lblLedGreenStatus.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
        //
        // tglLedGreen
        //
        this.tglLedGreen.AccessibleName = "Đèn LED xanh";
        this.tglLedGreen.ActiveColor = System.Drawing.Color.FromArgb(22, 159, 86);
        this.tglLedGreen.Appearance = System.Windows.Forms.Appearance.Button;
        this.tglLedGreen.BackColor = System.Drawing.Color.FromArgb(22, 159, 86);
        this.tglLedGreen.Checked = true;
        this.tglLedGreen.CheckState = System.Windows.Forms.CheckState.Checked;
        this.tglLedGreen.FlatAppearance.BorderColor = System.Drawing.Color.FromArgb(22, 159, 86);
        this.tglLedGreen.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
        this.tglLedGreen.ForeColor = System.Drawing.Color.White;
        this.tglLedGreen.Location = new System.Drawing.Point(550, 82);
        this.tglLedGreen.Name = "tglLedGreen";
        this.tglLedGreen.Size = new System.Drawing.Size(112, 40);
        this.tglLedGreen.TabIndex = 5;
        this.tglLedGreen.Text = "Bật";
        this.tglLedGreen.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
        //
        // chkLedGreenSchedule
        //
        this.chkLedGreenSchedule.AutoSize = true;
        this.chkLedGreenSchedule.Checked = true;
        this.chkLedGreenSchedule.CheckState = System.Windows.Forms.CheckState.Checked;
        this.chkLedGreenSchedule.Font = new System.Drawing.Font("Segoe UI", 9F);
        this.chkLedGreenSchedule.ForeColor = System.Drawing.Color.FromArgb(20, 92, 78);
        this.chkLedGreenSchedule.Location = new System.Drawing.Point(46, 144);
        this.chkLedGreenSchedule.Name = "chkLedGreenSchedule";
        this.chkLedGreenSchedule.Size = new System.Drawing.Size(74, 19);
        this.chkLedGreenSchedule.TabIndex = 6;
        this.chkLedGreenSchedule.Text = "Theo lịch";
        //
        // lblLedGreenFrom
        //
        this.lblLedGreenFrom.AutoSize = true;
        this.lblLedGreenFrom.Font = new System.Drawing.Font("Segoe UI", 9F);
        this.lblLedGreenFrom.ForeColor = System.Drawing.Color.FromArgb(102, 116, 102);
        this.lblLedGreenFrom.Location = new System.Drawing.Point(142, 146);
        this.lblLedGreenFrom.Name = "lblLedGreenFrom";
        this.lblLedGreenFrom.Size = new System.Drawing.Size(21, 15);
        this.lblLedGreenFrom.TabIndex = 7;
        this.lblLedGreenFrom.Text = "Từ";
        //
        // dtpLedGreenStart
        //
        this.dtpLedGreenStart.CustomFormat = "HH:mm";
        this.dtpLedGreenStart.Font = new System.Drawing.Font("Segoe UI", 9F);
        this.dtpLedGreenStart.Format = System.Windows.Forms.DateTimePickerFormat.Custom;
        this.dtpLedGreenStart.Location = new System.Drawing.Point(172, 140);
        this.dtpLedGreenStart.Name = "dtpLedGreenStart";
        this.dtpLedGreenStart.ShowUpDown = true;
        this.dtpLedGreenStart.Size = new System.Drawing.Size(86, 23);
        this.dtpLedGreenStart.TabIndex = 8;
        //
        // lblLedGreenTo
        //
        this.lblLedGreenTo.AutoSize = true;
        this.lblLedGreenTo.Font = new System.Drawing.Font("Segoe UI", 9F);
        this.lblLedGreenTo.ForeColor = System.Drawing.Color.FromArgb(102, 116, 102);
        this.lblLedGreenTo.Location = new System.Drawing.Point(274, 146);
        this.lblLedGreenTo.Name = "lblLedGreenTo";
        this.lblLedGreenTo.Size = new System.Drawing.Size(28, 15);
        this.lblLedGreenTo.TabIndex = 9;
        this.lblLedGreenTo.Text = "Đến";
        //
        // dtpLedGreenEnd
        //
        this.dtpLedGreenEnd.CustomFormat = "HH:mm";
        this.dtpLedGreenEnd.Font = new System.Drawing.Font("Segoe UI", 9F);
        this.dtpLedGreenEnd.Format = System.Windows.Forms.DateTimePickerFormat.Custom;
        this.dtpLedGreenEnd.Location = new System.Drawing.Point(312, 140);
        this.dtpLedGreenEnd.Name = "dtpLedGreenEnd";
        this.dtpLedGreenEnd.ShowUpDown = true;
        this.dtpLedGreenEnd.Size = new System.Drawing.Size(86, 23);
        this.dtpLedGreenEnd.TabIndex = 10;
        //
        // lblLedRedDot
        //
        this.lblLedRedDot.Font = new System.Drawing.Font("Segoe UI", 13F, System.Drawing.FontStyle.Bold);
        this.lblLedRedDot.ForeColor = System.Drawing.Color.FromArgb(224, 82, 82);
        this.lblLedRedDot.Location = new System.Drawing.Point(18, 196);
        this.lblLedRedDot.Name = "lblLedRedDot";
        this.lblLedRedDot.Size = new System.Drawing.Size(24, 28);
        this.lblLedRedDot.TabIndex = 11;
        this.lblLedRedDot.Text = "●";
        this.lblLedRedDot.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
        //
        // lblLedRedName
        //
        this.lblLedRedName.Font = new System.Drawing.Font("Segoe UI", 11F, System.Drawing.FontStyle.Bold);
        this.lblLedRedName.ForeColor = System.Drawing.Color.FromArgb(6, 62, 52);
        this.lblLedRedName.Location = new System.Drawing.Point(46, 196);
        this.lblLedRedName.Name = "lblLedRedName";
        this.lblLedRedName.Size = new System.Drawing.Size(420, 26);
        this.lblLedRedName.TabIndex = 12;
        this.lblLedRedName.Text = "Đèn LED đỏ";
        this.lblLedRedName.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
        //
        // lblLedRedStatus
        //
        this.lblLedRedStatus.Font = new System.Drawing.Font("Segoe UI", 9F);
        this.lblLedRedStatus.ForeColor = System.Drawing.Color.FromArgb(102, 116, 102);
        this.lblLedRedStatus.Location = new System.Drawing.Point(46, 224);
        this.lblLedRedStatus.Name = "lblLedRedStatus";
        this.lblLedRedStatus.Size = new System.Drawing.Size(480, 22);
        this.lblLedRedStatus.TabIndex = 13;
        this.lblLedRedStatus.Text = "Đang tắt · Theo lịch · 18:00–20:00";
        this.lblLedRedStatus.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
        //
        // tglLedRed
        //
        this.tglLedRed.AccessibleName = "Đèn LED đỏ";
        this.tglLedRed.ActiveColor = System.Drawing.Color.FromArgb(224, 82, 82);
        this.tglLedRed.Appearance = System.Windows.Forms.Appearance.Button;
        this.tglLedRed.BackColor = System.Drawing.Color.FromArgb(231, 247, 236);
        this.tglLedRed.FlatAppearance.BorderColor = System.Drawing.Color.FromArgb(220, 235, 239);
        this.tglLedRed.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
        this.tglLedRed.ForeColor = System.Drawing.Color.FromArgb(20, 92, 78);
        this.tglLedRed.Location = new System.Drawing.Point(550, 198);
        this.tglLedRed.Name = "tglLedRed";
        this.tglLedRed.Size = new System.Drawing.Size(112, 40);
        this.tglLedRed.TabIndex = 14;
        this.tglLedRed.Text = "Tắt";
        this.tglLedRed.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
        //
        // chkLedRedSchedule
        //
        this.chkLedRedSchedule.AutoSize = true;
        this.chkLedRedSchedule.Checked = true;
        this.chkLedRedSchedule.CheckState = System.Windows.Forms.CheckState.Checked;
        this.chkLedRedSchedule.Font = new System.Drawing.Font("Segoe UI", 9F);
        this.chkLedRedSchedule.ForeColor = System.Drawing.Color.FromArgb(20, 92, 78);
        this.chkLedRedSchedule.Location = new System.Drawing.Point(46, 260);
        this.chkLedRedSchedule.Name = "chkLedRedSchedule";
        this.chkLedRedSchedule.Size = new System.Drawing.Size(74, 19);
        this.chkLedRedSchedule.TabIndex = 15;
        this.chkLedRedSchedule.Text = "Theo lịch";
        //
        // lblLedRedFrom
        //
        this.lblLedRedFrom.AutoSize = true;
        this.lblLedRedFrom.Font = new System.Drawing.Font("Segoe UI", 9F);
        this.lblLedRedFrom.ForeColor = System.Drawing.Color.FromArgb(102, 116, 102);
        this.lblLedRedFrom.Location = new System.Drawing.Point(142, 262);
        this.lblLedRedFrom.Name = "lblLedRedFrom";
        this.lblLedRedFrom.Size = new System.Drawing.Size(21, 15);
        this.lblLedRedFrom.TabIndex = 16;
        this.lblLedRedFrom.Text = "Từ";
        //
        // dtpLedRedStart
        //
        this.dtpLedRedStart.CustomFormat = "HH:mm";
        this.dtpLedRedStart.Font = new System.Drawing.Font("Segoe UI", 9F);
        this.dtpLedRedStart.Format = System.Windows.Forms.DateTimePickerFormat.Custom;
        this.dtpLedRedStart.Location = new System.Drawing.Point(172, 256);
        this.dtpLedRedStart.Name = "dtpLedRedStart";
        this.dtpLedRedStart.ShowUpDown = true;
        this.dtpLedRedStart.Size = new System.Drawing.Size(86, 23);
        this.dtpLedRedStart.TabIndex = 17;
        //
        // lblLedRedTo
        //
        this.lblLedRedTo.AutoSize = true;
        this.lblLedRedTo.Font = new System.Drawing.Font("Segoe UI", 9F);
        this.lblLedRedTo.ForeColor = System.Drawing.Color.FromArgb(102, 116, 102);
        this.lblLedRedTo.Location = new System.Drawing.Point(274, 262);
        this.lblLedRedTo.Name = "lblLedRedTo";
        this.lblLedRedTo.Size = new System.Drawing.Size(28, 15);
        this.lblLedRedTo.TabIndex = 18;
        this.lblLedRedTo.Text = "Đến";
        //
        // dtpLedRedEnd
        //
        this.dtpLedRedEnd.CustomFormat = "HH:mm";
        this.dtpLedRedEnd.Font = new System.Drawing.Font("Segoe UI", 9F);
        this.dtpLedRedEnd.Format = System.Windows.Forms.DateTimePickerFormat.Custom;
        this.dtpLedRedEnd.Location = new System.Drawing.Point(312, 256);
        this.dtpLedRedEnd.Name = "dtpLedRedEnd";
        this.dtpLedRedEnd.ShowUpDown = true;
        this.dtpLedRedEnd.Size = new System.Drawing.Size(86, 23);
        this.dtpLedRedEnd.TabIndex = 19;
        //
        // pnlDeviceCard
        //
        this.pnlDeviceCard.BackColor = System.Drawing.Color.White;
        this.pnlDeviceCard.Controls.Add(this.lblAlertUnit);
        this.pnlDeviceCard.Controls.Add(this.nudAlertThreshold);
        this.pnlDeviceCard.Controls.Add(this.cboAlertDirection);
        this.pnlDeviceCard.Controls.Add(this.cboAlertSensor);
        this.pnlDeviceCard.Controls.Add(this.lblAlertRule);
        this.pnlDeviceCard.Controls.Add(this.tglBuzzer);
        this.pnlDeviceCard.Controls.Add(this.lblBuzzerStatus);
        this.pnlDeviceCard.Controls.Add(this.lblBuzzerName);
        this.pnlDeviceCard.Controls.Add(this.tglPump);
        this.pnlDeviceCard.Controls.Add(this.lblPumpStatus);
        this.pnlDeviceCard.Controls.Add(this.lblPumpName);
        this.pnlDeviceCard.Controls.Add(this.lblDeviceSubtitle);
        this.pnlDeviceCard.Controls.Add(this.lblDeviceTitle);
        this.pnlDeviceCard.Location = new System.Drawing.Point(720, 608);
        this.pnlDeviceCard.Name = "pnlDeviceCard";
        this.pnlDeviceCard.Padding = new System.Windows.Forms.Padding(14);
        this.pnlDeviceCard.Size = new System.Drawing.Size(472, 316);
        this.pnlDeviceCard.TabIndex = 7;
        //
        // lblDeviceTitle
        //
        this.lblDeviceTitle.Font = new System.Drawing.Font("Segoe UI", 11F, System.Drawing.FontStyle.Bold);
        this.lblDeviceTitle.ForeColor = System.Drawing.Color.FromArgb(6, 62, 52);
        this.lblDeviceTitle.Location = new System.Drawing.Point(18, 14);
        this.lblDeviceTitle.Name = "lblDeviceTitle";
        this.lblDeviceTitle.Size = new System.Drawing.Size(436, 28);
        this.lblDeviceTitle.TabIndex = 0;
        this.lblDeviceTitle.Text = "Thiết bị khác";
        this.lblDeviceTitle.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
        //
        // lblDeviceSubtitle
        //
        this.lblDeviceSubtitle.Font = new System.Drawing.Font("Segoe UI", 9F);
        this.lblDeviceSubtitle.ForeColor = System.Drawing.Color.FromArgb(102, 116, 102);
        this.lblDeviceSubtitle.Location = new System.Drawing.Point(18, 42);
        this.lblDeviceSubtitle.Name = "lblDeviceSubtitle";
        this.lblDeviceSubtitle.Size = new System.Drawing.Size(436, 22);
        this.lblDeviceSubtitle.TabIndex = 1;
        this.lblDeviceSubtitle.Text = "Bơm nước và cấu hình còi cảnh báo.";
        this.lblDeviceSubtitle.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
        //
        // lblPumpName
        //
        this.lblPumpName.Font = new System.Drawing.Font("Segoe UI", 11F, System.Drawing.FontStyle.Bold);
        this.lblPumpName.ForeColor = System.Drawing.Color.FromArgb(6, 62, 52);
        this.lblPumpName.Location = new System.Drawing.Point(18, 80);
        this.lblPumpName.Name = "lblPumpName";
        this.lblPumpName.Size = new System.Drawing.Size(310, 26);
        this.lblPumpName.TabIndex = 2;
        this.lblPumpName.Text = "Máy bơm nước";
        this.lblPumpName.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
        //
        // lblPumpStatus
        //
        this.lblPumpStatus.Font = new System.Drawing.Font("Segoe UI", 9F);
        this.lblPumpStatus.ForeColor = System.Drawing.Color.FromArgb(102, 116, 102);
        this.lblPumpStatus.Location = new System.Drawing.Point(18, 108);
        this.lblPumpStatus.Name = "lblPumpStatus";
        this.lblPumpStatus.Size = new System.Drawing.Size(310, 22);
        this.lblPumpStatus.TabIndex = 3;
        this.lblPumpStatus.Text = "Đang tắt · Bơm số 1";
        this.lblPumpStatus.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
        //
        // tglPump
        //
        this.tglPump.AccessibleName = "Máy bơm nước";
        this.tglPump.ActiveColor = System.Drawing.Color.FromArgb(22, 159, 86);
        this.tglPump.Appearance = System.Windows.Forms.Appearance.Button;
        this.tglPump.BackColor = System.Drawing.Color.FromArgb(231, 247, 236);
        this.tglPump.FlatAppearance.BorderColor = System.Drawing.Color.FromArgb(220, 235, 239);
        this.tglPump.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
        this.tglPump.ForeColor = System.Drawing.Color.FromArgb(20, 92, 78);
        this.tglPump.Location = new System.Drawing.Point(342, 82);
        this.tglPump.Name = "tglPump";
        this.tglPump.Size = new System.Drawing.Size(112, 40);
        this.tglPump.TabIndex = 4;
        this.tglPump.Text = "Tắt";
        this.tglPump.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
        //
        // lblBuzzerName
        //
        this.lblBuzzerName.Font = new System.Drawing.Font("Segoe UI", 11F, System.Drawing.FontStyle.Bold);
        this.lblBuzzerName.ForeColor = System.Drawing.Color.FromArgb(6, 62, 52);
        this.lblBuzzerName.Location = new System.Drawing.Point(18, 144);
        this.lblBuzzerName.Name = "lblBuzzerName";
        this.lblBuzzerName.Size = new System.Drawing.Size(310, 26);
        this.lblBuzzerName.TabIndex = 5;
        this.lblBuzzerName.Text = "Còi báo hiệu";
        this.lblBuzzerName.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
        //
        // lblBuzzerStatus
        //
        this.lblBuzzerStatus.Font = new System.Drawing.Font("Segoe UI", 9F);
        this.lblBuzzerStatus.ForeColor = System.Drawing.Color.FromArgb(102, 116, 102);
        this.lblBuzzerStatus.Location = new System.Drawing.Point(18, 172);
        this.lblBuzzerStatus.Name = "lblBuzzerStatus";
        this.lblBuzzerStatus.Size = new System.Drawing.Size(310, 22);
        this.lblBuzzerStatus.TabIndex = 6;
        this.lblBuzzerStatus.Text = "Đang bật cảnh báo";
        this.lblBuzzerStatus.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
        //
        // tglBuzzer
        //
        this.tglBuzzer.AccessibleName = "Còi báo hiệu";
        this.tglBuzzer.ActiveColor = System.Drawing.Color.FromArgb(22, 159, 86);
        this.tglBuzzer.Appearance = System.Windows.Forms.Appearance.Button;
        this.tglBuzzer.BackColor = System.Drawing.Color.FromArgb(22, 159, 86);
        this.tglBuzzer.Checked = true;
        this.tglBuzzer.CheckState = System.Windows.Forms.CheckState.Checked;
        this.tglBuzzer.FlatAppearance.BorderColor = System.Drawing.Color.FromArgb(22, 159, 86);
        this.tglBuzzer.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
        this.tglBuzzer.ForeColor = System.Drawing.Color.White;
        this.tglBuzzer.Location = new System.Drawing.Point(342, 146);
        this.tglBuzzer.Name = "tglBuzzer";
        this.tglBuzzer.Size = new System.Drawing.Size(112, 40);
        this.tglBuzzer.TabIndex = 7;
        this.tglBuzzer.Text = "Bật";
        this.tglBuzzer.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
        //
        // lblAlertRule
        //
        this.lblAlertRule.Font = new System.Drawing.Font("Segoe UI", 9F);
        this.lblAlertRule.ForeColor = System.Drawing.Color.FromArgb(20, 92, 78);
        this.lblAlertRule.Location = new System.Drawing.Point(18, 206);
        this.lblAlertRule.Name = "lblAlertRule";
        this.lblAlertRule.Size = new System.Drawing.Size(436, 22);
        this.lblAlertRule.TabIndex = 8;
        this.lblAlertRule.Text = "Phát còi khi sự cố";
        this.lblAlertRule.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
        //
        // cboAlertSensor
        //
        this.cboAlertSensor.BackColor = System.Drawing.Color.White;
        this.cboAlertSensor.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
        this.cboAlertSensor.Font = new System.Drawing.Font("Segoe UI", 9F);
        this.cboAlertSensor.ForeColor = System.Drawing.Color.FromArgb(6, 62, 52);
        this.cboAlertSensor.FormattingEnabled = true;
        this.cboAlertSensor.Items.AddRange(new object[] {
            "Độ ẩm đất",
            "Nhiệt độ không khí",
            "Độ ẩm không khí",
            "Ánh sáng"
        });
        this.cboAlertSensor.Location = new System.Drawing.Point(18, 232);
        this.cboAlertSensor.Name = "cboAlertSensor";
        this.cboAlertSensor.Size = new System.Drawing.Size(436, 23);
        this.cboAlertSensor.TabIndex = 9;
        //
        // cboAlertDirection
        //
        this.cboAlertDirection.BackColor = System.Drawing.Color.White;
        this.cboAlertDirection.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
        this.cboAlertDirection.Font = new System.Drawing.Font("Segoe UI", 9F);
        this.cboAlertDirection.ForeColor = System.Drawing.Color.FromArgb(6, 62, 52);
        this.cboAlertDirection.FormattingEnabled = true;
        this.cboAlertDirection.Items.AddRange(new object[] {
            "Dưới ngưỡng",
            "Trên ngưỡng"
        });
        this.cboAlertDirection.Location = new System.Drawing.Point(18, 268);
        this.cboAlertDirection.Name = "cboAlertDirection";
        this.cboAlertDirection.Size = new System.Drawing.Size(140, 23);
        this.cboAlertDirection.TabIndex = 10;
        //
        // nudAlertThreshold
        //
        this.nudAlertThreshold.Font = new System.Drawing.Font("Segoe UI", 10F);
        this.nudAlertThreshold.Location = new System.Drawing.Point(168, 267);
        this.nudAlertThreshold.Maximum = new decimal(new int[] { 10000, 0, 0, 0 });
        this.nudAlertThreshold.Name = "nudAlertThreshold";
        this.nudAlertThreshold.Size = new System.Drawing.Size(96, 25);
        this.nudAlertThreshold.TabIndex = 11;
        this.nudAlertThreshold.Value = new decimal(new int[] { 30, 0, 0, 0 });
        //
        // lblAlertUnit
        //
        this.lblAlertUnit.AutoSize = true;
        this.lblAlertUnit.Font = new System.Drawing.Font("Segoe UI", 9F);
        this.lblAlertUnit.ForeColor = System.Drawing.Color.FromArgb(102, 116, 102);
        this.lblAlertUnit.Location = new System.Drawing.Point(272, 272);
        this.lblAlertUnit.Name = "lblAlertUnit";
        this.lblAlertUnit.Size = new System.Drawing.Size(17, 15);
        this.lblAlertUnit.TabIndex = 12;
        this.lblAlertUnit.Text = "%";
        //
        // pnlCameraCard
        //
        this.pnlCameraCard.BackColor = System.Drawing.Color.White;
        this.pnlCameraCard.Controls.Add(this.picCamera);
        this.pnlCameraCard.Controls.Add(this.lblCameraSubtitle);
        this.pnlCameraCard.Controls.Add(this.lblCameraTitle);
        this.pnlCameraCard.Location = new System.Drawing.Point(24, 940);
        this.pnlCameraCard.Name = "pnlCameraCard";
        this.pnlCameraCard.Padding = new System.Windows.Forms.Padding(14);
        this.pnlCameraCard.Size = new System.Drawing.Size(1168, 260);
        this.pnlCameraCard.TabIndex = 8;
        //
        // lblCameraTitle
        //
        this.lblCameraTitle.Font = new System.Drawing.Font("Segoe UI", 11F, System.Drawing.FontStyle.Bold);
        this.lblCameraTitle.ForeColor = System.Drawing.Color.FromArgb(6, 62, 52);
        this.lblCameraTitle.Location = new System.Drawing.Point(18, 14);
        this.lblCameraTitle.Name = "lblCameraTitle";
        this.lblCameraTitle.Size = new System.Drawing.Size(1132, 28);
        this.lblCameraTitle.TabIndex = 0;
        this.lblCameraTitle.Text = "Camera theo dõi vườn";
        this.lblCameraTitle.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
        //
        // lblCameraSubtitle
        //
        this.lblCameraSubtitle.Font = new System.Drawing.Font("Segoe UI", 9F);
        this.lblCameraSubtitle.ForeColor = System.Drawing.Color.FromArgb(102, 116, 102);
        this.lblCameraSubtitle.Location = new System.Drawing.Point(18, 42);
        this.lblCameraSubtitle.Name = "lblCameraSubtitle";
        this.lblCameraSubtitle.Size = new System.Drawing.Size(1132, 22);
        this.lblCameraSubtitle.TabIndex = 1;
        this.lblCameraSubtitle.Text = "Ảnh minh họa · camera chưa kết nối trực tiếp.";
        this.lblCameraSubtitle.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
        //
        // picCamera
        //
        this.picCamera.AccessibleName = "Ảnh minh họa khu vườn; camera chưa kết nối";
        this.picCamera.BackColor = System.Drawing.Color.FromArgb(243, 250, 253);
        this.picCamera.Location = new System.Drawing.Point(18, 72);
        this.picCamera.Name = "picCamera";
        this.picCamera.Size = new System.Drawing.Size(1132, 170);
        this.picCamera.SizeMode = System.Windows.Forms.PictureBoxSizeMode.Zoom;
        this.picCamera.TabIndex = 2;
        this.picCamera.TabStop = false;
        //
        // IoTDashboardForm
        //
        this.AutoScaleDimensions = new System.Drawing.SizeF(96F, 96F);
        this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Dpi;
        this.AutoScroll = true;
        this.AutoScrollMargin = new System.Drawing.Size(24, 24);
        this.BackColor = System.Drawing.Color.FromArgb(243, 250, 253);
        this.ClientSize = new System.Drawing.Size(1220, 880);
        this.Controls.Add(this.pnlCameraCard);
        this.Controls.Add(this.pnlDeviceCard);
        this.Controls.Add(this.pnlLedCard);
        this.Controls.Add(this.pnlAirCard);
        this.Controls.Add(this.pnlLightCard);
        this.Controls.Add(this.pnlSoilCard);
        this.Controls.Add(this.lblNotice);
        this.Controls.Add(this.lblSubtitle);
        this.Controls.Add(this.lblTitle);
        this.MinimumSize = new System.Drawing.Size(720, 520);
        this.Name = "IoTDashboardForm";
        this.StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen;
        this.Text = "Thiết bị & cảm biến | SmartFarm";
        this.pnlSoilCard.ResumeLayout(false);
        this.pnlLightCard.ResumeLayout(false);
        this.pnlAirCard.ResumeLayout(false);
        this.pnlAirCard.PerformLayout();
        this.pnlLedCard.ResumeLayout(false);
        this.pnlLedCard.PerformLayout();
        this.pnlDeviceCard.ResumeLayout(false);
        this.pnlDeviceCard.PerformLayout();
        ((System.ComponentModel.ISupportInitialize)(this.nudAlertThreshold)).EndInit();
        this.pnlCameraCard.ResumeLayout(false);
        ((System.ComponentModel.ISupportInitialize)(this.picCamera)).EndInit();
        this.ResumeLayout(false);
        this.PerformLayout();
    }

    private System.Windows.Forms.Label lblTitle;
    private System.Windows.Forms.Label lblSubtitle;
    private System.Windows.Forms.Label lblNotice;
    private SmartFarm.UI.Controls.CardPanel pnlSoilCard;
    private System.Windows.Forms.Label lblSoilTitle;
    private System.Windows.Forms.Label lblSoilSubtitle;
    private System.Windows.Forms.Label lblSoilStatus;
    private SmartFarm.UI.Controls.ToggleSwitch tglSoilSensor;
    private System.Windows.Forms.Label lblSoilValue;
    private System.Windows.Forms.Label lblSoilUpdated;
    private SmartFarm.UI.Controls.SimpleLineChart chartSoil;
    private SmartFarm.UI.Controls.CardPanel pnlLightCard;
    private System.Windows.Forms.Label lblLightTitle;
    private System.Windows.Forms.Label lblLightSubtitle;
    private System.Windows.Forms.Label lblLightValue;
    private System.Windows.Forms.Label lblLightStatus;
    private SmartFarm.UI.Controls.ToggleSwitch tglLightSensor;
    private SmartFarm.UI.Controls.CardPanel pnlAirCard;
    private System.Windows.Forms.Label lblAirTitle;
    private System.Windows.Forms.Label lblAirSubtitle;
    private System.Windows.Forms.Label lblAirStatus;
    private SmartFarm.UI.Controls.ToggleSwitch tglAirSensor;
    private System.Windows.Forms.Label lblTempTitle;
    private System.Windows.Forms.Label lblTempValue;
    private System.Windows.Forms.Label lblHumidTitle;
    private System.Windows.Forms.Label lblHumidValue;
    private SmartFarm.UI.Controls.SimpleLineChart chartAir;
    private System.Windows.Forms.Label lblLegendTemp;
    private System.Windows.Forms.Label lblLegendHumid;
    private SmartFarm.UI.Controls.CardPanel pnlLedCard;
    private System.Windows.Forms.Label lblLedTitle;
    private System.Windows.Forms.Label lblLedSubtitle;
    private System.Windows.Forms.Label lblLedGreenDot;
    private System.Windows.Forms.Label lblLedGreenName;
    private System.Windows.Forms.Label lblLedGreenStatus;
    private SmartFarm.UI.Controls.ToggleSwitch tglLedGreen;
    private System.Windows.Forms.CheckBox chkLedGreenSchedule;
    private System.Windows.Forms.Label lblLedGreenFrom;
    private System.Windows.Forms.DateTimePicker dtpLedGreenStart;
    private System.Windows.Forms.Label lblLedGreenTo;
    private System.Windows.Forms.DateTimePicker dtpLedGreenEnd;
    private System.Windows.Forms.Label lblLedRedDot;
    private System.Windows.Forms.Label lblLedRedName;
    private System.Windows.Forms.Label lblLedRedStatus;
    private SmartFarm.UI.Controls.ToggleSwitch tglLedRed;
    private System.Windows.Forms.CheckBox chkLedRedSchedule;
    private System.Windows.Forms.Label lblLedRedFrom;
    private System.Windows.Forms.DateTimePicker dtpLedRedStart;
    private System.Windows.Forms.Label lblLedRedTo;
    private System.Windows.Forms.DateTimePicker dtpLedRedEnd;
    private SmartFarm.UI.Controls.CardPanel pnlDeviceCard;
    private System.Windows.Forms.Label lblDeviceTitle;
    private System.Windows.Forms.Label lblDeviceSubtitle;
    private System.Windows.Forms.Label lblPumpName;
    private System.Windows.Forms.Label lblPumpStatus;
    private SmartFarm.UI.Controls.ToggleSwitch tglPump;
    private System.Windows.Forms.Label lblBuzzerName;
    private System.Windows.Forms.Label lblBuzzerStatus;
    private SmartFarm.UI.Controls.ToggleSwitch tglBuzzer;
    private System.Windows.Forms.Label lblAlertRule;
    private System.Windows.Forms.ComboBox cboAlertSensor;
    private System.Windows.Forms.ComboBox cboAlertDirection;
    private System.Windows.Forms.NumericUpDown nudAlertThreshold;
    private System.Windows.Forms.Label lblAlertUnit;
    private SmartFarm.UI.Controls.CardPanel pnlCameraCard;
    private System.Windows.Forms.Label lblCameraTitle;
    private System.Windows.Forms.Label lblCameraSubtitle;
    private System.Windows.Forms.PictureBox picCamera;
}
}
