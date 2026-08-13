using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace SOPMistakeProofing.DAL
{
    public class MouseCtrl : IDisposable
    {
        /// <summary>
        /// 把 MouseCtrl 附着到指定 PictureBox 并完成默认初始化。
        /// 返回已创建并初始化的实例。
        /// </summary>
        public static MouseCtrl AttachTo(PictureBox pb)
        {
            var originalDock = pb.Dock;
            var mc = new MouseCtrl(pb, pb.Location, pb.ClientSize)
            {
                //BackColor = Color.Black,
                pbSizeMode = PictureBoxSizeMode.StretchImage,
                pbLayout = ImageLayout.Stretch
            };
            pb.Dock = originalDock;

            // 内部注册控件自身的鼠标事件（如果有此方法）
            mc.RegisterEvent();

            // 在控件内部处理光标变化，外部无需再订阅事件
            mc.StartTranslate += (s, e) =>
            {
                var f = pb.FindForm();
                if (f != null) f.Cursor = Cursors.Hand;
            };
            mc.StopTranslate += (s, e) =>
            {
                var f = pb.FindForm();
                if (f != null) f.Cursor = Cursors.Default;
            };

            mc.Refresh();
            return mc;
        }

        protected MouseCtrl()
        { }

        public MouseCtrl(Control parent, Point location, Size size)
        {
            //_ctrl = new PictureBox();
            _ctrl = parent as PictureBox;
            _ctrl.SizeMode = PictureBoxSizeMode.StretchImage;

            _zoomMatrix = new Matrix();
            _rect = new Rectangle(0, 0, size.Width, size.Height);
            _ctrl.Location = location;
            _ctrl.Size = size;
            //_ctrl.Parent = parent;
            _ctrl.Dock = DockStyle.None;
            RegisterEvent();
        }


        #region 变量

        /// <summary>
        /// 表示 MouseCtrl 是否拥有并创建了控件（若为 true，Dispose 时才释放控件）
        /// </summary>
        private bool _ownsControl = false;

        /// <summary>
        /// 用于内部激活是否重绘
        /// </summary>
        private bool _mEnable = true;
        /// <summary>
        /// 显示的控件
        /// </summary>
        private PictureBox _ctrl;
        /// <summary>
        /// 背景纹理画刷(设置图像后会将图像转换成纹理画刷，因为填充画刷的速度要比绘制图像的速度快得多)
        /// </summary>
        private TextureBrush _tBrush;

        /// <summary>
        /// 控件的矩形区域
        /// </summary>
        private Rectangle _rect = new Rectangle();

        /// <summary>
        /// 图像宽度
        /// </summary>
        private int _imgWidth = 1;

        /// <summary>
        /// 图像高度
        /// </summary>
        private int _imgHeight = 1;

        /// <summary>
        /// 按下平移键，鼠标在控件上的横坐标
        /// </summary>
        private float _mouseDownX = 0.0f;

        /// <summary>
        /// 按下平移键，鼠标在控件上的纵坐标
        /// </summary>
        private float _mouseDownY = 0.0f;

        /// <summary>
        /// 缩放系数
        /// </summary>
        private float _zoom = 1.0f;

        /// <summary>
        /// 图片左上角X轴的偏移量
        /// </summary>
        private float _imgX = 0.0f;
        /// <summary>
        /// 图片左上角Y轴的偏移量
        /// </summary>
        private float _imgY = 0.0f;

        /// <summary>
        /// 按下平移键，记录当前的_imgX
        /// </summary>
        private float _imgStartX = 0.0f;

        /// <summary>
        /// 按下平移键，记录当前的_imgY
        /// </summary>
        private float _imgStartY = 0.0f;

        /// <summary>
        /// 当前的缩放矩阵
        /// </summary>
        public Matrix _zoomMatrix { get; set; }

        /// <summary>
        /// 最小缩放倍率
        /// </summary>
        private float _minZoom = 0.01f;

        /// <summary>
        /// 最大缩放倍率
        /// </summary>
        private float _maxZoom = 10.0f;

        /// <summary>
        /// 每次鼠标滚轮时，缩放系数的增量值
        /// </summary>
        private float _mouseZoomDV = 0.1f;

        /// <summary>
        /// 平移按键
        /// </summary>
        private MouseButtons _translateBtn = MouseButtons.Left;

        /// <summary>
        /// 附加的图像平移按键。
        /// </summary>
        private MouseButtons _secondaryTranslateBtn = MouseButtons.None;

        /// <summary>
        /// 记录当前平移手势是否已经产生有效位移。
        /// </summary>
        private bool _translateMoved;

        /// <summary>
        /// 还原按键
        /// </summary>
        private MouseButtons _ResizeBtn = MouseButtons.Right;

        /// <summary>
        /// 指示是否正在执行平移操作
        /// </summary>
        private bool _inTranslate = false;


        #endregion

        #region 属性

        /// <summary>
        /// 获取或设置背景颜色
        /// </summary>
        public Color BackColor
        {
            get { return _ctrl.BackColor; }
            set { _ctrl.BackColor = value; }
        }

        public PictureBoxSizeMode pbSizeMode
        {
            get { return _ctrl.SizeMode; }
            set { _ctrl.SizeMode = value; }
        }

        public ImageLayout pbLayout
        {
            get { return _ctrl.BackgroundImageLayout; }
            set { _ctrl.BackgroundImageLayout = value; }
        }
        /// <summary>
        /// 获取是否正在执行平移操作
        /// </summary>
        public bool InTranslate
        {
            get { return _inTranslate; }
            protected set
            {
                if (value != _inTranslate)
                {
                    _inTranslate = value;
                    if (value)
                    {
                        OnStartTranslate();
                    }
                    else
                    {
                        OnStopTranslate();
                    }
                }
            }
        }

        /// <summary>用于平移图像的鼠标按键，默认保持左键。</summary>
        public MouseButtons TranslateButton
        {
            get { return _translateBtn; }
            set { _translateBtn = value; }
        }

        /// <summary>获取或设置附加的图像平移按键；设置为 None 时禁用。</summary>
        public MouseButtons SecondaryTranslateButton
        {
            get { return _secondaryTranslateBtn; }
            set { _secondaryTranslateBtn = value; }
        }

        /// <summary>将PictureBox客户区坐标转换为原始图像坐标。</summary>
        public bool TryClientToImage(Point clientPoint, out PointF imagePoint)
        {
            imagePoint = PointF.Empty;
            if (_zoomMatrix == null || !_zoomMatrix.IsInvertible)
            {
                return false;
            }

            using (var inverse = _zoomMatrix.Clone())
            {
                inverse.Invert();
                var points = new[] { new PointF(clientPoint.X, clientPoint.Y) };
                inverse.TransformPoints(points);
                imagePoint = points[0];
            }

            return imagePoint.X >= 0 && imagePoint.Y >= 0 && imagePoint.X <= _imgWidth && imagePoint.Y <= _imgHeight;
        }

        /// <summary>将原始图像坐标转换为PictureBox客户区坐标。</summary>
        public PointF ImageToClient(PointF imagePoint)
        {
            var points = new[] { imagePoint };
            _zoomMatrix.TransformPoints(points);
            return points[0];
        }

        public RectangleF ImageToClient(Rectangle imageRectangle)
        {
            var topLeft = ImageToClient(new PointF(imageRectangle.Left, imageRectangle.Top));
            var bottomRight = ImageToClient(new PointF(imageRectangle.Right, imageRectangle.Bottom));
            return RectangleF.FromLTRB(topLeft.X, topLeft.Y, bottomRight.X, bottomRight.Y);
        }


        #endregion


        #region 方法



        /// <summary>
        /// 注册事件
        /// </summary>
        public void RegisterEvent()
        {
            // 先解绑以防重复注册
            UnregisterEvent();

            _ctrl.MouseDown += new MouseEventHandler(_ctrl_MouseDown);
            _ctrl.MouseMove += new MouseEventHandler(_ctrl_MouseMove);
            _ctrl.MouseUp += new MouseEventHandler(_ctrl_MouseUp);
            _ctrl.MouseEnter += new EventHandler(_ctrl_MouseEnter);
            _ctrl.MouseWheel += new MouseEventHandler(_ctrl_MouseWheel);
            _ctrl.Paint += new PaintEventHandler(_ctrl_Paint);
        }

        /// <summary>
        /// 取消注册事件（不销毁控件）
        /// </summary>
        public void UnregisterEvent()
        {
            if (_ctrl == null) return;
            try
            {
                _ctrl.MouseDown -= new MouseEventHandler(_ctrl_MouseDown);
                _ctrl.MouseMove -= new MouseEventHandler(_ctrl_MouseMove);
                _ctrl.MouseUp -= new MouseEventHandler(_ctrl_MouseUp);
                _ctrl.MouseEnter -= new EventHandler(_ctrl_MouseEnter);
                _ctrl.MouseWheel -= new MouseEventHandler(_ctrl_MouseWheel);
                _ctrl.Paint -= new PaintEventHandler(_ctrl_Paint);
            }
            catch
            {
                // 忽略解绑异常
            }
        }

        /// <summary>
        /// 主动分离（解绑事件但不释放控件）
        /// </summary>
        public void Detach()
        {
            UnregisterEvent();
        }

        /// <summary>
        /// 释放背景纹理画刷
        /// </summary>
        protected virtual void tBrushDispose()
        {
            if (_tBrush != null)
            {
                _tBrush.Dispose();
                _tBrush = null;
            }
        }

        /// <summary>
        /// 释放资源
        /// </summary>
        public void Dispose()
        {
            // 先解绑事件，避免事件回调访问已经释放的资源
            UnregisterEvent();

            tBrushDispose();
            if (_zoomMatrix != null)
            {
                _zoomMatrix.Dispose();
                _zoomMatrix = null;
            }
            // 不再无条件释放外部传入的控件 _ctrl
            if (_ownsControl)
            {
                if (_ctrl != null)
                {
                    _ctrl.Dispose();
                    _ctrl = null;
                }
            }
            else
            {
                // 仅清理引用，控件由外部（窗体）管理，不在此处释放
                _ctrl = null;
            }
        }

        /// <summary>
        /// 强制触发重绘事件
        /// </summary>
        public void Refresh()
        {
            _ctrl?.Refresh();
        }

        /// <summary>
        /// 设置背景图像
        /// </summary>
        /// <param name="img"></param>
        public void SetBackImage(Image img)
        {
            _mEnable = false;

            tBrushDispose();        //释放当前纹理
            if (img != null)
            {
                _imgWidth = img.Width;
                _imgHeight = img.Height;

                //当图像的水平分辨率和垂直分辨率不为96时，将图像转换成纹理画刷之后会导致图像自动被裁剪掉一部分
                if (img.VerticalResolution != 96 || img.HorizontalResolution != 96)
                {
                    //重新实例化一张图片之后，新图片的水平分辨率和垂直分辨率会自动调整为96
                    using (Bitmap bmp = new Bitmap(img))
                    {
                        _tBrush = new TextureBrush(img, WrapMode.Clamp);
                    }
                }
                else
                {
                    _tBrush = new TextureBrush(img, WrapMode.Clamp);
                }
            }
            else
            {
                _imgWidth = 1;
                _imgHeight = 1;

            }

            _mEnable = true;
            FitImageToViewport();
        }

        /// <summary>
        /// 按当前 PictureBox 客户区重新等比例适配并居中显示图像。
        /// </summary>
        public void FitImageToViewport()
        {
            if (_ctrl == null || _zoomMatrix == null)
            {
                return;
            }

            _rect = new Rectangle(Point.Empty, _ctrl.ClientSize);
            if (_rect.Width <= 0 || _rect.Height <= 0 || _tBrush == null)
            {
                _ctrl.Invalidate();
                return;
            }

            var zoomScale = Math.Min((float)_rect.Width / _imgWidth, (float)_rect.Height / _imgHeight);
            _zoom = Math.Max(_minZoom, Math.Min(_maxZoom, zoomScale));
            _imgX = (_rect.Width / _zoom - _imgWidth) / 2F;
            _imgY = (_rect.Height / _zoom - _imgHeight) / 2F;

            _zoomMatrix.Reset();
            _zoomMatrix.Scale(_zoom, _zoom);
            _zoomMatrix.Translate(_imgX, _imgY);
            _ctrl.Invalidate();
        }

        /// <summary>
        /// 缩放图像
        /// </summary>
        /// <param name="x">缩放的中心点X</param>
        /// <param name="y">缩放的中心点Y</param>
        /// <param name="zoom">缩放系数</param>
        protected void ZoomImage(int x, int y, float zoom)
        {
            if (zoom > _maxZoom)
                zoom = _maxZoom;
            else if (zoom < _minZoom)
                zoom = _minZoom;
            float oldX = x / _zoom;
            float oldY = y / _zoom;
            _zoom = zoom;
            _imgX = x / zoom - oldX + _imgX;
            _imgY = y / zoom - oldY + _imgY;
            _zoomMatrix.Reset();
            _zoomMatrix.Scale(zoom, zoom);
            _zoomMatrix.Translate(_imgX, _imgY);

            _ctrl?.Refresh();
        }


        /// <summary>
        /// 归一化当前矩阵
        /// </summary>
        protected virtual void NormalMatrix()
        {
            _zoom = 1.0f;
            _imgX = 0.0f;
            _imgY = 0.0f;
            _zoomMatrix.Reset();
            _zoomMatrix.Scale(_zoom, _zoom);
            _zoomMatrix.Translate(_imgX, _imgY);
        }

        #endregion


        #region 控件事件

        private void _ctrl_Paint(object sender, PaintEventArgs e)
        {
            if (_mEnable)
            {
                Graphics g = e.Graphics;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;         //设置插值模式
                if (_tBrush != null)
                {
                    g.Transform = _zoomMatrix;                                      //设置变换矩阵
                    g.FillRectangle(_tBrush, 0, 0, _imgWidth, _imgHeight);
                }
            }
        }

        private void _ctrl_MouseWheel(object sender, MouseEventArgs e)
        {
            if (_mEnable)
            {
                if (e.Delta >= 0)

                    ZoomImage(e.X, e.Y, _zoom + _mouseZoomDV);
                else
                    ZoomImage(e.X, e.Y, _zoom - _mouseZoomDV);
            }
        }

        private void _ctrl_MouseEnter(object sender, EventArgs e)
        {
            //为控件设置焦点，因为只有控件有焦点才能为控件触发鼠标滚轮事件
            _ctrl.Focus();
        }

        private void _ctrl_MouseUp(object sender, MouseEventArgs e)
        {
            if (_mEnable)
            {
                if (e.Button == _translateBtn || e.Button == _secondaryTranslateBtn)
                {
                    var shouldReset = !_translateMoved && e.Button == _ResizeBtn;
                    InTranslate = false;
                    if (shouldReset)
                    {
                        FitImageToViewport();
                    }
                }
            }
        }

        private void _ctrl_MouseMove(object sender, MouseEventArgs e)
        {
            if (_mEnable)
            {
                if (_inTranslate)
                {
                    float deltaX = e.X - _mouseDownX;
                    float deltaY = e.Y - _mouseDownY;
                    if (Math.Abs(deltaX) >= 3F || Math.Abs(deltaY) >= 3F)
                    {
                        _translateMoved = true;
                    }
                    _imgX = _imgStartX + (deltaX / _zoom);
                    _imgY = _imgStartY + (deltaY / _zoom);
                    _zoomMatrix.Reset();
                    _zoomMatrix.Scale(_zoom, _zoom);
                    _zoomMatrix.Translate(_imgX, _imgY);
                    _ctrl.Refresh();
                }
            }
        }

        private void _ctrl_MouseDown(object sender, MouseEventArgs e)
        {
            if (_mEnable)
            {
                if (e.Button == _translateBtn || e.Button == _secondaryTranslateBtn)
                {
                    _mouseDownX = e.X;
                    _mouseDownY = e.Y;
                    _imgStartX = _imgX;
                    _imgStartY = _imgY;
                    _translateMoved = false;
                    InTranslate = true;
                }
                else if (e.Button == _ResizeBtn)
                {
                    FitImageToViewport();
                }
            }
        }

        #endregion

        #region 自定义事件

        /// <summary>
        /// 在开始平移时发生
        /// </summary>
        public event EventHandler StartTranslate;

        /// <summary>
        /// 在结束平移时发生
        /// </summary>
        public event EventHandler StopTranslate;

        /// <summary>
        /// 触发开始平移事件
        /// </summary>
        protected virtual void OnStartTranslate()
        {
            if (StartTranslate != null)
            {
                StartTranslate(this, EventArgs.Empty);
            }
        }

        /// <summary>
        /// 触发结束平移事件
        /// </summary>
        protected virtual void OnStopTranslate()
        {
            if (StopTranslate != null)
            {
                StopTranslate(this, EventArgs.Empty);
            }
        }

        #endregion
    }
}
