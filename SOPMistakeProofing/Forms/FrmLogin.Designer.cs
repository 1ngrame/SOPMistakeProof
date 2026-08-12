namespace SOPMistakeProofing
{
    partial class FrmLogin
    {
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// 释放登录窗体的设计器组件资源。
        /// </summary>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        /// <summary>
        /// 初始化登录窗体的Designer可见控件和事件绑定。
        /// </summary>
        private void InitializeComponent()
        {
            components = new System.ComponentModel.Container();
            panelHeader = new System.Windows.Forms.Panel();
            lblSubtitle = new System.Windows.Forms.Label();
            lblTitle = new System.Windows.Forms.Label();
            panelLogin = new System.Windows.Forms.Panel();
            lblCapsLock = new System.Windows.Forms.Label();
            lnkChangePassword = new System.Windows.Forms.LinkLabel();
            chkShowPassword = new System.Windows.Forms.CheckBox();
            chkRememberUserName = new System.Windows.Forms.CheckBox();
            txt_Password = new System.Windows.Forms.TextBox();
            lbl_Password = new System.Windows.Forms.Label();
            txt_Username = new System.Windows.Forms.TextBox();
            lbl_Username = new System.Windows.Forms.Label();
            lblStatus = new System.Windows.Forms.Label();
            btn_Login = new System.Windows.Forms.Button();
            btn_Cancel = new System.Windows.Forms.Button();
            panelFooter = new System.Windows.Forms.Panel();
            lblSecurityHint = new System.Windows.Forms.Label();
            lblVersion = new System.Windows.Forms.Label();
            loginStateTimer = new System.Windows.Forms.Timer(components);
            panelHeader.SuspendLayout();
            panelLogin.SuspendLayout();
            panelFooter.SuspendLayout();
            SuspendLayout();
            //
            // panelHeader
            //
            panelHeader.BackColor = System.Drawing.Color.FromArgb(14, 37, 51);
            panelHeader.Controls.Add(lblSubtitle);
            panelHeader.Controls.Add(lblTitle);
            panelHeader.Dock = System.Windows.Forms.DockStyle.Top;
            panelHeader.Location = new System.Drawing.Point(1, 1);
            panelHeader.Name = "panelHeader";
            panelHeader.Size = new System.Drawing.Size(478, 92);
            panelHeader.TabIndex = 0;
            //
            // lblSubtitle
            //
            lblSubtitle.AutoSize = true;
            lblSubtitle.ForeColor = System.Drawing.Color.FromArgb(142, 183, 201);
            lblSubtitle.Location = new System.Drawing.Point(31, 58);
            lblSubtitle.Name = "lblSubtitle";
            lblSubtitle.Size = new System.Drawing.Size(199, 17);
            lblSubtitle.TabIndex = 1;
            lblSubtitle.Text = "工业视觉 · 拉铆行为监测与防错平台";
            //
            // lblTitle
            //
            lblTitle.AutoSize = true;
            lblTitle.Font = new System.Drawing.Font("Microsoft YaHei UI", 20F, System.Drawing.FontStyle.Bold);
            lblTitle.ForeColor = System.Drawing.Color.White;
            lblTitle.Location = new System.Drawing.Point(27, 17);
            lblTitle.Name = "lblTitle";
            lblTitle.Size = new System.Drawing.Size(188, 36);
            lblTitle.TabIndex = 0;
            lblTitle.Text = "SOP防错系统";
            //
            // panelLogin
            //
            panelLogin.BackColor = System.Drawing.Color.FromArgb(18, 32, 43);
            panelLogin.Controls.Add(lblCapsLock);
            panelLogin.Controls.Add(lnkChangePassword);
            panelLogin.Controls.Add(chkShowPassword);
            panelLogin.Controls.Add(chkRememberUserName);
            panelLogin.Controls.Add(txt_Password);
            panelLogin.Controls.Add(lbl_Password);
            panelLogin.Controls.Add(txt_Username);
            panelLogin.Controls.Add(lbl_Username);
            panelLogin.Location = new System.Drawing.Point(31, 115);
            panelLogin.Name = "panelLogin";
            panelLogin.Size = new System.Drawing.Size(418, 160);
            panelLogin.TabIndex = 1;
            //
            // lblCapsLock
            //
            lblCapsLock.AutoSize = true;
            lblCapsLock.ForeColor = System.Drawing.Color.FromArgb(244, 190, 81);
            lblCapsLock.Location = new System.Drawing.Point(98, 130);
            lblCapsLock.Name = "lblCapsLock";
            lblCapsLock.Size = new System.Drawing.Size(100, 17);
            lblCapsLock.TabIndex = 7;
            lblCapsLock.Text = "Caps Lock已开启";
            lblCapsLock.Visible = false;
            //
            // lnkChangePassword
            //
            lnkChangePassword.ActiveLinkColor = System.Drawing.Color.White;
            lnkChangePassword.AutoSize = true;
            lnkChangePassword.LinkColor = System.Drawing.Color.FromArgb(103, 190, 226);
            lnkChangePassword.Location = new System.Drawing.Point(330, 102);
            lnkChangePassword.Name = "lnkChangePassword";
            lnkChangePassword.Size = new System.Drawing.Size(68, 17);
            lnkChangePassword.TabIndex = 5;
            lnkChangePassword.TabStop = true;
            lnkChangePassword.Text = "修改密码";
            lnkChangePassword.LinkClicked += lnkChangePassword_LinkClicked;
            //
            // chkShowPassword
            //
            chkShowPassword.AutoSize = true;
            chkShowPassword.ForeColor = System.Drawing.Color.FromArgb(192, 210, 220);
            chkShowPassword.Location = new System.Drawing.Point(210, 101);
            chkShowPassword.Name = "chkShowPassword";
            chkShowPassword.Size = new System.Drawing.Size(75, 21);
            chkShowPassword.TabIndex = 4;
            chkShowPassword.Text = "显示密码";
            chkShowPassword.UseVisualStyleBackColor = true;
            chkShowPassword.CheckedChanged += chkShowPassword_CheckedChanged;
            //
            // chkRememberUserName
            //
            chkRememberUserName.AutoSize = true;
            chkRememberUserName.ForeColor = System.Drawing.Color.FromArgb(192, 210, 220);
            chkRememberUserName.Location = new System.Drawing.Point(98, 101);
            chkRememberUserName.Name = "chkRememberUserName";
            chkRememberUserName.Size = new System.Drawing.Size(75, 21);
            chkRememberUserName.TabIndex = 3;
            chkRememberUserName.Text = "记住账号";
            chkRememberUserName.UseVisualStyleBackColor = true;
            //
            // txt_Password
            //
            txt_Password.BackColor = System.Drawing.Color.FromArgb(10, 22, 31);
            txt_Password.BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle;
            txt_Password.ForeColor = System.Drawing.Color.FromArgb(225, 235, 242);
            txt_Password.Location = new System.Drawing.Point(98, 61);
            txt_Password.MaxLength = 64;
            txt_Password.Name = "txt_Password";
            txt_Password.Size = new System.Drawing.Size(300, 25);
            txt_Password.TabIndex = 2;
            txt_Password.UseSystemPasswordChar = true;
            //
            // lbl_Password
            //
            lbl_Password.AutoSize = true;
            lbl_Password.ForeColor = System.Drawing.Color.FromArgb(225, 235, 242);
            lbl_Password.Location = new System.Drawing.Point(24, 65);
            lbl_Password.Name = "lbl_Password";
            lbl_Password.Size = new System.Drawing.Size(44, 17);
            lbl_Password.TabIndex = 2;
            lbl_Password.Text = "密码：";
            //
            // txt_Username
            //
            txt_Username.BackColor = System.Drawing.Color.FromArgb(10, 22, 31);
            txt_Username.BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle;
            txt_Username.ForeColor = System.Drawing.Color.FromArgb(225, 235, 242);
            txt_Username.Location = new System.Drawing.Point(98, 21);
            txt_Username.MaxLength = 64;
            txt_Username.Name = "txt_Username";
            txt_Username.Size = new System.Drawing.Size(300, 25);
            txt_Username.TabIndex = 1;
            txt_Username.TextChanged += txt_Username_TextChanged;
            //
            // lbl_Username
            //
            lbl_Username.AutoSize = true;
            lbl_Username.ForeColor = System.Drawing.Color.FromArgb(225, 235, 242);
            lbl_Username.Location = new System.Drawing.Point(24, 25);
            lbl_Username.Name = "lbl_Username";
            lbl_Username.Size = new System.Drawing.Size(44, 17);
            lbl_Username.TabIndex = 0;
            lbl_Username.Text = "账号：";
            //
            // lblStatus
            //
            lblStatus.ForeColor = System.Drawing.Color.FromArgb(142, 183, 201);
            lblStatus.Location = new System.Drawing.Point(31, 284);
            lblStatus.Name = "lblStatus";
            lblStatus.Size = new System.Drawing.Size(418, 36);
            lblStatus.TabIndex = 2;
            lblStatus.Text = "请输入账号和密码。首次使用建议登录后修改初始密码。";
            lblStatus.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            //
            // btn_Login
            //
            btn_Login.BackColor = System.Drawing.Color.FromArgb(35, 106, 140);
            btn_Login.FlatAppearance.BorderColor = System.Drawing.Color.FromArgb(73, 151, 187);
            btn_Login.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            btn_Login.ForeColor = System.Drawing.Color.White;
            btn_Login.Location = new System.Drawing.Point(130, 329);
            btn_Login.Name = "btn_Login";
            btn_Login.Size = new System.Drawing.Size(104, 36);
            btn_Login.TabIndex = 6;
            btn_Login.Text = "登录";
            btn_Login.UseVisualStyleBackColor = false;
            btn_Login.Click += btn_Login_Click;
            //
            // btn_Cancel
            //
            btn_Cancel.BackColor = System.Drawing.Color.FromArgb(27, 43, 56);
            btn_Cancel.DialogResult = System.Windows.Forms.DialogResult.Cancel;
            btn_Cancel.FlatAppearance.BorderColor = System.Drawing.Color.FromArgb(62, 82, 96);
            btn_Cancel.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            btn_Cancel.ForeColor = System.Drawing.Color.FromArgb(225, 235, 242);
            btn_Cancel.Location = new System.Drawing.Point(246, 329);
            btn_Cancel.Name = "btn_Cancel";
            btn_Cancel.Size = new System.Drawing.Size(104, 36);
            btn_Cancel.TabIndex = 7;
            btn_Cancel.Text = "取消";
            btn_Cancel.UseVisualStyleBackColor = false;
            btn_Cancel.Click += btn_Cancel_Click;
            //
            // panelFooter
            //
            panelFooter.BackColor = System.Drawing.Color.FromArgb(14, 27, 37);
            panelFooter.Controls.Add(lblSecurityHint);
            panelFooter.Controls.Add(lblVersion);
            panelFooter.Dock = System.Windows.Forms.DockStyle.Bottom;
            panelFooter.Location = new System.Drawing.Point(1, 384);
            panelFooter.Name = "panelFooter";
            panelFooter.Size = new System.Drawing.Size(478, 35);
            panelFooter.TabIndex = 5;
            //
            // lblSecurityHint
            //
            lblSecurityHint.AutoSize = true;
            lblSecurityHint.ForeColor = System.Drawing.Color.FromArgb(116, 145, 158);
            lblSecurityHint.Location = new System.Drawing.Point(15, 9);
            lblSecurityHint.Name = "lblSecurityHint";
            lblSecurityHint.Size = new System.Drawing.Size(152, 17);
            lblSecurityHint.TabIndex = 0;
            lblSecurityHint.Text = "本地安全验证 · 不保存密码";
            //
            // lblVersion
            //
            lblVersion.ForeColor = System.Drawing.Color.FromArgb(116, 145, 158);
            lblVersion.Location = new System.Drawing.Point(315, 9);
            lblVersion.Name = "lblVersion";
            lblVersion.Size = new System.Drawing.Size(147, 17);
            lblVersion.TabIndex = 1;
            lblVersion.Text = "版本 1.0.0";
            lblVersion.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
            //
            // loginStateTimer
            //
            loginStateTimer.Enabled = true;
            loginStateTimer.Interval = 500;
            loginStateTimer.Tick += loginStateTimer_Tick;
            //
            // FrmLogin
            //
            AcceptButton = btn_Login;
            AutoScaleDimensions = new System.Drawing.SizeF(8F, 17F);
            AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            BackColor = System.Drawing.Color.FromArgb(10, 22, 31);
            CancelButton = btn_Cancel;
            ClientSize = new System.Drawing.Size(480, 420);
            Controls.Add(panelFooter);
            Controls.Add(btn_Cancel);
            Controls.Add(btn_Login);
            Controls.Add(lblStatus);
            Controls.Add(panelLogin);
            Controls.Add(panelHeader);
            Font = new System.Drawing.Font("Microsoft YaHei UI", 9F);
            ForeColor = System.Drawing.Color.FromArgb(225, 235, 242);
            FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            MinimizeBox = false;
            Name = "FrmLogin";
            Padding = new System.Windows.Forms.Padding(1);
            StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen;
            Text = "SOP防错系统 - 用户登录";
            panelHeader.ResumeLayout(false);
            panelHeader.PerformLayout();
            panelLogin.ResumeLayout(false);
            panelLogin.PerformLayout();
            panelFooter.ResumeLayout(false);
            panelFooter.PerformLayout();
            ResumeLayout(false);
        }

        #endregion

        private System.Windows.Forms.Panel panelHeader;
        private System.Windows.Forms.Label lblSubtitle;
        private System.Windows.Forms.Label lblTitle;
        private System.Windows.Forms.Panel panelLogin;
        private System.Windows.Forms.Label lblCapsLock;
        private System.Windows.Forms.LinkLabel lnkChangePassword;
        private System.Windows.Forms.CheckBox chkShowPassword;
        private System.Windows.Forms.CheckBox chkRememberUserName;
        private System.Windows.Forms.TextBox txt_Password;
        private System.Windows.Forms.Label lbl_Password;
        private System.Windows.Forms.TextBox txt_Username;
        private System.Windows.Forms.Label lbl_Username;
        private System.Windows.Forms.Label lblStatus;
        private System.Windows.Forms.Button btn_Login;
        private System.Windows.Forms.Button btn_Cancel;
        private System.Windows.Forms.Panel panelFooter;
        private System.Windows.Forms.Label lblSecurityHint;
        private System.Windows.Forms.Label lblVersion;
        private System.Windows.Forms.Timer loginStateTimer;
    }
}
