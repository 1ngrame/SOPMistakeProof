using System.Windows.Forms;

using System;
using System.ComponentModel;
using System.Runtime.InteropServices;

namespace SOPMistakeProofing.Common.Controls
{
    /// <summary>保留标准ListView与设计器行为，以原生双缓冲、完整绘制及空闲补绘恢复诊断行显示。</summary>
    public sealed class BufferedListView : ListView
    {
        private bool _fullRowRedrawQueued;
        private bool _nativeRedrawSuspended;
        private bool _handlingPaint;
        private long _lastFullPaintAt;
        private readonly Timer _displayRecoveryTimer = new Timer { Interval = 1000 };
        internal long FullRowRedrawCount { get; private set; }

        /// <summary>只扩大无效区域，不擦背景、不立即发送绘制消息。</summary>
        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool InvalidateRect(IntPtr window, IntPtr rectangle, [MarshalAs(UnmanagedType.Bool)] bool erase);

        /// <summary>识别真正需要绘制的窗口区域，避免将内部空绘制消息变成整表刷新。</summary>
        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetUpdateRect(IntPtr window, IntPtr rectangle, [MarshalAs(UnmanagedType.Bool)] bool erase);

        /// <summary>启用原生双缓冲并注册显示恢复定时器，不改变数据和滚动规则。</summary>
        public BufferedListView()
        {
            DoubleBuffered = true;
            _displayRecoveryTimer.Tick += DisplayRecoveryTimer_Tick;
        }

        /// <summary>合并整行重绘请求，在当前批量更新结束后执行，保留行、选择和滚动位置。</summary>
        public void RequestFullRowRedraw()
        {
            if (IsDisposed || Disposing || !IsHandleCreated) return;
            if (InvokeRequired)
            {
                try { BeginInvoke(new System.Action(RequestFullRowRedraw)); }
                catch (System.InvalidOperationException) { }
                return;
            }
            if (_fullRowRedrawQueued) return;
            _fullRowRedrawQueued = true;
            try { BeginInvoke(new System.Action(RedrawVisibleRows)); }
            catch (System.InvalidOperationException) { _fullRowRedrawQueued = false; }
        }

        /// <summary>让原生控件重绘所有行并处理绘制消息，避免仅修改文字却残留空白行。</summary>
        private void RedrawVisibleRows()
        {
            _fullRowRedrawQueued = false;
            if (!CanRedrawRows()) return;
            if (Items.Count > 0) RedrawItems(0, Items.Count - 1, false);
            Invalidate();
            Update();
            FullRowRedrawCount++;
        }

        /// <summary>仅在运行期可见且未批量更新时绘制；最小化、隐藏及设计器内不补绘。</summary>
        private bool CanRedrawRows()
        {
            return !IsDisposed && !Disposing && IsHandleCreated && Visible && !_nativeRedrawSuspended
                && !DesignMode && LicenseManager.UsageMode != LicenseUsageMode.Designtime
                && FindForm()?.WindowState != FormWindowState.Minimized;
        }

        /// <summary>无数据变化时也恢复显示；近期已完整绘制则跳过，不重建行或修改诊断数据。</summary>
        private void DisplayRecoveryTimer_Tick(object sender, EventArgs e)
        {
            if (CanRedrawRows() && Items.Count > 0 && Environment.TickCount64 - _lastFullPaintAt >= 1000)
                RequestFullRowRedraw();
        }

        /// <summary>正常绘制覆盖完整客户区，避免点击只补出一行；遵守原生批量更新的重绘开关。</summary>
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x000B) // WM_SETREDRAW：BeginUpdate/EndUpdate拥有此开关，补绘不能强行打开。
            {
                _nativeRedrawSuspended = m.WParam == IntPtr.Zero;
                base.WndProc(ref m);
                if (!_nativeRedrawSuspended) RequestFullRowRedraw();
                return;
            }
            if (m.Msg == 0x000F && m.WParam == IntPtr.Zero && !_handlingPaint && CanRedrawRows()
                && GetUpdateRect(Handle, IntPtr.Zero, false)) // WM_PAINT：仅在BeginPaint前扩大区域。
            {
                _handlingPaint = true;
                try
                {
                    InvalidateRect(Handle, IntPtr.Zero, false);
                    base.WndProc(ref m);
                    _lastFullPaintAt = Environment.TickCount64;
                }
                finally { _handlingPaint = false; }
                return;
            }
            base.WndProc(ref m);
        }

        /// <summary>页签重新显示时补绘所有行，数据未变化也不能跳过显示恢复。</summary>
        protected override void OnVisibleChanged(System.EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (_displayRecoveryTimer != null)
                _displayRecoveryTimer.Enabled = CanRedrawRows();
            if (Visible) RequestFullRowRedraw();
        }

        /// <summary>尺寸变化后重新绘制完整行区域。</summary>
        protected override void OnSizeChanged(System.EventArgs e)
        {
            base.OnSizeChanged(e);
            RequestFullRowRedraw();
        }

        /// <summary>窗口句柄建立后重新绘制，覆盖窗口重建和首次显示。</summary>
        protected override void OnHandleCreated(System.EventArgs e)
        {
            base.OnHandleCreated(e);
            _fullRowRedrawQueued = false;
            _nativeRedrawSuspended = false;
            if (_displayRecoveryTimer != null)
                _displayRecoveryTimer.Enabled = CanRedrawRows();
            RequestFullRowRedraw();
        }

        /// <summary>句柄销毁后停止补绘，重建时由OnHandleCreated恢复。</summary>
        protected override void OnHandleDestroyed(EventArgs e)
        {
            _displayRecoveryTimer?.Stop();
            _fullRowRedrawQueued = false;
            base.OnHandleDestroyed(e);
        }

        /// <summary>释放UI定时器，避免关闭窗口后残留刷新回调。</summary>
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _displayRecoveryTimer.Stop();
                _displayRecoveryTimer.Tick -= DisplayRecoveryTimer_Tick;
                _displayRecoveryTimer.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
