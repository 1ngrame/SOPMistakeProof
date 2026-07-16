using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using SOPMistakeProofing.Common.Models;
using SOPMistakeProofing.Common.Services;
using SOPMistakeProofing.DAL;

namespace SOPMistakeProofing.Forms
{
    public partial class FrmActionEdit : Form
    {
        private readonly BindingList<SopActionItem> _actions = new BindingList<SopActionItem>();
        private readonly BindingSource _bindingSource = new BindingSource();
        private readonly string _projectName;
        private HoleRoiDefinition _editingRoi = new HoleRoiDefinition();
        private Image _referenceImage;
        private MouseCtrl _imageMouseCtrl;
        private string _sharedReferenceImagePath;
        private string _loadedReferenceImagePath;
        private bool _loadingRoiValues;
        private bool _suspendSelectionChanged;
        private Point _mouseStartImage;
        private Rectangle _mouseStartRoi;
        private RoiDragMode _roiDragMode;

        private enum RoiDragMode
        {
            None,
            Draw,
            Move,
            Resize
        }

        public FrmActionEdit() : this(RuntimeContextService.CurrentProjectName)
        {
        }

        public FrmActionEdit(string projectName)
        {
            _projectName = string.IsNullOrWhiteSpace(projectName) ? RuntimeContextService.CurrentProjectName : projectName;
            InitializeComponent();
            InitializeActionEditor();
        }

        public List<SopActionItem> ActionItems
        {
            get { return _actions.Select(item => item.Clone()).ToList(); }
            set
            {
                _actions.Clear();

                if (value != null)
                {
                    foreach (var item in value)
                    {
                        _actions.Add(item.Clone());
                    }
                }

                NormalizeStepNo();
                RefreshSummary();
                ResetEditorForNewItem();
            }
        }

        private void InitializeActionEditor()
        {
            _bindingSource.DataSource = _actions;
            dgvActions.AutoGenerateColumns = false;
            dgvActions.DataSource = _bindingSource;

            btnNew.Click += BtnNew_Click;
            btnDelete.Click += BtnDelete_Click;
            btnMoveUp.Click += BtnMoveUp_Click;
            btnMoveDown.Click += BtnMoveDown_Click;
            btnApply.Click += BtnApply_Click;
            btnReset.Click += BtnReset_Click;
            btnSave.Click += BtnSave_Click;
            dgvActions.SelectionChanged += DgvActions_SelectionChanged;
            btnLoadRoiImage.Click += BtnLoadRoiImage_Click;
            btnClearRoi.Click += BtnClearRoi_Click;
            _imageMouseCtrl = MouseCtrl.AttachTo(picRoiImage);
            _imageMouseCtrl.TranslateButton = MouseButtons.Middle;
            picRoiImage.Paint += PicRoiImage_Paint;
            picRoiImage.MouseDown += PicRoiImage_MouseDown;
            picRoiImage.MouseMove += PicRoiImage_MouseMove;
            picRoiImage.MouseUp += PicRoiImage_MouseUp;
            picRoiImage.Resize += (sender, args) => picRoiImage.Invalidate();
            numRoiX.ValueChanged += RoiNumeric_ValueChanged;
            numRoiY.ValueChanged += RoiNumeric_ValueChanged;
            numRoiWidth.ValueChanged += RoiNumeric_ValueChanged;
            numRoiHeight.ValueChanged += RoiNumeric_ValueChanged;

            LoadActionsFromStorage();
            RefreshSummary();
            ResetEditorForNewItem();
            UpdateButtonState();
        }

        private void BtnNew_Click(object sender, EventArgs e)
        {
            dgvActions.ClearSelection();
            dgvActions.CurrentCell = null;
            if (SaveCurrentAction(true))
            {
                ResetEditorForNewItem();
            }
        }

