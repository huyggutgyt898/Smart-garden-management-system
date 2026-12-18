namespace SmartFarm.Features.AI.Views
{
    partial class AiCameraView
    {
        /// <summary> 
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary> 
        /// Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Component Designer generated code

        /// <summary> 
        /// Required method for Designer support - do not modify 
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(AiCameraView));
            image3d1 = new AntdUI.Image3D();
            label1 = new System.Windows.Forms.Label();
            label2 = new System.Windows.Forms.Label();
            comboBox1 = new System.Windows.Forms.ComboBox();
            label3 = new System.Windows.Forms.Label();
            label4 = new System.Windows.Forms.Label();
            pictureBox1 = new System.Windows.Forms.PictureBox();
            pictureBox2 = new System.Windows.Forms.PictureBox();
            button1 = new System.Windows.Forms.Button();
            button2 = new System.Windows.Forms.Button();
            button3 = new System.Windows.Forms.Button();
            label5 = new System.Windows.Forms.Label();
            richTextBox1 = new System.Windows.Forms.RichTextBox();
            button4 = new System.Windows.Forms.Button();
            ((System.ComponentModel.ISupportInitialize)pictureBox1).BeginInit();
            ((System.ComponentModel.ISupportInitialize)pictureBox2).BeginInit();
            SuspendLayout();
            // 
            // image3d1
            // 
            image3d1.Location = new System.Drawing.Point(279, 305);
            image3d1.Name = "image3d1";
            image3d1.Size = new System.Drawing.Size(112, 34);
            image3d1.TabIndex = 0;
            image3d1.Text = "image3d1";
            // 
            // label1
            // 
            label1.AutoSize = true;
            label1.Font = new System.Drawing.Font("Segoe UI", 18F, System.Drawing.FontStyle.Bold);
            label1.Location = new System.Drawing.Point(453, 11);
            label1.Name = "label1";
            label1.Size = new System.Drawing.Size(453, 48);
            label1.TabIndex = 1;
            label1.Text = "SMARTFARM – AI Camera";
            label1.Click += label1_Click;
            // 
            // label2
            // 
            label2.AutoSize = true;
            label2.Font = new System.Drawing.Font("Segoe UI", 11F);
            label2.Location = new System.Drawing.Point(28, 95);
            label2.Name = "label2";
            label2.Size = new System.Drawing.Size(256, 30);
            label2.TabIndex = 2;
            label2.Text = "CHỌN THIẾT BỊ CAMERA";
            label2.Click += label2_Click;
            // 
            // comboBox1
            // 
            comboBox1.FormattingEnabled = true;
            comboBox1.Location = new System.Drawing.Point(28, 144);
            comboBox1.Name = "comboBox1";
            comboBox1.Size = new System.Drawing.Size(674, 33);
            comboBox1.TabIndex = 3;
            comboBox1.SelectedIndexChanged += comboBox1_SelectedIndexChanged;
            // 
            // label3
            // 
            label3.AutoSize = true;
            label3.Font = new System.Drawing.Font("Segoe UI", 11F);
            label3.Location = new System.Drawing.Point(38, 213);
            label3.Name = "label3";
            label3.Size = new System.Drawing.Size(175, 30);
            label3.TabIndex = 4;
            label3.Text = "Camera trực tiếp";
            label3.Click += label3_Click;
            // 
            // label4
            // 
            label4.AutoSize = true;
            label4.Font = new System.Drawing.Font("Segoe UI", 11F);
            label4.Location = new System.Drawing.Point(755, 231);
            label4.Name = "label4";
            label4.Size = new System.Drawing.Size(182, 30);
            label4.TabIndex = 5;
            label4.Text = "Hình ảnh đã chụp";
            // 
            // pictureBox1
            // 
            pictureBox1.BackColor = System.Drawing.Color.FloralWhite;
            pictureBox1.Image = (System.Drawing.Image)resources.GetObject("pictureBox1.Image");
            pictureBox1.Location = new System.Drawing.Point(38, 264);
            pictureBox1.Name = "pictureBox1";
            pictureBox1.Size = new System.Drawing.Size(689, 484);
            pictureBox1.SizeMode = System.Windows.Forms.PictureBoxSizeMode.StretchImage;
            pictureBox1.TabIndex = 6;
            pictureBox1.TabStop = false;
            pictureBox1.Click += pictureBox1_Click;
            // 
            // pictureBox2
            // 
            pictureBox2.BackColor = System.Drawing.Color.FloralWhite;
            pictureBox2.Image = (System.Drawing.Image)resources.GetObject("pictureBox2.Image");
            pictureBox2.Location = new System.Drawing.Point(755, 264);
            pictureBox2.Name = "pictureBox2";
            pictureBox2.Size = new System.Drawing.Size(655, 484);
            pictureBox2.SizeMode = System.Windows.Forms.PictureBoxSizeMode.StretchImage;
            pictureBox2.TabIndex = 7;
            pictureBox2.TabStop = false;
            pictureBox2.Click += pictureBox2_Click;
            // 
            // button1
            // 
            button1.BackColor = System.Drawing.Color.FromArgb(8, 127, 97);
            button1.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            button1.Font = new System.Drawing.Font("Segoe UI", 9F);
            button1.ForeColor = System.Drawing.SystemColors.ActiveCaptionText;
            button1.ImageAlign = System.Drawing.ContentAlignment.MiddleLeft;
            button1.Location = new System.Drawing.Point(38, 783);
            button1.Name = "button1";
            button1.Size = new System.Drawing.Size(254, 68);
            button1.TabIndex = 8;
            button1.Text = "Mở camera";
            button1.UseVisualStyleBackColor = false;
            button1.Click += button1_Click;
            // 
            // button2
            // 
            button2.BackColor = System.Drawing.Color.FromArgb(7, 133, 109);
            button2.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            button2.Location = new System.Drawing.Point(424, 782);
            button2.Name = "button2";
            button2.Size = new System.Drawing.Size(255, 71);
            button2.TabIndex = 9;
            button2.Text = "Chụp ảnh";
            button2.UseVisualStyleBackColor = false;
            button2.Click += button2_Click;
            // 
            // button3
            // 
            button3.BackColor = System.Drawing.Color.FromArgb(20, 143, 80);
            button3.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            button3.Location = new System.Drawing.Point(775, 783);
            button3.Name = "button3";
            button3.Size = new System.Drawing.Size(235, 71);
            button3.TabIndex = 10;
            button3.Text = "Phân tích AI";
            button3.UseVisualStyleBackColor = false;
            button3.Click += button3_Click;
            // 
            // label5
            // 
            label5.AutoSize = true;
            label5.Font = new System.Drawing.Font("Segoe UI", 11F);
            label5.Location = new System.Drawing.Point(36, 884);
            label5.Name = "label5";
            label5.Size = new System.Drawing.Size(207, 30);
            label5.TabIndex = 11;
            label5.Text = "Kết quả phân tích AI";
            // 
            // richTextBox1
            // 
            richTextBox1.Location = new System.Drawing.Point(38, 941);
            richTextBox1.Name = "richTextBox1";
            richTextBox1.Size = new System.Drawing.Size(1193, 250);
            richTextBox1.TabIndex = 12;
            richTextBox1.Text = "";
            richTextBox1.TextChanged += richTextBox1_TextChanged;
            // 
            // button4
            // 
            button4.BackColor = System.Drawing.Color.FromArgb(100, 116, 139);
            button4.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            button4.Font = new System.Drawing.Font("Segoe UI", 9F);
            button4.Location = new System.Drawing.Point(1146, 783);
            button4.Name = "button4";
            button4.Size = new System.Drawing.Size(235, 72);
            button4.TabIndex = 13;
            button4.Text = "Tắt camera";
            button4.UseVisualStyleBackColor = false;
            button4.Click += button4_Click;
            // 
            // AiCameraView
            // 
            AutoScaleDimensions = new System.Drawing.SizeF(10F, 25F);
            AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            BackColor = System.Drawing.Color.Cornsilk;
            Controls.Add(button4);
            Controls.Add(richTextBox1);
            Controls.Add(label5);
            Controls.Add(button3);
            Controls.Add(button2);
            Controls.Add(button1);
            Controls.Add(pictureBox2);
            Controls.Add(pictureBox1);
            Controls.Add(label4);
            Controls.Add(label3);
            Controls.Add(comboBox1);
            Controls.Add(label2);
            Controls.Add(label1);
            Controls.Add(image3d1);
            Name = "AiCameraView";
            Size = new System.Drawing.Size(1433, 1221);
            Load += AiCameraView_Load;
            ((System.ComponentModel.ISupportInitialize)pictureBox1).EndInit();
            ((System.ComponentModel.ISupportInitialize)pictureBox2).EndInit();
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion

        private AntdUI.Image3D image3d1;
        private System.Windows.Forms.Label label1;
        private System.Windows.Forms.Label label2;
        private System.Windows.Forms.ComboBox comboBox1;
        private System.Windows.Forms.Label label3;
        private System.Windows.Forms.Label label4;
        private System.Windows.Forms.PictureBox pictureBox1;
        private System.Windows.Forms.PictureBox pictureBox2;
        private System.Windows.Forms.Button button1;
        private System.Windows.Forms.Button button2;
        private System.Windows.Forms.Button button3;
        private System.Windows.Forms.Label label5;
        private System.Windows.Forms.RichTextBox richTextBox1;
        private System.Windows.Forms.Button button4;
    }
}
