using System;
using System.Windows.Forms;

namespace SOPMistakeProofing.Common.Controls
{
    /// <summary>
    /// 为PlayCtrl等原生播放器提供稳定窗口句柄，避免WinForms重绘覆盖视频画面。
    /// </summary>
    public sealed class NativeVideoPictureBox : PictureBox
    {
        private const int WmEraseBackground = 0x0014;

        public bool NativeRenderingActive { get; private set; }

        /// <summary>
        /// 进入原生视频绘制模式，后续重绘不再擦除播放器已经写入的画面。
        /// </summary>
        public void BeginNativeRendering()
        {
            NativeRenderingActive = true;
        }

        /// <summary>
        /// 退出原生视频绘制模式，并恢复PictureBox自身的正常绘制。
        /// </summary>
        public void EndNativeRendering()
        {
            if (!NativeRenderingActive)
            {
                return;
            }
            NativeRenderingActive = false;
            Invalidate();
        }

        /// <summary>
        /// 原生视频播放期间跳过背景擦除，防止视频帧被短暂清成背景色。
        /// </summary>
        protected override void OnPaintBackground(PaintEventArgs pevent)
        {
            if (!NativeRenderingActive)
            {
                base.OnPaintBackground(pevent);
            }
        }

        /// <summary>
        /// 原生视频播放期间只验证重绘区域，不让PictureBox内容覆盖播放器画面。
        /// </summary>
        protected override void OnPaint(PaintEventArgs pe)
        {
            if (!NativeRenderingActive)
            {
                base.OnPaint(pe);
            }
        }

        /// <summary>
        /// 原生视频播放期间直接确认WM_ERASEBKGND，阻止系统背景刷造成闪烁。
        /// </summary>
        protected override void WndProc(ref Message m)
        {
            if (NativeRenderingActive && m.Msg == WmEraseBackground)
            {
                m.Result = new IntPtr(1);
                return;
            }
            base.WndProc(ref m);
        }
    }
}