        private void BtnDelete_Click(object sender, EventArgs e)
        {
            var selectedIndex = GetSelectedIndex();
            if (selectedIndex < 0)
            {
                MessageBox.Show(this, "请先选择要删除的孔位。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            if (MessageBox.Show(this, "确认删除当前选中的孔位吗？", "删除确认", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            {
                return;
            }

            _actions.RemoveAt(selectedIndex);
            NormalizeStepNo();
            RefreshSummary();

            if (_actions.Count > 0)
            {
                SelectRow(Math.Min(selectedIndex, _actions.Count - 1));
            }
            else
            {
                ResetEditorForNewItem();
            }
        }

        private void BtnMoveUp_Click(object sender, EventArgs e)
        {
            MoveSelectedAction(-1);
        }

        private void BtnMoveDown_Click(object sender, EventArgs e)
        {
            MoveSelectedAction(1);
        }

        private void BtnApply_Click(object sender, EventArgs e)
        {
            SaveCurrentAction(true);
        }

        private void BtnReset_Click(object sender, EventArgs e)
        {
            ResetEditorForNewItem();
        }

        private void BtnSave_Click(object sender, EventArgs e)
        {
            if (!CommitPendingEditor(true))
            {
                return;
            }

            if (!SaveActionsToStorage())
            {
                return;
            }

            lblRoiStatus.Text = string.Format("SOP已保存，共 {0} 个孔位。", _actions.Count);
        }

        private void DgvActions_SelectionChanged(object sender, EventArgs e)
        {
            if (_suspendSelectionChanged)
            {
                return;
            }
            var action = GetSelectedAction();
            if (action == null)
            {
                UpdateButtonState();
                return;
            }

            LoadEditor(action);
            UpdateButtonState();
        }

        private bool CommitPendingEditor(bool showMessage)
        {
            if (IsEditorEmpty())
            {
                return true;
            }

            return SaveCurrentAction(showMessage);
        }

        private bool SaveCurrentAction(bool showMessage)
        {
            SopActionItem editorItem;
            if (!TryBuildActionFromEditor(out editorItem, showMessage))
            {
                return false;
            }

            var selectedIndex = GetSelectedIndex();
            if (selectedIndex < 0)
            {
                _suspendSelectionChanged = true;
                try
                {
                    editorItem.StepNo = _actions.Count + 1;
                    _actions.Add(editorItem);
                    NormalizeStepNo();
                    dgvActions.ClearSelection();
                    dgvActions.CurrentCell = null;
                }
                finally
                {
                    _suspendSelectionChanged = false;
                }
                lblRoiStatus.Text = string.Format("孔位“{0}”已添加，继续编辑下一个孔位。", editorItem.ActionName);
            }
            else
            {
                var action = _actions[selectedIndex];
                action.ActionName = editorItem.ActionName;
                action.ActionType = editorItem.ActionType;
                action.Device = editorItem.Device;
                action.TriggerCondition = editorItem.TriggerCondition;
                action.TimeoutSeconds = editorItem.TimeoutSeconds;
                action.Enabled = editorItem.Enabled;
                action.Description = editorItem.Description;
                action.Roi = editorItem.Roi.Clone();
                _suspendSelectionChanged = true;
                try
                {
                    _bindingSource.ResetBindings(false);
                }
                finally
                {
                    _suspendSelectionChanged = false;
                }

                if (showMessage)
                {
                    MessageBox.Show(this, "当前孔位参数和ROI已更新。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }

            RefreshSummary();
            return true;
        }

        private bool TryBuildActionFromEditor(out SopActionItem item, bool showMessage)
        {
            item = null;

            var holeName = txtHoleName.Text.Trim();
            if (string.IsNullOrWhiteSpace(holeName))
            {
                if (showMessage)
                {
                    MessageBox.Show(this, "请输入孔位名称。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
                txtHoleName.Focus();
                return false;
            }

            item = new SopActionItem
            {
                ActionName = holeName,
                ActionType = "拉铆",
                Device = "拉铆枪",
                TriggerCondition = "枪嘴进入孔位ROI",
                Enabled = true,
                Description = string.Empty
            };

            item.Roi = BuildRoiFromEditor();
            item.TimeoutSeconds = Math.Max(1, (item.Roi.MinStayMs + 999) / 1000 + 4);

            if (!item.Roi.IsConfigured)
            {
                if (showMessage)
                {
                    MessageBox.Show(this, "请加载参考图并框选当前孔位ROI。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
                item = null;
                return false;
            }

            if (item.Roi.AngleMin > item.Roi.AngleMax)
            {
                if (showMessage)
                {
                    MessageBox.Show(this, "允许角度的最小值不能大于最大值。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
                item = null;
                return false;
            }

            return true;
        }

        private void MoveSelectedAction(int offset)
        {
            var selectedIndex = GetSelectedIndex();
            if (selectedIndex < 0)
            {
                MessageBox.Show(this, "请先选择要调整顺序的孔位。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var targetIndex = selectedIndex + offset;
            if (targetIndex < 0 || targetIndex >= _actions.Count)
            {
                return;
            }

            var currentAction = _actions[selectedIndex];
            _actions.RemoveAt(selectedIndex);
            _actions.Insert(targetIndex, currentAction);
            NormalizeStepNo();
            SelectRow(targetIndex);
            RefreshSummary();
        }

        private void NormalizeStepNo()
        {
            for (var i = 0; i < _actions.Count; i++)
            {
                _actions[i].StepNo = i + 1;
            }
        }

        private void RefreshSummary()
        {
            lblSummary.Text = string.Format("共 {0} 个拉铆孔位，已确认ROI {1} 个", _actions.Count, _actions.Count(item => item.Roi != null && item.Roi.IsConfigured));
            UpdateButtonState();
        }

        private void LoadActionsFromStorage()
        {
            var parameters = string.Equals(_projectName, RuntimeContextService.CurrentProjectName, StringComparison.OrdinalIgnoreCase)
                ? RuntimeContextService.CurrentProjectParameters
                : ProjectManagerService.LoadProjectParameters(_projectName);
            var items = parameters.SopActions ?? new List<SopActionItem>();

            _actions.Clear();
            foreach (var item in items)
            {
                _actions.Add(item.Clone());
            }

            NormalizeStepNo();
            _bindingSource.ResetBindings(false);

            if (_actions.Count > 0)
            {
                SelectRow(0);
            }
        }

        private bool SaveActionsToStorage()
        {
            try
            {
                RuntimeContextService.UpdateProjectParameters(_projectName, parameters =>
                {
                    var items = ActionItems.Select(item => item.Clone()).ToList();
                    foreach (var item in items.Where(item => item.Roi != null))
                    {
                        item.Roi.ReferenceImagePath = _sharedReferenceImagePath;
                    }
                    parameters.SopActions = items;
                });

                return true;
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "SOP配置保存失败：" + ex.Message, "提示", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }
        }

        private void LoadEditor(SopActionItem action)
        {
            txtStepNo.Text = action.StepNo.ToString();
            var roi = action.Roi == null ? new HoleRoiDefinition() : action.Roi.Clone();
            if (string.IsNullOrWhiteSpace(roi.HoleName))
            {
                roi.HoleName = action.ActionName;
            }
            LoadRoiEditor(roi);
        }

        private void ResetEditorForNewItem()
        {
            dgvActions.ClearSelection();
            dgvActions.CurrentCell = null;
            txtStepNo.Text = (_actions.Count + 1).ToString();
            LoadRoiEditor(new HoleRoiDefinition
            {
                HoleId = GetNextHoleId(),
                HoleName = string.Format("孔位{0}", _actions.Count + 1),
                ReferenceImagePath = _sharedReferenceImagePath
            });
            txtHoleName.Focus();
            UpdateButtonState();
        }

        private int GetSelectedIndex()
        {
            return dgvActions.SelectedRows.Count == 0 ? -1 : dgvActions.SelectedRows[0].Index;
        }

        private SopActionItem GetSelectedAction()
        {
            var selectedIndex = GetSelectedIndex();
            if (selectedIndex < 0 || selectedIndex >= _actions.Count)
            {
                return null;
            }

            return _actions[selectedIndex];
        }

        private void SelectRow(int index)
        {
            if (index < 0 || index >= dgvActions.Rows.Count)
            {
                return;
            }

            dgvActions.ClearSelection();
            dgvActions.Rows[index].Selected = true;
            dgvActions.CurrentCell = dgvActions.Rows[index].Cells[0];
        }

        private void UpdateButtonState()
        {
            var selectedIndex = GetSelectedIndex();
            var hasSelection = selectedIndex >= 0;
            btnDelete.Enabled = hasSelection;
            btnMoveUp.Enabled = hasSelection && selectedIndex > 0;
            btnMoveDown.Enabled = hasSelection && selectedIndex < _actions.Count - 1;
        }

        private bool IsEditorEmpty()
        {
            return !_editingRoi.IsConfigured;
        }

        private string GetNextHoleId()
        {
            var index = 1;
            while (_actions.Any(action => action.Roi != null
                   && string.Equals(action.Roi.HoleId, string.Format("H{0:00}", index), StringComparison.OrdinalIgnoreCase)))
            {
                index++;
            }
            return string.Format("H{0:00}", index);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            if (_imageMouseCtrl != null)
            {
                _imageMouseCtrl.Dispose();
                _imageMouseCtrl = null;
            }
            SetReferenceImage(null);
            base.OnFormClosed(e);
        }

        private HoleRoiDefinition BuildRoiFromEditor()
        {
            var roi = _editingRoi == null ? new HoleRoiDefinition() : _editingRoi.Clone();
            if (string.IsNullOrWhiteSpace(roi.HoleId))
            {
                roi.HoleId = GetNextHoleId();
            }
            roi.HoleName = txtHoleName.Text.Trim();
            roi.AngleMin = Convert.ToDouble(numAngleMin.Value);
            roi.AngleMax = Convert.ToDouble(numAngleMax.Value);
            roi.MinStayMs = Convert.ToInt32(numMinStay.Value);
            return roi;
        }

        private void LoadRoiEditor(HoleRoiDefinition roi)
        {
            _editingRoi = roi == null ? new HoleRoiDefinition() : roi.Clone();
            txtHoleName.Text = _editingRoi.HoleName ?? string.Empty;
            numAngleMin.Value = ClampDecimal(Convert.ToDecimal(_editingRoi.AngleMin), numAngleMin.Minimum, numAngleMin.Maximum);
            numAngleMax.Value = ClampDecimal(Convert.ToDecimal(_editingRoi.AngleMax), numAngleMax.Minimum, numAngleMax.Maximum);
            numMinStay.Value = ClampDecimal(_editingRoi.MinStayMs <= 0 ? 800 : _editingRoi.MinStayMs, numMinStay.Minimum, numMinStay.Maximum);
            if (!string.IsNullOrWhiteSpace(_sharedReferenceImagePath))
            {
                _editingRoi.ReferenceImagePath = _sharedReferenceImagePath;
            }
            UpdateRoiNumericControls();
            UpdateRoiStatus();
            picRoiImage.Invalidate();
        }

        private decimal ClampDecimal(decimal value, decimal minimum, decimal maximum)
        {
            return Math.Max(minimum, Math.Min(maximum, value));
        }

        private void BtnLoadRoiImage_Click(object sender, EventArgs e)
        {
            using (var dialog = new OpenFileDialog())
            {
                dialog.Title = "选择SOP孔位参考图";
                dialog.Filter = "图像文件|*.bmp;*.jpg;*.jpeg;*.png;*.tif;*.tiff|所有文件|*.*";
                if (dialog.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }

                try
                {
                    var relativePath = ImportReferenceImage(dialog.FileName);
                    _sharedReferenceImagePath = relativePath;
                    _editingRoi.ReferenceImagePath = relativePath;
                    LoadReferenceImage(relativePath, false);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "参考图加载失败：" + ex.Message, "提示", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private string ImportReferenceImage(string sourcePath)
        {
            var projectDirectory = ProjectManagerService.GetProjectDirectory(_projectName);
            var targetDirectory = Path.Combine(projectDirectory, "Images", "SopReference");
            Directory.CreateDirectory(targetDirectory);
            var targetName = DateTime.Now.ToString("yyyyMMddHHmmssfff") + "_" + Path.GetFileName(sourcePath);
            var targetPath = Path.Combine(targetDirectory, targetName);
            File.Copy(sourcePath, targetPath, false);
            return Path.Combine("Images", "SopReference", targetName);
        }

        private void LoadReferenceImage(string storedPath, bool resetRoi)
        {
            if (string.IsNullOrWhiteSpace(storedPath))
            {
                SetReferenceImage(null);
                _loadedReferenceImagePath = null;
                UpdateRoiStatus();
                return;
            }
            _sharedReferenceImagePath = storedPath;

            if (_referenceImage != null && string.Equals(_loadedReferenceImagePath, storedPath, StringComparison.OrdinalIgnoreCase))
            {
                if (resetRoi)
                {
                    SetRoiRectangle(Rectangle.Empty);
                }
                UpdateRoiStatus();
                picRoiImage.Invalidate();
                return;
            }

            var path = Path.IsPathRooted(storedPath)
                ? storedPath
                : Path.Combine(ProjectManagerService.GetProjectDirectory(_projectName), storedPath);
            if (!File.Exists(path))
            {
                lblRoiStatus.Text = "参考图不存在：" + path;
                return;
            }

            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (var source = Image.FromStream(stream))
            {
                SetReferenceImage(new Bitmap(source));
            }
            _loadedReferenceImagePath = storedPath;

            if (resetRoi)
            {
                _editingRoi.X = 0;
                _editingRoi.Y = 0;
                _editingRoi.Width = 0;
                _editingRoi.Height = 0;
            }
            UpdateRoiStatus();
        }

        private void SetReferenceImage(Image image)
        {
            var oldImage = _referenceImage;
            _referenceImage = image;
            if (_imageMouseCtrl != null)
            {
                _imageMouseCtrl.SetBackImage(image);
            }
            if (oldImage != null && !ReferenceEquals(oldImage, image))
            {
                oldImage.Dispose();
            }
            picRoiImage.Invalidate();
        }

        private void BtnClearRoi_Click(object sender, EventArgs e)
        {
            _editingRoi.X = 0;
            _editingRoi.Y = 0;
            _editingRoi.Width = 0;
            _editingRoi.Height = 0;
            UpdateRoiStatus();
            picRoiImage.Invalidate();
        }

        private void PicRoiImage_MouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left || _referenceImage == null)
            {
                return;
            }

            Point imagePoint;
            if (!TryDisplayToImage(e.Location, out imagePoint))
            {
                return;
            }

            _mouseStartImage = imagePoint;
            _mouseStartRoi = GetRoiRectangle();
            if (_mouseStartRoi.Width > 0 && IsNearResizeHandle(imagePoint, _mouseStartRoi))
            {
                _roiDragMode = RoiDragMode.Resize;
            }
            else if (_mouseStartRoi.Contains(imagePoint))
            {
                _roiDragMode = RoiDragMode.Move;
            }
            else
            {
                _roiDragMode = RoiDragMode.Draw;
                SetRoiRectangle(new Rectangle(imagePoint, Size.Empty));
            }
        }

        private void PicRoiImage_MouseMove(object sender, MouseEventArgs e)
        {
            if (_roiDragMode == RoiDragMode.None || _referenceImage == null)
            {
                return;
            }

            Point current;
            if (!TryDisplayToImage(e.Location, out current, true))
            {
                return;
            }

            Rectangle roi;
            if (_roiDragMode == RoiDragMode.Draw)
            {
                roi = Rectangle.FromLTRB(Math.Min(_mouseStartImage.X, current.X), Math.Min(_mouseStartImage.Y, current.Y),
                    Math.Max(_mouseStartImage.X, current.X), Math.Max(_mouseStartImage.Y, current.Y));
            }
            else if (_roiDragMode == RoiDragMode.Move)
            {
                roi = _mouseStartRoi;
                roi.Offset(current.X - _mouseStartImage.X, current.Y - _mouseStartImage.Y);
            }
            else
            {
                roi = _mouseStartRoi;
                roi.Width = Math.Max(1, current.X - roi.X);
                roi.Height = Math.Max(1, current.Y - roi.Y);
            }

            SetRoiRectangle(ClampRoi(roi));
            UpdateRoiStatus();
            picRoiImage.Invalidate();
        }

        private void PicRoiImage_MouseUp(object sender, MouseEventArgs e)
        {
            if (_roiDragMode == RoiDragMode.None)
            {
                return;
            }
            _roiDragMode = RoiDragMode.None;
            var roi = ClampRoi(GetRoiRectangle());
            if (roi.Width < 3 || roi.Height < 3)
            {
                roi = Rectangle.Empty;
            }
            SetRoiRectangle(roi);
            UpdateRoiStatus();
            picRoiImage.Invalidate();
        }

        private void PicRoiImage_Paint(object sender, PaintEventArgs e)
        {
            if (_referenceImage == null || !_editingRoi.IsConfigured)
            {
                return;
            }

            var displayRoi = ImageToDisplay(GetRoiRectangle());
            e.Graphics.ResetTransform();
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var fill = new SolidBrush(Color.FromArgb(48, Color.LimeGreen)))
            using (var pen = new Pen(Color.LimeGreen, 2F))
            using (var handle = new SolidBrush(Color.Yellow))
            {
                e.Graphics.FillRectangle(fill, displayRoi);
                e.Graphics.DrawRectangle(pen, displayRoi.X, displayRoi.Y, displayRoi.Width, displayRoi.Height);
                e.Graphics.FillRectangle(handle, displayRoi.Right - 6, displayRoi.Bottom - 6, 12, 12);
                var title = string.IsNullOrWhiteSpace(txtHoleName.Text) ? "ROI" : txtHoleName.Text;
                e.Graphics.DrawString(title, Font, Brushes.Yellow, displayRoi.Left + 3, Math.Max(0, displayRoi.Top - 20));
            }
        }

        private bool TryDisplayToImage(Point displayPoint, out Point imagePoint, bool clamp = false)
        {
            imagePoint = Point.Empty;
            if (_imageMouseCtrl == null || _referenceImage == null)
            {
                return false;
            }

            PointF converted;
            if (!_imageMouseCtrl.TryClientToImage(displayPoint, out converted))
            {
                if (!clamp)
                {
                    return false;
                }
                converted = new PointF(
                    Math.Max(0, Math.Min(_referenceImage.Width, converted.X)),
                    Math.Max(0, Math.Min(_referenceImage.Height, converted.Y)));
            }
            imagePoint = new Point(
                Math.Max(0, Math.Min(_referenceImage.Width, (int)Math.Round(converted.X))),
                Math.Max(0, Math.Min(_referenceImage.Height, (int)Math.Round(converted.Y))));
            return true;
        }

        private RectangleF ImageToDisplay(Rectangle imageRectangle)
        {
            return _imageMouseCtrl.ImageToClient(imageRectangle);
        }

        private bool IsNearResizeHandle(Point imagePoint, Rectangle roi)
        {
            var tolerance = Math.Max(5, _referenceImage.Width / Math.Max(50, picRoiImage.ClientSize.Width));
            return Math.Abs(imagePoint.X - roi.Right) <= tolerance && Math.Abs(imagePoint.Y - roi.Bottom) <= tolerance;
        }

        private Rectangle ClampRoi(Rectangle roi)
        {
            if (_referenceImage == null)
            {
                return Rectangle.Empty;
            }
            roi.Width = Math.Min(roi.Width, _referenceImage.Width);
            roi.Height = Math.Min(roi.Height, _referenceImage.Height);
            roi.X = Math.Max(0, Math.Min(_referenceImage.Width - roi.Width, roi.X));
            roi.Y = Math.Max(0, Math.Min(_referenceImage.Height - roi.Height, roi.Y));
            return roi;
        }

        private Rectangle GetRoiRectangle()
        {
            return new Rectangle(_editingRoi.X, _editingRoi.Y, _editingRoi.Width, _editingRoi.Height);
        }

        private void SetRoiRectangle(Rectangle roi)
        {
            _editingRoi.X = roi.X;
            _editingRoi.Y = roi.Y;
            _editingRoi.Width = roi.Width;
            _editingRoi.Height = roi.Height;
            UpdateRoiNumericControls();
        }

        private void UpdateRoiNumericControls()
        {
            _loadingRoiValues = true;
            try
            {
                numRoiX.Value = ClampDecimal(_editingRoi.X, numRoiX.Minimum, numRoiX.Maximum);
                numRoiY.Value = ClampDecimal(_editingRoi.Y, numRoiY.Minimum, numRoiY.Maximum);
                numRoiWidth.Value = ClampDecimal(_editingRoi.Width, numRoiWidth.Minimum, numRoiWidth.Maximum);
                numRoiHeight.Value = ClampDecimal(_editingRoi.Height, numRoiHeight.Minimum, numRoiHeight.Maximum);
            }
            finally
            {
                _loadingRoiValues = false;
            }
        }

        private void RoiNumeric_ValueChanged(object sender, EventArgs e)
        {
            if (_loadingRoiValues)
            {
                return;
            }
            var roi = new Rectangle(Convert.ToInt32(numRoiX.Value), Convert.ToInt32(numRoiY.Value),
                Convert.ToInt32(numRoiWidth.Value), Convert.ToInt32(numRoiHeight.Value));
            SetRoiRectangle(_referenceImage == null ? roi : ClampRoi(roi));
            UpdateRoiStatus();
            picRoiImage.Invalidate();
        }

        private void UpdateRoiStatus()
        {
            if (_referenceImage == null)
            {
                lblRoiStatus.Text = "请加载本地参考图，然后拖动鼠标框选孔位ROI。";
                return;
            }
            lblRoiStatus.Text = _editingRoi.IsConfigured
                ? string.Format("原图 {0}×{1}；ROI：X={2}, Y={3}, W={4}, H={5}", _referenceImage.Width, _referenceImage.Height,
                    _editingRoi.X, _editingRoi.Y, _editingRoi.Width, _editingRoi.Height)
                : string.Format("原图 {0}×{1}；请拖动鼠标框选ROI。", _referenceImage.Width, _referenceImage.Height);
        }

    }
}
