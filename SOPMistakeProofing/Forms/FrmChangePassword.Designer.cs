namespace SOPMistakeProofing
{
    partial class FrmChangePassword
    {
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// 释放修改密码窗体的设计器组件资源。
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
        /// 初始化修改密码窗体的Designer可见控件和事件绑定。
        /// </summary>
        private void InitializeComponent()
        {
            lblTitle = new System.Windows.Forms.Label();
            tableLayoutPanel = new System.Windows.Forms.TableLayoutPanel();
            lblUserName = new System.Windows.Forms.Label();
            txtUserName = new System.Windows.Forms.TextBox();
            lblOldPassword = new System.Windows.Forms.Label();
            txtOldPassword = new System.Windows.Forms.TextBox();
            lblNewPassword = new System.Windows.Forms.Label();
            txtNewPassword = new System.Windows.Forms.TextBox();
            lblConfirmPassword = new System.Windows.Forms.Label();
            txtConfirmPassword = new System.Windows.Forms.TextBox();
            lblPolicy = new System.Windows.Forms.Label();
            lblStatus = new System.Windows.Forms.Label();
            btnConfirm = new System.Windows.Forms.Button();
            btnCancel = new System.Windows.Forms.Button();
            tableLayoutPanel.SuspendLayout();
            SuspendLayout();
            // 
            // lblTitle
            // 
            lblTitle.AutoSize = true;
            lblTitle.Font = new System.Drawing.Font("Microsoft YaHei UI", 16F, System.Drawing.FontStyle.Bold);
            lblTitle.ForeColor = System.Drawing.Color.White;
            lblTitle.Location = new System.Drawing.Point(24, 20);
            lblTitle.Name = "lblTitle";
            lblTitle.Size = new System.Drawing.Size(101, 30);
            lblTitle.TabIndex = 0;
            lblTitle.Text = "修改密码";
            // 
            // tableLayoutPanel
            // 
            tableLayoutPanel.ColumnCount = 2;
            tableLayoutPanel.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Absolute, 100F));
            tableLayoutPanel.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            tableLayoutPanel.Controls.Add(lblUserName, 0, 0);
            tableLayoutPanel.Controls.Add(txtUserName, 1, 0);
            tableLayoutPanel.Controls.Add(lblOldPassword, 0, 1);
            tableLayoutPanel.Controls.Add(txtOldPassword, 1, 1);
            tableLayoutPanel.Controls.Add(lblNewPassword, 0, 2);
            tableLayoutPanel.Controls.Add(txtNewPassword, 1, 2);
            tableLayoutPanel.Controls.Add(lblConfirmPassword, 0, 3);
            tableLayoutPanel.Controls.Add(txtConfirmPassword, 1, 3);
            tableLayoutPanel.Location = new System.Drawing.Point(24, 66);
            tableLayoutPanel.Name = "tableLayoutPanel";
            tableLayoutPanel.RowCount = 4;
            tableLayoutPanel.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 43F));
            tableLayoutPanel.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 43F));
            tableLayoutPanel.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 43F));
            tableLayoutPanel.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 43F));
            tableLayoutPanel.Size = new System.Drawing.Size(392, 172);
            tableLayoutPanel.TabIndex = 1;
            // 
            // lblUserName
            // 
            lblUserName.Dock = System.Windows.Forms.DockStyle.Fill;
            lblUserName.ForeColor = System.Drawing.Color.FromArgb(225, 235, 242);
            lblUserName.Location = new System.Drawing.Point(3, 0);
            lblUserName.Name = "lblUserName";
            lblUserName.Size = new System.Drawing.Size(94, 43);
            lblUserName.TabIndex = 0;
            lblUserName.Text = "账号：";
            lblUserName.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
            // 
            // txtUserName
            // 
            txtUserName.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            txtUserName.BackColor = System.Drawing.Color.FromArgb(10, 22, 31);
            txtUserName.BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle;
            txtUserName.ForeColor = System.Drawing.Color.FromArgb(225, 235, 242);
            txtUserName.Location = new System.Drawing.Point(103, 9);
            txtUserName.MaxLength = 64;
            txtUserName.Name = "txtUserName";
            txtUserName.Size = new System.Drawing.Size(286, 25);
            txtUserName.TabIndex = 1;
            // 
            // lblOldPassword
            // 
            lblOldPassword.Dock = System.Windows.Forms.DockStyle.Fill;
            lblOldPassword.ForeColor = System.Drawing.Color.FromArgb(225, 235, 242);
            lblOldPassword.Location = new System.Drawing.Point(3, 43);
            lblOldPassword.Name = "lblOldPassword";
            lblOldPassword.Size = new System.Drawing.Size(94, 43);
            lblOldPassword.TabIndex = 2;
            lblOldPassword.Text = "原密码：";
            lblOldPassword.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
            // 
            // txtOldPassword
            // 
            txtOldPassword.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            txtOldPassword.BackColor = System.Drawing.Color.FromArgb(10, 22, 31);
            txtOldPassword.BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle;
            txtOldPassword.ForeColor = System.Drawing.Color.FromArgb(225, 235, 242);
            txtOldPassword.Location = new System.Drawing.Point(103, 52);
            txtOldPassword.MaxLength = 64;
            txtOldPassword.Name = "txtOldPassword";
            txtOldPassword.Size = new System.Drawing.Size(286, 25);
            txtOldPassword.TabIndex = 2;
            txtOldPassword.UseSystemPasswordChar = true;
            // 
            // lblNewPassword
            // 
            lblNewPassword.Dock = System.Windows.Forms.DockStyle.Fill;
            lblNewPassword.ForeColor = System.Drawing.Color.FromArgb(225, 235, 242);
            lblNewPassword.Location = new System.Drawing.Point(3, 86);
            lblNewPassword.Name = "lblNewPassword";
            lblNewPassword.Size = new System.Drawing.Size(94, 43);
            lblNewPassword.TabIndex = 4;
            lblNewPassword.Text = "新密码：";
            lblNewPassword.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
            // 
            // txtNewPassword
            // 
            txtNewPassword.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            txtNewPassword.BackColor = System.Drawing.Color.FromArgb(10, 22, 31);
            txtNewPassword.BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle;
            txtNewPassword.ForeColor = System.Drawing.Color.FromArgb(225, 235, 242);
            txtNewPassword.Location = new System.Drawing.Point(103, 95);
            txtNewPassword.MaxLength = 64;
            txtNewPassword.Name = "txtNewPassword";
            txtNewPassword.Size = new System.Drawing.Size(286, 25);
            txtNewPassword.TabIndex = 3;
            txtNewPassword.UseSystemPasswordChar = true;
            // 
            // lblConfirmPassword
            // 
            lblConfirmPassword.Dock = System.Windows.Forms.DockStyle.Fill;
            lblConfirmPassword.ForeColor = System.Drawing.Color.FromArgb(225, 235, 242);
            lblConfirmPassword.Location = new System.Drawing.Point(3, 129);
            lblConfirmPassword.Name = "lblConfirmPassword";
            lblConfirmPassword.Size = new System.Drawing.Size(94, 43);
            lblConfirmPassword.TabIndex = 6;
            lblConfirmPassword.Text = "确认密码：";
            lblConfirmPassword.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
            // 
            // txtConfirmPassword
            // 
            txtConfirmPassword.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            txtConfirmPassword.BackColor = System.Drawing.Color.FromArgb(10, 22, 31);
            txtConfirmPassword.BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle;
            txtConfirmPassword.ForeColor = System.Drawing.Color.FromArgb(225, 235, 242);
            txtConfirmPassword.Location = new System.Drawing.Point(103, 138);
            txtConfirmPassword.MaxLength = 64;
            txtConfirmPassword.Name = "txtConfirmPassword";
            txtConfirmPassword.Size = new System.Drawing.Size(286, 25);
            txtConfirmPassword.TabIndex = 4;
            txtConfirmPassword.UseSystemPasswordChar = true;
            // 
            // lblPolicy
            // 
            lblPolicy.ForeColor = System.Drawing.Color.FromArgb(142, 183, 201);
            lblPolicy.Location = new System.Drawing.Point(27, 244);
            lblPolicy.Name = "lblPolicy";
            lblPolicy.Size = new System.Drawing.Size(389, 23);
            lblPolicy.TabIndex = 2;
            lblPolicy.Text = "新密码至少8位，并同时包含字母和数字。";
            // 
            // lblStatus
            // 
            lblStatus.ForeColor = System.Drawing.Color.FromArgb(255, 125, 125);
            lblStatus.Location = new System.Drawing.Point(27, 270);
            lblStatus.Name = "lblStatus";
            lblStatus.Size = new System.Drawing.Size(389, 27);
            lblStatus.TabIndex = 3;
            lblStatus.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            // 
            // btnConfirm
            // 
            btnConfirm.BackColor = System.Drawing.Color.FromArgb(35, 106, 140);
            btnConfirm.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            btnConfirm.ForeColor = System.Drawing.Color.White;
            btnConfirm.Location = new System.Drawing.Point(111, 307);
            btnConfirm.Name = "btnConfirm";
            btnConfirm.Size = new System.Drawing.Size(100, 34);
            btnConfirm.TabIndex = 5;
            btnConfirm.Text = "确认修改";
            btnConfirm.UseVisualStyleBackColor = false;
            btnConfirm.Click += btnConfirm_Click;
            // 
            // btnCancel
            // 
            btnCancel.BackColor = System.Drawing.Color.FromArgb(27, 43, 56);
            btnCancel.DialogResult = System.Windows.Forms.DialogResult.Cancel;
            btnCancel.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            btnCancel.ForeColor = System.Drawing.Color.FromArgb(225, 235, 242);
            btnCancel.Location = new System.Drawing.Point(229, 307);
            btnCancel.Name = "btnCancel";
            btnCancel.Size = new System.Drawing.Size(100, 34);
            btnCancel.TabIndex = 6;
            btnCancel.Text = "取消";
            btnCancel.UseVisualStyleBackColor = false;
            btnCancel.Click += btnCancel_Click;
            // 
            // FrmChangePassword
            // 
            AcceptButton = btnConfirm;
            AutoScaleDimensions = new System.Drawing.SizeF(8F, 17F);
            AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            BackColor = System.Drawing.Color.FromArgb(18, 32, 43);
            CancelButton = btnCancel;
            ClientSize = new System.Drawing.Size(440, 364);
            Controls.Add(btnCancel);
            Controls.Add(btnConfirm);
            Controls.Add(lblStatus);
            Controls.Add(lblPolicy);
            Controls.Add(tableLayoutPanel);
            Controls.Add(lblTitle);
            Font = new System.Drawing.Font("Microsoft YaHei UI", 9F);
            FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            Name = "FrmChangePassword";
            StartPosition = System.Windows.Forms.FormStartPosition.CenterParent;
            Text = "修改密码";
            tableLayoutPanel.ResumeLayout(false);
            tableLayoutPanel.PerformLayout();
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion

        private System.Windows.Forms.Label lblTitle;
        private System.Windows.Forms.TableLayoutPanel tableLayoutPanel;
        private System.Windows.Forms.Label lblUserName;
        private System.Windows.Forms.TextBox txtUserName;
        private System.Windows.Forms.Label lblOldPassword;
        private System.Windows.Forms.TextBox txtOldPassword;
        private System.Windows.Forms.Label lblNewPassword;
        private System.Windows.Forms.TextBox txtNewPassword;
        private System.Windows.Forms.Label lblConfirmPassword;
        private System.Windows.Forms.TextBox txtConfirmPassword;
        private System.Windows.Forms.Label lblPolicy;
        private System.Windows.Forms.Label lblStatus;
        private System.Windows.Forms.Button btnConfirm;
        private System.Windows.Forms.Button btnCancel;
    }
}
