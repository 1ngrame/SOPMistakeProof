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
        private List<CameraObservationDefinition> _editingCameraObservations = new List<CameraObservationDefinition>();
        private string _selectedCameraId = "CAM1";
        private string _editingHoleId = string.Empty;
        private bool _switchingCameraObservation;
        private int _globalRoiRadiusPixels = 30; // 当前项目全部孔位共用的ROI扩散像素。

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
            var parameters = string.Equals(_projectName, RuntimeContextService.CurrentProjectName, StringComparison.OrdinalIgnoreCase)
                ? RuntimeContextService.CurrentProjectParameters
                : ProjectManagerService.LoadProjectParameters(_projectName);
            ProjectConfigurationNormalizer.Normalize(parameters);
            _globalRoiRadiusPixels = parameters.ProductionConfig.HoleRoiRadiusPixels;
            _loadingRoiValues = true;
            numRoiRadius.Value = ClampDecimal(_globalRoiRadiusPixels, numRoiRadius.Minimum, numRoiRadius.Maximum);
            _loadingRoiValues = false;

            _bindingSource.DataSource = _actions;
            dgvActions.AutoGenerateColumns = false;
            dgvActions.DataSource = _bindingSource;

            _imageMouseCtrl = MouseCtrl.AttachTo(picRoiImage);
            _imageMouseCtrl.TranslateButton = MouseButtons.Middle;
            _imageMouseCtrl.SecondaryTranslateButton = MouseButtons.Right;
            picRoiImage.Paint -= PicRoiImage_Paint;
            picRoiImage.Paint += PicRoiImage_Paint;

            InitializeCameraSelector();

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
                action.LaneId = editorItem.LaneId;
                action.ActionName = editorItem.ActionName;
                action.ActionType = editorItem.ActionType;
                action.Device = editorItem.Device;
                action.TriggerCondition = editorItem.TriggerCondition;
                action.TimeoutSeconds = editorItem.TimeoutSeconds;
                action.Enabled = editorItem.Enabled;
                action.Description = editorItem.Description;
                action.Roi = editorItem.Roi.Clone();
                action.CameraObservations = editorItem.CameraObservations.ConvertAll(item => item.Clone());
                NormalizeStepNo();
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
                LaneId = cmbLane.SelectedIndex == 1 ? 2 : 1,
                ActionName = holeName,
                ActionType = "拉铆",
                Device = "拉铆枪",
                TriggerCondition = "枪嘴进入孔位ROI",
                Enabled = true,
                Description = string.Empty
            };

            SaveCurrentCameraObservation();
            item.CameraObservations = _editingCameraObservations.ConvertAll(observation => observation.Clone());
            var camera1Observation = item.CameraObservations.FirstOrDefault(observation => observation != null
                && string.Equals(observation.CameraId, "CAM1", StringComparison.OrdinalIgnoreCase));
            item.Roi = camera1Observation == null ? BuildRoiFromEditor() : camera1Observation.Roi.Clone();
            item.TimeoutSeconds = Math.Max(1, (item.Roi.MinStayMs + 999) / 1000 + 4);

            if (!item.CameraObservations.Any(observation => observation != null
                && observation.Enabled
                && observation.Roi != null
                && observation.Roi.IsConfigured))
            {
                if (showMessage)
                {
                    MessageBox.Show(this, "请加载参考图并框选当前孔位ROI。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
                item = null;
                return false;
            }

            if (item.CameraObservations.Any(observation => observation != null
                && observation.Roi != null
                && observation.Roi.AngleMin > observation.Roi.AngleMax))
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

            var selectedLaneId = _actions[selectedIndex].LaneId;
            var targetIndex = selectedIndex + offset;
            while (targetIndex >= 0
                   && targetIndex < _actions.Count
                   && _actions[targetIndex].LaneId != selectedLaneId)
            {
                targetIndex += offset;
            }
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
            var laneOrders = new Dictionary<int, int>();
            for (var i = 0; i < _actions.Count; i++)
            {
                var action = _actions[i];
                action.StepNo = i + 1;
                action.LaneId = action.LaneId == 2 ? 2 : 1;
                int laneOrder;
                laneOrders.TryGetValue(action.LaneId, out laneOrder);
                action.LaneOrder = laneOrder + 1;
                laneOrders[action.LaneId] = action.LaneOrder;
            }
        }

        /// <summary>
        /// 二次确认后清空当前项目的全部孔位，并在保存失败时恢复原数据。
        /// </summary>
        private void BtnClearAll_Click(object sender, EventArgs e)
        {
            if (_actions.Count == 0 && IsEditorEmpty())
            {
                MessageBox.Show(this, "当前没有可清除的孔位数据。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var result = MessageBox.Show(
                this,
                string.Format("确定要清除当前项目的全部孔位数据吗？\r\n当前已保存 {0} 个孔位，清除后将立即保存且无法撤销。", _actions.Count),
                "清除所有孔位确认",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button2);
            if (result != DialogResult.Yes)
            {
                return;
            }

            var backup = _actions.Select(item => item.Clone()).ToList();
            _actions.Clear();
            _bindingSource.ResetBindings(false);

            if (!SaveActionsToStorage())
            {
                foreach (var item in backup)
                {
                    _actions.Add(item);
                }
                NormalizeStepNo();
                _bindingSource.ResetBindings(false);
                RefreshSummary();
                return;
            }

            RefreshSummary();
            ResetEditorForNewItem();
            lblRoiStatus.Text = "所有孔位数据已清除并保存。";
        }

        private void RefreshSummary()
        {
            lblSummary.Text = string.Format("共 {0} 个拉铆孔位（通路1：{1}，通路2：{2}），已配置多相机ROI {3} 个",
                _actions.Count,
                _actions.Count(item => item.LaneId == 1),
                _actions.Count(item => item.LaneId == 2),
                _actions.Sum(item => item.CameraObservations == null
                    ? 0
                    : item.CameraObservations.Count(observation => observation != null
                        && observation.Enabled
                        && observation.Roi != null
                        && observation.Roi.IsConfigured)));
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
                    parameters.SopActions = items;
                    parameters.ProductionConfig = parameters.ProductionConfig ?? new ProductionConfig();
                    parameters.ProductionConfig.HoleRoiRadiusPixels = _globalRoiRadiusPixels;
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
            cmbLane.SelectedIndex = action.LaneId == 2 ? 1 : 0;
            _editingHoleId = action.HoleId;
            _editingCameraObservations = action.CameraObservations == null
                ? new List<CameraObservationDefinition>()
                : action.CameraObservations.ConvertAll(item => item == null ? new CameraObservationDefinition() : item.Clone());
            if (_editingCameraObservations.All(item => !string.Equals(item.CameraId, "CAM1", StringComparison.OrdinalIgnoreCase))
                && action.Roi != null)
            {
                _editingCameraObservations.Add(new CameraObservationDefinition
                {
                    CameraId = "CAM1",
                    Enabled = true,
                    Roi = action.Roi.Clone()
                });
            }
            var roi = GetOrCreateCameraObservation(_selectedCameraId).Roi.Clone();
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
            cmbLane.SelectedIndex = 0;
            _editingHoleId = GetNextHoleId();
            _editingCameraObservations = new List<CameraObservationDefinition>();
            SelectCamera("CAM1");
            LoadRoiEditor(new HoleRoiDefinition
            {
                HoleId = _editingHoleId,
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
            var selectedLaneId = hasSelection ? _actions[selectedIndex].LaneId : 0;
            btnMoveUp.Enabled = hasSelection
                                && _actions.Take(selectedIndex).Any(action => action.LaneId == selectedLaneId);
            btnMoveDown.Enabled = hasSelection
                                  && _actions.Skip(selectedIndex + 1).Any(action => action.LaneId == selectedLaneId);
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

        /// <summary>
        /// 初始化CAM1至CAM4视角选择器，使每个SOP步骤可以保存四套独立图像ROI。
        /// </summary>
        private void InitializeCameraSelector()
        {
            _switchingCameraObservation = true;
            try
            {
                cmbRoiCamera.Items.Clear();
                cmbRoiCamera.Items.AddRange(new object[] { "CAM1 相机1", "CAM2 相机2", "CAM3 相机3", "CAM4 相机4" });
                cmbRoiCamera.SelectedIndex = 0;
            }
            finally
            {
                _switchingCameraObservation = false;
            }
        }

        /// <summary>
        /// 切换相机视角前保存当前ROI，再加载目标相机自己的参考图和ROI。
        /// </summary>
        private void CmbRoiCamera_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (_switchingCameraObservation || cmbRoiCamera.SelectedItem == null)
            {
                return;
            }

            SaveCurrentCameraObservation();
            _selectedCameraId = cmbRoiCamera.SelectedItem.ToString().Substring(0, 4);
            var observation = GetOrCreateCameraObservation(_selectedCameraId);
            LoadRoiEditor(observation.Roi);
        }

        /// <summary>
        /// 以不触发重复切换事件的方式选择指定相机视角。
        /// </summary>
        private void SelectCamera(string cameraId)
        {
            _selectedCameraId = string.IsNullOrWhiteSpace(cameraId) ? "CAM1" : cameraId;
            _switchingCameraObservation = true;
            try
            {
                for (var index = 0; index < cmbRoiCamera.Items.Count; index++)
                {
                    if (cmbRoiCamera.Items[index].ToString().StartsWith(_selectedCameraId, StringComparison.OrdinalIgnoreCase))
                    {
                        cmbRoiCamera.SelectedIndex = index;
                        break;
                    }
                }
            }
            finally
            {
                _switchingCameraObservation = false;
            }
        }

        /// <summary>
        /// 将界面中的ROI参数写回当前相机观察定义，并保持所有相机使用同一孔位编号。
        /// </summary>
        private void SaveCurrentCameraObservation()
        {
            if (_editingCameraObservations == null)
            {
                _editingCameraObservations = new List<CameraObservationDefinition>();
            }

            var observation = GetOrCreateCameraObservation(_selectedCameraId);
            var roi = BuildRoiFromEditor();
            roi.HoleId = _editingHoleId;
            observation.Roi = roi;
            observation.Enabled = true;
        }

        /// <summary>
        /// 返回当前步骤的指定相机观察定义，不存在时创建空ROI。
        /// </summary>
        private CameraObservationDefinition GetOrCreateCameraObservation(string cameraId)
        {
            var observation = _editingCameraObservations.FirstOrDefault(item => item != null
                && string.Equals(item.CameraId, cameraId, StringComparison.OrdinalIgnoreCase));
            if (observation != null)
            {
                observation.Roi = observation.Roi ?? new HoleRoiDefinition();
                return observation;
            }

            observation = new CameraObservationDefinition
            {
                CameraId = cameraId,
                Enabled = true,
                Roi = new HoleRoiDefinition
                {
                    HoleId = _editingHoleId,
                    HoleName = txtHoleName.Text.Trim()
                }
            };
            _editingCameraObservations.Add(observation);
            return observation;
        }

        private HoleRoiDefinition BuildRoiFromEditor()
        {
            var roi = _editingRoi == null ? new HoleRoiDefinition() : _editingRoi.Clone();
            roi.HoleId = string.IsNullOrWhiteSpace(_editingHoleId) ? GetNextHoleId() : _editingHoleId;
            roi.HoleName = txtHoleName.Text.Trim();
            roi.AngleMin = Convert.ToDouble(numAngleMin.Value);
            roi.AngleMax = Convert.ToDouble(numAngleMax.Value);
            roi.MinStayMs = Convert.ToInt32(numMinStay.Value);
            return roi;
        }

        private void LoadRoiEditor(HoleRoiDefinition roi)
        {
            _editingRoi = roi == null ? new HoleRoiDefinition() : roi.Clone();
            _editingRoi.HoleId = string.IsNullOrWhiteSpace(_editingHoleId) ? _editingRoi.HoleId : _editingHoleId;
            txtHoleName.Text = _editingRoi.HoleName ?? string.Empty;
            numAngleMin.Value = ClampDecimal(Convert.ToDecimal(_editingRoi.AngleMin), numAngleMin.Minimum, numAngleMin.Maximum);
            numAngleMax.Value = ClampDecimal(Convert.ToDecimal(_editingRoi.AngleMax), numAngleMax.Minimum, numAngleMax.Maximum);
            numMinStay.Value = ClampDecimal(_editingRoi.MinStayMs <= 0 ? 800 : _editingRoi.MinStayMs, numMinStay.Minimum, numMinStay.Maximum);
            _sharedReferenceImagePath = _editingRoi.ReferenceImagePath;
            LoadReferenceImage(_editingRoi.ReferenceImagePath, false);
            if (_editingRoi.IsConfigured)
            {
                var roiRectangle = GetRoiRectangle();
                var center = new Point(roiRectangle.Left + roiRectangle.Width / 2, roiRectangle.Top + roiRectangle.Height / 2);
                if (_referenceImage == null)
                {
                    ResizeRoiDefinition(_editingRoi, _globalRoiRadiusPixels);
                }
                else
                {
                    SetRoiRectangle(CreateRoiFromCenter(center, _globalRoiRadiusPixels));
                }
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

            SetRoiRectangle(CreateRoiFromCenter(imagePoint, Convert.ToInt32(numRoiRadius.Value)));
            UpdateRoiStatus();
            picRoiImage.Invalidate();
        }

        private void PicRoiImage_Resize(object sender, EventArgs e)
        {
            if (_imageMouseCtrl != null)
            {
                _imageMouseCtrl.FitImageToViewport();
                return;
            }

            picRoiImage.Invalidate();
        }

        private void PicRoiImage_Paint(object sender, PaintEventArgs e)
        {
            if (_referenceImage == null || !_editingRoi.IsConfigured)
            {
                return;
            }

            var roi = GetRoiRectangle();
            var displayRoi = ImageToDisplay(roi);
            var center = ImageToDisplay(new Rectangle(
                roi.Left + roi.Width / 2,
                roi.Top + roi.Height / 2,
                1,
                1)).Location;
            var markerBounds = new RectangleF(center.X - 14F, center.Y - 14F, 28F, 28F);
            e.Graphics.ResetTransform();
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var roiPen = new Pen(Color.FromArgb(210, Color.Red), 2F))
            using (var markerBrush = new SolidBrush(Color.Red))
            using (var numberBrush = new SolidBrush(Color.White))
            using (var numberFont = new Font(Font.FontFamily, 10F, FontStyle.Bold))
            {
                roiPen.DashStyle = DashStyle.Dash;
                e.Graphics.DrawRectangle(roiPen, displayRoi.X, displayRoi.Y, displayRoi.Width, displayRoi.Height);
                e.Graphics.FillEllipse(markerBrush, markerBounds);
                var number = GetCurrentMarkerNumber().ToString();
                var numberSize = e.Graphics.MeasureString(number, numberFont);
                e.Graphics.DrawString(
                    number,
                    numberFont,
                    numberBrush,
                    markerBounds.Left + (markerBounds.Width - numberSize.Width) / 2F,
                    markerBounds.Top + (markerBounds.Height - numberSize.Height) / 2F);
            }
        }

        /// <summary>
        /// 以图像点为中心向四周扩散指定像素，并裁剪为有效图像范围内的正方形ROI。
        /// </summary>
        private Rectangle CreateRoiFromCenter(Point center, int radius)
        {
            var safeRadius = Math.Max(1, radius);
            return ClampRoi(Rectangle.FromLTRB(
                center.X - safeRadius,
                center.Y - safeRadius,
                center.X + safeRadius,
                center.Y + safeRadius));
        }

        /// <summary>
        /// 返回当前选中孔位的步骤号，新建孔位尚未保存时使用下一步骤号。
        /// </summary>
        private int GetCurrentMarkerNumber()
        {
            var selected = GetSelectedAction();
            return selected == null ? _actions.Count + 1 : Math.Max(1, selected.StepNo);
        }

        /// <summary>
        /// 修改项目级扩散像素后保持各标记中心不变，并统一重建全部孔位ROI。
        /// </summary>
        private void NumRoiRadius_ValueChanged(object sender, EventArgs e)
        {
            if (_loadingRoiValues)
            {
                return;
            }

            _globalRoiRadiusPixels = Convert.ToInt32(numRoiRadius.Value);
            ApplyGlobalRoiRadiusToAllActions(_globalRoiRadiusPixels);
            if (!_editingRoi.IsConfigured)
            {
                return;
            }

            var roi = GetRoiRectangle();
            var center = new Point(roi.Left + roi.Width / 2, roi.Top + roi.Height / 2);
            SetRoiRectangle(CreateRoiFromCenter(center, Convert.ToInt32(numRoiRadius.Value)));
            UpdateRoiStatus();
            picRoiImage.Invalidate();
        }

        /// <summary>
        /// 将项目中的主ROI和全部相机观察ROI统一调整为相同扩散半径。
        /// </summary>
        private void ApplyGlobalRoiRadiusToAllActions(int radius)
        {
            foreach (var action in _actions.Where(item => item != null))
            {
                ResizeRoiDefinition(action.Roi, radius);
                if (action.CameraObservations == null)
                {
                    continue;
                }
                foreach (var observation in action.CameraObservations.Where(item => item != null))
                {
                    ResizeRoiDefinition(observation.Roi, radius);
                }
            }
            _bindingSource.ResetBindings(false);
        }

        /// <summary>
        /// 保持一个已配置ROI的中心不变，并按统一半径更新其正方形范围。
        /// </summary>
        private static void ResizeRoiDefinition(HoleRoiDefinition roi, int radius)
        {
            if (roi == null || !roi.IsConfigured)
            {
                return;
            }
            var centerX = roi.X + roi.Width / 2;
            var centerY = roi.Y + roi.Height / 2;
            roi.X = Math.Max(0, centerX - radius);
            roi.Y = Math.Max(0, centerY - radius);
            roi.Width = radius * 2;
            roi.Height = radius * 2;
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
                lblRoiStatus.Text = "请加载本地参考图，然后选择孔位并在图中单击标记中心点。";
                return;
            }
            lblRoiStatus.Text = _editingRoi.IsConfigured
                ? string.Format("原图 {0}×{1}；标记{2}：中心({3},{4})；ROI向外扩散{5}px。", _referenceImage.Width, _referenceImage.Height,
                    GetCurrentMarkerNumber(), _editingRoi.X + _editingRoi.Width / 2, _editingRoi.Y + _editingRoi.Height / 2,
                    Convert.ToInt32(numRoiRadius.Value))
                : string.Format("原图 {0}×{1}；选择左侧孔位后在图中单击放置顺序标记。", _referenceImage.Width, _referenceImage.Height);
        }

    }
}
