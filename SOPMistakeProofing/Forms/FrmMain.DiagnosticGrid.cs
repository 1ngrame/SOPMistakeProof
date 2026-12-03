using System;
using System.Linq;
using System.Windows.Forms;

namespace SOPMistakeProofing
{
    public partial class FrmMain
    {
        /// <summary>按目标表的设计器模板创建行，继承固定行高并初始化含节拍的12个单元格。</summary>
        private static DataGridViewRow CreateSopGridRow(DataGridView table)
        {
            var row = (DataGridViewRow)table.RowTemplate.Clone();
            EnsureDiagnosticCells(row);
            return row;
        }

        /// <summary>统一读取字符串单元格，空值保持原列表的空字符串语义。</summary>
        private static string GetSopCellText(DataGridViewRow row, int column)
        {
            return Convert.ToString(row.Cells[column].Value) ?? string.Empty;
        }

        /// <summary>在各单元格保留同一份完整诊断，鼠标悬停任意列都可查看证据。</summary>
        private static void SetSopGridTooltip(DataGridViewRow row, string text)
        {
            foreach (DataGridViewCell cell in row.Cells)
                if (cell.ToolTipText != text) cell.ToolTipText = text;
        }

        /// <summary>仅在原流程要求跟随步骤时滚动到目标行，普通状态刷新不移动用户视口。</summary>
        private static void EnsureSopGridRowVisible(DataGridViewRow row)
        {
            var table = row?.DataGridView;
            if (table == null || !table.IsHandleCreated || !row.Visible) return;
            var bounds = table.GetRowDisplayRectangle(row.Index, false);
            if (row.Displayed && bounds.Top >= table.ColumnHeadersHeight && bounds.Bottom <= table.ClientSize.Height) return;
            var first = table.FirstDisplayedScrollingRowIndex;
            table.FirstDisplayedScrollingRowIndex = first < 0 || row.Index < first ? row.Index
                : Math.Max(0, row.Index - Math.Max(1, table.DisplayedRowCount(false)) + 1);
        }

        /// <summary>结构调整前保存行对象视口与选中项，仅暂停布局，不关闭控件绘制消息。</summary>
        private (DataGridViewRow Top, DataGridViewRow Selected, DataGridViewCell Current, int HorizontalOffset)
            BeginDiagnosticGridUpdate(DataGridView table)
        {
            var first = table.FirstDisplayedScrollingRowIndex;
            var state = (first >= 0 ? table.Rows[first] : null,
                table.SelectedRows.Cast<DataGridViewRow>().FirstOrDefault(), table.CurrentCell, table.HorizontalScrollingOffset);
            _diagnosticGridUpdateDepth++;
            table.SuspendLayout();
            return state;
        }

        /// <summary>结构调整后按原行对象恢复视口和选择，避免插入未绑定动作抢选首行或跳到顶部。</summary>
        private void EndDiagnosticGridUpdate(DataGridView table,
            (DataGridViewRow Top, DataGridViewRow Selected, DataGridViewCell Current, int HorizontalOffset) state)
        {
            try
            {
                var current = state.Current?.DataGridView == table ? state.Current : null;
                if (current != null && !current.Visible)
                    current = current.OwningRow.Cells.Cast<DataGridViewCell>().FirstOrDefault(cell => cell.Visible);
                if (table.CurrentCell != current) table.CurrentCell = current;
                var selected = state.Selected?.DataGridView == table ? state.Selected : null;
                if (selected == null)
                {
                    if (table.SelectedRows.Count > 0) table.ClearSelection();
                }
                else if (!selected.Selected || table.SelectedRows.Count != 1)
                {
                    table.ClearSelection();
                    selected.Selected = true;
                }
                if (state.Top?.DataGridView == table && state.Top.Visible && table.IsHandleCreated
                    && table.ClientSize.Height > table.ColumnHeadersHeight
                    && table.FirstDisplayedScrollingRowIndex != state.Top.Index)
                    table.FirstDisplayedScrollingRowIndex = state.Top.Index;
                if (table.HorizontalScrollingOffset != state.HorizontalOffset)
                    table.HorizontalScrollingOffset = state.HorizontalOffset;
            }
            finally
            {
                table.ResumeLayout(false);
                _diagnosticGridUpdateDepth--;
            }
            if (_diagnosticGridUpdateDepth == 0) RefreshAllSopHoleOverlays();
        }
    }
}
