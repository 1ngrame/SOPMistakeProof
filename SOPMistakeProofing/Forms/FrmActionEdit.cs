using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows.Forms;
using SOPMistakeProofing.Common.Models;
using SOPMistakeProofing.Common.Services;

namespace SOPMistakeProofing.Forms
{
    public partial class FrmActionEdit : Form
    {
        private readonly BindingList<SopActionItem> _actions = new BindingList<SopActionItem>();
        private readonly BindingSource _bindingSource = new BindingSource();
        private readonly string _projectName;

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
            cboActionType.Items.Clear();
            cboActionType.Items.AddRange(new object[]
            {
                "拍照",
                "检测",
                "提示",
                "等待",
                "扫码",
                "数据记录",
                "其他"
            });
            cboActionType.SelectedIndex = 0;

            _bindingSource.DataSource = _actions;
            dgvActions.AutoGenerateColumns = false;
            dgvActions.DataSource = _bindingSource;

            btnNew.Click += BtnNew_Click;
            btnDelete.Click += BtnDelete_Click;
            btnMoveUp.Click += BtnMoveUp_Click;
            btnMoveDown.Click += BtnMoveDown_Click;
            btnApply.Click += BtnApply_Click;
            btnReset.Click += BtnReset_Click;
            btnSaveClose.Click += BtnSaveClose_Click;
            btnClose.Click += BtnClose_Click;
            dgvActions.SelectionChanged += DgvActions_SelectionChanged;

            LoadActionsFromStorage();
            RefreshSummary();
            ResetEditorForNewItem();
            UpdateButtonState();
        }

        private void BtnNew_Click(object sender, EventArgs e)
        {
            ResetEditorForNewItem();
        }

        private void BtnDelete_Click(object sender, EventArgs e)
        {
            var selectedIndex = GetSelectedIndex();
            if (selectedIndex < 0)
            {
                MessageBox.Show(this, "请先选择要删除的SOP行为。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            if (MessageBox.Show(this, "确认删除当前选中的SOP行为吗？", "删除确认", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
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

        private void BtnSaveClose_Click(object sender, EventArgs e)
        {
            if (!CommitPendingEditor(false))
            {
                return;
            }

            if (!SaveActionsToStorage())
            {
                return;
            }

            DialogResult = DialogResult.OK;
            Close();
        }

        private void BtnClose_Click(object sender, EventArgs e)
        {
            Close();
        }

        private void DgvActions_SelectionChanged(object sender, EventArgs e)
        {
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
                _actions.Add(editorItem);
                NormalizeStepNo();
                SelectRow(_actions.Count - 1);

                if (showMessage)
                {
                    MessageBox.Show(this, "SOP行为已新增。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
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
                _bindingSource.ResetBindings(false);
                SelectRow(selectedIndex);

                if (showMessage)
                {
                    MessageBox.Show(this, "当前SOP行为已更新。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }

            RefreshSummary();
            return true;
        }

        private bool TryBuildActionFromEditor(out SopActionItem item, bool showMessage)
        {
            item = null;

            var actionName = txtActionName.Text.Trim();
            if (string.IsNullOrWhiteSpace(actionName))
            {
                if (showMessage)
                {
                    MessageBox.Show(this, "请输入行为名称。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }

                txtActionName.Focus();
                return false;
            }

            item = new SopActionItem
            {
                ActionName = actionName,
                ActionType = cboActionType.Text,
                Device = txtDevice.Text.Trim(),
                TriggerCondition = txtTrigger.Text.Trim(),
                TimeoutSeconds = Convert.ToInt32(numTimeout.Value),
                Enabled = chkEnabled.Checked,
                Description = txtDescription.Text.Trim()
            };

            return true;
        }

        private void MoveSelectedAction(int offset)
        {
            var selectedIndex = GetSelectedIndex();
            if (selectedIndex < 0)
            {
                MessageBox.Show(this, "请先选择要调整顺序的SOP行为。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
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
            var enabledCount = _actions.Count(item => item.Enabled);
            lblSummary.Text = string.Format("共 {0} 个SOP行为，已启用 {1} 个", _actions.Count, enabledCount);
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
                    parameters.SopActions = ActionItems.Select(item => item.Clone()).ToList();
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
            cboActionType.SelectedItem = cboActionType.Items.Contains(action.ActionType) ? action.ActionType : "其他";
            txtActionName.Text = action.ActionName;
            txtDevice.Text = action.Device;
            txtTrigger.Text = action.TriggerCondition;
            numTimeout.Value = Math.Max(numTimeout.Minimum, Math.Min(numTimeout.Maximum, action.TimeoutSeconds));
            chkEnabled.Checked = action.Enabled;
            txtDescription.Text = action.Description;
        }

        private void ResetEditorForNewItem()
        {
            dgvActions.ClearSelection();
            dgvActions.CurrentCell = null;
            txtStepNo.Text = (_actions.Count + 1).ToString();
            txtActionName.Clear();
            cboActionType.SelectedIndex = 0;
            txtDevice.Clear();
            txtTrigger.Clear();
            numTimeout.Value = 5;
            chkEnabled.Checked = true;
            txtDescription.Clear();
            txtActionName.Focus();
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
            return string.IsNullOrWhiteSpace(txtActionName.Text)
                   && string.IsNullOrWhiteSpace(txtDevice.Text)
                   && string.IsNullOrWhiteSpace(txtTrigger.Text)
                   && string.IsNullOrWhiteSpace(txtDescription.Text);
        }
    }
}
