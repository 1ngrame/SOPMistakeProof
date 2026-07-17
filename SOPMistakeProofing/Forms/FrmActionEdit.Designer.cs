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
        private System.Windows.Forms.Button btnSave;
        private System.Windows.Forms.SplitContainer splitContainerMain;
        private System.Windows.Forms.GroupBox groupBoxList;
        private System.Windows.Forms.DataGridView dgvActions;
        private System.Windows.Forms.DataGridViewTextBoxColumn colStepNo;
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
            this.panelToolbar = new System.Windows.Forms.Panel();
            this.btnSave = new System.Windows.Forms.Button();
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
            this.colRoiStatus = new System.Windows.Forms.DataGridViewTextBoxColumn();
            this.picRoiImage = new System.Windows.Forms.PictureBox();
            this.lblRoiStatus = new System.Windows.Forms.Label();
            this.roiToolbar = new System.Windows.Forms.FlowLayoutPanel();
            this.btnLoadRoiImage = new System.Windows.Forms.Button();
            this.btnClearRoi = new System.Windows.Forms.Button();
            this.lblHoleName = new System.Windows.Forms.Label();
            this.txtHoleName = new System.Windows.Forms.TextBox();
            this.lblAngleMin = new System.Windows.Forms.Label();
            this.numAngleMin = new System.Windows.Forms.NumericUpDown();
            this.lblAngleMax = new System.Windows.Forms.Label();
            this.numAngleMax = new System.Windows.Forms.NumericUpDown();
            this.lblMinStay = new System.Windows.Forms.Label();
            this.numMinStay = new System.Windows.Forms.NumericUpDown();
            this.lblRoiX = new System.Windows.Forms.Label();
            this.numRoiX = new System.Windows.Forms.NumericUpDown();
            this.lblRoiY = new System.Windows.Forms.Label();
            this.numRoiY = new System.Windows.Forms.NumericUpDown();
            this.lblRoiWidth = new System.Windows.Forms.Label();
            this.numRoiWidth = new System.Windows.Forms.NumericUpDown();
            this.lblRoiHeight = new System.Windows.Forms.Label();
            this.numRoiHeight = new System.Windows.Forms.NumericUpDown();
            this.btnApply = new System.Windows.Forms.Button();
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
            this.panelFooter = new System.Windows.Forms.Panel();
            this.lblSummary = new System.Windows.Forms.Label();
            this.panelToolbar.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.splitContainerMain)).BeginInit();
            this.splitContainerMain.Panel1.SuspendLayout();
            this.splitContainerMain.Panel2.SuspendLayout();
            this.splitContainerMain.SuspendLayout();
            this.groupBoxList.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.dgvActions)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.picRoiImage)).BeginInit();
            this.roiToolbar.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.numAngleMin)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.numAngleMax)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.numMinStay)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.numRoiX)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.numRoiY)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.numRoiWidth)).BeginInit();
            ((System.ComponentModel.ISupportInitialize)(this.numRoiHeight)).BeginInit();
            this.groupBoxEditor.SuspendLayout();
            this.editorLayout.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.numTimeout)).BeginInit();
            this.panelEditorButtons.SuspendLayout();
            this.panelFooter.SuspendLayout();
            this.SuspendLayout();
            // 
            // panelToolbar
            // 
            this.panelToolbar.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(14)))), ((int)(((byte)(37)))), ((int)(((byte)(51)))));
            this.panelToolbar.Controls.Add(this.btnSave);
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
            // btnSave
            // 
            this.btnSave.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
            this.btnSave.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(31)))), ((int)(((byte)(122)))), ((int)(((byte)(89)))));
            this.btnSave.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.btnSave.Location = new System.Drawing.Point(422, 12);
            this.btnSave.Name = "btnSave";
            this.btnSave.Size = new System.Drawing.Size(95, 32);
            this.btnSave.TabIndex = 4;
            this.btnSave.Text = "保存";
            this.btnSave.UseVisualStyleBackColor = false;
            this.btnSave.Click += new System.EventHandler(this.BtnSave_Click);
            // 
            // btnMoveDown
            // 
            this.btnMoveDown.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(25)))), ((int)(((byte)(47)))), ((int)(((byte)(61)))));
            this.btnMoveDown.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.btnMoveDown.Location = new System.Drawing.Point(321, 12);
            this.btnMoveDown.Name = "btnMoveDown";
            this.btnMoveDown.Size = new System.Drawing.Size(95, 32);
            this.btnMoveDown.TabIndex = 3;
            this.btnMoveDown.Text = "顺序下移";
            this.btnMoveDown.UseVisualStyleBackColor = false;
            this.btnMoveDown.Click += new System.EventHandler(this.BtnMoveDown_Click);
            // 
            // btnMoveUp
            // 
            this.btnMoveUp.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(25)))), ((int)(((byte)(47)))), ((int)(((byte)(61)))));
            this.btnMoveUp.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.btnMoveUp.Location = new System.Drawing.Point(220, 12);
            this.btnMoveUp.Name = "btnMoveUp";
            this.btnMoveUp.Size = new System.Drawing.Size(95, 32);
            this.btnMoveUp.TabIndex = 2;
            this.btnMoveUp.Text = "顺序上移";
            this.btnMoveUp.UseVisualStyleBackColor = false;
            this.btnMoveUp.Click += new System.EventHandler(this.BtnMoveUp_Click);
            // 
            // btnDelete
            // 
            this.btnDelete.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(151)))), ((int)(((byte)(57)))), ((int)(((byte)(62)))));
            this.btnDelete.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.btnDelete.Location = new System.Drawing.Point(119, 12);
            this.btnDelete.Name = "btnDelete";
            this.btnDelete.Size = new System.Drawing.Size(95, 32);
            this.btnDelete.TabIndex = 1;
            this.btnDelete.Text = "删除孔位";
            this.btnDelete.UseVisualStyleBackColor = false;
            this.btnDelete.Click += new System.EventHandler(this.BtnDelete_Click);
            // 
            // btnNew
            // 
            this.btnNew.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(35)))), ((int)(((byte)(106)))), ((int)(((byte)(140)))));
            this.btnNew.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.btnNew.Location = new System.Drawing.Point(18, 12);
            this.btnNew.Name = "btnNew";
            this.btnNew.Size = new System.Drawing.Size(95, 32);
            this.btnNew.TabIndex = 0;
            this.btnNew.Text = "新增孔位";
            this.btnNew.UseVisualStyleBackColor = false;
            this.btnNew.Click += new System.EventHandler(this.BtnNew_Click);
            // 
            // splitContainerMain
            // 
            this.splitContainerMain.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(10)))), ((int)(((byte)(22)))), ((int)(((byte)(31)))));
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
            this.splitContainerMain.Panel2.Controls.Add(this.picRoiImage);
            this.splitContainerMain.Panel2.Controls.Add(this.lblRoiStatus);
            this.splitContainerMain.Panel2.Controls.Add(this.roiToolbar);
            this.splitContainerMain.Size = new System.Drawing.Size(1084, 565);
            this.splitContainerMain.SplitterDistance = 593;
            this.splitContainerMain.TabIndex = 1;
            // 
            // groupBoxList
            // 
            this.groupBoxList.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(18)))), ((int)(((byte)(32)))), ((int)(((byte)(43)))));
            this.groupBoxList.Controls.Add(this.dgvActions);
            this.groupBoxList.Dock = System.Windows.Forms.DockStyle.Fill;
            this.groupBoxList.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(225)))), ((int)(((byte)(235)))), ((int)(((byte)(242)))));
            this.groupBoxList.Location = new System.Drawing.Point(0, 0);
            this.groupBoxList.Name = "groupBoxList";
            this.groupBoxList.Padding = new System.Windows.Forms.Padding(10, 12, 10, 10);
            this.groupBoxList.Size = new System.Drawing.Size(593, 565);
            this.groupBoxList.TabIndex = 0;
            this.groupBoxList.TabStop = false;
            this.groupBoxList.Text = "拉铆孔位时序";
            // 
            // dgvActions
            // 
            this.dgvActions.AllowUserToAddRows = false;
            this.dgvActions.AllowUserToDeleteRows = false;
            this.dgvActions.AllowUserToResizeRows = false;
            this.dgvActions.AutoSizeColumnsMode = System.Windows.Forms.DataGridViewAutoSizeColumnsMode.Fill;
            this.dgvActions.BackgroundColor = System.Drawing.Color.FromArgb(((int)(((byte)(12)))), ((int)(((byte)(24)))), ((int)(((byte)(33)))));
            dataGridViewCellStyle1.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(27)))), ((int)(((byte)(43)))), ((int)(((byte)(56)))));
            dataGridViewCellStyle1.Font = new System.Drawing.Font("Microsoft YaHei UI", 9F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(134)));
            dataGridViewCellStyle1.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(225)))), ((int)(((byte)(235)))), ((int)(((byte)(242)))));
            this.dgvActions.ColumnHeadersDefaultCellStyle = dataGridViewCellStyle1;
            this.dgvActions.ColumnHeadersHeightSizeMode = System.Windows.Forms.DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            this.dgvActions.Columns.AddRange(new System.Windows.Forms.DataGridViewColumn[] {
            this.colStepNo,
            this.colActionName,
            this.colActionType,
            this.colDevice,
            this.colTriggerCondition,
            this.colEnabled,
            this.colRoiStatus});
            dataGridViewCellStyle2.Alignment = System.Windows.Forms.DataGridViewContentAlignment.MiddleLeft;
            dataGridViewCellStyle2.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(18)))), ((int)(((byte)(32)))), ((int)(((byte)(43)))));
            dataGridViewCellStyle2.Font = new System.Drawing.Font("Microsoft YaHei UI", 9F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(134)));
            dataGridViewCellStyle2.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(225)))), ((int)(((byte)(235)))), ((int)(((byte)(242)))));
            dataGridViewCellStyle2.SelectionBackColor = System.Drawing.Color.FromArgb(((int)(((byte)(35)))), ((int)(((byte)(92)))), ((int)(((byte)(119)))));
            dataGridViewCellStyle2.SelectionForeColor = System.Drawing.Color.White;
            dataGridViewCellStyle2.WrapMode = System.Windows.Forms.DataGridViewTriState.False;
            this.dgvActions.DefaultCellStyle = dataGridViewCellStyle2;
            this.dgvActions.Dock = System.Windows.Forms.DockStyle.Fill;
            this.dgvActions.EnableHeadersVisualStyles = false;
            this.dgvActions.GridColor = System.Drawing.Color.FromArgb(((int)(((byte)(45)))), ((int)(((byte)(64)))), ((int)(((byte)(77)))));
            this.dgvActions.Location = new System.Drawing.Point(10, 28);
            this.dgvActions.MultiSelect = false;
            this.dgvActions.Name = "dgvActions";
            this.dgvActions.ReadOnly = true;
            this.dgvActions.RowHeadersVisible = false;
            this.dgvActions.RowTemplate.Height = 23;
            this.dgvActions.SelectionMode = System.Windows.Forms.DataGridViewSelectionMode.FullRowSelect;
            this.dgvActions.Size = new System.Drawing.Size(573, 527);
            this.dgvActions.TabIndex = 0;
            this.dgvActions.SelectionChanged += new System.EventHandler(this.DgvActions_SelectionChanged);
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
            this.colActionName.HeaderText = "孔位名称";
            this.colActionName.Name = "colActionName";
            this.colActionName.ReadOnly = true;
            // 
            // colActionType
            // 
            this.colActionType.DataPropertyName = "StayTimeMs";
            this.colActionType.FillWeight = 90F;
            this.colActionType.HeaderText = "停留(ms)";
            this.colActionType.Name = "colActionType";
            this.colActionType.ReadOnly = true;
            // 
            // colDevice
            // 
            this.colDevice.DataPropertyName = "RoiRectangleText";
            this.colDevice.FillWeight = 170F;
            this.colDevice.HeaderText = "ROI坐标";
            this.colDevice.Name = "colDevice";
            this.colDevice.ReadOnly = true;
            // 
            // colTriggerCondition
            // 
            this.colTriggerCondition.DataPropertyName = "AngleRangeText";
            this.colTriggerCondition.HeaderText = "允许角度";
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
            this.colEnabled.Visible = false;
            // 
            // colRoiStatus
            // 
            this.colRoiStatus.DataPropertyName = "RoiStatus";
            this.colRoiStatus.FillWeight = 70F;
            this.colRoiStatus.HeaderText = "ROI";
            this.colRoiStatus.Name = "colRoiStatus";
            this.colRoiStatus.ReadOnly = true;
            // 
            // picRoiImage
            // 
            this.picRoiImage.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(28)))), ((int)(((byte)(31)))), ((int)(((byte)(36)))));
            this.picRoiImage.BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle;
            this.picRoiImage.Cursor = System.Windows.Forms.Cursors.Cross;
            this.picRoiImage.Dock = System.Windows.Forms.DockStyle.Fill;
            this.picRoiImage.Location = new System.Drawing.Point(0, 128);
            this.picRoiImage.Name = "picRoiImage";
            this.picRoiImage.Size = new System.Drawing.Size(487, 411);
            this.picRoiImage.TabIndex = 1;
            this.picRoiImage.TabStop = false;
            this.picRoiImage.Paint += new System.Windows.Forms.PaintEventHandler(this.PicRoiImage_Paint);
            this.picRoiImage.MouseDown += new System.Windows.Forms.MouseEventHandler(this.PicRoiImage_MouseDown);
            this.picRoiImage.MouseMove += new System.Windows.Forms.MouseEventHandler(this.PicRoiImage_MouseMove);
            this.picRoiImage.MouseUp += new System.Windows.Forms.MouseEventHandler(this.PicRoiImage_MouseUp);
            this.picRoiImage.Resize += new System.EventHandler(this.PicRoiImage_Resize);
            // 
            // lblRoiStatus
            // 
            this.lblRoiStatus.Dock = System.Windows.Forms.DockStyle.Bottom;
            this.lblRoiStatus.Location = new System.Drawing.Point(0, 539);
            this.lblRoiStatus.Name = "lblRoiStatus";
            this.lblRoiStatus.Size = new System.Drawing.Size(487, 26);
            this.lblRoiStatus.TabIndex = 2;
            this.lblRoiStatus.Text = "左键框选/移动ROI，拖动右下角缩放；中键平移，滚轮缩放图像，右键复位。";
            this.lblRoiStatus.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            // 
            // roiToolbar
            // 
            this.roiToolbar.AutoScroll = true;
            this.roiToolbar.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(14)))), ((int)(((byte)(27)))), ((int)(((byte)(37)))));
            this.roiToolbar.Controls.Add(this.btnLoadRoiImage);
            this.roiToolbar.Controls.Add(this.btnClearRoi);
            this.roiToolbar.Controls.Add(this.lblHoleName);
            this.roiToolbar.Controls.Add(this.txtHoleName);
            this.roiToolbar.Controls.Add(this.lblAngleMin);
            this.roiToolbar.Controls.Add(this.numAngleMin);
            this.roiToolbar.Controls.Add(this.lblAngleMax);
            this.roiToolbar.Controls.Add(this.numAngleMax);
            this.roiToolbar.Controls.Add(this.lblMinStay);
            this.roiToolbar.Controls.Add(this.numMinStay);
            this.roiToolbar.Controls.Add(this.lblRoiX);
            this.roiToolbar.Controls.Add(this.numRoiX);
            this.roiToolbar.Controls.Add(this.lblRoiY);
            this.roiToolbar.Controls.Add(this.numRoiY);
            this.roiToolbar.Controls.Add(this.lblRoiWidth);
            this.roiToolbar.Controls.Add(this.numRoiWidth);
            this.roiToolbar.Controls.Add(this.lblRoiHeight);
            this.roiToolbar.Controls.Add(this.numRoiHeight);
            this.roiToolbar.Dock = System.Windows.Forms.DockStyle.Top;
            this.roiToolbar.Location = new System.Drawing.Point(0, 0);
            this.roiToolbar.Name = "roiToolbar";
            this.roiToolbar.Padding = new System.Windows.Forms.Padding(3);
            this.roiToolbar.Size = new System.Drawing.Size(487, 128);
            this.roiToolbar.TabIndex = 0;
            // 
            // btnLoadRoiImage
            // 
            this.btnLoadRoiImage.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(25)))), ((int)(((byte)(47)))), ((int)(((byte)(61)))));
            this.btnLoadRoiImage.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.btnLoadRoiImage.Location = new System.Drawing.Point(6, 6);
            this.btnLoadRoiImage.Name = "btnLoadRoiImage";
            this.btnLoadRoiImage.Size = new System.Drawing.Size(108, 30);
            this.btnLoadRoiImage.TabIndex = 0;
            this.btnLoadRoiImage.Text = "加载参考图";
            this.btnLoadRoiImage.UseVisualStyleBackColor = false;
            this.btnLoadRoiImage.Click += new System.EventHandler(this.BtnLoadRoiImage_Click);
            // 
            // btnClearRoi
            // 
            this.btnClearRoi.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(151)))), ((int)(((byte)(57)))), ((int)(((byte)(62)))));
            this.btnClearRoi.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.btnClearRoi.Location = new System.Drawing.Point(120, 6);
            this.btnClearRoi.Name = "btnClearRoi";
            this.btnClearRoi.Size = new System.Drawing.Size(92, 30);
            this.btnClearRoi.TabIndex = 1;
            this.btnClearRoi.Text = "清除ROI";
            this.btnClearRoi.UseVisualStyleBackColor = false;
            this.btnClearRoi.Click += new System.EventHandler(this.BtnClearRoi_Click);
            // 
            // lblHoleName
            // 
            this.lblHoleName.AutoSize = true;
            this.lblHoleName.Location = new System.Drawing.Point(218, 11);
            this.lblHoleName.Margin = new System.Windows.Forms.Padding(3, 8, 3, 0);
            this.lblHoleName.Name = "lblHoleName";
            this.lblHoleName.Size = new System.Drawing.Size(56, 17);
            this.lblHoleName.TabIndex = 4;
            this.lblHoleName.Text = "孔位名称";
            // 
            // txtHoleName
            // 
            this.txtHoleName.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(12)))), ((int)(((byte)(24)))), ((int)(((byte)(33)))));
            this.txtHoleName.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(225)))), ((int)(((byte)(235)))), ((int)(((byte)(242)))));
            this.txtHoleName.Location = new System.Drawing.Point(280, 8);
            this.txtHoleName.Margin = new System.Windows.Forms.Padding(3, 5, 3, 3);
            this.txtHoleName.Name = "txtHoleName";
            this.txtHoleName.Size = new System.Drawing.Size(100, 23);
            this.txtHoleName.TabIndex = 5;
            // 
            // lblAngleMin
            // 
            this.lblAngleMin.AutoSize = true;
            this.lblAngleMin.Location = new System.Drawing.Point(386, 11);
            this.lblAngleMin.Margin = new System.Windows.Forms.Padding(3, 8, 3, 0);
            this.lblAngleMin.Name = "lblAngleMin";
            this.lblAngleMin.Size = new System.Drawing.Size(56, 17);
            this.lblAngleMin.TabIndex = 6;
            this.lblAngleMin.Text = "最小角度";
            // 
            // numAngleMin
            // 
            this.numAngleMin.DecimalPlaces = 1;
            this.numAngleMin.Location = new System.Drawing.Point(6, 42);
            this.numAngleMin.Maximum = new decimal(new int[] {
            360,
            0,
            0,
            0});
            this.numAngleMin.Minimum = new decimal(new int[] {
            360,
            0,
            0,
            -2147483648});
            this.numAngleMin.Name = "numAngleMin";
            this.numAngleMin.Size = new System.Drawing.Size(72, 23);
            this.numAngleMin.TabIndex = 7;
            this.numAngleMin.Value = new decimal(new int[] {
            60,
            0,
            0,
            0});
            // 
            // lblAngleMax
            // 
            this.lblAngleMax.AutoSize = true;
            this.lblAngleMax.Location = new System.Drawing.Point(84, 47);
            this.lblAngleMax.Margin = new System.Windows.Forms.Padding(3, 8, 3, 0);
            this.lblAngleMax.Name = "lblAngleMax";
            this.lblAngleMax.Size = new System.Drawing.Size(56, 17);
            this.lblAngleMax.TabIndex = 8;
            this.lblAngleMax.Text = "最大角度";
            // 
            // numAngleMax
            // 
            this.numAngleMax.DecimalPlaces = 1;
            this.numAngleMax.Location = new System.Drawing.Point(146, 42);
            this.numAngleMax.Maximum = new decimal(new int[] {
            360,
            0,
            0,
            0});
            this.numAngleMax.Minimum = new decimal(new int[] {
            360,
            0,
            0,
            -2147483648});
            this.numAngleMax.Name = "numAngleMax";
            this.numAngleMax.Size = new System.Drawing.Size(72, 23);
            this.numAngleMax.TabIndex = 9;
            this.numAngleMax.Value = new decimal(new int[] {
            120,
            0,
            0,
            0});
            // 
            // lblMinStay
            // 
            this.lblMinStay.AutoSize = true;
            this.lblMinStay.Location = new System.Drawing.Point(224, 47);
            this.lblMinStay.Margin = new System.Windows.Forms.Padding(3, 8, 3, 0);
            this.lblMinStay.Name = "lblMinStay";
            this.lblMinStay.Size = new System.Drawing.Size(81, 17);
            this.lblMinStay.TabIndex = 10;
            this.lblMinStay.Text = "最短停留(ms)";
            // 
            // numMinStay
            // 
            this.numMinStay.Increment = new decimal(new int[] {
            100,
            0,
            0,
            0});
            this.numMinStay.Location = new System.Drawing.Point(311, 42);
            this.numMinStay.Maximum = new decimal(new int[] {
            60000,
            0,
            0,
            0});
            this.numMinStay.Name = "numMinStay";
            this.numMinStay.Size = new System.Drawing.Size(86, 23);
            this.numMinStay.TabIndex = 11;
            this.numMinStay.Value = new decimal(new int[] {
            800,
            0,
            0,
            0});
            // 
            // lblRoiX
            // 
            this.lblRoiX.AutoSize = true;
            this.lblRoiX.Location = new System.Drawing.Point(403, 47);
            this.lblRoiX.Margin = new System.Windows.Forms.Padding(3, 8, 3, 0);
            this.lblRoiX.Name = "lblRoiX";
            this.lblRoiX.Size = new System.Drawing.Size(42, 17);
            this.lblRoiX.TabIndex = 12;
            this.lblRoiX.Text = "ROI X";
            // 
            // numRoiX
            // 
            this.numRoiX.Location = new System.Drawing.Point(6, 71);
            this.numRoiX.Maximum = new decimal(new int[] {
            100000,
            0,
            0,
            0});
            this.numRoiX.Name = "numRoiX";
            this.numRoiX.Size = new System.Drawing.Size(72, 23);
            this.numRoiX.TabIndex = 13;
            this.numRoiX.ValueChanged += new System.EventHandler(this.RoiNumeric_ValueChanged);
            // 
            // lblRoiY
            // 
            this.lblRoiY.AutoSize = true;
            this.lblRoiY.Location = new System.Drawing.Point(84, 76);
            this.lblRoiY.Margin = new System.Windows.Forms.Padding(3, 8, 3, 0);
            this.lblRoiY.Name = "lblRoiY";
            this.lblRoiY.Size = new System.Drawing.Size(15, 17);
            this.lblRoiY.TabIndex = 14;
            this.lblRoiY.Text = "Y";
            // 
            // numRoiY
            // 
            this.numRoiY.Location = new System.Drawing.Point(105, 71);
            this.numRoiY.Maximum = new decimal(new int[] {
            100000,
            0,
            0,
            0});
            this.numRoiY.Name = "numRoiY";
            this.numRoiY.Size = new System.Drawing.Size(72, 23);
            this.numRoiY.TabIndex = 15;
            this.numRoiY.ValueChanged += new System.EventHandler(this.RoiNumeric_ValueChanged);
            // 
            // lblRoiWidth
            // 
            this.lblRoiWidth.AutoSize = true;
            this.lblRoiWidth.Location = new System.Drawing.Point(183, 76);
            this.lblRoiWidth.Margin = new System.Windows.Forms.Padding(3, 8, 3, 0);
            this.lblRoiWidth.Name = "lblRoiWidth";
            this.lblRoiWidth.Size = new System.Drawing.Size(20, 17);
            this.lblRoiWidth.TabIndex = 16;
            this.lblRoiWidth.Text = "宽";
            // 
            // numRoiWidth
            // 
            this.numRoiWidth.Location = new System.Drawing.Point(209, 71);
            this.numRoiWidth.Maximum = new decimal(new int[] {
            100000,
            0,
            0,
            0});
            this.numRoiWidth.Name = "numRoiWidth";
            this.numRoiWidth.Size = new System.Drawing.Size(72, 23);
            this.numRoiWidth.TabIndex = 17;
            this.numRoiWidth.ValueChanged += new System.EventHandler(this.RoiNumeric_ValueChanged);
            // 
            // lblRoiHeight
            // 
            this.lblRoiHeight.AutoSize = true;
            this.lblRoiHeight.Location = new System.Drawing.Point(287, 76);
            this.lblRoiHeight.Margin = new System.Windows.Forms.Padding(3, 8, 3, 0);
            this.lblRoiHeight.Name = "lblRoiHeight";
            this.lblRoiHeight.Size = new System.Drawing.Size(20, 17);
            this.lblRoiHeight.TabIndex = 18;
            this.lblRoiHeight.Text = "高";
            // 
            // numRoiHeight
            // 
            this.numRoiHeight.Location = new System.Drawing.Point(313, 71);
            this.numRoiHeight.Maximum = new decimal(new int[] {
            100000,
            0,
            0,
            0});
            this.numRoiHeight.Name = "numRoiHeight";
            this.numRoiHeight.Size = new System.Drawing.Size(72, 23);
            this.numRoiHeight.TabIndex = 19;
            this.numRoiHeight.ValueChanged += new System.EventHandler(this.RoiNumeric_ValueChanged);
            // 
            // btnApply
            // 
            this.btnApply.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
            this.btnApply.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(35)))), ((int)(((byte)(106)))), ((int)(((byte)(140)))));
            this.btnApply.Location = new System.Drawing.Point(218, 6);
            this.btnApply.Name = "btnApply";
            this.btnApply.Size = new System.Drawing.Size(92, 30);
            this.btnApply.TabIndex = 1;
            this.btnApply.Text = "保存孔位";
            this.btnApply.UseVisualStyleBackColor = false;
            this.btnApply.Click += new System.EventHandler(this.BtnApply_Click);
            // 
            // groupBoxEditor
            // 
            this.groupBoxEditor.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(18)))), ((int)(((byte)(32)))), ((int)(((byte)(43)))));
            this.groupBoxEditor.Controls.Add(this.editorLayout);
            this.groupBoxEditor.Dock = System.Windows.Forms.DockStyle.Fill;
            this.groupBoxEditor.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(225)))), ((int)(((byte)(235)))), ((int)(((byte)(242)))));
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
            this.editorLayout.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(18)))), ((int)(((byte)(32)))), ((int)(((byte)(43)))));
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
            this.editorLayout.Location = new System.Drawing.Point(10, 26);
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
            this.editorLayout.Size = new System.Drawing.Size(467, 529);
            this.editorLayout.TabIndex = 0;
            // 
            // lblStepNoTitle
            // 
            this.lblStepNoTitle.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this.lblStepNoTitle.AutoSize = true;
            this.lblStepNoTitle.Location = new System.Drawing.Point(3, 13);
            this.lblStepNoTitle.Name = "lblStepNoTitle";
            this.lblStepNoTitle.Size = new System.Drawing.Size(53, 12);
            this.lblStepNoTitle.TabIndex = 0;
            this.lblStepNoTitle.Text = "步骤序号";
            // 
            // lblActionNameTitle
            // 
            this.lblActionNameTitle.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this.lblActionNameTitle.AutoSize = true;
            this.lblActionNameTitle.Location = new System.Drawing.Point(3, 55);
            this.lblActionNameTitle.Name = "lblActionNameTitle";
            this.lblActionNameTitle.Size = new System.Drawing.Size(53, 12);
            this.lblActionNameTitle.TabIndex = 1;
            this.lblActionNameTitle.Text = "行为名称";
            // 
            // lblActionTypeTitle
            // 
            this.lblActionTypeTitle.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this.lblActionTypeTitle.AutoSize = true;
            this.lblActionTypeTitle.Location = new System.Drawing.Point(3, 101);
            this.lblActionTypeTitle.Name = "lblActionTypeTitle";
            this.lblActionTypeTitle.Size = new System.Drawing.Size(53, 12);
            this.lblActionTypeTitle.TabIndex = 2;
            this.lblActionTypeTitle.Text = "行为类型";
            // 
            // lblDeviceTitle
            // 
            this.lblDeviceTitle.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this.lblDeviceTitle.AutoSize = true;
            this.lblDeviceTitle.Location = new System.Drawing.Point(3, 147);
            this.lblDeviceTitle.Name = "lblDeviceTitle";
            this.lblDeviceTitle.Size = new System.Drawing.Size(53, 12);
            this.lblDeviceTitle.TabIndex = 3;
            this.lblDeviceTitle.Text = "关联设备";
            // 
            // lblTriggerTitle
            // 
            this.lblTriggerTitle.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this.lblTriggerTitle.AutoSize = true;
            this.lblTriggerTitle.Location = new System.Drawing.Point(3, 193);
            this.lblTriggerTitle.Name = "lblTriggerTitle";
            this.lblTriggerTitle.Size = new System.Drawing.Size(53, 12);
            this.lblTriggerTitle.TabIndex = 4;
            this.lblTriggerTitle.Text = "触发条件";
            // 
            // lblTimeoutTitle
            // 
            this.lblTimeoutTitle.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this.lblTimeoutTitle.AutoSize = true;
            this.lblTimeoutTitle.Location = new System.Drawing.Point(3, 239);
            this.lblTimeoutTitle.Name = "lblTimeoutTitle";
            this.lblTimeoutTitle.Size = new System.Drawing.Size(53, 12);
            this.lblTimeoutTitle.TabIndex = 5;
            this.lblTimeoutTitle.Text = "超时时间";
            // 
            // lblEnabledTitle
            // 
            this.lblEnabledTitle.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this.lblEnabledTitle.AutoSize = true;
            this.lblEnabledTitle.Location = new System.Drawing.Point(3, 283);
            this.lblEnabledTitle.Name = "lblEnabledTitle";
            this.lblEnabledTitle.Size = new System.Drawing.Size(53, 12);
            this.lblEnabledTitle.TabIndex = 6;
            this.lblEnabledTitle.Text = "是否启用";
            // 
            // lblDescriptionTitle
            // 
            this.lblDescriptionTitle.Anchor = System.Windows.Forms.AnchorStyles.Left;
            this.lblDescriptionTitle.AutoSize = true;
            this.lblDescriptionTitle.Location = new System.Drawing.Point(3, 387);
            this.lblDescriptionTitle.Name = "lblDescriptionTitle";
            this.lblDescriptionTitle.Size = new System.Drawing.Size(53, 12);
            this.lblDescriptionTitle.TabIndex = 7;
            this.lblDescriptionTitle.Text = "操作说明";
            // 
            // txtStepNo
            // 
            this.txtStepNo.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right)));
            this.txtStepNo.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(12)))), ((int)(((byte)(24)))), ((int)(((byte)(33)))));
            this.txtStepNo.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(225)))), ((int)(((byte)(235)))), ((int)(((byte)(242)))));
            this.txtStepNo.Location = new System.Drawing.Point(93, 8);
            this.txtStepNo.Name = "txtStepNo";
            this.txtStepNo.ReadOnly = true;
            this.txtStepNo.Size = new System.Drawing.Size(371, 21);
            this.txtStepNo.TabIndex = 8;
            // 
            // txtActionName
            // 
            this.txtActionName.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right)));
            this.txtActionName.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(12)))), ((int)(((byte)(24)))), ((int)(((byte)(33)))));
            this.txtActionName.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(225)))), ((int)(((byte)(235)))), ((int)(((byte)(242)))));
            this.txtActionName.Location = new System.Drawing.Point(93, 50);
            this.txtActionName.Name = "txtActionName";
            this.txtActionName.Size = new System.Drawing.Size(371, 21);
            this.txtActionName.TabIndex = 9;
            // 
            // cboActionType
            // 
            this.cboActionType.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right)));
            this.cboActionType.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(12)))), ((int)(((byte)(24)))), ((int)(((byte)(33)))));
            this.cboActionType.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.cboActionType.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(225)))), ((int)(((byte)(235)))), ((int)(((byte)(242)))));
            this.cboActionType.FormattingEnabled = true;
            this.cboActionType.Location = new System.Drawing.Point(93, 97);
            this.cboActionType.Name = "cboActionType";
            this.cboActionType.Size = new System.Drawing.Size(371, 20);
            this.cboActionType.TabIndex = 10;
            // 
            // txtDevice
            // 
            this.txtDevice.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right)));
            this.txtDevice.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(12)))), ((int)(((byte)(24)))), ((int)(((byte)(33)))));
            this.txtDevice.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(225)))), ((int)(((byte)(235)))), ((int)(((byte)(242)))));
            this.txtDevice.Location = new System.Drawing.Point(93, 142);
            this.txtDevice.Name = "txtDevice";
            this.txtDevice.Size = new System.Drawing.Size(371, 21);
            this.txtDevice.TabIndex = 11;
            // 
            // txtTrigger
            // 
            this.txtTrigger.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right)));
            this.txtTrigger.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(12)))), ((int)(((byte)(24)))), ((int)(((byte)(33)))));
            this.txtTrigger.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(225)))), ((int)(((byte)(235)))), ((int)(((byte)(242)))));
            this.txtTrigger.Location = new System.Drawing.Point(93, 188);
            this.txtTrigger.Name = "txtTrigger";
            this.txtTrigger.Size = new System.Drawing.Size(371, 21);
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
            this.numTimeout.Size = new System.Drawing.Size(120, 21);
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
            this.chkEnabled.Location = new System.Drawing.Point(93, 281);
            this.chkEnabled.Name = "chkEnabled";
            this.chkEnabled.Size = new System.Drawing.Size(60, 16);
            this.chkEnabled.TabIndex = 14;
            this.chkEnabled.Text = "启用中";
            this.chkEnabled.UseVisualStyleBackColor = true;
            // 
            // txtDescription
            // 
            this.txtDescription.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(12)))), ((int)(((byte)(24)))), ((int)(((byte)(33)))));
            this.txtDescription.Dock = System.Windows.Forms.DockStyle.Fill;
            this.txtDescription.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(225)))), ((int)(((byte)(235)))), ((int)(((byte)(242)))));
            this.txtDescription.Location = new System.Drawing.Point(93, 313);
            this.txtDescription.Multiline = true;
            this.txtDescription.Name = "txtDescription";
            this.txtDescription.ScrollBars = System.Windows.Forms.ScrollBars.Vertical;
            this.txtDescription.Size = new System.Drawing.Size(371, 161);
            this.txtDescription.TabIndex = 15;
            // 
            // panelEditorButtons
            // 
            this.panelEditorButtons.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(14)))), ((int)(((byte)(27)))), ((int)(((byte)(37)))));
            this.panelEditorButtons.Controls.Add(this.btnReset);
            this.panelEditorButtons.Controls.Add(this.btnApply);
            this.panelEditorButtons.Dock = System.Windows.Forms.DockStyle.Fill;
            this.panelEditorButtons.Location = new System.Drawing.Point(93, 480);
            this.panelEditorButtons.Name = "panelEditorButtons";
            this.panelEditorButtons.Size = new System.Drawing.Size(371, 46);
            this.panelEditorButtons.TabIndex = 16;
            // 
            // btnReset
            // 
            this.btnReset.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right)));
            this.btnReset.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(27)))), ((int)(((byte)(43)))), ((int)(((byte)(56)))));
            this.btnReset.Location = new System.Drawing.Point(170, 7);
            this.btnReset.Name = "btnReset";
            this.btnReset.Size = new System.Drawing.Size(95, 32);
            this.btnReset.TabIndex = 0;
            this.btnReset.Text = "清空编辑";
            this.btnReset.UseVisualStyleBackColor = false;
            this.btnReset.Click += new System.EventHandler(this.BtnReset_Click);
            // 
            // panelFooter
            // 
            this.panelFooter.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(14)))), ((int)(((byte)(27)))), ((int)(((byte)(37)))));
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
            this.lblSummary.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(168)))), ((int)(((byte)(205)))), ((int)(((byte)(219)))));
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
            this.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(10)))), ((int)(((byte)(22)))), ((int)(((byte)(31)))));
            this.ClientSize = new System.Drawing.Size(1084, 661);
            this.Controls.Add(this.splitContainerMain);
            this.Controls.Add(this.panelFooter);
            this.Controls.Add(this.panelToolbar);
            this.Font = new System.Drawing.Font("Microsoft YaHei UI", 9F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(134)));
            this.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(225)))), ((int)(((byte)(235)))), ((int)(((byte)(242)))));
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.MinimumSize = new System.Drawing.Size(1100, 700);
            this.Name = "FrmActionEdit";
            this.StartPosition = System.Windows.Forms.FormStartPosition.CenterParent;
            this.Text = "SOP拉铆孔位时序与ROI编辑";
            this.panelToolbar.ResumeLayout(false);
            this.splitContainerMain.Panel1.ResumeLayout(false);
            this.splitContainerMain.Panel2.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)(this.splitContainerMain)).EndInit();
            this.splitContainerMain.ResumeLayout(false);
            this.groupBoxList.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)(this.dgvActions)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.picRoiImage)).EndInit();
            this.roiToolbar.ResumeLayout(false);
            this.roiToolbar.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)(this.numAngleMin)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.numAngleMax)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.numMinStay)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.numRoiX)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.numRoiY)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.numRoiWidth)).EndInit();
            ((System.ComponentModel.ISupportInitialize)(this.numRoiHeight)).EndInit();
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
