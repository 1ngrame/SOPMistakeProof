using System;
using System.Windows.Forms;

namespace SOPMistakeProofing
{
    public partial class FrmLogin : Form
    {
        public FrmLogin()
        {
            InitializeComponent();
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

        private void btn_Cancel_Click(object sender, EventArgs e)
        {
            this.Close();
        }
    }
}
