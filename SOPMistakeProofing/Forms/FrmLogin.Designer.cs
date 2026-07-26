namespace SOPMistakeProofing
{
    partial class FrmLogin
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

        #region Windows Form Designer generated code

        private void InitializeComponent()
        {
            tableLayoutPanel1 = new System.Windows.Forms.TableLayoutPanel();
            lbl_Username = new System.Windows.Forms.Label();
            txt_Username = new System.Windows.Forms.TextBox();
            lbl_Password = new System.Windows.Forms.Label();
            txt_Password = new System.Windows.Forms.TextBox();
            btn_Login = new System.Windows.Forms.Button();
            btn_Cancel = new System.Windows.Forms.Button();
            label1 = new System.Windows.Forms.Label();
            tableLayoutPanel1.SuspendLayout();
            SuspendLayout();
            // 
            // tableLayoutPanel1
            // 
            tableLayoutPanel1.BackColor = System.Drawing.Color.FromArgb(10, 22, 31);
            tableLayoutPanel1.ColumnCount = 2;
            tableLayoutPanel1.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 30F));
            tableLayoutPanel1.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 70F));
            tableLayoutPanel1.Controls.Add(lbl_Username, 0, 0);
            tableLayoutPanel1.Controls.Add(txt_Username, 1, 0);
            tableLayoutPanel1.Controls.Add(lbl_Password, 0, 1);
            tableLayoutPanel1.Controls.Add(txt_Password, 1, 1);
            tableLayoutPanel1.Font = new System.Drawing.Font("微软雅黑", 9F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, 134);
            tableLayoutPanel1.Location = new System.Drawing.Point(12, 70);
            tableLayoutPanel1.Name = "tableLayoutPanel1";
            tableLayoutPanel1.Padding = new System.Windows.Forms.Padding(10);
            tableLayoutPanel1.RowCount = 2;
            tableLayoutPanel1.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 50F));
            tableLayoutPanel1.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 50F));
            tableLayoutPanel1.Size = new System.Drawing.Size(320, 86);
            tableLayoutPanel1.TabIndex = 0;
            // 
            // lbl_Username
            // 
            lbl_Username.AutoSize = true;
            lbl_Username.Dock = System.Windows.Forms.DockStyle.Fill;
            lbl_Username.ForeColor = System.Drawing.Color.FromArgb(225, 235, 242);
            lbl_Username.Location = new System.Drawing.Point(13, 10);
            lbl_Username.Name = "lbl_Username";
            lbl_Username.Size = new System.Drawing.Size(84, 33);
            lbl_Username.TabIndex = 0;
            lbl_Username.Text = "用户名：";
            lbl_Username.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
            // 
            // txt_Username
            // 
            txt_Username.BackColor = System.Drawing.Color.FromArgb(18, 35, 47);
            txt_Username.BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle;
            txt_Username.Dock = System.Windows.Forms.DockStyle.Fill;
            txt_Username.ForeColor = System.Drawing.Color.FromArgb(225, 235, 242);
            txt_Username.Location = new System.Drawing.Point(103, 13);
            txt_Username.Name = "txt_Username";
            txt_Username.Size = new System.Drawing.Size(204, 23);
            txt_Username.TabIndex = 0;
            // 
            // lbl_Password
            // 
            lbl_Password.AutoSize = true;
            lbl_Password.Dock = System.Windows.Forms.DockStyle.Fill;
            lbl_Password.ForeColor = System.Drawing.Color.FromArgb(225, 235, 242);
            lbl_Password.Location = new System.Drawing.Point(13, 43);
            lbl_Password.Name = "lbl_Password";
            lbl_Password.Size = new System.Drawing.Size(84, 33);
            lbl_Password.TabIndex = 2;
            lbl_Password.Text = "密  码：";
            lbl_Password.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
            // 
            // txt_Password
            // 
            txt_Password.BackColor = System.Drawing.Color.FromArgb(18, 35, 47);
            txt_Password.BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle;
            txt_Password.Dock = System.Windows.Forms.DockStyle.Fill;
            txt_Password.ForeColor = System.Drawing.Color.FromArgb(225, 235, 242);
            txt_Password.Location = new System.Drawing.Point(103, 46);
            txt_Password.Name = "txt_Password";
            txt_Password.PasswordChar = '*';
            txt_Password.Size = new System.Drawing.Size(204, 23);
            txt_Password.TabIndex = 1;
            // 
            // btn_Login
            // 
            btn_Login.BackColor = System.Drawing.Color.FromArgb(35, 106, 140);
            btn_Login.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            btn_Login.ForeColor = System.Drawing.Color.White;
            btn_Login.Location = new System.Drawing.Point(43, 173);
            btn_Login.Name = "btn_Login";
            btn_Login.Size = new System.Drawing.Size(110, 34);
            btn_Login.TabIndex = 2;
            btn_Login.Text = "登录";
            btn_Login.UseVisualStyleBackColor = false;
            btn_Login.Click += btn_Login_Click;
            // 
            // btn_Cancel
            // 
            btn_Cancel.BackColor = System.Drawing.Color.FromArgb(27, 43, 56);
            btn_Cancel.DialogResult = System.Windows.Forms.DialogResult.Cancel;
            btn_Cancel.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            btn_Cancel.ForeColor = System.Drawing.Color.FromArgb(225, 235, 242);
            btn_Cancel.Location = new System.Drawing.Point(191, 173);
            btn_Cancel.Name = "btn_Cancel";
            btn_Cancel.Size = new System.Drawing.Size(110, 34);
            btn_Cancel.TabIndex = 3;
            btn_Cancel.Text = "取消";
            btn_Cancel.UseVisualStyleBackColor = false;
            btn_Cancel.Click += btn_Cancel_Click;
            // 
            // label1
            // 
            label1.AutoSize = true;
            label1.Font = new System.Drawing.Font("Microsoft YaHei UI", 20F);
            label1.Location = new System.Drawing.Point(83, 16);
            label1.Name = "label1";
            label1.Size = new System.Drawing.Size(178, 35);
            label1.TabIndex = 4;
            label1.Text = "SOP防错系统";
            // 
            // FrmLogin
            // 
            AutoScaleDimensions = new System.Drawing.SizeF(7F, 17F);
            AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            BackColor = System.Drawing.Color.FromArgb(10, 22, 31);
            ClientSize = new System.Drawing.Size(347, 236);
            Controls.Add(label1);
            Controls.Add(btn_Login);
            Controls.Add(btn_Cancel);
            Controls.Add(tableLayoutPanel1);
            Font = new System.Drawing.Font("Microsoft YaHei UI", 9F);
            ForeColor = System.Drawing.Color.FromArgb(225, 235, 242);
            FormBorderStyle = System.Windows.Forms.FormBorderStyle.None;
            MaximizeBox = false;
            MinimizeBox = false;
            Name = "FrmLogin";
            Padding = new System.Windows.Forms.Padding(12);
            StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen;
            Text = "用户登录";
            tableLayoutPanel1.ResumeLayout(false);
            tableLayoutPanel1.PerformLayout();
            ResumeLayout(false);
            PerformLayout();

        }

        #endregion

        private System.Windows.Forms.TableLayoutPanel tableLayoutPanel1;
        private System.Windows.Forms.Label lbl_Username;
        private System.Windows.Forms.TextBox txt_Username;
        private System.Windows.Forms.Label lbl_Password;
        private System.Windows.Forms.TextBox txt_Password;
        private System.Windows.Forms.Button btn_Login;
        private System.Windows.Forms.Button btn_Cancel;
        private System.Windows.Forms.Label label1;
    }
}
