using System;
using System.Windows.Forms;

namespace SOPMistakeProofing
{
    public partial class FrmLogin : Form
    {
        public FrmLogin()
        {
            InitializeComponent();
            Text = "用户登录";
            lbl_Username.Text = "用户名：";
            lbl_Password.Text = "密码：";
            btn_Login.Text = "登录";
            btn_Cancel.Text = "取消";
            txt_Username.Text = "user";
            txt_Password.Text = "1234";
        }

        private void btn_Login_Click(object sender, EventArgs e)
        {
            if (txt_Username.Text.Trim() == "user" && txt_Password.Text == "1234")
            {
                DialogResult = DialogResult.OK;
                Close();
            }
            else
            {
                MessageBox.Show("用户名或密码错误，请重新输入。", "登录失败",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txt_Password.SelectAll();
                txt_Password.Focus();
            }
        }
    }
}
