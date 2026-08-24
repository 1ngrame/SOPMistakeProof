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
        private System.Windows.Forms.Button btnClearAll;
        private System.Windows.Forms.Button btnSave;
        private System.Windows.Forms.SplitContainer splitContainerMain;
        private System.Windows.Forms.GroupBox groupBoxList;
        private System.Windows.Forms.DataGridView dgvActions;
        private System.Windows.Forms.DataGridViewTextBoxColumn colStepNo;
        private System.Windows.Forms.DataGridViewTextBoxColumn colLaneId;
        private System.Windows.Forms.DataGridViewTextBoxColumn colLaneOrder;
        private System.Windows.Forms.DataGridViewTextBoxColumn colActionName;
        private System.Windows.Forms.DataGridViewTextBoxColumn colActionType;
        private System.Windows.Forms.DataGridViewTextBoxColumn colDevice;
        private System.Windows.Forms.DataGridViewTextBoxColumn colTriggerCondition;
        private System.Windows.Forms.DataGridViewCheckBoxColumn colEnabled;
        private System.Windows.Forms.DataGridViewTextBoxColumn colRoiStatus;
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
        private System.Windows.Forms.FlowLayoutPanel roiToolbar;
        private System.Windows.Forms.Button btnLoadRoiImage;
        private System.Windows.Forms.Button btnClearRoi;
        private System.Windows.Forms.Button btnDefineReferenceCorners;
        private System.Windows.Forms.Button btnClearReferenceCorners;
        private System.Windows.Forms.Label lblRoiCamera;
        private System.Windows.Forms.ComboBox cmbRoiCamera;
        private System.Windows.Forms.Label lblLane;
        private System.Windows.Forms.ComboBox cmbLane;
        private System.Windows.Forms.Label lblHoleName;
        private System.Windows.Forms.TextBox txtHoleName;
        private System.Windows.Forms.Label lblAngleMin;
        private System.Windows.Forms.NumericUpDown numAngleMin;
        private System.Windows.Forms.Label lblAngleMax;
        private System.Windows.Forms.NumericUpDown numAngleMax;
        private System.Windows.Forms.Label lblMinStay;
        private System.Windows.Forms.NumericUpDown numMinStay;
        private System.Windows.Forms.PictureBox picRoiImage;
        private System.Windows.Forms.Label lblRoiStatus;
        private System.Windows.Forms.Label lblRoiX;
        private System.Windows.Forms.NumericUpDown numRoiX;
        private System.Windows.Forms.Label lblRoiY;
        private System.Windows.Forms.NumericUpDown numRoiY;
        private System.Windows.Forms.Label lblRoiWidth;
        private System.Windows.Forms.NumericUpDown numRoiWidth;
        private System.Windows.Forms.Label lblRoiHeight;
        private System.Windows.Forms.NumericUpDown numRoiHeight;
        private System.Windows.Forms.Label lblRoiRadius;
        private System.Windows.Forms.NumericUpDown numRoiRadius;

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
            System.Windows.Forms.DataGridViewCellStyle dataGridViewCellStyle1 = new System.Windows.Forms.DataGridViewCellStyle();
            System.Windows.Forms.DataGridViewCellStyle dataGridViewCellStyle2 = new System.Windows.Forms.DataGridViewCellStyle();
            panelToolbar = new System.Windows.Forms.Panel();
            btnSave = new System.Windows.Forms.Button();
            btnClearAll = new System.Windows.Forms.Button();
            btnMoveDown = new System.Windows.Forms.Button();
            btnMoveUp = new System.Windows.Forms.Button();
            btnDelete = new System.Windows.Forms.Button();
            btnNew = new System.Windows.Forms.Button();
            splitContainerMain = new System.Windows.Forms.SplitContainer();
            groupBoxList = new System.Windows.Forms.GroupBox();
            dgvActions = new System.Windows.Forms.DataGridView();
            colStepNo = new System.Windows.Forms.DataGridViewTextBoxColumn();
            colLaneId = new System.Windows.Forms.DataGridViewTextBoxColumn();
            colLaneOrder = new System.Windows.Forms.DataGridViewTextBoxColumn();
            colActionName = new System.Windows.Forms.DataGridViewTextBoxColumn();
            colActionType = new System.Windows.Forms.DataGridViewTextBoxColumn();
            colDevice = new System.Windows.Forms.DataGridViewTextBoxColumn();
            colTriggerCondition = new System.Windows.Forms.DataGridViewTextBoxColumn();
            colEnabled = new System.Windows.Forms.DataGridViewCheckBoxColumn();
            colRoiStatus = new System.Windows.Forms.DataGridViewTextBoxColumn();
            picRoiImage = new System.Windows.Forms.PictureBox();
            lblRoiStatus = new System.Windows.Forms.Label();
            roiToolbar = new System.Windows.Forms.FlowLayoutPanel();
            btnLoadRoiImage = new System.Windows.Forms.Button();
            btnClearRoi = new System.Windows.Forms.Button();
            btnDefineReferenceCorners = new System.Windows.Forms.Button();
            btnClearReferenceCorners = new System.Windows.Forms.Button();
            lblRoiCamera = new System.Windows.Forms.Label();
            cmbRoiCamera = new System.Windows.Forms.ComboBox();
            lblLane = new System.Windows.Forms.Label();
            cmbLane = new System.Windows.Forms.ComboBox();
            lblHoleName = new System.Windows.Forms.Label();
            txtHoleName = new System.Windows.Forms.TextBox();
            lblAngleMin = new System.Windows.Forms.Label();
            numAngleMin = new System.Windows.Forms.NumericUpDown();
            lblAngleMax = new System.Windows.Forms.Label();
            numAngleMax = new System.Windows.Forms.NumericUpDown();
            lblMinStay = new System.Windows.Forms.Label();
            numMinStay = new System.Windows.Forms.NumericUpDown();
            lblRoiRadius = new System.Windows.Forms.Label();
            numRoiRadius = new System.Windows.Forms.NumericUpDown();
            lblRoiX = new System.Windows.Forms.Label();
            numRoiX = new System.Windows.Forms.NumericUpDown();
            lblRoiY = new System.Windows.Forms.Label();
            numRoiY = new System.Windows.Forms.NumericUpDown();
            lblRoiWidth = new System.Windows.Forms.Label();
            numRoiWidth = new System.Windows.Forms.NumericUpDown();
            lblRoiHeight = new System.Windows.Forms.Label();
            numRoiHeight = new System.Windows.Forms.NumericUpDown();
            btnApply = new System.Windows.Forms.Button();
            groupBoxEditor = new System.Windows.Forms.GroupBox();
            editorLayout = new System.Windows.Forms.TableLayoutPanel();
            lblStepNoTitle = new System.Windows.Forms.Label();
            lblActionNameTitle = new System.Windows.Forms.Label();
            lblActionTypeTitle = new System.Windows.Forms.Label();
            lblDeviceTitle = new System.Windows.Forms.Label();
            lblTriggerTitle = new System.Windows.Forms.Label();
            lblTimeoutTitle = new System.Windows.Forms.Label();
            lblEnabledTitle = new System.Windows.Forms.Label();
            lblDescriptionTitle = new System.Windows.Forms.Label();
            txtStepNo = new System.Windows.Forms.TextBox();
            txtActionName = new System.Windows.Forms.TextBox();
            cboActionType = new System.Windows.Forms.ComboBox();
            txtDevice = new System.Windows.Forms.TextBox();
            txtTrigger = new System.Windows.Forms.TextBox();
            numTimeout = new System.Windows.Forms.NumericUpDown();
            chkEnabled = new System.Windows.Forms.CheckBox();
            txtDescription = new System.Windows.Forms.TextBox();
            panelEditorButtons = new System.Windows.Forms.Panel();
            btnReset = new System.Windows.Forms.Button();
            panelFooter = new System.Windows.Forms.Panel();
            lblSummary = new System.Windows.Forms.Label();
            panelToolbar.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)splitContainerMain).BeginInit();
            splitContainerMain.Panel1.SuspendLayout();
            splitContainerMain.Panel2.SuspendLayout();
            splitContainerMain.SuspendLayout();
            groupBoxList.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)dgvActions).BeginInit();
            ((System.ComponentModel.ISupportInitialize)picRoiImage).BeginInit();
            roiToolbar.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)numAngleMin).BeginInit();
            ((System.ComponentModel.ISupportInitialize)numAngleMax).BeginInit();
            ((System.ComponentModel.ISupportInitialize)numMinStay).BeginInit();
            ((System.ComponentModel.ISupportInitialize)numRoiRadius).BeginInit();
            ((System.ComponentModel.ISupportInitialize)numRoiX).BeginInit();
            ((System.ComponentModel.ISupportInitialize)numRoiY).BeginInit();
            ((System.ComponentModel.ISupportInitialize)numRoiWidth).BeginInit();
            ((System.ComponentModel.ISupportInitialize)numRoiHeight).BeginInit();
            groupBoxEditor.SuspendLayout();
            editorLayout.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)numTimeout).BeginInit();
            panelEditorButtons.SuspendLayout();
            panelFooter.SuspendLayout();
            SuspendLayout();
            // 
            // panelToolbar
            // 
            panelToolbar.BackColor = System.Drawing.Color.FromArgb(14, 37, 51);
            panelToolbar.Controls.Add(btnSave);
            panelToolbar.Controls.Add(btnClearAll);
            panelToolbar.Controls.Add(btnMoveDown);
            panelToolbar.Controls.Add(btnMoveUp);
            panelToolbar.Controls.Add(btnDelete);
            panelToolbar.Controls.Add(btnNew);
            panelToolbar.Dock = System.Windows.Forms.DockStyle.Top;
            panelToolbar.Location = new System.Drawing.Point(0, 0);
            panelToolbar.Name = "panelToolbar";
            panelToolbar.Padding = new System.Windows.Forms.Padding(12, 10, 12, 10);
            panelToolbar.Size = new System.Drawing.Size(1298, 56);
            panelToolbar.TabIndex = 0;
            // 
            // btnSave
            // 
            btnSave.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right;
            btnSave.BackColor = System.Drawing.Color.FromArgb(31, 122, 89);
            btnSave.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            btnSave.Location = new System.Drawing.Point(636, 12);
            btnSave.Name = "btnSave";
            btnSave.Size = new System.Drawing.Size(95, 32);
            btnSave.TabIndex = 5;
            btnSave.Text = "保存";
            btnSave.UseVisualStyleBackColor = false;
            btnSave.Click += BtnSave_Click;
            // 
            // btnClearAll
            // 
            btnClearAll.BackColor = System.Drawing.Color.FromArgb(151, 57, 62);
            btnClearAll.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            btnClearAll.Location = new System.Drawing.Point(422, 12);
            btnClearAll.Name = "btnClearAll";
            btnClearAll.Size = new System.Drawing.Size(120, 32);
            btnClearAll.TabIndex = 4;
            btnClearAll.Text = "清除所有孔位";
            btnClearAll.UseVisualStyleBackColor = false;
            btnClearAll.Click += BtnClearAll_Click;
            // 
            // btnMoveDown
            // 
            btnMoveDown.BackColor = System.Drawing.Color.FromArgb(25, 47, 61);
            btnMoveDown.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            btnMoveDown.Location = new System.Drawing.Point(321, 12);
            btnMoveDown.Name = "btnMoveDown";
            btnMoveDown.Size = new System.Drawing.Size(95, 32);
            btnMoveDown.TabIndex = 3;
            btnMoveDown.Text = "映射号下移";
            btnMoveDown.UseVisualStyleBackColor = false;
            btnMoveDown.Click += BtnMoveDown_Click;
            // 
            // btnMoveUp
            // 
            btnMoveUp.BackColor = System.Drawing.Color.FromArgb(25, 47, 61);
            btnMoveUp.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            btnMoveUp.Location = new System.Drawing.Point(220, 12);
            btnMoveUp.Name = "btnMoveUp";
            btnMoveUp.Size = new System.Drawing.Size(95, 32);
            btnMoveUp.TabIndex = 2;
            btnMoveUp.Text = "映射号上移";
            btnMoveUp.UseVisualStyleBackColor = false;
            btnMoveUp.Click += BtnMoveUp_Click;
            // 
            // btnDelete
            // 
            btnDelete.BackColor = System.Drawing.Color.FromArgb(151, 57, 62);
            btnDelete.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            btnDelete.Location = new System.Drawing.Point(119, 12);
            btnDelete.Name = "btnDelete";
            btnDelete.Size = new System.Drawing.Size(95, 32);
            btnDelete.TabIndex = 1;
            btnDelete.Text = "删除孔位";
            btnDelete.UseVisualStyleBackColor = false;
            btnDelete.Click += BtnDelete_Click;
            // 
            // btnNew
            // 
            btnNew.BackColor = System.Drawing.Color.FromArgb(35, 106, 140);
            btnNew.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            btnNew.Location = new System.Drawing.Point(18, 12);
            btnNew.Name = "btnNew";
            btnNew.Size = new System.Drawing.Size(95, 32);
            btnNew.TabIndex = 0;
            btnNew.Text = "新增孔位(A)";
            btnNew.UseVisualStyleBackColor = false;
            btnNew.Click += BtnNew_Click;
            // 
            // splitContainerMain
            // 
            splitContainerMain.BackColor = System.Drawing.Color.FromArgb(10, 22, 31);
            splitContainerMain.Dock = System.Windows.Forms.DockStyle.Fill;
            splitContainerMain.Location = new System.Drawing.Point(0, 56);
            splitContainerMain.Name = "splitContainerMain";
            // 
            // splitContainerMain.Panel1
            // 
            splitContainerMain.Panel1.Controls.Add(groupBoxList);
            // 
            // splitContainerMain.Panel2
            // 
            splitContainerMain.Panel2.Controls.Add(picRoiImage);
            splitContainerMain.Panel2.Controls.Add(lblRoiStatus);
            splitContainerMain.Panel2.Controls.Add(roiToolbar);
            splitContainerMain.Size = new System.Drawing.Size(1298, 659);
            splitContainerMain.SplitterDistance = 710;
            splitContainerMain.TabIndex = 1;
            // 
            // groupBoxList
            // 
            groupBoxList.BackColor = System.Drawing.Color.FromArgb(18, 32, 43);
            groupBoxList.Controls.Add(dgvActions);
            groupBoxList.Dock = System.Windows.Forms.DockStyle.Fill;
            groupBoxList.ForeColor = System.Drawing.Color.FromArgb(225, 235, 242);
            groupBoxList.Location = new System.Drawing.Point(0, 0);
            groupBoxList.Name = "groupBoxList";
            groupBoxList.Padding = new System.Windows.Forms.Padding(10, 12, 10, 10);
            groupBoxList.Size = new System.Drawing.Size(710, 659);
            groupBoxList.TabIndex = 0;
            groupBoxList.TabStop = false;
            groupBoxList.Text = "AIDT孔位映射";
            // 
            // dgvActions
            // 
            dgvActions.AllowUserToAddRows = false;
            dgvActions.AllowUserToDeleteRows = false;
            dgvActions.AllowUserToResizeRows = false;
            dgvActions.AutoSizeColumnsMode = System.Windows.Forms.DataGridViewAutoSizeColumnsMode.Fill;
            dgvActions.BackgroundColor = System.Drawing.Color.FromArgb(12, 24, 33);
            dataGridViewCellStyle1.BackColor = System.Drawing.Color.FromArgb(27, 43, 56);
            dataGridViewCellStyle1.Font = new System.Drawing.Font("Microsoft YaHei UI", 9F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, 134);
            dataGridViewCellStyle1.ForeColor = System.Drawing.Color.FromArgb(225, 235, 242);
            dgvActions.ColumnHeadersDefaultCellStyle = dataGridViewCellStyle1;
            dgvActions.ColumnHeadersHeightSizeMode = System.Windows.Forms.DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            dgvActions.Columns.AddRange(new System.Windows.Forms.DataGridViewColumn[] { colStepNo, colLaneId, colLaneOrder, colActionName, colActionType, colDevice, colTriggerCondition, colEnabled, colRoiStatus });
            dataGridViewCellStyle2.Alignment = System.Windows.Forms.DataGridViewContentAlignment.MiddleLeft;
            dataGridViewCellStyle2.BackColor = System.Drawing.Color.FromArgb(18, 32, 43);
            dataGridViewCellStyle2.Font = new System.Drawing.Font("Microsoft YaHei UI", 9F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, 134);
            dataGridViewCellStyle2.ForeColor = System.Drawing.Color.FromArgb(225, 235, 242);
            dataGridViewCellStyle2.SelectionBackColor = System.Drawing.Color.FromArgb(35, 92, 119);
            dataGridViewCellStyle2.SelectionForeColor = System.Drawing.Color.White;
            dataGridViewCellStyle2.WrapMode = System.Windows.Forms.DataGridViewTriState.False;
            dgvActions.DefaultCellStyle = dataGridViewCellStyle2;
            dgvActions.Dock = System.Windows.Forms.DockStyle.Fill;
            dgvActions.EnableHeadersVisualStyles = false;
            dgvActions.GridColor = System.Drawing.Color.FromArgb(45, 64, 77);
            dgvActions.Location = new System.Drawing.Point(10, 28);
            dgvActions.MultiSelect = false;
            dgvActions.Name = "dgvActions";
            dgvActions.ReadOnly = true;
            dgvActions.RowHeadersVisible = false;
            dgvActions.RowTemplate.Height = 23;
            dgvActions.SelectionMode = System.Windows.Forms.DataGridViewSelectionMode.FullRowSelect;
            dgvActions.Size = new System.Drawing.Size(690, 621);
            dgvActions.TabIndex = 0;
            dgvActions.SelectionChanged += DgvActions_SelectionChanged;
            // 
            // colStepNo
            // 
            colStepNo.DataPropertyName = "StepNo";
            colStepNo.FillWeight = 60F;
            colStepNo.HeaderText = "序号";
            colStepNo.Name = "colStepNo";
            colStepNo.ReadOnly = true;
            // 
            // colLaneId
            // 
            colLaneId.DataPropertyName = "LaneId";
            colLaneId.FillWeight = 55F;
            colLaneId.HeaderText = "通路";
            colLaneId.Name = "colLaneId";
            colLaneId.ReadOnly = true;
            // 
            // colLaneOrder
            // 
            colLaneOrder.DataPropertyName = "LaneOrder";
            colLaneOrder.FillWeight = 65F;
            colLaneOrder.HeaderText = "AIDT映射序号";
            colLaneOrder.Name = "colLaneOrder";
            colLaneOrder.ReadOnly = true;
            // 
            // colActionName
            // 
            colActionName.DataPropertyName = "ActionName";
            colActionName.FillWeight = 120F;
            colActionName.HeaderText = "孔位名称";
            colActionName.Name = "colActionName";
            colActionName.ReadOnly = true;
            // 
            // colActionType
            // 
            colActionType.DataPropertyName = "StayTimeMs";
            colActionType.FillWeight = 90F;
            colActionType.HeaderText = "停留(ms)";
            colActionType.Name = "colActionType";
            colActionType.ReadOnly = true;
            // 
            // colDevice
            // 
            colDevice.DataPropertyName = "RoiRectangleText";
            colDevice.FillWeight = 170F;
            colDevice.HeaderText = "ROI坐标";
            colDevice.Name = "colDevice";
            colDevice.ReadOnly = true;
            // 
            // colTriggerCondition
            // 
            colTriggerCondition.DataPropertyName = "AngleRangeText";
            colTriggerCondition.HeaderText = "允许角度";
            colTriggerCondition.Name = "colTriggerCondition";
            colTriggerCondition.ReadOnly = true;
            // 
            // colEnabled
            // 
            colEnabled.DataPropertyName = "Enabled";
            colEnabled.FillWeight = 65F;
            colEnabled.HeaderText = "启用";
            colEnabled.Name = "colEnabled";
            colEnabled.ReadOnly = true;
            colEnabled.Visible = false;
            // 
            // colRoiStatus
            // 
            colRoiStatus.DataPropertyName = "RoiStatus";
            colRoiStatus.FillWeight = 70F;
            colRoiStatus.HeaderText = "ROI";
            colRoiStatus.Name = "colRoiStatus";
            colRoiStatus.ReadOnly = true;
            // 
            // picRoiImage
            // 
            picRoiImage.BackColor = System.Drawing.Color.FromArgb(28, 31, 36);
            picRoiImage.BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle;
            picRoiImage.Cursor = System.Windows.Forms.Cursors.Cross;
            picRoiImage.Dock = System.Windows.Forms.DockStyle.Fill;
            picRoiImage.Location = new System.Drawing.Point(0, 160);
            picRoiImage.Name = "picRoiImage";
            picRoiImage.Size = new System.Drawing.Size(584, 473);
            picRoiImage.TabIndex = 1;
            picRoiImage.TabStop = false;
            picRoiImage.Paint += PicRoiImage_Paint;
            picRoiImage.MouseDown += PicRoiImage_MouseDown;
            picRoiImage.Resize += PicRoiImage_Resize;
            // 
            // lblRoiStatus
            // 
            lblRoiStatus.Dock = System.Windows.Forms.DockStyle.Bottom;
            lblRoiStatus.Location = new System.Drawing.Point(0, 633);
            lblRoiStatus.Name = "lblRoiStatus";
            lblRoiStatus.Size = new System.Drawing.Size(584, 26);
            lblRoiStatus.TabIndex = 2;
            lblRoiStatus.Text = "选择左侧孔位后，在图中单击放置红色顺序标记；ROI按标记点向外扩散指定像素。";
            lblRoiStatus.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            // 
            // roiToolbar
            // 
            roiToolbar.AutoScroll = true;
            roiToolbar.BackColor = System.Drawing.Color.FromArgb(14, 27, 37);
            roiToolbar.Controls.Add(btnLoadRoiImage);
            roiToolbar.Controls.Add(btnClearRoi);
            roiToolbar.Controls.Add(btnDefineReferenceCorners);
            roiToolbar.Controls.Add(btnClearReferenceCorners);
            roiToolbar.Controls.Add(lblRoiCamera);
            roiToolbar.Controls.Add(cmbRoiCamera);
            roiToolbar.Controls.Add(lblLane);
            roiToolbar.Controls.Add(cmbLane);
            roiToolbar.Controls.Add(lblHoleName);
            roiToolbar.Controls.Add(txtHoleName);
            roiToolbar.Controls.Add(lblAngleMin);
            roiToolbar.Controls.Add(numAngleMin);
            roiToolbar.Controls.Add(lblAngleMax);
            roiToolbar.Controls.Add(numAngleMax);
            roiToolbar.Controls.Add(lblMinStay);
            roiToolbar.Controls.Add(numMinStay);
            roiToolbar.Controls.Add(lblRoiRadius);
            roiToolbar.Controls.Add(numRoiRadius);
            roiToolbar.Dock = System.Windows.Forms.DockStyle.Top;
            roiToolbar.Location = new System.Drawing.Point(0, 0);
            roiToolbar.Name = "roiToolbar";
            roiToolbar.Padding = new System.Windows.Forms.Padding(3);
            roiToolbar.Size = new System.Drawing.Size(584, 160);
            roiToolbar.TabIndex = 0;
            // 
            // btnLoadRoiImage
            // 
            btnLoadRoiImage.BackColor = System.Drawing.Color.FromArgb(25, 47, 61);
            btnLoadRoiImage.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            btnLoadRoiImage.Location = new System.Drawing.Point(6, 6);
            btnLoadRoiImage.Name = "btnLoadRoiImage";
            btnLoadRoiImage.Size = new System.Drawing.Size(108, 30);
            btnLoadRoiImage.TabIndex = 0;
            btnLoadRoiImage.Text = "加载参考图";
            btnLoadRoiImage.UseVisualStyleBackColor = false;
            btnLoadRoiImage.Click += BtnLoadRoiImage_Click;
            // 
            // btnClearRoi
            // 
            btnClearRoi.BackColor = System.Drawing.Color.FromArgb(151, 57, 62);
            btnClearRoi.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            btnClearRoi.Location = new System.Drawing.Point(120, 6);
            btnClearRoi.Name = "btnClearRoi";
            btnClearRoi.Size = new System.Drawing.Size(92, 30);
            btnClearRoi.TabIndex = 1;
            btnClearRoi.Text = "清除ROI";
            btnClearRoi.UseVisualStyleBackColor = false;
            btnClearRoi.Click += BtnClearRoi_Click;
            //
            // btnDefineReferenceCorners
            //
            btnDefineReferenceCorners.BackColor = System.Drawing.Color.FromArgb(35, 106, 140);
            btnDefineReferenceCorners.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            btnDefineReferenceCorners.Location = new System.Drawing.Point(218, 6);
            btnDefineReferenceCorners.Name = "btnDefineReferenceCorners";
            btnDefineReferenceCorners.Size = new System.Drawing.Size(116, 30);
            btnDefineReferenceCorners.TabIndex = 2;
            btnDefineReferenceCorners.Text = "设置4个基准点";
            btnDefineReferenceCorners.UseVisualStyleBackColor = false;
            btnDefineReferenceCorners.Click += BtnDefineReferenceCorners_Click;
            //
            // btnClearReferenceCorners
            //
            btnClearReferenceCorners.BackColor = System.Drawing.Color.FromArgb(151, 57, 62);
            btnClearReferenceCorners.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            btnClearReferenceCorners.Location = new System.Drawing.Point(340, 6);
            btnClearReferenceCorners.Name = "btnClearReferenceCorners";
            btnClearReferenceCorners.Size = new System.Drawing.Size(100, 30);
            btnClearReferenceCorners.TabIndex = 3;
            btnClearReferenceCorners.Text = "清除基准点";
            btnClearReferenceCorners.UseVisualStyleBackColor = false;
            btnClearReferenceCorners.Click += BtnClearReferenceCorners_Click;
            // 
            // lblRoiCamera
            // 
            lblRoiCamera.AutoSize = true;
            lblRoiCamera.Location = new System.Drawing.Point(218, 11);
            lblRoiCamera.Margin = new System.Windows.Forms.Padding(3, 8, 3, 0);
            lblRoiCamera.Name = "lblRoiCamera";
            lblRoiCamera.Size = new System.Drawing.Size(56, 17);
            lblRoiCamera.TabIndex = 2;
            lblRoiCamera.Text = "相机视角";
            // 
            // cmbRoiCamera
            // 
            cmbRoiCamera.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            cmbRoiCamera.FormattingEnabled = true;
            cmbRoiCamera.Location = new System.Drawing.Point(280, 8);
            cmbRoiCamera.Margin = new System.Windows.Forms.Padding(3, 5, 3, 3);
            cmbRoiCamera.Name = "cmbRoiCamera";
            cmbRoiCamera.Size = new System.Drawing.Size(96, 25);
            cmbRoiCamera.TabIndex = 3;
            cmbRoiCamera.SelectedIndexChanged += CmbRoiCamera_SelectedIndexChanged;
            // 
            // lblLane
            // 
            lblLane.AutoSize = true;
            lblLane.Location = new System.Drawing.Point(382, 11);
            lblLane.Margin = new System.Windows.Forms.Padding(3, 8, 3, 0);
            lblLane.Name = "lblLane";
            lblLane.Size = new System.Drawing.Size(32, 17);
            lblLane.TabIndex = 4;
            lblLane.Text = "通路";
            // 
            // cmbLane
            // 
            cmbLane.BackColor = System.Drawing.Color.FromArgb(12, 24, 33);
            cmbLane.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            cmbLane.ForeColor = System.Drawing.Color.FromArgb(225, 235, 242);
            cmbLane.FormattingEnabled = true;
            cmbLane.Items.AddRange(new object[] { "通路1", "通路2" });
            cmbLane.Location = new System.Drawing.Point(420, 8);
            cmbLane.Margin = new System.Windows.Forms.Padding(3, 5, 3, 3);
            cmbLane.Name = "cmbLane";
            cmbLane.Size = new System.Drawing.Size(82, 25);
            cmbLane.TabIndex = 5;
            cmbLane.SelectedIndexChanged += CmbLane_SelectedIndexChanged;
            // 
            // lblHoleName
            // 
            lblHoleName.AutoSize = true;
            lblHoleName.Location = new System.Drawing.Point(508, 11);
            lblHoleName.Margin = new System.Windows.Forms.Padding(3, 8, 3, 0);
            lblHoleName.Name = "lblHoleName";
            lblHoleName.Size = new System.Drawing.Size(56, 17);
            lblHoleName.TabIndex = 4;
            lblHoleName.Text = "孔位名称";
            // 
            // txtHoleName
            // 
            txtHoleName.BackColor = System.Drawing.Color.FromArgb(12, 24, 33);
            txtHoleName.ForeColor = System.Drawing.Color.FromArgb(225, 235, 242);
            txtHoleName.Location = new System.Drawing.Point(6, 44);
            txtHoleName.Margin = new System.Windows.Forms.Padding(3, 5, 3, 3);
            txtHoleName.Name = "txtHoleName";
            txtHoleName.Size = new System.Drawing.Size(100, 23);
            txtHoleName.TabIndex = 5;
            // 
            // lblAngleMin
            // 
            lblAngleMin.AutoSize = true;
            lblAngleMin.Location = new System.Drawing.Point(112, 47);
            lblAngleMin.Margin = new System.Windows.Forms.Padding(3, 8, 3, 0);
            lblAngleMin.Name = "lblAngleMin";
            lblAngleMin.Size = new System.Drawing.Size(56, 17);
            lblAngleMin.TabIndex = 6;
            lblAngleMin.Text = "最小角度";
            // 
            // numAngleMin
            // 
            numAngleMin.DecimalPlaces = 1;
            numAngleMin.Location = new System.Drawing.Point(174, 42);
            numAngleMin.Maximum = new decimal(new int[] { 360, 0, 0, 0 });
            numAngleMin.Minimum = new decimal(new int[] { 360, 0, 0, int.MinValue });
            numAngleMin.Name = "numAngleMin";
            numAngleMin.Size = new System.Drawing.Size(72, 23);
            numAngleMin.TabIndex = 7;
            numAngleMin.Value = new decimal(new int[] { 60, 0, 0, 0 });
            // 
            // lblAngleMax
            // 
            lblAngleMax.AutoSize = true;
            lblAngleMax.Location = new System.Drawing.Point(252, 47);
            lblAngleMax.Margin = new System.Windows.Forms.Padding(3, 8, 3, 0);
            lblAngleMax.Name = "lblAngleMax";
            lblAngleMax.Size = new System.Drawing.Size(56, 17);
            lblAngleMax.TabIndex = 8;
            lblAngleMax.Text = "最大角度";
            // 
            // numAngleMax
            // 
            numAngleMax.DecimalPlaces = 1;
            numAngleMax.Location = new System.Drawing.Point(314, 42);
            numAngleMax.Maximum = new decimal(new int[] { 360, 0, 0, 0 });
            numAngleMax.Minimum = new decimal(new int[] { 360, 0, 0, int.MinValue });
            numAngleMax.Name = "numAngleMax";
            numAngleMax.Size = new System.Drawing.Size(72, 23);
            numAngleMax.TabIndex = 9;
            numAngleMax.Value = new decimal(new int[] { 120, 0, 0, 0 });
            // 
            // lblMinStay
            // 
            lblMinStay.AutoSize = true;
            lblMinStay.Location = new System.Drawing.Point(392, 47);
            lblMinStay.Margin = new System.Windows.Forms.Padding(3, 8, 3, 0);
            lblMinStay.Name = "lblMinStay";
            lblMinStay.Size = new System.Drawing.Size(81, 17);
            lblMinStay.TabIndex = 10;
            lblMinStay.Text = "最短停留(ms)";
            // 
            // numMinStay
            // 
            numMinStay.Increment = new decimal(new int[] { 100, 0, 0, 0 });
            numMinStay.Location = new System.Drawing.Point(479, 42);
            numMinStay.Maximum = new decimal(new int[] { 60000, 0, 0, 0 });
            numMinStay.Name = "numMinStay";
            numMinStay.Size = new System.Drawing.Size(86, 23);
            numMinStay.TabIndex = 11;
            numMinStay.Value = new decimal(new int[] { 800, 0, 0, 0 });
            // 
            // lblRoiRadius
            // 
            lblRoiRadius.AutoSize = true;
            lblRoiRadius.Location = new System.Drawing.Point(6, 78);
            lblRoiRadius.Margin = new System.Windows.Forms.Padding(3, 8, 3, 0);
            lblRoiRadius.Name = "lblRoiRadius";
            lblRoiRadius.Size = new System.Drawing.Size(120, 17);
            lblRoiRadius.TabIndex = 20;
            lblRoiRadius.Text = "全局ROI扩散像素(N)";
            // 
            // numRoiRadius
            // 
            numRoiRadius.Increment = new decimal(new int[] { 5, 0, 0, 0 });
            numRoiRadius.Location = new System.Drawing.Point(132, 73);
            numRoiRadius.Maximum = new decimal(new int[] { 2000, 0, 0, 0 });
            numRoiRadius.Minimum = new decimal(new int[] { 1, 0, 0, 0 });
            numRoiRadius.Name = "numRoiRadius";
            numRoiRadius.Size = new System.Drawing.Size(86, 23);
            numRoiRadius.TabIndex = 21;
            numRoiRadius.Value = new decimal(new int[] { 30, 0, 0, 0 });
            numRoiRadius.ValueChanged += NumRoiRadius_ValueChanged;
            // 
            // lblRoiX
            // 
            lblRoiX.AutoSize = true;
            lblRoiX.Location = new System.Drawing.Point(6, 78);
            lblRoiX.Margin = new System.Windows.Forms.Padding(3, 8, 3, 0);
            lblRoiX.Name = "lblRoiX";
            lblRoiX.Size = new System.Drawing.Size(42, 17);
            lblRoiX.TabIndex = 12;
            lblRoiX.Text = "ROI X";
            // 
            // numRoiX
            // 
            numRoiX.Location = new System.Drawing.Point(54, 73);
            numRoiX.Maximum = new decimal(new int[] { 100000, 0, 0, 0 });
            numRoiX.Name = "numRoiX";
            numRoiX.Size = new System.Drawing.Size(72, 23);
            numRoiX.TabIndex = 13;
            numRoiX.ValueChanged += RoiNumeric_ValueChanged;
            // 
            // lblRoiY
            // 
            lblRoiY.AutoSize = true;
            lblRoiY.Location = new System.Drawing.Point(132, 78);
            lblRoiY.Margin = new System.Windows.Forms.Padding(3, 8, 3, 0);
            lblRoiY.Name = "lblRoiY";
            lblRoiY.Size = new System.Drawing.Size(15, 17);
            lblRoiY.TabIndex = 14;
            lblRoiY.Text = "Y";
            // 
            // numRoiY
            // 
            numRoiY.Location = new System.Drawing.Point(153, 73);
            numRoiY.Maximum = new decimal(new int[] { 100000, 0, 0, 0 });
            numRoiY.Name = "numRoiY";
            numRoiY.Size = new System.Drawing.Size(72, 23);
            numRoiY.TabIndex = 15;
            numRoiY.ValueChanged += RoiNumeric_ValueChanged;
            // 
            // lblRoiWidth
            // 
            lblRoiWidth.AutoSize = true;
            lblRoiWidth.Location = new System.Drawing.Point(231, 78);
            lblRoiWidth.Margin = new System.Windows.Forms.Padding(3, 8, 3, 0);
            lblRoiWidth.Name = "lblRoiWidth";
            lblRoiWidth.Size = new System.Drawing.Size(20, 17);
            lblRoiWidth.TabIndex = 16;
            lblRoiWidth.Text = "宽";
            // 
            // numRoiWidth
            // 
            numRoiWidth.Location = new System.Drawing.Point(257, 73);
            numRoiWidth.Maximum = new decimal(new int[] { 100000, 0, 0, 0 });
            numRoiWidth.Name = "numRoiWidth";
            numRoiWidth.Size = new System.Drawing.Size(72, 23);
            numRoiWidth.TabIndex = 17;
            numRoiWidth.ValueChanged += RoiNumeric_ValueChanged;
            // 
            // lblRoiHeight
            // 
            lblRoiHeight.AutoSize = true;
            lblRoiHeight.Location = new System.Drawing.Point(335, 78);
            lblRoiHeight.Margin = new System.Windows.Forms.Padding(3, 8, 3, 0);
            lblRoiHeight.Name = "lblRoiHeight";
            lblRoiHeight.Size = new System.Drawing.Size(20, 17);
            lblRoiHeight.TabIndex = 18;
            lblRoiHeight.Text = "高";
            // 
            // numRoiHeight
            // 
            numRoiHeight.Location = new System.Drawing.Point(361, 73);
            numRoiHeight.Maximum = new decimal(new int[] { 100000, 0, 0, 0 });
            numRoiHeight.Name = "numRoiHeight";
            numRoiHeight.Size = new System.Drawing.Size(72, 23);
            numRoiHeight.TabIndex = 19;
            numRoiHeight.ValueChanged += RoiNumeric_ValueChanged;
            // 
            // btnApply
            // 
            btnApply.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right;
            btnApply.BackColor = System.Drawing.Color.FromArgb(35, 106, 140);
            btnApply.Location = new System.Drawing.Point(218, 6);
            btnApply.Name = "btnApply";
            btnApply.Size = new System.Drawing.Size(92, 30);
            btnApply.TabIndex = 1;
            btnApply.Text = "保存孔位(S)";
            btnApply.UseVisualStyleBackColor = false;
            btnApply.Click += BtnApply_Click;
            // 
            // groupBoxEditor
            // 
            groupBoxEditor.BackColor = System.Drawing.Color.FromArgb(18, 32, 43);
            groupBoxEditor.Controls.Add(editorLayout);
            groupBoxEditor.Dock = System.Windows.Forms.DockStyle.Fill;
            groupBoxEditor.ForeColor = System.Drawing.Color.FromArgb(225, 235, 242);
            groupBoxEditor.Location = new System.Drawing.Point(0, 0);
            groupBoxEditor.Name = "groupBoxEditor";
            groupBoxEditor.Padding = new System.Windows.Forms.Padding(10, 12, 10, 10);
            groupBoxEditor.Size = new System.Drawing.Size(487, 565);
            groupBoxEditor.TabIndex = 0;
            groupBoxEditor.TabStop = false;
            groupBoxEditor.Text = "行为内容编辑";
            // 
            // editorLayout
            // 
            editorLayout.BackColor = System.Drawing.Color.FromArgb(18, 32, 43);
            editorLayout.ColumnCount = 2;
            editorLayout.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Absolute, 90F));
            editorLayout.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            editorLayout.Controls.Add(lblStepNoTitle, 0, 0);
            editorLayout.Controls.Add(lblActionNameTitle, 0, 1);
            editorLayout.Controls.Add(lblActionTypeTitle, 0, 2);
            editorLayout.Controls.Add(lblDeviceTitle, 0, 3);
            editorLayout.Controls.Add(lblTriggerTitle, 0, 4);
            editorLayout.Controls.Add(lblTimeoutTitle, 0, 5);
            editorLayout.Controls.Add(lblEnabledTitle, 0, 6);
            editorLayout.Controls.Add(lblDescriptionTitle, 0, 7);
            editorLayout.Controls.Add(txtStepNo, 1, 0);
            editorLayout.Controls.Add(txtActionName, 1, 1);
            editorLayout.Controls.Add(cboActionType, 1, 2);
            editorLayout.Controls.Add(txtDevice, 1, 3);
            editorLayout.Controls.Add(txtTrigger, 1, 4);
            editorLayout.Controls.Add(numTimeout, 1, 5);
            editorLayout.Controls.Add(chkEnabled, 1, 6);
            editorLayout.Controls.Add(txtDescription, 1, 7);
            editorLayout.Controls.Add(panelEditorButtons, 1, 8);
            editorLayout.Dock = System.Windows.Forms.DockStyle.Fill;
            editorLayout.Location = new System.Drawing.Point(10, 28);
            editorLayout.Name = "editorLayout";
            editorLayout.RowCount = 9;
            editorLayout.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 38F));
            editorLayout.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 46F));
            editorLayout.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 46F));
            editorLayout.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 46F));
            editorLayout.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 46F));
            editorLayout.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 46F));
            editorLayout.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 42F));
            editorLayout.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100F));
            editorLayout.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 52F));
            editorLayout.Size = new System.Drawing.Size(467, 527);
            editorLayout.TabIndex = 0;
            // 
            // lblStepNoTitle
            // 
            lblStepNoTitle.Anchor = System.Windows.Forms.AnchorStyles.Left;
            lblStepNoTitle.AutoSize = true;
            lblStepNoTitle.Location = new System.Drawing.Point(3, 10);
            lblStepNoTitle.Name = "lblStepNoTitle";
            lblStepNoTitle.Size = new System.Drawing.Size(56, 17);
            lblStepNoTitle.TabIndex = 0;
            lblStepNoTitle.Text = "步骤序号";
            // 
            // lblActionNameTitle
            // 
            lblActionNameTitle.Anchor = System.Windows.Forms.AnchorStyles.Left;
            lblActionNameTitle.AutoSize = true;
            lblActionNameTitle.Location = new System.Drawing.Point(3, 52);
            lblActionNameTitle.Name = "lblActionNameTitle";
            lblActionNameTitle.Size = new System.Drawing.Size(56, 17);
            lblActionNameTitle.TabIndex = 1;
            lblActionNameTitle.Text = "行为名称";
            // 
            // lblActionTypeTitle
            // 
            lblActionTypeTitle.Anchor = System.Windows.Forms.AnchorStyles.Left;
            lblActionTypeTitle.AutoSize = true;
            lblActionTypeTitle.Location = new System.Drawing.Point(3, 98);
            lblActionTypeTitle.Name = "lblActionTypeTitle";
            lblActionTypeTitle.Size = new System.Drawing.Size(56, 17);
            lblActionTypeTitle.TabIndex = 2;
            lblActionTypeTitle.Text = "行为类型";
            // 
            // lblDeviceTitle
            // 
            lblDeviceTitle.Anchor = System.Windows.Forms.AnchorStyles.Left;
            lblDeviceTitle.AutoSize = true;
            lblDeviceTitle.Location = new System.Drawing.Point(3, 144);
            lblDeviceTitle.Name = "lblDeviceTitle";
            lblDeviceTitle.Size = new System.Drawing.Size(56, 17);
            lblDeviceTitle.TabIndex = 3;
            lblDeviceTitle.Text = "关联设备";
            // 
            // lblTriggerTitle
            // 
            lblTriggerTitle.Anchor = System.Windows.Forms.AnchorStyles.Left;
            lblTriggerTitle.AutoSize = true;
            lblTriggerTitle.Location = new System.Drawing.Point(3, 190);
            lblTriggerTitle.Name = "lblTriggerTitle";
            lblTriggerTitle.Size = new System.Drawing.Size(56, 17);
            lblTriggerTitle.TabIndex = 4;
            lblTriggerTitle.Text = "触发条件";
            // 
            // lblTimeoutTitle
            // 
            lblTimeoutTitle.Anchor = System.Windows.Forms.AnchorStyles.Left;
            lblTimeoutTitle.AutoSize = true;
            lblTimeoutTitle.Location = new System.Drawing.Point(3, 236);
            lblTimeoutTitle.Name = "lblTimeoutTitle";
            lblTimeoutTitle.Size = new System.Drawing.Size(56, 17);
            lblTimeoutTitle.TabIndex = 5;
            lblTimeoutTitle.Text = "超时时间";
            // 
            // lblEnabledTitle
            // 
            lblEnabledTitle.Anchor = System.Windows.Forms.AnchorStyles.Left;
            lblEnabledTitle.AutoSize = true;
            lblEnabledTitle.Location = new System.Drawing.Point(3, 280);
            lblEnabledTitle.Name = "lblEnabledTitle";
            lblEnabledTitle.Size = new System.Drawing.Size(56, 17);
            lblEnabledTitle.TabIndex = 6;
            lblEnabledTitle.Text = "是否启用";
            // 
            // lblDescriptionTitle
            // 
            lblDescriptionTitle.Anchor = System.Windows.Forms.AnchorStyles.Left;
            lblDescriptionTitle.AutoSize = true;
            lblDescriptionTitle.Location = new System.Drawing.Point(3, 384);
            lblDescriptionTitle.Name = "lblDescriptionTitle";
            lblDescriptionTitle.Size = new System.Drawing.Size(56, 17);
            lblDescriptionTitle.TabIndex = 7;
            lblDescriptionTitle.Text = "操作说明";
            // 
            // txtStepNo
            // 
            txtStepNo.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            txtStepNo.BackColor = System.Drawing.Color.FromArgb(12, 24, 33);
            txtStepNo.ForeColor = System.Drawing.Color.FromArgb(225, 235, 242);
            txtStepNo.Location = new System.Drawing.Point(93, 7);
            txtStepNo.Name = "txtStepNo";
            txtStepNo.ReadOnly = true;
            txtStepNo.Size = new System.Drawing.Size(371, 23);
            txtStepNo.TabIndex = 8;
            // 
            // txtActionName
            // 
            txtActionName.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            txtActionName.BackColor = System.Drawing.Color.FromArgb(12, 24, 33);
            txtActionName.ForeColor = System.Drawing.Color.FromArgb(225, 235, 242);
            txtActionName.Location = new System.Drawing.Point(93, 49);
            txtActionName.Name = "txtActionName";
            txtActionName.Size = new System.Drawing.Size(371, 23);
            txtActionName.TabIndex = 9;
            // 
            // cboActionType
            // 
            cboActionType.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            cboActionType.BackColor = System.Drawing.Color.FromArgb(12, 24, 33);
            cboActionType.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            cboActionType.ForeColor = System.Drawing.Color.FromArgb(225, 235, 242);
            cboActionType.FormattingEnabled = true;
            cboActionType.Location = new System.Drawing.Point(93, 94);
            cboActionType.Name = "cboActionType";
            cboActionType.Size = new System.Drawing.Size(371, 25);
            cboActionType.TabIndex = 10;
            // 
            // txtDevice
            // 
            txtDevice.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            txtDevice.BackColor = System.Drawing.Color.FromArgb(12, 24, 33);
            txtDevice.ForeColor = System.Drawing.Color.FromArgb(225, 235, 242);
            txtDevice.Location = new System.Drawing.Point(93, 141);
            txtDevice.Name = "txtDevice";
            txtDevice.Size = new System.Drawing.Size(371, 23);
            txtDevice.TabIndex = 11;
            // 
            // txtTrigger
            // 
            txtTrigger.Anchor = System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            txtTrigger.BackColor = System.Drawing.Color.FromArgb(12, 24, 33);
            txtTrigger.ForeColor = System.Drawing.Color.FromArgb(225, 235, 242);
            txtTrigger.Location = new System.Drawing.Point(93, 187);
            txtTrigger.Name = "txtTrigger";
            txtTrigger.Size = new System.Drawing.Size(371, 23);
            txtTrigger.TabIndex = 12;
            // 
            // numTimeout
            // 
            numTimeout.Location = new System.Drawing.Point(93, 225);
            numTimeout.Maximum = new decimal(new int[] { 3600, 0, 0, 0 });
            numTimeout.Name = "numTimeout";
            numTimeout.Size = new System.Drawing.Size(120, 23);
            numTimeout.TabIndex = 13;
            numTimeout.Value = new decimal(new int[] { 5, 0, 0, 0 });
            // 
            // chkEnabled
            // 
            chkEnabled.Anchor = System.Windows.Forms.AnchorStyles.Left;
            chkEnabled.AutoSize = true;
            chkEnabled.Checked = true;
            chkEnabled.CheckState = System.Windows.Forms.CheckState.Checked;
            chkEnabled.Location = new System.Drawing.Point(93, 278);
            chkEnabled.Name = "chkEnabled";
            chkEnabled.Size = new System.Drawing.Size(63, 21);
            chkEnabled.TabIndex = 14;
            chkEnabled.Text = "启用中";
            chkEnabled.UseVisualStyleBackColor = true;
            // 
            // txtDescription
            // 
            txtDescription.BackColor = System.Drawing.Color.FromArgb(12, 24, 33);
            txtDescription.Dock = System.Windows.Forms.DockStyle.Fill;
            txtDescription.ForeColor = System.Drawing.Color.FromArgb(225, 235, 242);
            txtDescription.Location = new System.Drawing.Point(93, 313);
            txtDescription.Multiline = true;
            txtDescription.Name = "txtDescription";
            txtDescription.ScrollBars = System.Windows.Forms.ScrollBars.Vertical;
            txtDescription.Size = new System.Drawing.Size(371, 159);
            txtDescription.TabIndex = 15;
            // 
            // panelEditorButtons
            // 
            panelEditorButtons.BackColor = System.Drawing.Color.FromArgb(14, 27, 37);
            panelEditorButtons.Controls.Add(btnReset);
            panelEditorButtons.Controls.Add(btnApply);
            panelEditorButtons.Dock = System.Windows.Forms.DockStyle.Fill;
            panelEditorButtons.Location = new System.Drawing.Point(93, 478);
            panelEditorButtons.Name = "panelEditorButtons";
            panelEditorButtons.Size = new System.Drawing.Size(371, 46);
            panelEditorButtons.TabIndex = 16;
            // 
            // btnReset
            // 
            btnReset.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right;
            btnReset.BackColor = System.Drawing.Color.FromArgb(27, 43, 56);
            btnReset.Location = new System.Drawing.Point(170, 7);
            btnReset.Name = "btnReset";
            btnReset.Size = new System.Drawing.Size(95, 32);
            btnReset.TabIndex = 0;
            btnReset.Text = "清空编辑";
            btnReset.UseVisualStyleBackColor = false;
            btnReset.Click += BtnReset_Click;
            // 
            // panelFooter
            // 
            panelFooter.BackColor = System.Drawing.Color.FromArgb(14, 27, 37);
            panelFooter.Controls.Add(lblSummary);
            panelFooter.Dock = System.Windows.Forms.DockStyle.Bottom;
            panelFooter.Location = new System.Drawing.Point(0, 715);
            panelFooter.Name = "panelFooter";
            panelFooter.Padding = new System.Windows.Forms.Padding(12, 0, 12, 8);
            panelFooter.Size = new System.Drawing.Size(1298, 40);
            panelFooter.TabIndex = 2;
            // 
            // lblSummary
            // 
            lblSummary.AutoSize = true;
            lblSummary.Dock = System.Windows.Forms.DockStyle.Left;
            lblSummary.ForeColor = System.Drawing.Color.FromArgb(168, 205, 219);
            lblSummary.Location = new System.Drawing.Point(12, 0);
            lblSummary.Name = "lblSummary";
            lblSummary.Padding = new System.Windows.Forms.Padding(0, 8, 0, 0);
            lblSummary.Size = new System.Drawing.Size(95, 25);
            lblSummary.TabIndex = 0;
            lblSummary.Text = "共 0 个SOP行为";
            // 
            // FrmActionEdit
            // 
            AcceptButton = btnApply;
            AutoScaleDimensions = new System.Drawing.SizeF(7F, 17F);
            AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            BackColor = System.Drawing.Color.FromArgb(10, 22, 31);
            ClientSize = new System.Drawing.Size(1298, 755);
            Controls.Add(splitContainerMain);
            Controls.Add(panelFooter);
            Controls.Add(panelToolbar);
            Font = new System.Drawing.Font("Microsoft YaHei UI", 9F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, 134);
            ForeColor = System.Drawing.Color.FromArgb(225, 235, 242);
            KeyPreview = true;
            MinimumSize = new System.Drawing.Size(1100, 700);
            Name = "FrmActionEdit";
            StartPosition = System.Windows.Forms.FormStartPosition.CenterParent;
            Text = "AIDT孔位映射与ROI编辑";
            KeyDown += FrmActionEdit_KeyDown;
            panelToolbar.ResumeLayout(false);
            splitContainerMain.Panel1.ResumeLayout(false);
            splitContainerMain.Panel2.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)splitContainerMain).EndInit();
            splitContainerMain.ResumeLayout(false);
            groupBoxList.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)dgvActions).EndInit();
            ((System.ComponentModel.ISupportInitialize)picRoiImage).EndInit();
            roiToolbar.ResumeLayout(false);
            roiToolbar.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)numAngleMin).EndInit();
            ((System.ComponentModel.ISupportInitialize)numAngleMax).EndInit();
            ((System.ComponentModel.ISupportInitialize)numMinStay).EndInit();
            ((System.ComponentModel.ISupportInitialize)numRoiRadius).EndInit();
            ((System.ComponentModel.ISupportInitialize)numRoiX).EndInit();
            ((System.ComponentModel.ISupportInitialize)numRoiY).EndInit();
            ((System.ComponentModel.ISupportInitialize)numRoiWidth).EndInit();
            ((System.ComponentModel.ISupportInitialize)numRoiHeight).EndInit();
            groupBoxEditor.ResumeLayout(false);
            editorLayout.ResumeLayout(false);
            editorLayout.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)numTimeout).EndInit();
            panelEditorButtons.ResumeLayout(false);
            panelFooter.ResumeLayout(false);
            panelFooter.PerformLayout();
            ResumeLayout(false);

        }
    }
}
