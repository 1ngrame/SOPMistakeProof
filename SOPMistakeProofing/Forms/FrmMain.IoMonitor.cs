using System;
using System.Windows.Forms;
using SOPMistakeProofing.Common.Models;
using SOPMistakeProofing.Forms;

namespace SOPMistakeProofing
{
    public partial class FrmMain
    {
        private FrmIoMonitor _ioMonitorForm;

        /// <summary>打开唯一的非模态IO监控窗口，重复点击只激活已有窗口。</summary>
        private void IoMonitorToolStripMenuItem_Click(object sender, EventArgs e)
        {
            if (_ioMonitorForm == null || _ioMonitorForm.IsDisposed)
            {
                _ioMonitorForm = new FrmIoMonitor(GetIoMonitorConfiguration);
                _ioMonitorForm.Show(this);
                return;
            }
            if (_ioMonitorForm.WindowState == FormWindowState.Minimized)
                _ioMonitorForm.WindowState = FormWindowState.Normal;
            _ioMonitorForm.Activate();
        }

        /// <summary>在UI线程读取当前项目双PLC参数，保存参数或切换项目后监控自动跟随。</summary>
        private PlcVariables[] GetIoMonitorConfiguration()
        {
            return new[] { _plc1Runtime.Variables, _plc2Runtime.Variables };
        }
    }
}
