using System;
using System.Drawing;
using System.Windows.Forms;
using SOPMistakeProofing.Common.Models;
using SOPMistakeProofing.Common.Services;
using SOPMistakeProofing.DAL;

namespace SOPMistakeProofing
{
    /// <summary>
    /// 提供本地账号验证、失败锁定、账号记忆和密码修改入口。
    /// </summary>
    public partial class FrmLogin : Form
    {
        private readonly AuthenticationService _authenticationService = new AuthenticationService();

        /// <summary>
        /// 初始化登录界面并恢复上次记住的账号。
        /// </summary>
        public FrmLogin()
        {
            InitializeComponent();
            LoadLoginPreferences();
            lblVersion.Text = "版本 " + Application.ProductVersion;
            UpdateCapsLockStatus();
        }

        /// <summary>
        /// 验证输入并在成功后建立当前用户会话。
        /// </summary>
        private void btn_Login_Click(object sender, EventArgs e)
        {
            var userName = txt_Username.Text.Trim();
            if (string.IsNullOrWhiteSpace(userName))
            {
                ShowStatus("请输入账号。", true);
                txt_Username.Focus();
                return;
            }
            if (string.IsNullOrEmpty(txt_Password.Text))
            {
                ShowStatus("请输入密码。", true);
                txt_Password.Focus();
                return;
            }

            SetLoginControlsEnabled(false);
            try
            {
                var result = _authenticationService.Authenticate(userName, txt_Password.Text);
                if (!result.Success)
                {
                    ShowStatus(BuildAuthenticationFailureMessage(result), true);
                    txt_Password.SelectAll();
                    txt_Password.Focus();
                    UpdateLockState();
                    return;
                }

                _authenticationService.SavePreferences(chkRememberUserName.Checked, result.UserName);
                AuthenticationSession.SignIn(result);
                ShowStatus(string.Format("欢迎，{0}。", result.DisplayName), false);
                if (result.MustChangePassword)
                {
                    LogHelper.Info(string.Format("账号使用初始密码登录，建议尽快修改：{0}", result.UserName));
                }
                DialogResult = DialogResult.OK;
                Close();
            }
            catch (Exception exception)
            {
                LogHelper.Error("登录模块发生异常", exception);
                ShowStatus("登录服务不可用：" + exception.Message, true);
            }
            finally
            {
                if (!IsDisposed)
                {
                    SetLoginControlsEnabled(true);
                }
            }
        }

        /// <summary>
        /// 取消登录并清除当前会话。
        /// </summary>
        private void btn_Cancel_Click(object sender, EventArgs e)
        {
            AuthenticationSession.SignOut();
            DialogResult = DialogResult.Cancel;
            Close();
        }

        /// <summary>
        /// 切换密码明文显示状态，不改变密码内容。
        /// </summary>
        private void chkShowPassword_CheckedChanged(object sender, EventArgs e)
        {
            txt_Password.UseSystemPasswordChar = !chkShowPassword.Checked;
        }

        /// <summary>
        /// 打开修改密码窗口，并沿用当前输入的账号。
        /// </summary>
        private void lnkChangePassword_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            using (var form = new FrmChangePassword(txt_Username.Text.Trim(), _authenticationService))
            {
                if (form.ShowDialog(this) == DialogResult.OK)
                {
                    txt_Username.Text = form.UserName;
                    txt_Password.Clear();
                    ShowStatus("密码已修改，请使用新密码登录。", false);
                    txt_Password.Focus();
                }
            }
        }

        /// <summary>
        /// 定时刷新锁定倒计时和Caps Lock提示。
        /// </summary>
        private void loginStateTimer_Tick(object sender, EventArgs e)
        {
            UpdateLockState();
            UpdateCapsLockStatus();
        }

        /// <summary>
        /// 当账号变化时立即刷新该账号的锁定状态。
        /// </summary>
        private void txt_Username_TextChanged(object sender, EventArgs e)
        {
            UpdateLockState();
        }

        /// <summary>
        /// 从非敏感偏好文件恢复记住的账号，不恢复密码。
        /// </summary>
        private void LoadLoginPreferences()
        {
            var preferences = _authenticationService.LoadPreferences();
            chkRememberUserName.Checked = preferences.RememberUserName;
            txt_Username.Text = preferences.RememberUserName && !string.IsNullOrWhiteSpace(preferences.UserName)
                ? preferences.UserName
                : "user";
            txt_Password.Clear();
            ActiveControl = txt_Password;
        }

        /// <summary>
        /// 根据当前账号锁定状态启用登录按钮并显示剩余秒数。
        /// </summary>
        private void UpdateLockState()
        {
            var remaining = _authenticationService.GetLockRemaining(txt_Username.Text);
            var locked = remaining > TimeSpan.Zero;
            var wasDisabled = !btn_Login.Enabled;
            btn_Login.Enabled = !locked;
            if (locked)
            {
                ShowStatus(string.Format("账号临时锁定，请在 {0} 秒后重试。", Math.Max(1, (int)Math.Ceiling(remaining.TotalSeconds))), true);
            }
            else if (wasDisabled && txt_Username.Enabled && txt_Password.Enabled)
            {
                ShowStatus("临时锁定已解除，可以重新登录。", false);
            }
        }

        /// <summary>
        /// 非成功登录关闭窗口时清除可能残留的用户会话。
        /// </summary>
        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            if (DialogResult != DialogResult.OK)
            {
                AuthenticationSession.SignOut();
            }
            base.OnFormClosed(e);
        }

        /// <summary>
        /// 显示或隐藏键盘大写锁定提示，减少现场密码输入错误。
        /// </summary>
        private void UpdateCapsLockStatus()
        {
            lblCapsLock.Visible = Control.IsKeyLocked(Keys.CapsLock);
        }

        /// <summary>
        /// 在身份验证期间临时禁止重复提交。
        /// </summary>
        private void SetLoginControlsEnabled(bool enabled)
        {
            txt_Username.Enabled = enabled;
            txt_Password.Enabled = enabled;
            chkRememberUserName.Enabled = enabled;
            chkShowPassword.Enabled = enabled;
            lnkChangePassword.Enabled = enabled;
            if (enabled)
            {
                UpdateLockState();
            }
            else
            {
                btn_Login.Enabled = false;
            }
        }

        /// <summary>
        /// 统一刷新登录状态文本和颜色。
        /// </summary>
        private void ShowStatus(string message, bool isError)
        {
            lblStatus.ForeColor = isError
                ? Color.FromArgb(255, 125, 125)
                : Color.FromArgb(103, 214, 162);
            lblStatus.Text = message ?? string.Empty;
        }

        /// <summary>
        /// 将验证结果转换为包含锁定倒计时的用户提示。
        /// </summary>
        private static string BuildAuthenticationFailureMessage(AuthenticationResult result)
        {
            if (result == null)
            {
                return "登录失败。";
            }
            return result.LockRemaining > TimeSpan.Zero
                ? string.Format("{0} 请在 {1} 秒后重试。", result.Message, Math.Max(1, (int)Math.Ceiling(result.LockRemaining.TotalSeconds)))
                : result.Message;
        }
    }
}
