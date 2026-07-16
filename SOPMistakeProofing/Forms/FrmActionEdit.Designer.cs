namespace SOPMistakeProofing.Forms
{
    partial class FrmActionEdit
    {
        private System.ComponentModel.IContainer components = null;
        private System.Windows.Forms.Panel panelToolbar;
        private System.Windows.Forms.Button btnNew;
        private System.Windows.Forms.Button btnDelete;
        private System.Windows.Forms.Button btnMoveUp;
        private System.Windows.Forms.Button btnMoveDown;
        private System.Windows.Forms.Button btnSaveClose;
        private System.Windows.Forms.Button btnClose;
        private System.Windows.Forms.SplitContainer splitContainerMain;
        private System.Windows.Forms.GroupBox groupBoxList;
        private System.Windows.Forms.DataGridView dgvActions;
        private System.Windows.Forms.DataGridViewTextBoxColumn colStepNo;
        private System.Windows.Forms.DataGridViewTextBoxColumn colActionName;
        private System.Windows.Forms.DataGridViewTextBoxColumn colActionType;
        private System.Windows.Forms.DataGridViewTextBoxColumn colDevice;
        private System.Windows.Forms.DataGridViewTextBoxColumn colTriggerCondition;
        private System.Windows.Forms.DataGridViewCheckBoxColumn colEnabled;
        private System.Windows.Forms.GroupBox groupBoxEditor;
        private System.Windows.Forms.TableLayoutPanel editorLayout;
        private System.Windows.Forms.Label lblStepNoTitle;
        private System.Windows.Forms.Label lblActionNameTitle;
        private System.Windows.Forms.Label lblActionTypeTitle;
        private System.Windows.Forms.Label lblDeviceTitle;
        private System.Windows.Forms.Label lblTriggerTitle;
        private System.Windows.Forms.Label lblTimeoutTitle;
        private System.Windows.Forms.Label lblEnabledTitle;
        private System.Windows.Forms.Label lblDescriptionTitle;
        private System.Windows.Forms.TextBox txtStepNo;
        private System.Windows.Forms.TextBox txtActionName;
        private System.Windows.Forms.ComboBox cboActionType;
        private System.Windows.Forms.TextBox txtDevice;
        private System.Windows.Forms.TextBox txtTrigger;
        private System.Windows.Forms.NumericUpDown numTimeout;
        private System.Windows.Forms.CheckBox chkEnabled;
        private System.Windows.Forms.TextBox txtDescription;
        private System.Windows.Forms.Panel panelEditorButtons;
        private System.Windows.Forms.Button btnReset;
        private System.Windows.Forms.Button btnApply;
        private System.Windows.Forms.Panel panelFooter;
        private System.Windows.Forms.Label lblSummary;

        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        private void InitializeComponent()
        {
            this.panelToolbar = new System.Windows.Forms.Panel();
            this.btnClose = new System.Windows.Forms.Button();
            this.btnSaveClose = new System.Windows.Forms.Button();
            this.btnMoveDown = new System.Windows.Forms.Button();
            this.btnMoveUp = new System.Windows.Forms.Button();
            this.btnDelete = new System.Windows.Forms.Button();
            this.btnNew = new System.Windows.Forms.Button();
            this.splitContainerMain = new System.Windows.Forms.SplitContainer();
            this.groupBoxList = new System.Windows.Forms.GroupBox();
            this.dgvActions = new System.Windows.Forms.DataGridView();
            this.colStepNo = new System.Windows.Forms.DataGridViewTextBoxColumn();
            this.colActionName = new System.Windows.Forms.DataGridViewTextBoxColumn();
            this.colActionType = new System.Windows.Forms.DataGridViewTextBoxColumn();
            this.colDevice = new System.Windows.Forms.DataGridViewTextBoxColumn();
            this.colTriggerCondition = new System.Windows.Forms.DataGridViewTextBoxColumn();
            this.colEnabled = new System.Windows.Forms.DataGridViewCheckBoxColumn();
            this.groupBoxEditor = new System.Windows.Forms.GroupBox();
            this.editorLayout = new System.Windows.Forms.TableLayoutPanel();
            this.lblStepNoTitle = new System.Windows.Forms.Label();
            this.lblActionNameTitle = new System.Windows.Forms.Label();
            this.lblActionTypeTitle = new System.Windows.Forms.Label();
            this.lblDeviceTitle = new System.Windows.Forms.Label();
            this.lblTriggerTitle = new System.Windows.Forms.Label();
            this.lblTimeoutTitle = new System.Windows.Forms.Label();
            this.lblEnabledTitle = new System.Windows.Forms.Label();
            this.lblDescriptionTitle = new System.Windows.Forms.Label();
            this.txtStepNo = new System.Windows.Forms.TextBox();
            this.txtActionName = new System.Windows.Forms.TextBox();
            this.cboActionType = new System.Windows.Forms.ComboBox();
            this.txtDevice = new System.Windows.Forms.TextBox();
            this.txtTrigger = new System.Windows.Forms.TextBox();
            this.numTimeout = new System.Windows.Forms.NumericUpDown();
            this.chkEnabled = new System.Windows.Forms.CheckBox();
            this.txtDescription = new System.Windows.Forms.TextBox();
            this.panelEditorButtons = new System.Windows.Forms.Panel();
            this.btnReset = new System.Windows.Forms.Button();
            this.btnApply = new System.Windows.Forms.Button();
            this.panelFooter = new System.Windows.Forms.Panel();
            this.lblSummary = new System.Windows.Forms.Label();
            this.panelToolbar.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.splitContainerMain)).BeginInit();
            this.splitContainerMain.Panel1.SuspendLayout();
            this.splitContainerMain.Panel2.SuspendLayout();
            this.splitContainerMain.SuspendLayout();
            this.groupBoxList.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.dgvActions)).BeginInit();
            this.groupBoxEditor.SuspendLayout();
            this.editorLayout.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.numTimeout)).BeginInit();
            this.panelEditorButtons.SuspendLayout();
            this.panelFooter.SuspendLayout();
            this.SuspendLayout();
            // 
            // panelToolbar
            // 
            this.panelToolbar.Controls.Add(this.btnClose);
            this.panelToolbar.Controls.Add(this.btnSaveClose);
            this.panelToolbar.Controls.Add(this.btnMoveDown);
            this.panelToolbar.Controls.Add(this.btnMoveUp);
            this.panelToolbar.Controls.Add(this.btnDelete);
            this.panelToolbar.Controls.Add(this.btnNew);
            this.panelToolbar.Dock = System.Windows.Forms.DockStyle.Top;
            this.panelToolbar.Location = new System.Drawing.Point(0, 0);
            this.panelToolbar.Name = "panelToolbar";
            this.panelToolbar.Padding = new System.Windows.Forms.Padding(12, 10, 12, 10);
            this.panelToolbar.Size = new System.Drawing.Size(1084, 56);
            this.panelToolbar.TabIndex = 0;
            // 
            // btnClose
            // 
            this.btnClose.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
            this.btnClose.DialogResult = System.Windows.Forms.DialogResult.Cancel;
            this.btnClose.Location = new System.Drawing.Point(977, 12);
            this.btnClose.Name = "btnClose";
            this.btnClose.Size = new System.Drawing.Size(95, 32);
            this.btnClose.TabIndex = 5;
            this.btnClose.Text = "关闭";
            this.btnClose.UseVisualStyleBackColor = true;
            // 
            // btnSaveClose
            // 
            this.btnSaveClose.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
            this.btnSaveClose.Location = new System.Drawing.Point(876, 12);
            this.btnSaveClose.Name = "btnSaveClose";
            this.btnSaveClose.Size = new System.Drawing.Size(95, 32);
            this.btnSaveClose.TabIndex = 4;
            this.btnSaveClose.Text = "保存并关闭";
            this.btnSaveClose.UseVisualStyleBackColor = true;
            // 
            // btnMoveDown
            // 
            this.btnMoveDown.Location = new System.Drawing.Point(321, 12);
            this.btnMoveDown.Name = "btnMoveDown";
            this.btnMoveDown.Size = new System.Drawing.Size(95, 32);
            this.btnMoveDown.TabIndex = 3;
            this.btnMoveDown.Text = "下移步骤";
            this.btnMoveDown.UseVisualStyleBackColor = true;
            // 
            // btnMoveUp
            // 
            this.btnMoveUp.Location = new System.Drawing.Point(220, 12);
            this.btnMoveUp.Name = "btnMoveUp";
            this.btnMoveUp.Size = new System.Drawing.Size(95, 32);
            this.btnMoveUp.TabIndex = 2;
            this.btnMoveUp.Text = "上移步骤";
            this.btnMoveUp.UseVisualStyleBackColor = true;
            // 
            // btnDelete
            // 
            this.btnDelete.Location = new System.Drawing.Point(119, 12);
            this.btnDelete.Name = "btnDelete";
            this.btnDelete.Size = new System.Drawing.Size(95, 32);
            this.btnDelete.TabIndex = 1;
            this.btnDelete.Text = "删除行为";
            this.btnDelete.UseVisualStyleBackColor = true;
            // 
            // btnNew
            // 
            this.btnNew.Location = new System.Drawing.Point(18, 12);
            this.btnNew.Name = "btnNew";
            this.btnNew.Size = new System.Drawing.Size(95, 32);
            this.btnNew.TabIndex = 0;
            this.btnNew.Text = "新增行为";
            this.btnNew.UseVisualStyleBackColor = true;
            // 
            // splitContainerMain
            // 
            this.splitContainerMain.Dock = System.Windows.Forms.DockStyle.Fill;
            this.splitContainerMain.Location = new System.Drawing.Point(0, 56);
            this.splitContainerMain.Name = "splitContainerMain";
            // 
            // splitContainerMain.Panel1
            // 
            this.splitContainerMain.Panel1.Controls.Add(this.groupBoxList);
            // 
            // splitContainerMain.Panel2
            // 
            this.splitContainerMain.Panel2.Controls.Add(this.groupBoxEditor);
            this.splitContainerMain.Size = new System.Drawing.Size(1084, 565);
            this.splitContainerMain.SplitterDistance = 593;
            this.splitContainerMain.TabIndex = 1;
            // 
            // groupBoxList
            // 
            this.groupBoxList.Controls.Add(this.dgvActions);
            this.groupBoxList.Dock = System.Windows.Forms.DockStyle.Fill;
            this.groupBoxList.Location = new System.Drawing.Point(0, 0);
            this.groupBoxList.Name = "groupBoxList";
            this.groupBoxList.Padding = new System.Windows.Forms.Padding(10, 12, 10, 10);
            this.groupBoxList.Size = new System.Drawing.Size(593, 565);
            this.groupBoxList.TabIndex = 0;
            this.groupBoxList.TabStop = false;
            this.groupBoxList.Text = "SOP行为列表";
            // 
            // dgvActions
            // 
            this.dgvActions.AllowUserToAddRows = false;
            this.dgvActions.AllowUserToDeleteRows = false;
            this.dgvActions.AllowUserToResizeRows = false;
            this.dgvActions.AutoSizeColumnsMode = System.Windows.Forms.DataGridViewAutoSizeColumnsMode.Fill;
            this.dgvActions.BackgroundColor = System.Drawing.Color.White;
            this.dgvActions.ColumnHeadersHeightSizeMode = System.Windows.Forms.DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            this.dgvActions.Columns.AddRange(new System.Windows.Forms.DataGridViewColumn[] {
            this.colStepNo,
            this.colActionName,
            this.colActionType,
            this.colDevice,
            this.colTriggerCondition,
            this.colEnabled});
            this.dgvActions.Dock = System.Windows.Forms.DockStyle.Fill;
            this.dgvActions.Location = new System.Drawing.Point(10, 28);
            this.dgvActions.MultiSelect = false;
            this.dgvActions.Name = "dgvActions";
            this.dgvActions.ReadOnly = true;
            this.dgvActions.RowHeadersVisible = false;
            this.dgvActions.RowTemplate.Height = 23;
            this.dgvActions.SelectionMode = System.Windows.Forms.DataGridViewSelectionMode.FullRowSelect;
            this.dgvActions.Size = new System.Drawing.Size(573, 527);
            this.dgvActions.TabIndex = 0;
            // 
            // colStepNo
            // 
            this.colStepNo.DataPropertyName = "StepNo";
            this.colStepNo.FillWeight = 60F;
            this.colStepNo.HeaderText = "序号";
            this.colStepNo.Name = "colStepNo";
            this.colStepNo.ReadOnly = true;
            // 
            // colActionName
            // 
            this.colActionName.DataPropertyName = "ActionName";
            this.colActionName.FillWeight = 120F;
            this.colActionName.HeaderText = "行为名称";
            this.colActionName.Name = "colActionName";
            this.colActionName.ReadOnly = true;
            // 
            // colActionType
            // 
            this.colActionType.DataPropertyName = "ActionType";
            this.colActionType.FillWeight = 90F;
            this.colActionType.HeaderText = "行为类型";
            this.colActionType.Name = "colActionType";
            this.colActionType.ReadOnly = true;
            // 
            // colDevice
            // 
            this.colDevice.DataPropertyName = "Device";
            this.colDevice.FillWeight = 90F;
            this.colDevice.HeaderText = "关联设备";
            this.colDevice.Name = "colDevice";
            this.colDevice.ReadOnly = true;
            // 
            // colTriggerCondition
            // 
            this.colTriggerCondition.DataPropertyName = "TriggerCondition";
            this.colTriggerCondition.FillWeight = 120F;
            this.colTriggerCondition.HeaderText = "触发条件";
            this.colTriggerCondition.Name = "colTriggerCondition";
            this.colTriggerCondition.ReadOnly = true;
            // 
            // colEnabled
            // 
            this.colEnabled.DataPropertyName = "Enabled";
            this.colEnabled.FillWeight = 65F;
            this.colEnabled.HeaderText = "启用";
            this.colEnabled.Name = "colEnabled";
            this.colEnabled.ReadOnly = true;
            // 
            // groupBoxEditor
            // 
            this.groupBoxEditor.Controls.Add(this.editorLayout);
            this.groupBoxEditor.Dock = System.Windows.Forms.DockStyle.Fill;
            this.groupBoxEditor.Location = new System.Drawing.Point(0, 0);
            this.groupBoxEditor.Name = "groupBoxEditor";
            this.groupBoxEditor.Padding = new System.Windows.Forms.Padding(10, 12, 10, 10);
            this.groupBoxEditor.Size = new System.Drawing.Size(487, 565);
            this.groupBoxEditor.TabIndex = 0;
            this.groupBoxEditor.TabStop = false;
            this.groupBoxEditor.Text = "行为内容编辑";
            // 
            // editorLayout
            // 
            this.editorLayout.ColumnCount = 2;
            this.editorLayout.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Absolute, 90F));
            this.editorLayout.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.editorLayout.Controls.Add(this.lblStepNoTitle, 0, 0);
            this.editorLayout.Controls.Add(this.lblActionNameTitle, 0, 1);
            this.editorLayout.Controls.Add(this.lblActionTypeTitle, 0, 2);
            this.editorLayout.Controls.Add(this.lblDeviceTitle, 0, 3);
            this.editorLayout.Controls.Add(this.lblTriggerTitle, 0, 4);
            this.editorLayout.Controls.Add(this.lblTimeoutTitle, 0, 5);
            this.editorLayout.Controls.Add(this.lblEnabledTitle, 0, 6);
            this.editorLayout.Controls.Add(this.lblDescriptionTitle, 0, 7);
            this.editorLayout.Controls.Add(this.txtStepNo, 1, 0);
            this.editorLayout.Controls.Add(this.txtActionName, 1, 1);
            this.editorLayout.Controls.Add(this.cboActionType, 1, 2);
            this.editorLayout.Controls.Add(this.txtDevice, 1, 3);
            this.editorLayout.Controls.Add(this.txtTrigger, 1, 4);
            this.editorLayout.Controls.Add(this.numTimeout, 1, 5);
            this.editorLayout.Controls.Add(this.chkEnabled, 1, 6);
            this.editorLayout.Controls.Add(this.txtDescription, 1, 7);
            this.editorLayout.Controls.Add(this.panelEditorButtons, 1, 8);
            this.editorLayout.Dock = System.Windows.Forms.DockStyle.Fill;
            this.editorLayout.Location = new System.Drawing.Point(10, 28);
            this.editorLayout.Name = "editorLayout";
            this.editorLayout.RowCount = 9;
            this.editorLayout.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 38F));
            this.editorLayout.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 46F));
            this.editorLayout.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 46F));
            this.editorLayout.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 46F));
            this.editorLayout.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 46F));
            this.editorLayout.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 46F));
            this.editorLayout.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 42F));
            this.editorLayout.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100F));
            this.editorLayout.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 52F));
            this.editorLayout.Size = new System.Drawing.Size(467, 527);
            this.editorLayout.TabIndex = 0;
            // 
            // lblStepNoTitle
            // 
            this.lblStepNoTitle.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this.lblStepNoTitle.AutoSize = true;
            this.lblStepNoTitle.Location = new System.Drawing.Point(3, 10);
            this.lblStepNoTitle.Name = "lblStepNoTitle";
            this.lblStepNoTitle.Size = new System.Drawing.Size(56, 17);
            this.lblStepNoTitle.TabIndex = 0;
            this.lblStepNoTitle.Text = "步骤序号";
            // 
            // lblActionNameTitle
            // 
            this.lblActionNameTitle.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this.lblActionNameTitle.AutoSize = true;
            this.lblActionNameTitle.Location = new System.Drawing.Point(3, 52);
            this.lblActionNameTitle.Name = "lblActionNameTitle";
            this.lblActionNameTitle.Size = new System.Drawing.Size(56, 17);
            this.lblActionNameTitle.TabIndex = 1;
            this.lblActionNameTitle.Text = "行为名称";
            // 
            // lblActionTypeTitle
            // 
            this.lblActionTypeTitle.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this.lblActionTypeTitle.AutoSize = true;
            this.lblActionTypeTitle.Location = new System.Drawing.Point(3, 98);
            this.lblActionTypeTitle.Name = "lblActionTypeTitle";
            this.lblActionTypeTitle.Size = new System.Drawing.Size(56, 17);
            this.lblActionTypeTitle.TabIndex = 2;
            this.lblActionTypeTitle.Text = "行为类型";
            // 
            // lblDeviceTitle
            // 
            this.lblDeviceTitle.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this.lblDeviceTitle.AutoSize = true;
            this.lblDeviceTitle.Location = new System.Drawing.Point(3, 144);
            this.lblDeviceTitle.Name = "lblDeviceTitle";
            this.lblDeviceTitle.Size = new System.Drawing.Size(56, 17);
            this.lblDeviceTitle.TabIndex = 3;
            this.lblDeviceTitle.Text = "关联设备";
            // 
            // lblTriggerTitle
            // 
            this.lblTriggerTitle.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this.lblTriggerTitle.AutoSize = true;
            this.lblTriggerTitle.Location = new System.Drawing.Point(3, 190);
            this.lblTriggerTitle.Name = "lblTriggerTitle";
            this.lblTriggerTitle.Size = new System.Drawing.Size(56, 17);
            this.lblTriggerTitle.TabIndex = 4;
            this.lblTriggerTitle.Text = "触发条件";
            // 
            // lblTimeoutTitle
            // 
            this.lblTimeoutTitle.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this.lblTimeoutTitle.AutoSize = true;
            this.lblTimeoutTitle.Location = new System.Drawing.Point(3, 236);
            this.lblTimeoutTitle.Name = "lblTimeoutTitle";
            this.lblTimeoutTitle.Size = new System.Drawing.Size(56, 17);
            this.lblTimeoutTitle.TabIndex = 5;
            this.lblTimeoutTitle.Text = "超时时间";
            // 
            // lblEnabledTitle
            // 
            this.lblEnabledTitle.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this.lblEnabledTitle.AutoSize = true;
            this.lblEnabledTitle.Location = new System.Drawing.Point(3, 280);
            this.lblEnabledTitle.Name = "lblEnabledTitle";
            this.lblEnabledTitle.Size = new System.Drawing.Size(56, 17);
            this.lblEnabledTitle.TabIndex = 6;
            this.lblEnabledTitle.Text = "是否启用";
            // 
            // lblDescriptionTitle
            // 
            this.lblDescriptionTitle.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this.lblDescriptionTitle.AutoSize = true;
            this.lblDescriptionTitle.Location = new System.Drawing.Point(3, 384);
            this.lblDescriptionTitle.Name = "lblDescriptionTitle";
            this.lblDescriptionTitle.Size = new System.Drawing.Size(56, 17);
            this.lblDescriptionTitle.TabIndex = 7;
            this.lblDescriptionTitle.Text = "操作说明";
            // 
            // txtStepNo
            // 
            this.txtStepNo.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right)));
            this.txtStepNo.Location = new System.Drawing.Point(93, 7);
            this.txtStepNo.Name = "txtStepNo";
            this.txtStepNo.ReadOnly = true;
            this.txtStepNo.Size = new System.Drawing.Size(371, 23);
            this.txtStepNo.TabIndex = 8;
            // 
            // txtActionName
            // 
            this.txtActionName.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right)));
            this.txtActionName.Location = new System.Drawing.Point(93, 49);
            this.txtActionName.Name = "txtActionName";
            this.txtActionName.Size = new System.Drawing.Size(371, 23);
            this.txtActionName.TabIndex = 9;
            // 
            // cboActionType
            // 
            this.cboActionType.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right)));
            this.cboActionType.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.cboActionType.FormattingEnabled = true;
            this.cboActionType.Location = new System.Drawing.Point(93, 97);
            this.cboActionType.Name = "cboActionType";
            this.cboActionType.Size = new System.Drawing.Size(371, 25);
            this.cboActionType.TabIndex = 10;
            // 
            // txtDevice
            // 
            this.txtDevice.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right)));
            this.txtDevice.Location = new System.Drawing.Point(93, 141);
            this.txtDevice.Name = "txtDevice";
            this.txtDevice.Size = new System.Drawing.Size(371, 23);
            this.txtDevice.TabIndex = 11;
            // 
            // txtTrigger
            // 
            this.txtTrigger.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right)));
            this.txtTrigger.Location = new System.Drawing.Point(93, 187);
            this.txtTrigger.Name = "txtTrigger";
            this.txtTrigger.Size = new System.Drawing.Size(371, 23);
            this.txtTrigger.TabIndex = 12;
            // 
            // numTimeout
            // 
            this.numTimeout.Location = new System.Drawing.Point(93, 225);
            this.numTimeout.Maximum = new decimal(new int[] {
            3600,
            0,
            0,
            0});
            this.numTimeout.Name = "numTimeout";
            this.numTimeout.Size = new System.Drawing.Size(120, 23);
            this.numTimeout.TabIndex = 13;
            this.numTimeout.Value = new decimal(new int[] {
            5,
            0,
            0,
            0});
            // 
            // chkEnabled
            // 
            this.chkEnabled.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this.chkEnabled.AutoSize = true;
            this.chkEnabled.Checked = true;
            this.chkEnabled.CheckState = System.Windows.Forms.CheckState.Checked;
            this.chkEnabled.Location = new System.Drawing.Point(93, 278);
            this.chkEnabled.Name = "chkEnabled";
            this.chkEnabled.Size = new System.Drawing.Size(63, 21);
            this.chkEnabled.TabIndex = 14;
            this.chkEnabled.Text = "启用中";
            this.chkEnabled.UseVisualStyleBackColor = true;
            // 
            // txtDescription
            // 
            this.txtDescription.Dock = System.Windows.Forms.DockStyle.Fill;
            this.txtDescription.Location = new System.Drawing.Point(93, 313);
            this.txtDescription.Multiline = true;
            this.txtDescription.Name = "txtDescription";
            this.txtDescription.ScrollBars = System.Windows.Forms.ScrollBars.Vertical;
            this.txtDescription.Size = new System.Drawing.Size(371, 159);
            this.txtDescription.TabIndex = 15;
            // 
            // panelEditorButtons
            // 
            this.panelEditorButtons.Controls.Add(this.btnReset);
            this.panelEditorButtons.Controls.Add(this.btnApply);
            this.panelEditorButtons.Dock = System.Windows.Forms.DockStyle.Fill;
            this.panelEditorButtons.Location = new System.Drawing.Point(93, 478);
            this.panelEditorButtons.Name = "panelEditorButtons";
            this.panelEditorButtons.Size = new System.Drawing.Size(371, 46);
            this.panelEditorButtons.TabIndex = 16;
            // 
            // btnReset
            // 
            this.btnReset.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
            this.btnReset.Location = new System.Drawing.Point(170, 7);
            this.btnReset.Name = "btnReset";
            this.btnReset.Size = new System.Drawing.Size(95, 32);
            this.btnReset.TabIndex = 0;
            this.btnReset.Text = "清空编辑";
            this.btnReset.UseVisualStyleBackColor = true;
            // 
            // btnApply
            // 
            this.btnApply.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
            this.btnApply.Location = new System.Drawing.Point(271, 7);
            this.btnApply.Name = "btnApply";
            this.btnApply.Size = new System.Drawing.Size(95, 32);
            this.btnApply.TabIndex = 1;
            this.btnApply.Text = "保存当前项";
            this.btnApply.UseVisualStyleBackColor = true;
            // 
            // panelFooter
            // 
            this.panelFooter.Controls.Add(this.lblSummary);
            this.panelFooter.Dock = System.Windows.Forms.DockStyle.Bottom;
            this.panelFooter.Location = new System.Drawing.Point(0, 621);
            this.panelFooter.Name = "panelFooter";
            this.panelFooter.Padding = new System.Windows.Forms.Padding(12, 0, 12, 8);
            this.panelFooter.Size = new System.Drawing.Size(1084, 40);
            this.panelFooter.TabIndex = 2;
            // 
            // lblSummary
            // 
            this.lblSummary.AutoSize = true;
            this.lblSummary.Dock = System.Windows.Forms.DockStyle.Left;
            this.lblSummary.Location = new System.Drawing.Point(12, 0);
            this.lblSummary.Name = "lblSummary";
            this.lblSummary.Padding = new System.Windows.Forms.Padding(0, 8, 0, 0);
            this.lblSummary.Size = new System.Drawing.Size(95, 25);
            this.lblSummary.TabIndex = 0;
            this.lblSummary.Text = "共 0 个SOP行为";
            // 
            // FrmActionEdit
            // 
            this.AcceptButton = this.btnApply;
            this.AutoScaleDimensions = new System.Drawing.SizeF(7F, 17F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.CancelButton = this.btnClose;
            this.ClientSize = new System.Drawing.Size(1084, 661);
            this.Controls.Add(this.splitContainerMain);
            this.Controls.Add(this.panelFooter);
            this.Controls.Add(this.panelToolbar);
            this.Font = new System.Drawing.Font("Microsoft YaHei UI", 9F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(134)));
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.MinimumSize = new System.Drawing.Size(1100, 700);
            this.Name = "FrmActionEdit";
            this.StartPosition = System.Windows.Forms.FormStartPosition.CenterParent;
            this.Text = "SOP行为编辑";
            this.panelToolbar.ResumeLayout(false);
            this.splitContainerMain.Panel1.ResumeLayout(false);
            this.splitContainerMain.Panel2.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)(this.splitContainerMain)).EndInit();
            this.splitContainerMain.ResumeLayout(false);
            this.groupBoxList.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)(this.dgvActions)).EndInit();
            this.groupBoxEditor.ResumeLayout(false);
            this.editorLayout.ResumeLayout(false);
            this.editorLayout.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)(this.numTimeout)).EndInit();
            this.panelEditorButtons.ResumeLayout(false);
            this.panelFooter.ResumeLayout(false);
            this.panelFooter.PerformLayout();
            this.ResumeLayout(false);

        }
    }
}
