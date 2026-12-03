using System.Windows.Forms;

namespace SOPMistakeProofing.Common.Controls
{
    /// <summary>保留标准表格及设计器行为，仅启用双缓冲以减少诊断数据更新时的闪烁。</summary>
    public sealed class BufferedDataGridView : DataGridView
    {
        /// <summary>启用控件双缓冲，绘制和刷新仍由标准 DataGridView 管理。</summary>
        public BufferedDataGridView()
        {
            DoubleBuffered = true;
        }
    }
}
