using System;
using System.Windows.Forms;
using SOPMistakeProofing.Common.Services;

namespace SOPMistakeProofing
{
    /// <summary>
    /// 校验原密码并设置符合安全策略的新密码。
    /// </summary>
    public partial class FrmChangePassword : Form
    {
        private readonly AuthenticationService _authenticationService;

        public string UserName
        {
            get { return txtUserName.Text.Trim(); }
        }

        /// <summary>
        /// 初始化修改密码窗口并预填登录界面中的账号。
        /// </summary>
        public FrmChangePassword(string userName, AuthenticationService authenticationService)
        {
            _authenticationService = authenticationService ?? throw new ArgumentNullException(nameof(authenticationService));
            InitializeComponent();
            txtUserName.Text = userName ?? string.Empty;
        }

        /// <summary>
        /// 校验两次新密码一致后提交密码修改。
        /// </summary>
        private void btnConfirm_Click(object sender, EventArgs e)
        {
            if (string.IsNullOrWhiteSpace(txtUserName.Text))
            {
                ShowError("请输入账号。");
                txtUserName.Focus();
                return;
            }
            if (!string.Equals(txtNewPassword.Text, txtConfirmPassword.Text, StringComparison.Ordinal))
            {
                ShowError("两次输入的新密码不一致。");
                txtConfirmPassword.SelectAll();
                txtConfirmPassword.Focus();
                return;
            }

            var result = _authenticationService.ChangePassword(
                txtUserName.Text,
                txtOldPassword.Text,
                txtNewPassword.Text);
            if (!result.Success)
            {
                ShowError(result.Message);
                return;
            }

            MessageBox.Show(this, "密码修改成功，请使用新密码登录。", "修改密码",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            DialogResult = DialogResult.OK;
            Close();
        }

        /// <summary>
        /// 取消修改并关闭窗口。
        /// </summary>
        private void btnCancel_Click(object sender, EventArgs e)
        {
            DialogResult = DialogResult.Cancel;
            Close();
        }

        /// <summary>
        /// 在窗口底部显示密码修改错误。
        /// </summary>
        private void ShowError(string message)
        {
            lblStatus.Text = message ?? string.Empty;
        }
    }
}
