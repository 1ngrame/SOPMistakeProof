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
        private readonly BindingList<ActionListRow> _visibleActions = new BindingList<ActionListRow>();
        private readonly BindingSource _bindingSource = new BindingSource();
        private readonly Dictionary<string, string> _cameraReferenceImagePaths = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, List<ImagePointDefinition>> _cameraReferenceCorners = new Dictionary<string, List<ImagePointDefinition>>(StringComparer.OrdinalIgnoreCase);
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
        private bool _switchingViewFilter;
        private int _selectedLaneId = 1;
        private readonly Dictionary<string, int> _gunCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        private int _editingGunNumberA;
        private int _editingGunNumberB;
        private int _selectedGunFilter = -1;
        private bool _loadingGunSelectors;
        private int _defaultRoiRadiusPixels = 30; // 参数设置提供的新孔位默认ROI扩散像素。
        private int _globalMinimumStayMilliseconds = 800; // 新增孔位默认使用的项目级最短停留时间。
        private bool _definingReferenceCorners; // 设置后左键依次采集左上、右上、右下、左下四个基准点。

        private sealed class ActionListRow
        {
            public SopActionItem Action { get; set; }
            public int StepNo { get; set; }
            public int LaneId { get; set; }
            public int LaneOrder { get; set; }
            public string GunAssignment { get; set; }
            public string ActionName { get; set; }
            public int StayTimeMs { get; set; }
            public string RoiRectangleText { get; set; }
            public string AngleRangeText { get; set; }
            public string Device { get; set; }
            public string TriggerCondition { get; set; }
            public bool Enabled { get; set; }
            public string RoiStatus { get; set; }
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
                RefreshActionList();
                RefreshSummary();
                ResetEditorForNewItem();
            }
        }

        /// <summary>按固定相机拓扑取得当前编辑的工位，使A/B枪孔分工各自保存。</summary>
        private string GetEditingWorkpieceSlotId()
        {
            return _selectedCameraId == "CAM3" || _selectedCameraId == "CAM4" ? "B" : "A";
        }

        /// <summary>按当前工位枪数显示可分配枪号，并在跨相机切换时复位枪筛选。</summary>
        private void RefreshGunSelectors(bool resetFilter)
        {
            _loadingGunSelectors = true;
            try
            {
                var slotId = GetEditingWorkpieceSlotId();
                int count;
                if (!_gunCounts.TryGetValue(slotId, out count))
                {
                    count = 2;
                }
                count = Math.Max(2, Math.Min(3, count));
                lblGunNumber.Text = "工位" + slotId + "所属枪";
                cmbGunNumber.Items.Clear();
                cmbGunNumber.Items.Add("未绑定");
                for (var number = 1; number <= count; number++)
                {
                    cmbGunNumber.Items.Add("枪" + number);
                }
                var assignedGun = slotId == "A" ? _editingGunNumberA : _editingGunNumberB;
                cmbGunNumber.SelectedIndex = assignedGun >= 0 && assignedGun <= count ? assignedGun : 0;
                if (resetFilter)
                {
                    _selectedGunFilter = -1;
                    cmbGunFilter.Items.Clear();
                    cmbGunFilter.Items.Add("全部枪孔位");
                    cmbGunFilter.Items.Add("未绑定孔位");
                    for (var number = 1; number <= count; number++)
                    {
                        cmbGunFilter.Items.Add("只看枪" + number);
                    }
                    cmbGunFilter.SelectedIndex = 0;
                }
            }
            finally
            {
                _loadingGunSelectors = false;
            }
        }

        /// <summary>先保存当前孔位，再按当前工位的枪号筛选列表，筛选不改变顺序通路。</summary>
        private void CmbGunFilter_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (_loadingGunSelectors || cmbGunFilter.SelectedIndex < 0)
            {
                return;
            }
            var nextFilter = cmbGunFilter.SelectedIndex - 1;
            if (!CommitPendingEditor(false))
            {
                _loadingGunSelectors = true;
                cmbGunFilter.SelectedIndex = _selectedGunFilter + 1;
                _loadingGunSelectors = false;
                return;
            }
            _selectedGunFilter = nextFilter;
            RefreshActionList();
            ResetEditorForNewItem();
            RefreshSummary();
        }

        /// <summary>将当前列表中在本工位有ROI的孔位批量归属给所选枪，不修改另一工位。</summary>
        private void BtnAssignVisibleGun_Click(object sender, EventArgs e)
        {
            var gunNumber = cmbGunNumber.SelectedIndex;
            if (gunNumber <= 0)
            {
                MessageBox.Show(this, "请先选择要分配的枪号。", "孔位枪分工", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (!CommitPendingEditor(false))
            {
                return;
            }
            var slotId = GetEditingWorkpieceSlotId();
            var cameraIds = slotId == "A" ? new[] { "CAM1", "CAM2" } : new[] { "CAM3", "CAM4" };
            var targets = _visibleActions.Select(row => row.Action)
                .Where(action => action.Enabled && cameraIds.Any(cameraId =>
                {
                    var observation = GetCameraObservationForDisplay(action, cameraId);
                    return observation != null && observation.Enabled && observation.Roi != null && observation.Roi.IsConfigured;
                })).Distinct().ToList();
            if (targets.Count == 0)
            {
                MessageBox.Show(this, "当前列表没有在本工位配置ROI的启用孔位。", "孔位枪分工", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (MessageBox.Show(this, string.Format("将工位{0}当前列表的{1}个孔位全部分配给枪{2}？\n仅修改当前通路及筛选范围内的孔位，另一工位保持不变。",
                    slotId, targets.Count, gunNumber), "批量分配孔位", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            {
                return;
            }
            foreach (var action in targets)
            {
                if (slotId == "A")
                {
                    action.GunNumberA = gunNumber;
                }
                else
                {
                    action.GunNumberB = gunNumber;
                }
            }
            RefreshActionList();
            ResetEditorForNewItem();
            lblRoiStatus.Text = string.Format("工位{0}：{1}个孔位已分配给枪{2}，请点击“保存”写入项目。", slotId, targets.Count, gunNumber);
        }

        private void InitializeActionEditor()
        {
            var parameters = string.Equals(_projectName, RuntimeContextService.CurrentProjectName, StringComparison.OrdinalIgnoreCase)
                ? RuntimeContextService.CurrentProjectParameters
                : ProjectManagerService.LoadProjectParameters(_projectName);
            ProjectConfigurationNormalizer.Normalize(parameters);
            foreach (var slot in parameters.WorkpieceSlots.Where(item => item != null))
            {
                _gunCounts[slot.SlotId] = slot.GunCount;
            }
            LoadCameraReferenceImagePaths(parameters);
            LoadCameraReferenceCorners(parameters);
            _defaultRoiRadiusPixels = parameters.ProductionConfig.HoleRoiRadiusPixels;
            _globalMinimumStayMilliseconds = parameters.ProductionConfig.GlobalHoleMinimumStayMilliseconds;

            _bindingSource.DataSource = _visibleActions;
            dgvActions.AutoGenerateColumns = false;
            dgvActions.DataSource = _bindingSource;

            _imageMouseCtrl = MouseCtrl.AttachTo(picRoiImage);
            _imageMouseCtrl.TranslateButton = MouseButtons.Middle;
            _imageMouseCtrl.SecondaryTranslateButton = MouseButtons.Right;
            picRoiImage.Paint -= PicRoiImage_Paint;
            picRoiImage.Paint += PicRoiImage_Paint;

            InitializeCameraSelector();
            RefreshGunSelectors(true);

            LoadActionsFromStorage();
            RefreshSummary();
            ResetEditorForNewItem();
            UpdateButtonState();
        }

        /// <summary>
        /// 退出左侧已选孔位的编辑状态，并切换到下一个未使用编号的新孔位。
        /// </summary>
        private void BtnNew_Click(object sender, EventArgs e)
        {
            ResetEditorForNewItem();
            lblRoiStatus.Text = string.Format(
                "已进入新增模式：当前孔位 {0}。请在画面中单击孔位中心，然后点击“保存孔位(S)”。",
                _editingHoleId);
        }

        /// <summary>
        /// 在非文本录入状态下按A新增孔位、按S保存孔位，文本编辑时保留正常字母输入。
        /// </summary>
        private void FrmActionEdit_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Modifiers != Keys.None || IsTextEntryControl(ActiveControl))
            {
                return;
            }

            if (e.KeyCode == Keys.A)
            {
                btnNew.PerformClick();
            }
            else if (e.KeyCode == Keys.S)
            {
                btnApply.PerformClick();
            }
            else
            {
                return;
            }

            e.Handled = true;
            e.SuppressKeyPress = true;
        }

        /// <summary>
        /// 判断当前焦点是否正在接收字符，防止快捷键抢占名称、描述或表格单元格输入。
        /// </summary>
        private static bool IsTextEntryControl(Control control)
        {
            if (control is TextBoxBase || control is ComboBox)
            {
                return true;
            }

            var grid = control as DataGridView;
            return grid != null && grid.IsCurrentCellInEditMode;
        }

        private void BtnDelete_Click(object sender, EventArgs e)
        {
            var selectedIndex = GetSelectedIndex();
            var selectedVisibleIndex = GetSelectedVisibleIndex();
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
            RefreshActionList();
            RefreshSummary();

            if (_visibleActions.Count > 0)
            {
                SelectVisibleRow(Math.Min(selectedVisibleIndex, _visibleActions.Count - 1));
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
            var action = GetSelectedAction();
            if (!SaveCurrentAction(false, false))
            {
                return;
            }

            if (action != null)
            {
                SelectNextUnconfiguredAction(action);
            }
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

        private bool SaveCurrentAction(bool showMessage, bool showConfirmationMessage = true)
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
                    RefreshActionList();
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
                action.GunNumberA = editorItem.GunNumberA;
                action.GunNumberB = editorItem.GunNumberB;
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
                    RefreshActionList(action);
                }
                finally
                {
                    _suspendSelectionChanged = false;
                }

                if (showMessage && showConfirmationMessage)
                {
                    MessageBox.Show(this, "当前孔位参数和ROI已更新。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }

            RefreshSummary();
            // 当前孔位改枪后可能离开筛选列表，及时清理编辑缓存，防止再次保存生成重复孔位。
            if (selectedIndex >= 0 && _selectedGunFilter >= 0 && GetSelectedAction() == null)
            {
                ResetEditorForNewItem();
            }
            return true;
        }

        private bool TryBuildActionFromEditor(out SopActionItem item, bool showMessage)
        {
            item = null;

            var holeName = txtHoleName.Text.Trim();
            if (string.IsNullOrWhiteSpace(holeName))
            {
                lblRoiStatus.Text = "保存失败：请输入孔位名称。";
                if (showMessage)
                {
                    MessageBox.Show(this, "请输入孔位名称。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
                txtHoleName.Focus();
                return false;
            }

            if (GetEditingWorkpieceSlotId() == "A")
            {
                _editingGunNumberA = Math.Max(0, cmbGunNumber.SelectedIndex);
            }
            else
            {
                _editingGunNumberB = Math.Max(0, cmbGunNumber.SelectedIndex);
            }

            item = new SopActionItem
            {
                LaneId = cmbLane.SelectedIndex >= 0 && cmbLane.SelectedIndex <= 2 ? cmbLane.SelectedIndex + 1 : 1,
                GunNumberA = _editingGunNumberA,
                GunNumberB = _editingGunNumberB,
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
                && string.Equals(observation.CameraId, "CAM1", StringComparison.OrdinalIgnoreCase)
                && observation.Roi != null
                && observation.Roi.IsConfigured);
            item.Roi = camera1Observation == null
                ? new HoleRoiDefinition
                {
                    HoleId = _editingHoleId,
                    HoleName = holeName,
                    AngleMin = Convert.ToDouble(numAngleMin.Value),
                    AngleMax = Convert.ToDouble(numAngleMax.Value),
                    MinStayMs = Convert.ToInt32(numMinStay.Value)
                }
                : camera1Observation.Roi.Clone();
            if (!item.CameraObservations.Any(observation => observation != null
                && observation.Enabled
                && observation.Roi != null
                && observation.Roi.IsConfigured))
            {
                lblRoiStatus.Text = "保存失败：请加载参考图并框选当前孔位ROI。";
                if (showMessage)
                {
                    MessageBox.Show(this, "请加载参考图并框选当前孔位ROI。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
                item = null;
                return false;
            }

            var timingRoi = item.CameraObservations.First(observation => observation != null
                && observation.Enabled
                && observation.Roi != null
                && observation.Roi.IsConfigured).Roi;
            item.TimeoutSeconds = Math.Max(1, (timingRoi.MinStayMs + 999) / 1000 + 4);

            if (item.CameraObservations.Any(observation => observation != null
                && observation.Roi != null
                && observation.Roi.AngleMin > observation.Roi.AngleMax))
            {
                lblRoiStatus.Text = "保存失败：允许角度的最小值不能大于最大值。";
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

            var selectedVisibleIndex = GetSelectedVisibleIndex();
            var targetVisibleIndex = selectedVisibleIndex + offset;
            if (targetVisibleIndex < 0 || targetVisibleIndex >= _visibleActions.Count)
            {
                return;
            }

            var currentAction = _actions[selectedIndex];
            var targetAction = _visibleActions[targetVisibleIndex].Action;
            var targetIndex = _actions.IndexOf(targetAction);
            _actions.RemoveAt(selectedIndex);
            _actions.Insert(targetIndex, currentAction);
            NormalizeStepNo();
            RefreshActionList(currentAction);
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
                action.LaneId = action.LaneId >= 1 && action.LaneId <= 3 ? action.LaneId : 1;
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
            RefreshActionList();

            if (!SaveActionsToStorage())
            {
                foreach (var item in backup)
                {
                    _actions.Add(item);
                }
                NormalizeStepNo();
                RefreshActionList();
                RefreshSummary();
                return;
            }

            RefreshSummary();
            ResetEditorForNewItem();
            lblRoiStatus.Text = "所有孔位数据已清除并保存。";
        }

        private void RefreshSummary()
        {
            lblSummary.Text = string.Format("通路{0}物理孔位：{1} 个；当前编辑 {2} ROI；项目共 {3} 个孔位（通路1：{4}，通路2：{5}，通路3：{6}），相机ROI {7} 个",
                _selectedLaneId,
                _visibleActions.Count,
                _selectedCameraId,
                _actions.Count,
                _actions.Count(item => item.LaneId == 1),
                _actions.Count(item => item.LaneId == 2),
                _actions.Count(item => item.LaneId == 3),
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
            RefreshActionList();

            if (_visibleActions.Count > 0)
            {
                SelectVisibleRow(0);
            }
        }

        private bool SaveActionsToStorage()
        {
            try
            {
                RuntimeContextService.UpdateProjectParameters(_projectName, parameters =>
                {
                    var items = ActionItems.Select(item => item.Clone()).ToList();
                    SynchronizeReferenceImagePaths(items);
                    parameters.SopActions = items;
                    foreach (var camera in parameters.Cameras.Where(item => item != null))
                    {
                        string referenceImagePath;
                        camera.SopReferenceImagePath = _cameraReferenceImagePaths.TryGetValue(camera.CameraId, out referenceImagePath)
                            ? referenceImagePath
                            : null;
                        camera.Localization = camera.Localization ?? new WorkpieceLocalizationDefinition();
                        camera.Localization.ReferenceCorners = GetReferenceCorners(camera.CameraId)
                            .Select(point => point.Clone())
                            .ToList();
                        camera.Localization.Enabled = camera.Localization.ReferenceCorners.Count == 4;
                        camera.Localization.MinimumValidCorners = 4;
                    }
                });
                CleanupUnusedReferenceImages();

                return true;
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "SOP配置保存失败：" + ex.Message, "提示", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }
        }

        /// <summary>将每个孔位的相机观察ROI统一关联到该相机当前唯一的参考图。</summary>
        private void SynchronizeReferenceImagePaths(IEnumerable<SopActionItem> actions)
        {
            foreach (var action in actions.Where(item => item != null))
            {
                foreach (var observation in action.CameraObservations ?? new List<CameraObservationDefinition>())
                {
                    if (observation == null || observation.Roi == null)
                    {
                        continue;
                    }

                    string referenceImagePath;
                    observation.Roi.ReferenceImagePath = _cameraReferenceImagePaths.TryGetValue(
                        observation.CameraId ?? string.Empty,
                        out referenceImagePath)
                        ? referenceImagePath
                        : null;
                }

                if (action.Roi != null)
                {
                    string camera1ReferenceImagePath;
                    action.Roi.ReferenceImagePath = _cameraReferenceImagePaths.TryGetValue("CAM1", out camera1ReferenceImagePath)
                        ? camera1ReferenceImagePath
                        : null;
                }
            }
        }

        /// <summary>删除项目参考图目录中未被CAM1至CAM4当前配置引用的历史图片。</summary>
        private void CleanupUnusedReferenceImages()
        {
            var projectDirectory = ProjectManagerService.GetProjectDirectory(_projectName);
            var referenceDirectory = Path.Combine(projectDirectory, "Images", "SopReference");
            if (!Directory.Exists(referenceDirectory))
            {
                return;
            }

            var activePaths = new HashSet<string>(
                _cameraReferenceImagePaths.Values
                    .Where(path => !string.IsNullOrWhiteSpace(path))
                    .Select(path => Path.GetFullPath(Path.IsPathRooted(path)
                        ? path
                        : Path.Combine(projectDirectory, path))),
                StringComparer.OrdinalIgnoreCase);
            foreach (var filePath in Directory.EnumerateFiles(referenceDirectory, "*", SearchOption.AllDirectories))
            {
                if (!activePaths.Contains(Path.GetFullPath(filePath)))
                {
                    File.Delete(filePath);
                }
            }
        }

        private void LoadEditor(SopActionItem action)
        {
            _editingGunNumberA = action.GunNumberA;
            _editingGunNumberB = action.GunNumberB;
            RefreshGunSelectors(false);
            txtStepNo.Text = action.StepNo.ToString();
            cmbLane.SelectedIndex = action.LaneId >= 1 && action.LaneId <= 3 ? action.LaneId - 1 : 0;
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

        /// <summary>
        /// 清除列表选择及旧孔位编辑缓存，并准备当前通路的下一个新孔位。
        /// </summary>
        private void ResetEditorForNewItem()
        {
            var selectionChangedWasSuspended = _suspendSelectionChanged;
            _suspendSelectionChanged = true;
            try
            {
                dgvActions.ClearSelection();
                dgvActions.CurrentCell = null;
            }
            finally
            {
                _suspendSelectionChanged = selectionChangedWasSuspended;
            }
            txtStepNo.Text = (_actions.Count + 1).ToString();
            _switchingViewFilter = true;
            try
            {
                cmbLane.SelectedIndex = _selectedLaneId - 1;
            }
            finally
            {
                _switchingViewFilter = false;
            }
            _editingGunNumberA = 0;
            _editingGunNumberB = 0;
            RefreshGunSelectors(false);
            _editingHoleId = GetNextHoleId();
            _editingCameraObservations = new List<CameraObservationDefinition>();
            SelectCamera(_selectedCameraId);
            LoadRoiEditor(new HoleRoiDefinition
            {
                HoleId = _editingHoleId,
                HoleName = string.Format("孔位{0}", _actions.Count + 1),
                MinStayMs = _globalMinimumStayMilliseconds,
                ReferenceImagePath = _sharedReferenceImagePath
            });
            txtHoleName.Focus();
            UpdateButtonState();
        }

        /// <summary>
        /// 按当前通路重建共享物理孔位列表，并显示当前相机对应的ROI配置状态。
        /// </summary>
        private void RefreshActionList(SopActionItem preferredAction = null)
        {
            var selectionChangedWasSuspended = _suspendSelectionChanged;
            _suspendSelectionChanged = true;
            _visibleActions.RaiseListChangedEvents = false;
            try
            {
                _visibleActions.Clear();
                foreach (var action in _actions.Where(item => item != null && item.LaneId == _selectedLaneId
                    && (_selectedGunFilter < 0 || item.GetGunNumber(GetEditingWorkpieceSlotId()) == _selectedGunFilter)))
                {
                    var observation = GetCameraObservationForDisplay(action, _selectedCameraId);
                    _visibleActions.Add(CreateActionListRow(action, observation));
                }
            }
            finally
            {
                _visibleActions.RaiseListChangedEvents = true;
                _bindingSource.ResetBindings(false);
                _suspendSelectionChanged = selectionChangedWasSuspended;
            }

            groupBoxList.Text = string.Format("AIDT孔位映射 - 通路{0}（当前编辑 {1} ROI）", _selectedLaneId, _selectedCameraId);
            if (preferredAction != null)
            {
                var visibleIndex = _visibleActions.ToList().FindIndex(row => ReferenceEquals(row.Action, preferredAction));
                SelectVisibleRow(visibleIndex);
            }

            UpdateButtonState();
        }

        /// <summary>
        /// 创建当前相机视角下的表格行，使ROI状态和停留时间显示当前相机的数据。
        /// </summary>
        private static ActionListRow CreateActionListRow(SopActionItem action, CameraObservationDefinition observation)
        {
            var roi = observation == null ? null : observation.Roi;
            return new ActionListRow
            {
                Action = action,
                StepNo = action.StepNo,
                LaneId = action.LaneId,
                LaneOrder = action.LaneOrder,
                ActionName = action.ActionName,
                GunAssignment = string.Format("A:{0} / B:{1}",
                    action.GunNumberA == 0 ? "未绑定" : "枪" + action.GunNumberA,
                    action.GunNumberB == 0 ? "未绑定" : "枪" + action.GunNumberB),
                StayTimeMs = roi == null ? 0 : roi.MinStayMs,
                RoiRectangleText = roi == null || !roi.IsConfigured
                    ? "-"
                    : string.Format("X:{0} Y:{1} W:{2} H:{3}", roi.X, roi.Y, roi.Width, roi.Height),
                AngleRangeText = roi == null ? "-" : string.Format("{0:0.#}°~{1:0.#}°", roi.AngleMin, roi.AngleMax),
                Device = action.Device,
                TriggerCondition = action.TriggerCondition,
                Enabled = action.Enabled,
                RoiStatus = observation != null && observation.Enabled && roi != null && roi.IsConfigured
                    ? "已设置"
                    : "未设置"
            };
        }

        /// <summary>
        /// 返回物理孔位在指定相机下的观察定义，并兼容旧版CAM1 ROI。
        /// </summary>
        private static CameraObservationDefinition GetCameraObservationForDisplay(SopActionItem action, string cameraId)
        {
            var observation = action.CameraObservations == null
                ? null
                : action.CameraObservations.FirstOrDefault(item => item != null
                    && string.Equals(item.CameraId, cameraId, StringComparison.OrdinalIgnoreCase));
            if (observation != null)
            {
                return observation;
            }

            if (!string.Equals(cameraId, "CAM1", StringComparison.OrdinalIgnoreCase)
                || action.Roi == null
                || !action.Roi.IsConfigured)
            {
                return null;
            }

            return new CameraObservationDefinition
            {
                CameraId = "CAM1",
                Enabled = true,
                Roi = action.Roi
            };
        }

        /// <summary>
        /// 返回当前表格选中行在筛选结果中的位置。
        /// </summary>
        private int GetSelectedVisibleIndex()
        {
            return dgvActions.SelectedRows.Count == 0 ? -1 : dgvActions.SelectedRows[0].Index;
        }

        /// <summary>
        /// 选择筛选结果中的指定行，索引无效时保持列表无选择状态。
        /// </summary>
        private void SelectVisibleRow(int index)
        {
            dgvActions.ClearSelection();
            dgvActions.CurrentCell = null;
            if (index < 0 || index >= dgvActions.Rows.Count)
            {
                return;
            }

            dgvActions.Rows[index].Selected = true;
            dgvActions.CurrentCell = dgvActions.Rows[index].Cells[0];
        }

        /// <summary>
        /// 保存当前相机ROI后循环查找并选中同通路下一个尚未配置的物理孔位。
        /// </summary>
        private void SelectNextUnconfiguredAction(SopActionItem savedAction)
        {
            var currentIndex = _visibleActions.ToList().FindIndex(row => ReferenceEquals(row.Action, savedAction));
            if (currentIndex < 0 || _visibleActions.Count <= 1)
            {
                lblRoiStatus.Text = string.Format("{0} / 通路{1} 当前孔位ROI已保存。", _selectedCameraId, _selectedLaneId);
                return;
            }

            for (var offset = 1; offset < _visibleActions.Count; offset++)
            {
                var targetIndex = (currentIndex + offset) % _visibleActions.Count;
                var targetAction = _visibleActions[targetIndex].Action;
                var observation = GetCameraObservationForDisplay(targetAction, _selectedCameraId);
                if (observation != null
                    && observation.Enabled
                    && observation.Roi != null
                    && observation.Roi.IsConfigured)
                {
                    continue;
                }

                SelectVisibleRow(targetIndex);
                lblRoiStatus.Text = string.Format(
                    "当前ROI已保存，已切换到下一个未配置孔位“{0}”。",
                    targetAction.ActionName);
                return;
            }

            lblRoiStatus.Text = string.Format("{0} / 通路{1} 的全部物理孔位ROI均已配置。", _selectedCameraId, _selectedLaneId);
        }

        private int GetSelectedIndex()
        {
            var action = GetSelectedAction();
            return action == null ? -1 : _actions.IndexOf(action);
        }

        private SopActionItem GetSelectedAction()
        {
            if (dgvActions.SelectedRows.Count == 0)
            {
                return null;
            }

            var row = dgvActions.SelectedRows[0].DataBoundItem as ActionListRow;
            return row == null ? null : row.Action;
        }

        private void SelectRow(int index)
        {
            if (index < 0 || index >= _actions.Count)
            {
                return;
            }

            var action = _actions[index];
            var visibleIndex = _visibleActions.ToList().FindIndex(row => ReferenceEquals(row.Action, action));
            SelectVisibleRow(visibleIndex);
        }

        private void UpdateButtonState()
        {
            var selectedIndex = GetSelectedVisibleIndex();
            var hasSelection = selectedIndex >= 0;
            btnDelete.Enabled = hasSelection;
            btnMoveUp.Enabled = hasSelection && selectedIndex > 0;
            btnMoveDown.Enabled = hasSelection && selectedIndex < _visibleActions.Count - 1;
        }

        private bool IsEditorEmpty()
        {
            return !_editingRoi.IsConfigured && GetSelectedAction() == null;
        }

        private string GetNextHoleId()
        {
            var index = 1;
            while (_actions.Any(action => string.Equals(
                       action.HoleId,
                       string.Format("H{0:00}", index),
                       StringComparison.OrdinalIgnoreCase)))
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

            _sharedReferenceImagePath = GetCameraReferenceImagePath(_selectedCameraId);
        }

        /// <summary>
        /// 读取每台相机持久化的SOP参考图，并从旧孔位ROI回填尚未保存的相机级路径。
        /// </summary>
        private void LoadCameraReferenceImagePaths(ProjectParameters parameters)
        {
            _cameraReferenceImagePaths.Clear();
            foreach (var camera in (parameters.Cameras ?? new List<CameraSlotDefinition>()).Where(item => item != null))
            {
                SetCameraReferenceImagePath(camera.CameraId, camera.SopReferenceImagePath);
            }

            foreach (var action in parameters.SopActions ?? new List<SopActionItem>())
            {
                foreach (var observation in action.CameraObservations ?? new List<CameraObservationDefinition>())
                {
                    if (observation != null && observation.Roi != null)
                    {
                        SetCameraReferenceImagePath(observation.CameraId, observation.Roi.ReferenceImagePath, false);
                    }
                }

                if (action.Roi != null)
                {
                    SetCameraReferenceImagePath("CAM1", action.Roi.ReferenceImagePath, false);
                }
            }
        }

        /// <summary>读取每台相机在参考图上保存的四个工件基准点。</summary>
        private void LoadCameraReferenceCorners(ProjectParameters parameters)
        {
            _cameraReferenceCorners.Clear();
            foreach (var camera in (parameters.Cameras ?? new List<CameraSlotDefinition>()).Where(item => item != null))
            {
                var points = camera.Localization == null || camera.Localization.ReferenceCorners == null
                    ? new List<ImagePointDefinition>()
                    : camera.Localization.ReferenceCorners.Where(point => point != null).Select(point => point.Clone()).Take(4).ToList();
                _cameraReferenceCorners[camera.CameraId ?? string.Empty] = points;
            }
        }

        /// <summary>返回指定相机的参考基准点集合，并在缺失时创建空集合。</summary>
        private List<ImagePointDefinition> GetReferenceCorners(string cameraId)
        {
            var key = string.IsNullOrWhiteSpace(cameraId) ? "CAM1" : cameraId;
            List<ImagePointDefinition> points;
            if (!_cameraReferenceCorners.TryGetValue(key, out points))
            {
                points = new List<ImagePointDefinition>();
                _cameraReferenceCorners[key] = points;
            }
            return points;
        }

        /// <summary>
        /// 返回指定相机当前共用的SOP参考图路径。
        /// </summary>
        private string GetCameraReferenceImagePath(string cameraId)
        {
            string referenceImagePath;
            return _cameraReferenceImagePaths.TryGetValue(cameraId ?? string.Empty, out referenceImagePath)
                ? referenceImagePath
                : null;
        }

        /// <summary>
        /// 保存指定相机的共享参考图路径，可选择是否覆盖已存在的有效路径。
        /// </summary>
        private void SetCameraReferenceImagePath(string cameraId, string referenceImagePath, bool overwrite = true)
        {
            if (string.IsNullOrWhiteSpace(cameraId) || string.IsNullOrWhiteSpace(referenceImagePath))
            {
                return;
            }

            if (overwrite || !_cameraReferenceImagePaths.ContainsKey(cameraId))
            {
                _cameraReferenceImagePaths[cameraId] = referenceImagePath;
            }
        }

        /// <summary>
        /// 切换相机前提交当前编辑，保持同一物理孔位并加载目标相机自己的ROI。
        /// </summary>
        private void CmbRoiCamera_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (_switchingCameraObservation || _switchingViewFilter || cmbRoiCamera.SelectedItem == null)
            {
                return;
            }

            var targetCameraId = cmbRoiCamera.SelectedItem.ToString().Substring(0, 4);
            if (string.Equals(targetCameraId, _selectedCameraId, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            var previousCameraId = _selectedCameraId;
            var selectedAction = GetSelectedAction();
            var editingHoleId = _editingHoleId;
            var editorWasEmpty = IsEditorEmpty();
            if (!CommitPendingEditor(false))
            {
                SelectCamera(previousCameraId);
                return;
            }

            if (selectedAction == null && !editorWasEmpty)
            {
                selectedAction = _actions.FirstOrDefault(action => string.Equals(
                    action.HoleId,
                    editingHoleId,
                    StringComparison.OrdinalIgnoreCase));
            }

            _selectedCameraId = targetCameraId;
            RefreshGunSelectors(true);
            _definingReferenceCorners = false;
            _sharedReferenceImagePath = GetCameraReferenceImagePath(targetCameraId);
            LoadReferenceImage(_sharedReferenceImagePath, false);
            RefreshActionList(selectedAction);
            if (selectedAction == null)
            {
                ResetEditorForNewItem();
            }
            else
            {
                LoadEditor(selectedAction);
            }
            RefreshSummary();
        }

        /// <summary>
        /// 切换通路前提交原通路编辑，并将左侧列表切换到当前相机的目标通路。
        /// </summary>
        private void CmbLane_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (_switchingViewFilter || cmbLane.SelectedIndex < 0)
            {
                return;
            }

            var targetLaneId = cmbLane.SelectedIndex >= 0 && cmbLane.SelectedIndex <= 2 ? cmbLane.SelectedIndex + 1 : 1;
            if (targetLaneId == _selectedLaneId)
            {
                return;
            }

            var previousLaneId = _selectedLaneId;
            _switchingViewFilter = true;
            try
            {
                cmbLane.SelectedIndex = previousLaneId - 1;
            }
            finally
            {
                _switchingViewFilter = false;
            }

            if (!CommitPendingEditor(false))
            {
                return;
            }

            _selectedLaneId = targetLaneId;
            _switchingViewFilter = true;
            try
            {
                cmbLane.SelectedIndex = targetLaneId - 1;
            }
            finally
            {
                _switchingViewFilter = false;
            }

            RefreshActionList();
            ResetEditorForNewItem();
            RefreshSummary();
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
            if (!string.IsNullOrWhiteSpace(_sharedReferenceImagePath))
            {
                roi.ReferenceImagePath = _sharedReferenceImagePath;
                SetCameraReferenceImagePath(_selectedCameraId, _sharedReferenceImagePath);
            }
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
                    HoleName = txtHoleName.Text.Trim(),
                    MinStayMs = _globalMinimumStayMilliseconds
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
            numMinStay.Value = ClampDecimal(
                _editingRoi.MinStayMs <= 0 ? _globalMinimumStayMilliseconds : _editingRoi.MinStayMs,
                numMinStay.Minimum,
                numMinStay.Maximum);
            var localRadius = _editingRoi.IsConfigured
                ? Math.Max(1, Math.Max(_editingRoi.Width, _editingRoi.Height) / 2)
                : _defaultRoiRadiusPixels;
            _loadingRoiValues = true;
            try
            {
                numRoiRadius.Value = ClampDecimal(localRadius, numRoiRadius.Minimum, numRoiRadius.Maximum);
            }
            finally
            {
                _loadingRoiValues = false;
            }
            var cameraReferenceImagePath = GetCameraReferenceImagePath(_selectedCameraId);
            if (string.IsNullOrWhiteSpace(cameraReferenceImagePath) && !string.IsNullOrWhiteSpace(_editingRoi.ReferenceImagePath))
            {
                cameraReferenceImagePath = _editingRoi.ReferenceImagePath;
                SetCameraReferenceImagePath(_selectedCameraId, cameraReferenceImagePath);
            }
            _sharedReferenceImagePath = cameraReferenceImagePath;
            _editingRoi.ReferenceImagePath = cameraReferenceImagePath;
            LoadReferenceImage(cameraReferenceImagePath, false);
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
                    SetCameraReferenceImagePath(_selectedCameraId, relativePath);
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

        /// <summary>清空当前相机旧点并进入四基准点采集模式。</summary>
        private void BtnDefineReferenceCorners_Click(object sender, EventArgs e)
        {
            if (_referenceImage == null)
            {
                lblRoiStatus.Text = "请先加载当前相机的参考图。";
                return;
            }

            GetReferenceCorners(_selectedCameraId).Clear();
            _definingReferenceCorners = true;
            lblRoiStatus.Text = "请依次点击：左上、右上、右下、左下（1/4）。";
            picRoiImage.Invalidate();
        }

        /// <summary>清除当前相机的四个参考基准点并退出采集模式。</summary>
        private void BtnClearReferenceCorners_Click(object sender, EventArgs e)
        {
            GetReferenceCorners(_selectedCameraId).Clear();
            _definingReferenceCorners = false;
            lblRoiStatus.Text = _selectedCameraId + " 基准点已清除，动态坐标映射将不可用。";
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

            if (_definingReferenceCorners)
            {
                AddReferenceCorner(imagePoint);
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
            if (_referenceImage == null)
            {
                return;
            }

            DrawReferenceCorners(e.Graphics);
            if (!_editingRoi.IsConfigured)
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

        /// <summary>按固定语义顺序记录一个参考基准点，集满四点后自动结束。</summary>
        private void AddReferenceCorner(Point imagePoint)
        {
            var points = GetReferenceCorners(_selectedCameraId);
            if (points.Count >= 4)
            {
                points.Clear();
            }
            points.Add(new ImagePointDefinition { X = imagePoint.X, Y = imagePoint.Y });
            _definingReferenceCorners = points.Count < 4;
            lblRoiStatus.Text = points.Count == 4
                ? _selectedCameraId + " 四个基准点已设置，请点击顶部保存。"
                : string.Format("请依次点击：左上、右上、右下、左下（{0}/4）。", points.Count + 1);
            picRoiImage.Invalidate();
        }

        /// <summary>在参考图上绘制当前相机的基准点编号和连接轮廓。</summary>
        private void DrawReferenceCorners(Graphics graphics)
        {
            var points = GetReferenceCorners(_selectedCameraId);
            if (points.Count == 0 || _imageMouseCtrl == null)
            {
                return;
            }

            var displayPoints = points.Select(point =>
            {
                var bounds = ImageToDisplay(new Rectangle(point.X, point.Y, 1, 1));
                return new PointF(bounds.X, bounds.Y);
            }).ToArray();
            graphics.ResetTransform();
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var pen = new Pen(Color.LimeGreen, 2F))
            using (var brush = new SolidBrush(Color.LimeGreen))
            using (var textBrush = new SolidBrush(Color.Black))
            using (var font = new Font(Font.FontFamily, 9F, FontStyle.Bold))
            {
                if (displayPoints.Length > 1)
                {
                    graphics.DrawLines(pen, displayPoints);
                }
                if (displayPoints.Length == 4)
                {
                    graphics.DrawLine(pen, displayPoints[3], displayPoints[0]);
                }
                for (var index = 0; index < displayPoints.Length; index++)
                {
                    var marker = new RectangleF(displayPoints[index].X - 10F, displayPoints[index].Y - 10F, 20F, 20F);
                    graphics.FillEllipse(brush, marker);
                    graphics.DrawString((index + 1).ToString(), font, textBrush, marker.X + 5F, marker.Y + 2F);
                }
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
        /// 修改当前孔位扩散像素时保持中心不变，仅重建当前相机的当前孔位ROI。
        /// </summary>
        private void NumRoiRadius_ValueChanged(object sender, EventArgs e)
        {
            if (_loadingRoiValues || !_editingRoi.IsConfigured)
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
        /// 返回当前选中孔位的步骤号，新建孔位尚未保存时使用下一步骤号。
        /// </summary>
        private int GetCurrentMarkerNumber()
        {
            var selected = GetSelectedAction();
            return selected == null ? _actions.Count + 1 : Math.Max(1, selected.StepNo);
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
        }

        private void UpdateRoiStatus()
        {
            if (_referenceImage == null)
            {
                lblRoiStatus.Text = "请加载本地参考图，然后选择孔位并在图中单击标记中心点。";
                return;
            }
            lblRoiStatus.Text = _editingRoi.IsConfigured
                ? string.Format("原图 {0}×{1}；标记{2}：中心({3},{4})；当前孔位向外扩散{5}px。", _referenceImage.Width, _referenceImage.Height,
                    GetCurrentMarkerNumber(), _editingRoi.X + _editingRoi.Width / 2, _editingRoi.Y + _editingRoi.Height / 2,
                    Convert.ToInt32(numRoiRadius.Value))
                : string.Format("原图 {0}×{1}；选择左侧孔位后在图中单击放置顺序标记。", _referenceImage.Width, _referenceImage.Height);
        }

    }
}
