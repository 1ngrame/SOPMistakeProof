namespace SOPMistakeProofing
{
    partial class FrmMain
    {
        /// <summary>
        /// 必需的设计器变量。
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// 清理所有正在使用的资源。
        /// </summary>
        /// <param name="disposing">如果应释放托管资源，为 true；否则为 false。</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows 窗体设计器生成的代码

        /// <summary>
        /// 设计器支持所需的方法 - 不要修改
        /// 使用代码编辑器修改此方法的内容。
        /// </summary>
        private void InitializeComponent()
        {
            components = new System.ComponentModel.Container();
            dailyProductionStatisticsTimer = new System.Windows.Forms.Timer(components);
            dailyProductionStatisticsTimer.Interval = 1000;
            dailyProductionStatisticsTimer.Tick += DailyProductionStatisticsTimer_Tick;
            dailyProductionStatisticsTimer.Enabled = true;
            System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(FrmMain));
            System.Windows.Forms.DataGridViewCellStyle diagnosticHeaderStyleA = new System.Windows.Forms.DataGridViewCellStyle();
            System.Windows.Forms.DataGridViewCellStyle diagnosticCellStyleA = new System.Windows.Forms.DataGridViewCellStyle();
            System.Windows.Forms.DataGridViewCellStyle diagnosticHeaderStyleB = new System.Windows.Forms.DataGridViewCellStyle();
            System.Windows.Forms.DataGridViewCellStyle diagnosticCellStyleB = new System.Windows.Forms.DataGridViewCellStyle();
            tableLayoutPanel1 = new System.Windows.Forms.TableLayoutPanel();
            tableLayoutPanel2 = new System.Windows.Forms.TableLayoutPanel();
            tableLayoutPanel3 = new System.Windows.Forms.TableLayoutPanel();
            pictureBox1 = new SOPMistakeProofing.Common.Controls.NativeVideoPictureBox();
            pictureBox2 = new SOPMistakeProofing.Common.Controls.NativeVideoPictureBox();
            pictureBox3 = new SOPMistakeProofing.Common.Controls.NativeVideoPictureBox();
            pictureBox4 = new SOPMistakeProofing.Common.Controls.NativeVideoPictureBox();
            tableLayoutPanel4 = new System.Windows.Forms.TableLayoutPanel();
            lbl_Conclusion = new System.Windows.Forms.Label();
            panel1 = new System.Windows.Forms.Panel();
            tableLayoutPanel12 = new System.Windows.Forms.TableLayoutPanel();
            lbl_CarModel = new System.Windows.Forms.Label();
            lbl_CurrentProjectName = new System.Windows.Forms.Label();
            tableLayoutPanel6 = new System.Windows.Forms.TableLayoutPanel();
            tableLayoutPanel8 = new System.Windows.Forms.TableLayoutPanel();
            label7 = new System.Windows.Forms.Label();
            lbl_OKCount = new System.Windows.Forms.Label();
            tableLayoutPanel9 = new System.Windows.Forms.TableLayoutPanel();
            label9 = new System.Windows.Forms.Label();
            lbl_NGCount = new System.Windows.Forms.Label();
            tableLayoutPanel10 = new System.Windows.Forms.TableLayoutPanel();
            label11 = new System.Windows.Forms.Label();
            lbl_ErrorCount = new System.Windows.Forms.Label();
            panel2 = new System.Windows.Forms.Panel();
            tableLayoutPanel11 = new System.Windows.Forms.TableLayoutPanel();
            lbl_ActionName = new System.Windows.Forms.Label();
            tabControl1 = new System.Windows.Forms.TabControl();
            tabPage1 = new System.Windows.Forms.TabPage();
            dgvWorkpieceA = new SOPMistakeProofing.Common.Controls.BufferedDataGridView();
            columnSopStepNo = new System.Windows.Forms.DataGridViewTextBoxColumn();
            columnSopHoleId = new System.Windows.Forms.DataGridViewTextBoxColumn();
            columnSopLane = new System.Windows.Forms.DataGridViewTextBoxColumn();
            columnSopElapsed = new System.Windows.Forms.DataGridViewTextBoxColumn();
            columnSopStatus = new System.Windows.Forms.DataGridViewTextBoxColumn();
            columnSopStatusB = new System.Windows.Forms.DataGridViewTextBoxColumn();
            columnDiagnosticVisual = new System.Windows.Forms.DataGridViewTextBoxColumn();
            columnDiagnosticTiming = new System.Windows.Forms.DataGridViewTextBoxColumn();
            columnDiagnosticForce = new System.Windows.Forms.DataGridViewTextBoxColumn();
            columnDiagnosticSequence = new System.Windows.Forms.DataGridViewTextBoxColumn();
            columnDiagnosticReason = new System.Windows.Forms.DataGridViewTextBoxColumn();
            columnDiagnosticTakt = new System.Windows.Forms.DataGridViewTextBoxColumn();
            panelHoleDiagnostics = new System.Windows.Forms.Panel();
            lblDiagnosticCycle = new System.Windows.Forms.Label();
            lblWorkpieceElapsedA = new System.Windows.Forms.Label();
            tabPageWorkpieceB = new System.Windows.Forms.TabPage();
            dgvWorkpieceB = new SOPMistakeProofing.Common.Controls.BufferedDataGridView();
            lblDiagnosticCycleB = new System.Windows.Forms.Label();
            lblWorkpieceElapsedB = new System.Windows.Forms.Label();
            columnBStepNo = new System.Windows.Forms.DataGridViewTextBoxColumn();
            columnBHoleId = new System.Windows.Forms.DataGridViewTextBoxColumn();
            columnBLane = new System.Windows.Forms.DataGridViewTextBoxColumn();
            columnBElapsed = new System.Windows.Forms.DataGridViewTextBoxColumn();
            columnBStatusA = new System.Windows.Forms.DataGridViewTextBoxColumn();
            columnBStatusB = new System.Windows.Forms.DataGridViewTextBoxColumn();
            columnBVisual = new System.Windows.Forms.DataGridViewTextBoxColumn();
            columnBTiming = new System.Windows.Forms.DataGridViewTextBoxColumn();
            columnBForce = new System.Windows.Forms.DataGridViewTextBoxColumn();
            columnBSequence = new System.Windows.Forms.DataGridViewTextBoxColumn();
            columnBReason = new System.Windows.Forms.DataGridViewTextBoxColumn();
            columnBTakt = new System.Windows.Forms.DataGridViewTextBoxColumn();
            tabPageSystemLog = new System.Windows.Forms.TabPage();
            txt_SystemLog = new System.Windows.Forms.TextBox();
            statusStrip1 = new System.Windows.Forms.StatusStrip();
            Ts_Camera = new System.Windows.Forms.ToolStripStatusLabel();
            Ts_AidtResults = new System.Windows.Forms.ToolStripStatusLabel();
            Ts_Plc1 = new System.Windows.Forms.ToolStripStatusLabel();
            Ts_Plc2 = new System.Windows.Forms.ToolStripStatusLabel();
            Ts_SoftwareVersion = new System.Windows.Forms.ToolStripStatusLabel();
            Ts_AidtVersion = new System.Windows.Forms.ToolStripStatusLabel();
            StartDetectionToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            StopDetectionToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            ManualWorkpieceCycleToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            ManualStartWorkpieceAToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            ManualEndWorkpieceAToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            ManualWorkpieceSeparator = new System.Windows.Forms.ToolStripSeparator();
            ManualStartWorkpieceBToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            ManualEndWorkpieceBToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            DetectionMenuSeparator = new System.Windows.Forms.ToolStripSeparator();
            Btn_CaptureSnapshot = new System.Windows.Forms.ToolStripMenuItem();
            CaptureCamera12ToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            CaptureCamera34ToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            Btn_RecordVideo = new System.Windows.Forms.ToolStripMenuItem();
            RecordCamera12ToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            RecordCamera34ToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            OfflineImageInferenceToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            OfflineVideoInferenceToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            OfflineDualVideoToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            OfflineDualVideo34ToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            StopOfflineVideoInferenceToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            ShowHoleStatusOverlayToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            menuStrip1 = new System.Windows.Forms.MenuStrip();
            项目管理ToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            行为编辑ToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            相机操作ToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            数据统计ToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            参数设置ToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            IoMonitorToolStripMenuItem = new System.Windows.Forms.ToolStripMenuItem();
            tableLayoutPanel1.SuspendLayout();
            tableLayoutPanel2.SuspendLayout();
            tableLayoutPanel3.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)pictureBox1).BeginInit();
            ((System.ComponentModel.ISupportInitialize)pictureBox2).BeginInit();
            ((System.ComponentModel.ISupportInitialize)pictureBox3).BeginInit();
            ((System.ComponentModel.ISupportInitialize)pictureBox4).BeginInit();
            tableLayoutPanel4.SuspendLayout();
            panel1.SuspendLayout();
            tableLayoutPanel12.SuspendLayout();
            tableLayoutPanel6.SuspendLayout();
            tableLayoutPanel8.SuspendLayout();
            tableLayoutPanel9.SuspendLayout();
            tableLayoutPanel10.SuspendLayout();
            panel2.SuspendLayout();
            tableLayoutPanel11.SuspendLayout();
            tabControl1.SuspendLayout();
            tabPage1.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)dgvWorkpieceA).BeginInit();
            panelHoleDiagnostics.SuspendLayout();
            tabPageWorkpieceB.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)dgvWorkpieceB).BeginInit();
            tabPageSystemLog.SuspendLayout();
            statusStrip1.SuspendLayout();
            menuStrip1.SuspendLayout();
            SuspendLayout();
            // 
            // tableLayoutPanel1
            // 
            tableLayoutPanel1.BackColor = System.Drawing.Color.FromArgb(10, 22, 31);
            tableLayoutPanel1.CellBorderStyle = System.Windows.Forms.TableLayoutPanelCellBorderStyle.Single;
            tableLayoutPanel1.ColumnCount = 1;
            tableLayoutPanel1.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            tableLayoutPanel1.Controls.Add(tableLayoutPanel2, 0, 0);
            tableLayoutPanel1.Controls.Add(statusStrip1, 0, 1);
            tableLayoutPanel1.Dock = System.Windows.Forms.DockStyle.Fill;
            tableLayoutPanel1.Location = new System.Drawing.Point(0, 28);
            tableLayoutPanel1.Margin = new System.Windows.Forms.Padding(4);
            tableLayoutPanel1.Name = "tableLayoutPanel1";
            tableLayoutPanel1.RowCount = 2;
            tableLayoutPanel1.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100F));
            tableLayoutPanel1.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 20F));
            tableLayoutPanel1.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 20F));
            tableLayoutPanel1.Size = new System.Drawing.Size(1924, 973);
            tableLayoutPanel1.TabIndex = 0;
            // 
            // tableLayoutPanel2
            // 
            tableLayoutPanel2.BackColor = System.Drawing.Color.FromArgb(10, 22, 31);
            tableLayoutPanel2.ColumnCount = 2;
            tableLayoutPanel2.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            tableLayoutPanel2.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Absolute, 600F));
            tableLayoutPanel2.Controls.Add(tableLayoutPanel3, 0, 0);
            tableLayoutPanel2.Controls.Add(tableLayoutPanel4, 1, 0);
            tableLayoutPanel2.Dock = System.Windows.Forms.DockStyle.Fill;
            tableLayoutPanel2.Location = new System.Drawing.Point(5, 5);
            tableLayoutPanel2.Margin = new System.Windows.Forms.Padding(4);
            tableLayoutPanel2.Name = "tableLayoutPanel2";
            tableLayoutPanel2.RowCount = 1;
            tableLayoutPanel2.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100F));
            tableLayoutPanel2.Size = new System.Drawing.Size(1914, 942);
            tableLayoutPanel2.TabIndex = 0;
            // 
            // tableLayoutPanel3
            // 
            tableLayoutPanel3.BackColor = System.Drawing.Color.FromArgb(18, 32, 43);
            tableLayoutPanel3.CellBorderStyle = System.Windows.Forms.TableLayoutPanelCellBorderStyle.Single;
            tableLayoutPanel3.ColumnCount = 2;
            tableLayoutPanel3.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 50F));
            tableLayoutPanel3.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 50F));
            tableLayoutPanel3.Controls.Add(pictureBox1, 0, 0);
            tableLayoutPanel3.Controls.Add(pictureBox2, 1, 0);
            tableLayoutPanel3.Controls.Add(pictureBox3, 0, 1);
            tableLayoutPanel3.Controls.Add(pictureBox4, 1, 1);
            tableLayoutPanel3.Dock = System.Windows.Forms.DockStyle.Fill;
            tableLayoutPanel3.Location = new System.Drawing.Point(4, 4);
            tableLayoutPanel3.Margin = new System.Windows.Forms.Padding(4);
            tableLayoutPanel3.Name = "tableLayoutPanel3";
            tableLayoutPanel3.RowCount = 2;
            tableLayoutPanel3.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 50F));
            tableLayoutPanel3.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 50F));
            tableLayoutPanel3.Size = new System.Drawing.Size(1306, 934);
            tableLayoutPanel3.TabIndex = 0;
            tableLayoutPanel3.Resize += TableLayoutPanel3_Resize;
            // 
            // pictureBox1
            // 
            pictureBox1.BackColor = System.Drawing.Color.Black;
            pictureBox1.Dock = System.Windows.Forms.DockStyle.Fill;
            pictureBox1.Location = new System.Drawing.Point(4, 4);
            pictureBox1.Name = "pictureBox1";
            pictureBox1.Size = new System.Drawing.Size(645, 459);
            pictureBox1.TabIndex = 0;
            pictureBox1.TabStop = false;
            // 
            // pictureBox2
            // 
            pictureBox2.BackColor = System.Drawing.Color.Black;
            pictureBox2.Dock = System.Windows.Forms.DockStyle.Fill;
            pictureBox2.Location = new System.Drawing.Point(656, 4);
            pictureBox2.Name = "pictureBox2";
            pictureBox2.Size = new System.Drawing.Size(646, 459);
            pictureBox2.TabIndex = 1;
            pictureBox2.TabStop = false;
            // 
            // pictureBox3
            // 
            pictureBox3.BackColor = System.Drawing.Color.Black;
            pictureBox3.Dock = System.Windows.Forms.DockStyle.Fill;
            pictureBox3.Location = new System.Drawing.Point(4, 470);
            pictureBox3.Name = "pictureBox3";
            pictureBox3.Size = new System.Drawing.Size(645, 460);
            pictureBox3.TabIndex = 2;
            pictureBox3.TabStop = false;
            // 
            // pictureBox4
            // 
            pictureBox4.BackColor = System.Drawing.Color.Black;
            pictureBox4.Dock = System.Windows.Forms.DockStyle.Fill;
            pictureBox4.Location = new System.Drawing.Point(656, 470);
            pictureBox4.Name = "pictureBox4";
            pictureBox4.Size = new System.Drawing.Size(646, 460);
            pictureBox4.TabIndex = 3;
            pictureBox4.TabStop = false;
            // 
            // tableLayoutPanel4
            // 
            tableLayoutPanel4.BackColor = System.Drawing.Color.FromArgb(10, 22, 31);
            tableLayoutPanel4.CellBorderStyle = System.Windows.Forms.TableLayoutPanelCellBorderStyle.Single;
            tableLayoutPanel4.ColumnCount = 1;
            tableLayoutPanel4.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            tableLayoutPanel4.Controls.Add(lbl_Conclusion, 0, 2);
            tableLayoutPanel4.Controls.Add(panel1, 0, 0);
            tableLayoutPanel4.Controls.Add(tableLayoutPanel6, 0, 1);
            tableLayoutPanel4.Controls.Add(panel2, 0, 3);
            tableLayoutPanel4.Controls.Add(tabControl1, 0, 4);
            tableLayoutPanel4.Dock = System.Windows.Forms.DockStyle.Fill;
            tableLayoutPanel4.Location = new System.Drawing.Point(1318, 4);
            tableLayoutPanel4.Margin = new System.Windows.Forms.Padding(4);
            tableLayoutPanel4.Name = "tableLayoutPanel4";
            tableLayoutPanel4.RowCount = 5;
            tableLayoutPanel4.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 50F));
            tableLayoutPanel4.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 100F));
            tableLayoutPanel4.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Absolute, 50F));
            tableLayoutPanel4.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 6.66666651F));
            tableLayoutPanel4.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 93.3333359F));
            tableLayoutPanel4.Size = new System.Drawing.Size(592, 934);
            tableLayoutPanel4.TabIndex = 1;
            // 
            // lbl_Conclusion
            // 
            lbl_Conclusion.AutoEllipsis = true;
            lbl_Conclusion.AutoSize = true;
            lbl_Conclusion.BackColor = System.Drawing.Color.FromArgb(18, 35, 47);
            lbl_Conclusion.Dock = System.Windows.Forms.DockStyle.Fill;
            lbl_Conclusion.Font = new System.Drawing.Font("微软雅黑", 9.75F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, 134);
            lbl_Conclusion.ForeColor = System.Drawing.Color.FromArgb(92, 199, 214);
            lbl_Conclusion.Location = new System.Drawing.Point(4, 153);
            lbl_Conclusion.Name = "lbl_Conclusion";
            lbl_Conclusion.Size = new System.Drawing.Size(584, 50);
            lbl_Conclusion.TabIndex = 4;
            lbl_Conclusion.Text = "结论:";
            lbl_Conclusion.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            // 
            // panel1
            // 
            panel1.BackColor = System.Drawing.Color.FromArgb(18, 35, 47);
            panel1.Controls.Add(tableLayoutPanel12);
            panel1.Dock = System.Windows.Forms.DockStyle.Fill;
            panel1.Location = new System.Drawing.Point(4, 4);
            panel1.Name = "panel1";
            panel1.Size = new System.Drawing.Size(584, 44);
            panel1.TabIndex = 0;
            // 
            // tableLayoutPanel12
            // 
            tableLayoutPanel12.ColumnCount = 2;
            tableLayoutPanel12.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 25F));
            tableLayoutPanel12.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 75F));
            tableLayoutPanel12.Controls.Add(lbl_CarModel, 1, 0);
            tableLayoutPanel12.Controls.Add(lbl_CurrentProjectName, 0, 0);
            tableLayoutPanel12.Dock = System.Windows.Forms.DockStyle.Fill;
            tableLayoutPanel12.Location = new System.Drawing.Point(0, 0);
            tableLayoutPanel12.Name = "tableLayoutPanel12";
            tableLayoutPanel12.RowCount = 1;
            tableLayoutPanel12.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100F));
            tableLayoutPanel12.Size = new System.Drawing.Size(584, 44);
            tableLayoutPanel12.TabIndex = 3;
            // 
            // lbl_CarModel
            // 
            lbl_CarModel.AutoEllipsis = true;
            lbl_CarModel.AutoSize = true;
            lbl_CarModel.Dock = System.Windows.Forms.DockStyle.Fill;
            lbl_CarModel.Font = new System.Drawing.Font("微软雅黑", 9.75F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, 134);
            lbl_CarModel.ForeColor = System.Drawing.Color.FromArgb(92, 199, 214);
            lbl_CarModel.Location = new System.Drawing.Point(149, 0);
            lbl_CarModel.Name = "lbl_CarModel";
            lbl_CarModel.Size = new System.Drawing.Size(432, 44);
            lbl_CarModel.TabIndex = 0;
            lbl_CarModel.Text = "工件SN：未读取";
            lbl_CarModel.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            // 
            // lbl_CurrentProjectName
            // 
            lbl_CurrentProjectName.AutoEllipsis = true;
            lbl_CurrentProjectName.AutoSize = true;
            lbl_CurrentProjectName.Dock = System.Windows.Forms.DockStyle.Fill;
            lbl_CurrentProjectName.Font = new System.Drawing.Font("微软雅黑", 9.75F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, 134);
            lbl_CurrentProjectName.ForeColor = System.Drawing.Color.FromArgb(92, 199, 214);
            lbl_CurrentProjectName.Location = new System.Drawing.Point(3, 0);
            lbl_CurrentProjectName.Name = "lbl_CurrentProjectName";
            lbl_CurrentProjectName.Size = new System.Drawing.Size(140, 44);
            lbl_CurrentProjectName.TabIndex = 1;
            lbl_CurrentProjectName.Text = "None";
            lbl_CurrentProjectName.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            // 
            // tableLayoutPanel6
            // 
            tableLayoutPanel6.BackColor = System.Drawing.Color.FromArgb(10, 22, 31);
            tableLayoutPanel6.ColumnCount = 3;
            tableLayoutPanel6.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 33.3333321F));
            tableLayoutPanel6.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 33.3333321F));
            tableLayoutPanel6.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 33.3333321F));
            tableLayoutPanel6.Controls.Add(tableLayoutPanel8, 0, 0);
            tableLayoutPanel6.Controls.Add(tableLayoutPanel9, 1, 0);
            tableLayoutPanel6.Controls.Add(tableLayoutPanel10, 2, 0);
            tableLayoutPanel6.Dock = System.Windows.Forms.DockStyle.Fill;
            tableLayoutPanel6.Location = new System.Drawing.Point(4, 55);
            tableLayoutPanel6.Name = "tableLayoutPanel6";
            tableLayoutPanel6.RowCount = 1;
            tableLayoutPanel6.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100F));
            tableLayoutPanel6.Size = new System.Drawing.Size(584, 94);
            tableLayoutPanel6.TabIndex = 1;
            // 
            // tableLayoutPanel8
            // 
            tableLayoutPanel8.ColumnCount = 1;
            tableLayoutPanel8.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 50F));
            tableLayoutPanel8.Controls.Add(label7, 0, 1);
            tableLayoutPanel8.Controls.Add(lbl_OKCount, 0, 0);
            tableLayoutPanel8.Dock = System.Windows.Forms.DockStyle.Fill;
            tableLayoutPanel8.Location = new System.Drawing.Point(3, 3);
            tableLayoutPanel8.Name = "tableLayoutPanel8";
            tableLayoutPanel8.RowCount = 2;
            tableLayoutPanel8.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 50F));
            tableLayoutPanel8.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 50F));
            tableLayoutPanel8.Size = new System.Drawing.Size(188, 88);
            tableLayoutPanel8.TabIndex = 6;
            // 
            // label7
            // 
            label7.AutoSize = true;
            label7.Dock = System.Windows.Forms.DockStyle.Fill;
            label7.Font = new System.Drawing.Font("微软雅黑", 11F, System.Drawing.FontStyle.Bold);
            label7.Location = new System.Drawing.Point(3, 44);
            label7.Name = "label7";
            label7.Size = new System.Drawing.Size(182, 44);
            label7.TabIndex = 3;
            label7.Text = "今日OK";
            label7.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
            // 
            // lbl_OKCount
            // 
            lbl_OKCount.AutoSize = true;
            lbl_OKCount.Dock = System.Windows.Forms.DockStyle.Fill;
            lbl_OKCount.Font = new System.Drawing.Font("微软雅黑", 11F, System.Drawing.FontStyle.Bold);
            lbl_OKCount.ForeColor = System.Drawing.Color.FromArgb(73, 190, 137);
            lbl_OKCount.Location = new System.Drawing.Point(3, 0);
            lbl_OKCount.Name = "lbl_OKCount";
            lbl_OKCount.Size = new System.Drawing.Size(182, 44);
            lbl_OKCount.TabIndex = 2;
            lbl_OKCount.Text = "0";
            lbl_OKCount.TextAlign = System.Drawing.ContentAlignment.BottomCenter;
            // 
            // tableLayoutPanel9
            // 
            tableLayoutPanel9.ColumnCount = 1;
            tableLayoutPanel9.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 50F));
            tableLayoutPanel9.Controls.Add(label9, 0, 1);
            tableLayoutPanel9.Controls.Add(lbl_NGCount, 0, 0);
            tableLayoutPanel9.Dock = System.Windows.Forms.DockStyle.Fill;
            tableLayoutPanel9.Location = new System.Drawing.Point(197, 3);
            tableLayoutPanel9.Name = "tableLayoutPanel9";
            tableLayoutPanel9.RowCount = 2;
            tableLayoutPanel9.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 50F));
            tableLayoutPanel9.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 50F));
            tableLayoutPanel9.Size = new System.Drawing.Size(188, 88);
            tableLayoutPanel9.TabIndex = 7;
            // 
            // label9
            // 
            label9.AutoSize = true;
            label9.Dock = System.Windows.Forms.DockStyle.Fill;
            label9.Font = new System.Drawing.Font("微软雅黑", 11F, System.Drawing.FontStyle.Bold);
            label9.Location = new System.Drawing.Point(3, 44);
            label9.Name = "label9";
            label9.Size = new System.Drawing.Size(182, 44);
            label9.TabIndex = 3;
            label9.Text = "今日NG";
            label9.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
            // 
            // lbl_NGCount
            // 
            lbl_NGCount.AutoSize = true;
            lbl_NGCount.Dock = System.Windows.Forms.DockStyle.Fill;
            lbl_NGCount.Font = new System.Drawing.Font("微软雅黑", 11F, System.Drawing.FontStyle.Bold);
            lbl_NGCount.ForeColor = System.Drawing.Color.FromArgb(239, 91, 91);
            lbl_NGCount.Location = new System.Drawing.Point(3, 0);
            lbl_NGCount.Name = "lbl_NGCount";
            lbl_NGCount.Size = new System.Drawing.Size(182, 44);
            lbl_NGCount.TabIndex = 2;
            lbl_NGCount.Text = "0";
            lbl_NGCount.TextAlign = System.Drawing.ContentAlignment.BottomCenter;
            // 
            // tableLayoutPanel10
            // 
            tableLayoutPanel10.ColumnCount = 1;
            tableLayoutPanel10.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 50F));
            tableLayoutPanel10.Controls.Add(label11, 0, 1);
            tableLayoutPanel10.Controls.Add(lbl_ErrorCount, 0, 0);
            tableLayoutPanel10.Dock = System.Windows.Forms.DockStyle.Fill;
            tableLayoutPanel10.Location = new System.Drawing.Point(391, 3);
            tableLayoutPanel10.Name = "tableLayoutPanel10";
            tableLayoutPanel10.RowCount = 2;
            tableLayoutPanel10.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 50F));
            tableLayoutPanel10.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 50F));
            tableLayoutPanel10.Size = new System.Drawing.Size(190, 88);
            tableLayoutPanel10.TabIndex = 8;
            // 
            // label11
            // 
            label11.AutoSize = true;
            label11.Dock = System.Windows.Forms.DockStyle.Fill;
            label11.Font = new System.Drawing.Font("微软雅黑", 11F, System.Drawing.FontStyle.Bold);
            label11.Location = new System.Drawing.Point(3, 44);
            label11.Name = "label11";
            label11.Size = new System.Drawing.Size(184, 44);
            label11.TabIndex = 3;
            label11.Text = "今日异常";
            label11.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
            // 
            // lbl_ErrorCount
            // 
            lbl_ErrorCount.AutoSize = true;
            lbl_ErrorCount.Dock = System.Windows.Forms.DockStyle.Fill;
            lbl_ErrorCount.Font = new System.Drawing.Font("微软雅黑", 11F, System.Drawing.FontStyle.Bold);
            lbl_ErrorCount.ForeColor = System.Drawing.Color.FromArgb(232, 178, 72);
            lbl_ErrorCount.Location = new System.Drawing.Point(3, 0);
            lbl_ErrorCount.Name = "lbl_ErrorCount";
            lbl_ErrorCount.Size = new System.Drawing.Size(184, 44);
            lbl_ErrorCount.TabIndex = 2;
            lbl_ErrorCount.Text = "0";
            lbl_ErrorCount.TextAlign = System.Drawing.ContentAlignment.BottomCenter;
            // 
            // panel2
            // 
            panel2.BackColor = System.Drawing.Color.FromArgb(18, 35, 47);
            panel2.Controls.Add(tableLayoutPanel11);
            panel2.Dock = System.Windows.Forms.DockStyle.Fill;
            panel2.Location = new System.Drawing.Point(4, 207);
            panel2.Name = "panel2";
            panel2.Size = new System.Drawing.Size(584, 42);
            panel2.TabIndex = 2;
            // 
            // tableLayoutPanel11
            // 
            tableLayoutPanel11.ColumnCount = 1;
            tableLayoutPanel11.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 100F));
            tableLayoutPanel11.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Absolute, 20F));
            tableLayoutPanel11.Controls.Add(lbl_ActionName, 0, 0);
            tableLayoutPanel11.Dock = System.Windows.Forms.DockStyle.Fill;
            tableLayoutPanel11.Location = new System.Drawing.Point(0, 0);
            tableLayoutPanel11.Name = "tableLayoutPanel11";
            tableLayoutPanel11.RowCount = 1;
            tableLayoutPanel11.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 100F));
            tableLayoutPanel11.Size = new System.Drawing.Size(584, 42);
            tableLayoutPanel11.TabIndex = 2;
            // 
            // lbl_ActionName
            // 
            lbl_ActionName.AutoSize = true;
            lbl_ActionName.Dock = System.Windows.Forms.DockStyle.Fill;
            lbl_ActionName.Font = new System.Drawing.Font("微软雅黑", 9.75F, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Point, 134);
            lbl_ActionName.ForeColor = System.Drawing.Color.FromArgb(225, 235, 242);
            lbl_ActionName.Location = new System.Drawing.Point(3, 0);
            lbl_ActionName.Name = "lbl_ActionName";
            lbl_ActionName.Size = new System.Drawing.Size(578, 42);
            lbl_ActionName.TabIndex = 1;
            lbl_ActionName.Text = "None";
            lbl_ActionName.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
            // 
            // tabControl1
            // 
            tabControl1.Controls.Add(tabPage1);
            tabControl1.Controls.Add(tabPageWorkpieceB);
            tabControl1.Controls.Add(tabPageSystemLog);
            tabControl1.Dock = System.Windows.Forms.DockStyle.Fill;
            tabControl1.Location = new System.Drawing.Point(4, 256);
            tabControl1.Name = "tabControl1";
            tabControl1.SelectedIndex = 0;
            tabControl1.Size = new System.Drawing.Size(584, 674);
            tabControl1.TabIndex = 3;
            tabControl1.SelectedIndexChanged += DiagnosticTabs_SelectedIndexChanged;
            // 
            // tabPage1
            // 
            tabPage1.BackColor = System.Drawing.Color.FromArgb(18, 32, 43);
            tabPage1.Controls.Add(dgvWorkpieceA);
            tabPage1.Controls.Add(panelHoleDiagnostics);
            tabPage1.Location = new System.Drawing.Point(4, 26);
            tabPage1.Name = "tabPage1";
            tabPage1.Padding = new System.Windows.Forms.Padding(3);
            tabPage1.Size = new System.Drawing.Size(576, 644);
            tabPage1.TabIndex = 0;
            tabPage1.Text = "工件A";
            // 
            // dgvWorkpieceA
            //
            dgvWorkpieceA.AllowUserToAddRows = false;
            dgvWorkpieceA.AllowUserToDeleteRows = false;
            dgvWorkpieceA.AllowUserToOrderColumns = false;
            dgvWorkpieceA.AllowUserToResizeColumns = false;
            dgvWorkpieceA.AllowUserToResizeRows = false;
            dgvWorkpieceA.AutoGenerateColumns = false;
            dgvWorkpieceA.AutoSizeColumnsMode = System.Windows.Forms.DataGridViewAutoSizeColumnsMode.None;
            dgvWorkpieceA.AutoSizeRowsMode = System.Windows.Forms.DataGridViewAutoSizeRowsMode.None;
            dgvWorkpieceA.BackgroundColor = System.Drawing.Color.FromArgb(18, 32, 43);
            dgvWorkpieceA.BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle;
            dgvWorkpieceA.CellBorderStyle = System.Windows.Forms.DataGridViewCellBorderStyle.SingleHorizontal;
            dgvWorkpieceA.ColumnHeadersBorderStyle = System.Windows.Forms.DataGridViewHeaderBorderStyle.None;
            dgvWorkpieceA.AdvancedColumnHeadersBorderStyle.Bottom = System.Windows.Forms.DataGridViewAdvancedCellBorderStyle.Single;
            diagnosticHeaderStyleA.Alignment = System.Windows.Forms.DataGridViewContentAlignment.MiddleLeft;
            diagnosticHeaderStyleA.BackColor = System.Drawing.SystemColors.Window;
            diagnosticHeaderStyleA.ForeColor = System.Drawing.SystemColors.ControlText;
            diagnosticHeaderStyleA.SelectionBackColor = System.Drawing.SystemColors.Window;
            diagnosticHeaderStyleA.SelectionForeColor = System.Drawing.SystemColors.ControlText;
            diagnosticHeaderStyleA.WrapMode = System.Windows.Forms.DataGridViewTriState.False;
            dgvWorkpieceA.ColumnHeadersDefaultCellStyle = diagnosticHeaderStyleA;
            dgvWorkpieceA.ColumnHeadersHeight = 24;
            dgvWorkpieceA.ColumnHeadersHeightSizeMode = System.Windows.Forms.DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            dgvWorkpieceA.Columns.AddRange(new System.Windows.Forms.DataGridViewColumn[] { columnSopStepNo, columnSopHoleId, columnSopLane, columnSopElapsed, columnSopStatus, columnSopStatusB, columnDiagnosticVisual, columnDiagnosticTiming, columnDiagnosticForce, columnDiagnosticSequence, columnDiagnosticReason, columnDiagnosticTakt });
            diagnosticCellStyleA.Alignment = System.Windows.Forms.DataGridViewContentAlignment.MiddleLeft;
            diagnosticCellStyleA.BackColor = System.Drawing.Color.FromArgb(18, 32, 43);
            diagnosticCellStyleA.ForeColor = System.Drawing.Color.FromArgb(225, 235, 242);
            diagnosticCellStyleA.SelectionBackColor = System.Drawing.SystemColors.Highlight;
            diagnosticCellStyleA.SelectionForeColor = System.Drawing.SystemColors.HighlightText;
            diagnosticCellStyleA.WrapMode = System.Windows.Forms.DataGridViewTriState.False;
            dgvWorkpieceA.DefaultCellStyle = diagnosticCellStyleA;
            dgvWorkpieceA.Dock = System.Windows.Forms.DockStyle.Fill;
            dgvWorkpieceA.EnableHeadersVisualStyles = false;
            dgvWorkpieceA.ForeColor = System.Drawing.Color.FromArgb(225, 235, 242);
            dgvWorkpieceA.GridColor = System.Drawing.Color.FromArgb(65, 83, 96);
            dgvWorkpieceA.Location = new System.Drawing.Point(3, 35);
            dgvWorkpieceA.MultiSelect = false;
            dgvWorkpieceA.Name = "dgvWorkpieceA";
            dgvWorkpieceA.ReadOnly = true;
            dgvWorkpieceA.RowHeadersVisible = false;
            dgvWorkpieceA.RowTemplate.Height = 22;
            dgvWorkpieceA.RowTemplate.Resizable = System.Windows.Forms.DataGridViewTriState.False;
            dgvWorkpieceA.SelectionMode = System.Windows.Forms.DataGridViewSelectionMode.FullRowSelect;
            dgvWorkpieceA.ShowCellToolTips = true;
            dgvWorkpieceA.Size = new System.Drawing.Size(570, 606);
            dgvWorkpieceA.TabIndex = 1;
            dgvWorkpieceA.SelectionChanged += DiagnosticGrid_SelectionChanged;
            dgvWorkpieceA.SizeChanged += DiagnosticTable_SizeChanged;
            // 
            // columnSopStepNo
            // 
            columnSopStepNo.HeaderText = "孔位";
            columnSopStepNo.Name = "columnSopStepNo";
            columnSopStepNo.SortMode = System.Windows.Forms.DataGridViewColumnSortMode.NotSortable;
            columnSopStepNo.Width = 88;
            // 
            // columnSopHoleId
            // 
            columnSopHoleId.HeaderText = "孔位";
            columnSopHoleId.Visible = false;
            columnSopHoleId.Name = "columnSopHoleId";
            columnSopHoleId.SortMode = System.Windows.Forms.DataGridViewColumnSortMode.NotSortable;
            columnSopHoleId.Width = 60;
            // 
            // columnSopLane
            // 
            columnSopLane.HeaderText = "通路";
            columnSopLane.Visible = false;
            columnSopLane.Name = "columnSopLane";
            columnSopLane.SortMode = System.Windows.Forms.DataGridViewColumnSortMode.NotSortable;
            columnSopLane.Width = 60;
            // 
            // columnSopElapsed
            // 
            columnSopElapsed.HeaderText = "动作耗时";
            columnSopElapsed.Visible = false;
            columnSopElapsed.Name = "columnSopElapsed";
            columnSopElapsed.SortMode = System.Windows.Forms.DataGridViewColumnSortMode.NotSortable;
            columnSopElapsed.Width = 60;
            // 
            // columnSopStatus
            // 
            columnSopStatus.HeaderText = "工件A";
            columnSopStatus.Visible = false;
            columnSopStatus.Name = "columnSopStatus";
            columnSopStatus.SortMode = System.Windows.Forms.DataGridViewColumnSortMode.NotSortable;
            columnSopStatus.Width = 60;
            // 
            // columnSopStatusB
            // 
            columnSopStatusB.HeaderText = "工件B";
            columnSopStatusB.Visible = false;
            columnSopStatusB.Name = "columnSopStatusB";
            columnSopStatusB.SortMode = System.Windows.Forms.DataGridViewColumnSortMode.NotSortable;
            columnSopStatusB.Width = 60;
            // 
            // columnDiagnosticVisual
            // 
            columnDiagnosticVisual.HeaderText = "视觉";
            columnDiagnosticVisual.Name = "columnDiagnosticVisual";
            columnDiagnosticVisual.SortMode = System.Windows.Forms.DataGridViewColumnSortMode.NotSortable;
            columnDiagnosticVisual.Width = 68;
            // 
            // columnDiagnosticTiming
            // 
            columnDiagnosticTiming.HeaderText = "起止";
            columnDiagnosticTiming.Name = "columnDiagnosticTiming";
            columnDiagnosticTiming.SortMode = System.Windows.Forms.DataGridViewColumnSortMode.NotSortable;
            columnDiagnosticTiming.Width = 68;
            // 
            // columnDiagnosticForce
            // 
            columnDiagnosticForce.HeaderText = "拉力";
            columnDiagnosticForce.Name = "columnDiagnosticForce";
            columnDiagnosticForce.SortMode = System.Windows.Forms.DataGridViewColumnSortMode.NotSortable;
            columnDiagnosticForce.Width = 68;
            // 
            // columnDiagnosticSequence
            // 
            columnDiagnosticSequence.HeaderText = "顺序";
            columnDiagnosticSequence.Name = "columnDiagnosticSequence";
            columnDiagnosticSequence.SortMode = System.Windows.Forms.DataGridViewColumnSortMode.NotSortable;
            columnDiagnosticSequence.Width = 68;
            // 
            // columnDiagnosticReason
            // 
            columnDiagnosticReason.HeaderText = "原因／动作";
            columnDiagnosticReason.Name = "columnDiagnosticReason";
            columnDiagnosticReason.SortMode = System.Windows.Forms.DataGridViewColumnSortMode.NotSortable;
            columnDiagnosticReason.Width = 180;
            // columnDiagnosticTakt
            columnDiagnosticTakt.HeaderText = "节拍(s)";
            columnDiagnosticTakt.Name = "columnDiagnosticTakt";
            columnDiagnosticTakt.SortMode = System.Windows.Forms.DataGridViewColumnSortMode.NotSortable;
            columnDiagnosticTakt.Width = 78;
            columnDiagnosticTakt.DisplayIndex = 10;
            columnDiagnosticTakt.ToolTipText = "上一孔完成至当前孔完成的耗时；首孔从工件开始计时。";
            // 
            // panelHoleDiagnostics
            // 
            panelHoleDiagnostics.Controls.Add(lblDiagnosticCycle);
            panelHoleDiagnostics.Controls.Add(lblWorkpieceElapsedA);
            panelHoleDiagnostics.Dock = System.Windows.Forms.DockStyle.Top;
            panelHoleDiagnostics.Location = new System.Drawing.Point(3, 3);
            panelHoleDiagnostics.Name = "panelHoleDiagnostics";
            panelHoleDiagnostics.Size = new System.Drawing.Size(570, 56);
            panelHoleDiagnostics.TabIndex = 2;
            // 
            // lblDiagnosticCycle
            // 
            lblDiagnosticCycle.Dock = System.Windows.Forms.DockStyle.Fill;
            lblDiagnosticCycle.ForeColor = System.Drawing.Color.Silver;
            lblDiagnosticCycle.Location = new System.Drawing.Point(0, 0);
            lblDiagnosticCycle.Name = "lblDiagnosticCycle";
            lblDiagnosticCycle.Size = new System.Drawing.Size(470, 32);
            lblDiagnosticCycle.TabIndex = 0;
            lblDiagnosticCycle.Text = "等待启动";
            lblDiagnosticCycle.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            // lblWorkpieceElapsedA
            lblWorkpieceElapsedA.Dock = System.Windows.Forms.DockStyle.Bottom;
            lblWorkpieceElapsedA.ForeColor = System.Drawing.Color.FromArgb(89, 217, 239);
            lblWorkpieceElapsedA.Name = "lblWorkpieceElapsedA";
            lblWorkpieceElapsedA.Size = new System.Drawing.Size(570, 24);
            lblWorkpieceElapsedA.Text = "整件耗时：—";
            lblWorkpieceElapsedA.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            //
            // tabPageWorkpieceB
            //
            tabPageWorkpieceB.BackColor = System.Drawing.Color.FromArgb(18, 32, 43);
            tabPageWorkpieceB.Controls.Add(dgvWorkpieceB);
            tabPageWorkpieceB.Controls.Add(lblWorkpieceElapsedB);
            tabPageWorkpieceB.Controls.Add(lblDiagnosticCycleB);
            tabPageWorkpieceB.Location = new System.Drawing.Point(4, 26);
            tabPageWorkpieceB.Name = "tabPageWorkpieceB";
            tabPageWorkpieceB.Padding = new System.Windows.Forms.Padding(3);
            tabPageWorkpieceB.Size = new System.Drawing.Size(576, 644);
            tabPageWorkpieceB.TabIndex = 1;
            tabPageWorkpieceB.Text = "工件B";
            //
            // dgvWorkpieceB
            //
            dgvWorkpieceB.AllowUserToAddRows = false;
            dgvWorkpieceB.AllowUserToDeleteRows = false;
            dgvWorkpieceB.AllowUserToOrderColumns = false;
            dgvWorkpieceB.AllowUserToResizeColumns = false;
            dgvWorkpieceB.AllowUserToResizeRows = false;
            dgvWorkpieceB.AutoGenerateColumns = false;
            dgvWorkpieceB.AutoSizeColumnsMode = System.Windows.Forms.DataGridViewAutoSizeColumnsMode.None;
            dgvWorkpieceB.AutoSizeRowsMode = System.Windows.Forms.DataGridViewAutoSizeRowsMode.None;
            dgvWorkpieceB.BackgroundColor = System.Drawing.Color.FromArgb(18, 32, 43);
            dgvWorkpieceB.BorderStyle = System.Windows.Forms.BorderStyle.FixedSingle;
            dgvWorkpieceB.CellBorderStyle = System.Windows.Forms.DataGridViewCellBorderStyle.SingleHorizontal;
            dgvWorkpieceB.ColumnHeadersBorderStyle = System.Windows.Forms.DataGridViewHeaderBorderStyle.None;
            dgvWorkpieceB.AdvancedColumnHeadersBorderStyle.Bottom = System.Windows.Forms.DataGridViewAdvancedCellBorderStyle.Single;
            diagnosticHeaderStyleB.Alignment = System.Windows.Forms.DataGridViewContentAlignment.MiddleLeft;
            diagnosticHeaderStyleB.BackColor = System.Drawing.SystemColors.Window;
            diagnosticHeaderStyleB.ForeColor = System.Drawing.SystemColors.ControlText;
            diagnosticHeaderStyleB.SelectionBackColor = System.Drawing.SystemColors.Window;
            diagnosticHeaderStyleB.SelectionForeColor = System.Drawing.SystemColors.ControlText;
            diagnosticHeaderStyleB.WrapMode = System.Windows.Forms.DataGridViewTriState.False;
            dgvWorkpieceB.ColumnHeadersDefaultCellStyle = diagnosticHeaderStyleB;
            dgvWorkpieceB.ColumnHeadersHeight = 24;
            dgvWorkpieceB.ColumnHeadersHeightSizeMode = System.Windows.Forms.DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            dgvWorkpieceB.Columns.AddRange(new System.Windows.Forms.DataGridViewColumn[] { columnBStepNo, columnBHoleId, columnBLane, columnBElapsed, columnBStatusA, columnBStatusB, columnBVisual, columnBTiming, columnBForce, columnBSequence, columnBReason, columnBTakt });
            diagnosticCellStyleB.Alignment = System.Windows.Forms.DataGridViewContentAlignment.MiddleLeft;
            diagnosticCellStyleB.BackColor = System.Drawing.Color.FromArgb(18, 32, 43);
            diagnosticCellStyleB.ForeColor = System.Drawing.Color.FromArgb(225, 235, 242);
            diagnosticCellStyleB.SelectionBackColor = System.Drawing.SystemColors.Highlight;
            diagnosticCellStyleB.SelectionForeColor = System.Drawing.SystemColors.HighlightText;
            diagnosticCellStyleB.WrapMode = System.Windows.Forms.DataGridViewTriState.False;
            dgvWorkpieceB.DefaultCellStyle = diagnosticCellStyleB;
            dgvWorkpieceB.Dock = System.Windows.Forms.DockStyle.Fill;
            dgvWorkpieceB.EnableHeadersVisualStyles = false;
            dgvWorkpieceB.ForeColor = System.Drawing.Color.FromArgb(225, 235, 242);
            dgvWorkpieceB.GridColor = System.Drawing.Color.FromArgb(65, 83, 96);
            dgvWorkpieceB.Location = new System.Drawing.Point(3, 35);
            dgvWorkpieceB.MultiSelect = false;
            dgvWorkpieceB.Name = "dgvWorkpieceB";
            dgvWorkpieceB.ReadOnly = true;
            dgvWorkpieceB.RowHeadersVisible = false;
            dgvWorkpieceB.RowTemplate.Height = 22;
            dgvWorkpieceB.RowTemplate.Resizable = System.Windows.Forms.DataGridViewTriState.False;
            dgvWorkpieceB.SelectionMode = System.Windows.Forms.DataGridViewSelectionMode.FullRowSelect;
            dgvWorkpieceB.ShowCellToolTips = true;
            dgvWorkpieceB.Size = new System.Drawing.Size(570, 606);
            dgvWorkpieceB.TabIndex = 0;
            dgvWorkpieceB.SelectionChanged += DiagnosticGrid_SelectionChanged;
            dgvWorkpieceB.SizeChanged += DiagnosticTable_SizeChanged;
            //
            // lblDiagnosticCycleB
            //
            lblDiagnosticCycleB.Dock = System.Windows.Forms.DockStyle.Top;
            lblDiagnosticCycleB.ForeColor = System.Drawing.Color.Silver;
            lblDiagnosticCycleB.Name = "lblDiagnosticCycleB";
            lblDiagnosticCycleB.Size = new System.Drawing.Size(570, 32);
            lblDiagnosticCycleB.Text = "等待启动";
            lblDiagnosticCycleB.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            columnBStepNo.HeaderText = "孔位";
            columnBStepNo.Name = "columnBStepNo";
            columnBStepNo.SortMode = System.Windows.Forms.DataGridViewColumnSortMode.NotSortable;
            columnBStepNo.Width = 88;
            columnBHoleId.HeaderText = "孔位";
            columnBHoleId.Visible = false;
            columnBHoleId.Name = "columnBHoleId";
            columnBHoleId.SortMode = System.Windows.Forms.DataGridViewColumnSortMode.NotSortable;
            columnBHoleId.Width = 60;
            columnBLane.HeaderText = "通路";
            columnBLane.Visible = false;
            columnBLane.Name = "columnBLane";
            columnBLane.SortMode = System.Windows.Forms.DataGridViewColumnSortMode.NotSortable;
            columnBLane.Width = 60;
            columnBElapsed.HeaderText = "动作耗时";
            columnBElapsed.Visible = false;
            columnBElapsed.Name = "columnBElapsed";
            columnBElapsed.SortMode = System.Windows.Forms.DataGridViewColumnSortMode.NotSortable;
            columnBElapsed.Width = 60;
            columnBStatusA.HeaderText = "工件A";
            columnBStatusA.Visible = false;
            columnBStatusA.Name = "columnBStatusA";
            columnBStatusA.SortMode = System.Windows.Forms.DataGridViewColumnSortMode.NotSortable;
            columnBStatusA.Width = 60;
            columnBStatusB.HeaderText = "工件B";
            columnBStatusB.Visible = false;
            columnBStatusB.Name = "columnBStatusB";
            columnBStatusB.SortMode = System.Windows.Forms.DataGridViewColumnSortMode.NotSortable;
            columnBStatusB.Width = 60;
            columnBVisual.HeaderText = "视觉";
            columnBVisual.Name = "columnBVisual";
            columnBVisual.SortMode = System.Windows.Forms.DataGridViewColumnSortMode.NotSortable;
            columnBVisual.Width = 68;
            columnBTiming.HeaderText = "起止";
            columnBTiming.Name = "columnBTiming";
            columnBTiming.SortMode = System.Windows.Forms.DataGridViewColumnSortMode.NotSortable;
            columnBTiming.Width = 68;
            columnBForce.HeaderText = "拉力";
            columnBForce.Name = "columnBForce";
            columnBForce.SortMode = System.Windows.Forms.DataGridViewColumnSortMode.NotSortable;
            columnBForce.Width = 68;
            columnBSequence.HeaderText = "顺序";
            columnBSequence.Name = "columnBSequence";
            columnBSequence.SortMode = System.Windows.Forms.DataGridViewColumnSortMode.NotSortable;
            columnBSequence.Width = 68;
            columnBReason.HeaderText = "原因／动作";
            columnBReason.Name = "columnBReason";
            columnBReason.SortMode = System.Windows.Forms.DataGridViewColumnSortMode.NotSortable;
            columnBReason.Width = 180;
            // columnBTakt
            columnBTakt.HeaderText = "节拍(s)";
            columnBTakt.Name = "columnBTakt";
            columnBTakt.SortMode = System.Windows.Forms.DataGridViewColumnSortMode.NotSortable;
            columnBTakt.Width = 78;
            columnBTakt.DisplayIndex = 10;
            columnBTakt.ToolTipText = "上一孔完成至当前孔完成的耗时；首孔从工件开始计时。";
            // lblWorkpieceElapsedB
            lblWorkpieceElapsedB.Dock = System.Windows.Forms.DockStyle.Top;
            lblWorkpieceElapsedB.ForeColor = System.Drawing.Color.FromArgb(89, 217, 239);
            lblWorkpieceElapsedB.Name = "lblWorkpieceElapsedB";
            lblWorkpieceElapsedB.Size = new System.Drawing.Size(570, 24);
            lblWorkpieceElapsedB.Text = "整件耗时：—";
            lblWorkpieceElapsedB.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            // 
            // tabPageSystemLog
            // 
            tabPageSystemLog.BackColor = System.Drawing.Color.FromArgb(12, 24, 33);
            tabPageSystemLog.Controls.Add(txt_SystemLog);
            tabPageSystemLog.Location = new System.Drawing.Point(4, 26);
            tabPageSystemLog.Name = "tabPageSystemLog";
            tabPageSystemLog.Padding = new System.Windows.Forms.Padding(3);
            tabPageSystemLog.Size = new System.Drawing.Size(576, 644);
            tabPageSystemLog.TabIndex = 3;
            tabPageSystemLog.Text = "整体日志";
            // 
            // txt_SystemLog
            // 
            txt_SystemLog.BackColor = System.Drawing.Color.FromArgb(12, 24, 33);
            txt_SystemLog.Dock = System.Windows.Forms.DockStyle.Fill;
            txt_SystemLog.ForeColor = System.Drawing.Color.FromArgb(168, 205, 219);
            txt_SystemLog.Location = new System.Drawing.Point(3, 3);
            txt_SystemLog.Multiline = true;
            txt_SystemLog.Name = "txt_SystemLog";
            txt_SystemLog.ReadOnly = true;
            txt_SystemLog.ScrollBars = System.Windows.Forms.ScrollBars.Vertical;
            txt_SystemLog.Size = new System.Drawing.Size(570, 638);
            txt_SystemLog.TabIndex = 1;
            // 
            // statusStrip1
            // 
            statusStrip1.BackColor = System.Drawing.Color.FromArgb(18, 35, 47);
            statusStrip1.ForeColor = System.Drawing.Color.FromArgb(225, 235, 242);
            statusStrip1.Items.AddRange(new System.Windows.Forms.ToolStripItem[] { Ts_Camera, Ts_AidtResults, Ts_Plc1, Ts_Plc2, Ts_SoftwareVersion, Ts_AidtVersion });
            statusStrip1.Location = new System.Drawing.Point(1, 952);
            statusStrip1.Name = "statusStrip1";
            statusStrip1.ShowItemToolTips = true;
            statusStrip1.Size = new System.Drawing.Size(1922, 20);
            statusStrip1.TabIndex = 1;
            statusStrip1.Text = "statusStrip1";
            // 
            // Ts_Camera
            // 
            Ts_Camera.BackColor = System.Drawing.Color.Red;
            Ts_Camera.ForeColor = System.Drawing.Color.White;
            Ts_Camera.Name = "Ts_Camera";
            Ts_Camera.Size = new System.Drawing.Size(68, 15);
            Ts_Camera.Text = "相机未连接";
            // 
            // Ts_AidtResults
            // 
            Ts_AidtResults.BackColor = System.Drawing.Color.DimGray;
            Ts_AidtResults.ForeColor = System.Drawing.Color.White;
            Ts_AidtResults.Name = "Ts_AidtResults";
            Ts_AidtResults.Size = new System.Drawing.Size(149, 15);
            Ts_AidtResults.Text = "AIDT结果：A等待 / B等待";
            // 
            // Ts_Plc1
            // 
            Ts_Plc1.BackColor = System.Drawing.Color.DimGray;
            Ts_Plc1.ForeColor = System.Drawing.Color.White;
            Ts_Plc1.Name = "Ts_Plc1";
            Ts_Plc1.Size = new System.Drawing.Size(171, 15);
            Ts_Plc1.Text = "PLC1(CAM1+CAM2)：未启用";
            // 
            // Ts_Plc2
            // 
            Ts_Plc2.BackColor = System.Drawing.Color.DimGray;
            Ts_Plc2.ForeColor = System.Drawing.Color.White;
            Ts_Plc2.Name = "Ts_Plc2";
            Ts_Plc2.Size = new System.Drawing.Size(171, 15);
            Ts_Plc2.Text = "PLC2(CAM3+CAM4)：未启用";
            // 
            // Ts_SoftwareVersion
            // 
            Ts_SoftwareVersion.ForeColor = System.Drawing.Color.FromArgb(168, 205, 219);
            Ts_SoftwareVersion.Name = "Ts_SoftwareVersion";
            Ts_SoftwareVersion.Size = new System.Drawing.Size(1216, 15);
            Ts_SoftwareVersion.Spring = true;
            Ts_SoftwareVersion.Text = "软件版本：V1.0.2.4";
            Ts_SoftwareVersion.TextAlign = System.Drawing.ContentAlignment.MiddleRight;
            // 
            // Ts_AidtVersion
            // 
            Ts_AidtVersion.ForeColor = System.Drawing.Color.FromArgb(168, 205, 219);
            Ts_AidtVersion.Name = "Ts_AidtVersion";
            Ts_AidtVersion.Padding = new System.Windows.Forms.Padding(12, 0, 0, 0);
            Ts_AidtVersion.Size = new System.Drawing.Size(132, 15);
            Ts_AidtVersion.Text = "AIDT包版本：未识别";
            // 
            // StartDetectionToolStripMenuItem
            // 
            StartDetectionToolStripMenuItem.BackColor = System.Drawing.Color.FromArgb(18, 35, 47);
            StartDetectionToolStripMenuItem.ForeColor = System.Drawing.Color.White;
            StartDetectionToolStripMenuItem.Name = "StartDetectionToolStripMenuItem";
            StartDetectionToolStripMenuItem.Size = new System.Drawing.Size(190, 24);
            StartDetectionToolStripMenuItem.Text = "开始检测";
            StartDetectionToolStripMenuItem.Click += Btn_StartMultiCamera_Click;
            // 
            // StopDetectionToolStripMenuItem
            // 
            StopDetectionToolStripMenuItem.BackColor = System.Drawing.Color.FromArgb(18, 35, 47);
            StopDetectionToolStripMenuItem.Enabled = false;
            StopDetectionToolStripMenuItem.ForeColor = System.Drawing.Color.Gray;
            StopDetectionToolStripMenuItem.Name = "StopDetectionToolStripMenuItem";
            StopDetectionToolStripMenuItem.Size = new System.Drawing.Size(190, 24);
            StopDetectionToolStripMenuItem.Text = "停止检测";
            StopDetectionToolStripMenuItem.Click += Btn_StopMultiCamera_Click;
            // 
            // ManualWorkpieceCycleToolStripMenuItem
            // 
            ManualWorkpieceCycleToolStripMenuItem.BackColor = System.Drawing.Color.FromArgb(18, 35, 47);
            ManualWorkpieceCycleToolStripMenuItem.DropDownItems.AddRange(new System.Windows.Forms.ToolStripItem[] { ManualStartWorkpieceAToolStripMenuItem, ManualEndWorkpieceAToolStripMenuItem, ManualWorkpieceSeparator, ManualStartWorkpieceBToolStripMenuItem, ManualEndWorkpieceBToolStripMenuItem });
            ManualWorkpieceCycleToolStripMenuItem.Enabled = false;
            ManualWorkpieceCycleToolStripMenuItem.ForeColor = System.Drawing.Color.White;
            ManualWorkpieceCycleToolStripMenuItem.Name = "ManualWorkpieceCycleToolStripMenuItem";
            ManualWorkpieceCycleToolStripMenuItem.Size = new System.Drawing.Size(190, 24);
            ManualWorkpieceCycleToolStripMenuItem.Text = "固定工位手动周期";
            // 
            // ManualStartWorkpieceAToolStripMenuItem
            // 
            ManualStartWorkpieceAToolStripMenuItem.ForeColor = System.Drawing.Color.White;
            ManualStartWorkpieceAToolStripMenuItem.Name = "ManualStartWorkpieceAToolStripMenuItem";
            ManualStartWorkpieceAToolStripMenuItem.Size = new System.Drawing.Size(172, 24);
            ManualStartWorkpieceAToolStripMenuItem.Tag = "A";
            ManualStartWorkpieceAToolStripMenuItem.Text = "手动开始工件A";
            ManualStartWorkpieceAToolStripMenuItem.Click += ManualStartWorkpieceToolStripMenuItem_Click;
            // 
            // ManualEndWorkpieceAToolStripMenuItem
            // 
            ManualEndWorkpieceAToolStripMenuItem.Enabled = false;
            ManualEndWorkpieceAToolStripMenuItem.ForeColor = System.Drawing.Color.Gray;
            ManualEndWorkpieceAToolStripMenuItem.Name = "ManualEndWorkpieceAToolStripMenuItem";
            ManualEndWorkpieceAToolStripMenuItem.Size = new System.Drawing.Size(172, 24);
            ManualEndWorkpieceAToolStripMenuItem.Tag = "A";
            ManualEndWorkpieceAToolStripMenuItem.Text = "手动结束工件A";
            ManualEndWorkpieceAToolStripMenuItem.Click += ManualEndWorkpieceToolStripMenuItem_Click;
            // 
            // ManualWorkpieceSeparator
            // 
            ManualWorkpieceSeparator.Name = "ManualWorkpieceSeparator";
            ManualWorkpieceSeparator.Size = new System.Drawing.Size(169, 6);
            // 
            // ManualStartWorkpieceBToolStripMenuItem
            // 
            ManualStartWorkpieceBToolStripMenuItem.ForeColor = System.Drawing.Color.White;
            ManualStartWorkpieceBToolStripMenuItem.Name = "ManualStartWorkpieceBToolStripMenuItem";
            ManualStartWorkpieceBToolStripMenuItem.Size = new System.Drawing.Size(172, 24);
            ManualStartWorkpieceBToolStripMenuItem.Tag = "B";
            ManualStartWorkpieceBToolStripMenuItem.Text = "手动开始工件B";
            ManualStartWorkpieceBToolStripMenuItem.Click += ManualStartWorkpieceToolStripMenuItem_Click;
            // 
            // ManualEndWorkpieceBToolStripMenuItem
            // 
            ManualEndWorkpieceBToolStripMenuItem.Enabled = false;
            ManualEndWorkpieceBToolStripMenuItem.ForeColor = System.Drawing.Color.Gray;
            ManualEndWorkpieceBToolStripMenuItem.Name = "ManualEndWorkpieceBToolStripMenuItem";
            ManualEndWorkpieceBToolStripMenuItem.Size = new System.Drawing.Size(172, 24);
            ManualEndWorkpieceBToolStripMenuItem.Tag = "B";
            ManualEndWorkpieceBToolStripMenuItem.Text = "手动结束工件B";
            ManualEndWorkpieceBToolStripMenuItem.Click += ManualEndWorkpieceToolStripMenuItem_Click;
            // 
            // DetectionMenuSeparator
            // 
            DetectionMenuSeparator.Name = "DetectionMenuSeparator";
            DetectionMenuSeparator.Size = new System.Drawing.Size(187, 6);
            // 
            // Btn_CaptureSnapshot
            // 
            Btn_CaptureSnapshot.BackColor = System.Drawing.Color.FromArgb(18, 35, 47);
            Btn_CaptureSnapshot.DropDownItems.AddRange(new System.Windows.Forms.ToolStripItem[] { CaptureCamera12ToolStripMenuItem, CaptureCamera34ToolStripMenuItem });
            Btn_CaptureSnapshot.ForeColor = System.Drawing.Color.White;
            Btn_CaptureSnapshot.Name = "Btn_CaptureSnapshot";
            Btn_CaptureSnapshot.Size = new System.Drawing.Size(190, 24);
            Btn_CaptureSnapshot.Text = "抓拍当前画面";
            // 
            // CaptureCamera12ToolStripMenuItem
            // 
            CaptureCamera12ToolStripMenuItem.Enabled = false;
            CaptureCamera12ToolStripMenuItem.ForeColor = System.Drawing.Color.White;
            CaptureCamera12ToolStripMenuItem.Name = "CaptureCamera12ToolStripMenuItem";
            CaptureCamera12ToolStripMenuItem.Size = new System.Drawing.Size(230, 24);
            CaptureCamera12ToolStripMenuItem.Tag = 1;
            CaptureCamera12ToolStripMenuItem.Text = "相机1+相机2 - 同步抓拍";
            CaptureCamera12ToolStripMenuItem.Click += CaptureCameraPairToolStripMenuItem_Click;
            // 
            // CaptureCamera34ToolStripMenuItem
            // 
            CaptureCamera34ToolStripMenuItem.Enabled = false;
            CaptureCamera34ToolStripMenuItem.ForeColor = System.Drawing.Color.White;
            CaptureCamera34ToolStripMenuItem.Name = "CaptureCamera34ToolStripMenuItem";
            CaptureCamera34ToolStripMenuItem.Size = new System.Drawing.Size(230, 24);
            CaptureCamera34ToolStripMenuItem.Tag = 3;
            CaptureCamera34ToolStripMenuItem.Text = "相机3+相机4 - 同步抓拍";
            CaptureCamera34ToolStripMenuItem.Click += CaptureCameraPairToolStripMenuItem_Click;
            // 
            // Btn_RecordVideo
            // 
            Btn_RecordVideo.BackColor = System.Drawing.Color.FromArgb(18, 35, 47);
            Btn_RecordVideo.DropDownItems.AddRange(new System.Windows.Forms.ToolStripItem[] { RecordCamera12ToolStripMenuItem, RecordCamera34ToolStripMenuItem });
            Btn_RecordVideo.ForeColor = System.Drawing.Color.White;
            Btn_RecordVideo.Name = "Btn_RecordVideo";
            Btn_RecordVideo.Size = new System.Drawing.Size(190, 24);
            Btn_RecordVideo.Text = "开始录像";
            // 
            // RecordCamera12ToolStripMenuItem
            // 
            RecordCamera12ToolStripMenuItem.Enabled = false;
            RecordCamera12ToolStripMenuItem.ForeColor = System.Drawing.Color.White;
            RecordCamera12ToolStripMenuItem.Name = "RecordCamera12ToolStripMenuItem";
            RecordCamera12ToolStripMenuItem.Size = new System.Drawing.Size(258, 24);
            RecordCamera12ToolStripMenuItem.Tag = 1;
            RecordCamera12ToolStripMenuItem.Text = "相机1+相机2 - 同步开始录像";
            RecordCamera12ToolStripMenuItem.Click += RecordCameraPairToolStripMenuItem_Click;
            // 
            // RecordCamera34ToolStripMenuItem
            // 
            RecordCamera34ToolStripMenuItem.Enabled = false;
            RecordCamera34ToolStripMenuItem.ForeColor = System.Drawing.Color.White;
            RecordCamera34ToolStripMenuItem.Name = "RecordCamera34ToolStripMenuItem";
            RecordCamera34ToolStripMenuItem.Size = new System.Drawing.Size(258, 24);
            RecordCamera34ToolStripMenuItem.Tag = 3;
            RecordCamera34ToolStripMenuItem.Text = "相机3+相机4 - 同步开始录像";
            RecordCamera34ToolStripMenuItem.Click += RecordCameraPairToolStripMenuItem_Click;
            // 
            // OfflineImageInferenceToolStripMenuItem
            // 
            OfflineImageInferenceToolStripMenuItem.BackColor = System.Drawing.Color.FromArgb(18, 35, 47);
            OfflineImageInferenceToolStripMenuItem.ForeColor = System.Drawing.Color.White;
            OfflineImageInferenceToolStripMenuItem.Name = "OfflineImageInferenceToolStripMenuItem";
            OfflineImageInferenceToolStripMenuItem.Size = new System.Drawing.Size(190, 24);
            OfflineImageInferenceToolStripMenuItem.Text = "离线读图检测";
            OfflineImageInferenceToolStripMenuItem.Click += OfflineImageInferenceToolStripMenuItem_Click;
            // 
            // OfflineVideoInferenceToolStripMenuItem
            // 
            OfflineVideoInferenceToolStripMenuItem.BackColor = System.Drawing.Color.FromArgb(18, 35, 47);
            OfflineVideoInferenceToolStripMenuItem.DropDownItems.AddRange(new System.Windows.Forms.ToolStripItem[] { OfflineDualVideoToolStripMenuItem, OfflineDualVideo34ToolStripMenuItem, StopOfflineVideoInferenceToolStripMenuItem });
            OfflineVideoInferenceToolStripMenuItem.ForeColor = System.Drawing.Color.White;
            OfflineVideoInferenceToolStripMenuItem.Name = "OfflineVideoInferenceToolStripMenuItem";
            OfflineVideoInferenceToolStripMenuItem.Size = new System.Drawing.Size(190, 24);
            OfflineVideoInferenceToolStripMenuItem.Text = "离线视频检测";
            // 
            // OfflineDualVideoToolStripMenuItem
            // 
            OfflineDualVideoToolStripMenuItem.BackColor = System.Drawing.Color.FromArgb(18, 35, 47);
            OfflineDualVideoToolStripMenuItem.ForeColor = System.Drawing.Color.White;
            OfflineDualVideoToolStripMenuItem.Name = "OfflineDualVideoToolStripMenuItem";
            OfflineDualVideoToolStripMenuItem.Size = new System.Drawing.Size(226, 24);
            OfflineDualVideoToolStripMenuItem.Text = "CAM1+CAM2同步检测";
            OfflineDualVideoToolStripMenuItem.Click += OfflineDualVideoToolStripMenuItem_Click;
            // 
            // OfflineDualVideo34ToolStripMenuItem
            // 
            OfflineDualVideo34ToolStripMenuItem.BackColor = System.Drawing.Color.FromArgb(18, 35, 47);
            OfflineDualVideo34ToolStripMenuItem.ForeColor = System.Drawing.Color.White;
            OfflineDualVideo34ToolStripMenuItem.Name = "OfflineDualVideo34ToolStripMenuItem";
            OfflineDualVideo34ToolStripMenuItem.Size = new System.Drawing.Size(226, 24);
            OfflineDualVideo34ToolStripMenuItem.Tag = 3;
            OfflineDualVideo34ToolStripMenuItem.Text = "CAM3+CAM4同步检测";
            OfflineDualVideo34ToolStripMenuItem.Click += OfflineDualVideoToolStripMenuItem_Click;
            // 
            // StopOfflineVideoInferenceToolStripMenuItem
            // 
            StopOfflineVideoInferenceToolStripMenuItem.BackColor = System.Drawing.Color.FromArgb(18, 35, 47);
            StopOfflineVideoInferenceToolStripMenuItem.Enabled = false;
            StopOfflineVideoInferenceToolStripMenuItem.ForeColor = System.Drawing.Color.Gray;
            StopOfflineVideoInferenceToolStripMenuItem.Name = "StopOfflineVideoInferenceToolStripMenuItem";
            StopOfflineVideoInferenceToolStripMenuItem.Size = new System.Drawing.Size(226, 24);
            StopOfflineVideoInferenceToolStripMenuItem.Text = "停止离线视频检测";
            StopOfflineVideoInferenceToolStripMenuItem.Click += StopOfflineVideoInferenceToolStripMenuItem_Click;
            // 
            // ShowHoleStatusOverlayToolStripMenuItem
            // 
            ShowHoleStatusOverlayToolStripMenuItem.BackColor = System.Drawing.Color.FromArgb(18, 35, 47);
            ShowHoleStatusOverlayToolStripMenuItem.Checked = true;
            ShowHoleStatusOverlayToolStripMenuItem.CheckOnClick = true;
            ShowHoleStatusOverlayToolStripMenuItem.CheckState = System.Windows.Forms.CheckState.Checked;
            ShowHoleStatusOverlayToolStripMenuItem.ForeColor = System.Drawing.Color.White;
            ShowHoleStatusOverlayToolStripMenuItem.Name = "ShowHoleStatusOverlayToolStripMenuItem";
            ShowHoleStatusOverlayToolStripMenuItem.Size = new System.Drawing.Size(190, 24);
            ShowHoleStatusOverlayToolStripMenuItem.Text = "显示孔位状态叠加";
            ShowHoleStatusOverlayToolStripMenuItem.Click += ShowHoleStatusOverlayToolStripMenuItem_Click;
            // 
            // menuStrip1
            // 
            menuStrip1.BackColor = System.Drawing.Color.FromArgb(14, 37, 51);
            menuStrip1.Font = new System.Drawing.Font("Microsoft YaHei UI", 10F);
            menuStrip1.Items.AddRange(new System.Windows.Forms.ToolStripItem[] { 项目管理ToolStripMenuItem, 行为编辑ToolStripMenuItem, 相机操作ToolStripMenuItem, 数据统计ToolStripMenuItem, 参数设置ToolStripMenuItem, IoMonitorToolStripMenuItem });
            menuStrip1.Location = new System.Drawing.Point(0, 0);
            menuStrip1.Name = "menuStrip1";
            menuStrip1.Size = new System.Drawing.Size(1924, 28);
            menuStrip1.TabIndex = 1;
            menuStrip1.Text = "menuStrip1";
            // 
            // 项目管理ToolStripMenuItem
            // 
            项目管理ToolStripMenuItem.ForeColor = System.Drawing.Color.White;
            项目管理ToolStripMenuItem.Name = "项目管理ToolStripMenuItem";
            项目管理ToolStripMenuItem.Size = new System.Drawing.Size(77, 24);
            项目管理ToolStripMenuItem.Text = "项目管理";
            项目管理ToolStripMenuItem.Click += 项目管理ToolStripMenuItem_Click;
            // 
            // 行为编辑ToolStripMenuItem
            // 
            行为编辑ToolStripMenuItem.ForeColor = System.Drawing.Color.White;
            行为编辑ToolStripMenuItem.Name = "行为编辑ToolStripMenuItem";
            行为编辑ToolStripMenuItem.Size = new System.Drawing.Size(77, 24);
            行为编辑ToolStripMenuItem.Text = "行为编辑";
            行为编辑ToolStripMenuItem.Click += 行为编辑ToolStripMenuItem_Click;
            // 
            // 相机操作ToolStripMenuItem
            // 
            相机操作ToolStripMenuItem.DropDownItems.AddRange(new System.Windows.Forms.ToolStripItem[] { StartDetectionToolStripMenuItem, StopDetectionToolStripMenuItem, ManualWorkpieceCycleToolStripMenuItem, DetectionMenuSeparator, Btn_CaptureSnapshot, Btn_RecordVideo, ShowHoleStatusOverlayToolStripMenuItem, OfflineImageInferenceToolStripMenuItem, OfflineVideoInferenceToolStripMenuItem });
            相机操作ToolStripMenuItem.ForeColor = System.Drawing.Color.White;
            相机操作ToolStripMenuItem.Name = "相机操作ToolStripMenuItem";
            相机操作ToolStripMenuItem.Size = new System.Drawing.Size(77, 24);
            相机操作ToolStripMenuItem.Text = "相机操作";
            相机操作ToolStripMenuItem.DropDownOpening += CameraOperationToolStripMenuItem_DropDownOpening;
            // 
            // 数据统计ToolStripMenuItem
            // 
            数据统计ToolStripMenuItem.ForeColor = System.Drawing.Color.White;
            数据统计ToolStripMenuItem.Name = "数据统计ToolStripMenuItem";
            数据统计ToolStripMenuItem.Size = new System.Drawing.Size(77, 24);
            数据统计ToolStripMenuItem.Text = "数据统计";
            数据统计ToolStripMenuItem.Visible = true;
            数据统计ToolStripMenuItem.Click += 数据统计ToolStripMenuItem_Click;
            // 
            // 参数设置ToolStripMenuItem
            // 
            参数设置ToolStripMenuItem.ForeColor = System.Drawing.Color.White;
            参数设置ToolStripMenuItem.Name = "参数设置ToolStripMenuItem";
            参数设置ToolStripMenuItem.Size = new System.Drawing.Size(77, 24);
            参数设置ToolStripMenuItem.Text = "参数设置";
            参数设置ToolStripMenuItem.Click += 参数设置ToolStripMenuItem_Click;
            // 
            // IoMonitorToolStripMenuItem
            // 
            IoMonitorToolStripMenuItem.ForeColor = System.Drawing.Color.White;
            IoMonitorToolStripMenuItem.Name = "IoMonitorToolStripMenuItem";
            IoMonitorToolStripMenuItem.Size = new System.Drawing.Size(64, 24);
            IoMonitorToolStripMenuItem.Text = "IO监控";
            IoMonitorToolStripMenuItem.Click += IoMonitorToolStripMenuItem_Click;
            // 
            // FrmMain
            // 
            AutoScaleDimensions = new System.Drawing.SizeF(7F, 17F);
            AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            BackColor = System.Drawing.Color.FromArgb(10, 22, 31);
            ClientSize = new System.Drawing.Size(1924, 1001);
            Controls.Add(tableLayoutPanel1);
            Controls.Add(menuStrip1);
            Font = new System.Drawing.Font("Microsoft YaHei UI", 9F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, 134);
            ForeColor = System.Drawing.Color.FromArgb(225, 235, 242);
            Icon = (System.Drawing.Icon)resources.GetObject("$this.Icon");
            MainMenuStrip = menuStrip1;
            Margin = new System.Windows.Forms.Padding(4);
            Name = "FrmMain";
            StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen;
            Text = "SOP防错AI智能体";
            WindowState = System.Windows.Forms.FormWindowState.Maximized;
            tableLayoutPanel1.ResumeLayout(false);
            tableLayoutPanel1.PerformLayout();
            tableLayoutPanel2.ResumeLayout(false);
            tableLayoutPanel3.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)pictureBox1).EndInit();
            ((System.ComponentModel.ISupportInitialize)pictureBox2).EndInit();
            ((System.ComponentModel.ISupportInitialize)pictureBox3).EndInit();
            ((System.ComponentModel.ISupportInitialize)pictureBox4).EndInit();
            tableLayoutPanel4.ResumeLayout(false);
            tableLayoutPanel4.PerformLayout();
            panel1.ResumeLayout(false);
            tableLayoutPanel12.ResumeLayout(false);
            tableLayoutPanel12.PerformLayout();
            tableLayoutPanel6.ResumeLayout(false);
            tableLayoutPanel8.ResumeLayout(false);
            tableLayoutPanel8.PerformLayout();
            tableLayoutPanel9.ResumeLayout(false);
            tableLayoutPanel9.PerformLayout();
            tableLayoutPanel10.ResumeLayout(false);
            tableLayoutPanel10.PerformLayout();
            panel2.ResumeLayout(false);
            tableLayoutPanel11.ResumeLayout(false);
            tableLayoutPanel11.PerformLayout();
            tabControl1.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)dgvWorkpieceA).EndInit();
            tabPage1.ResumeLayout(false);
            panelHoleDiagnostics.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)dgvWorkpieceB).EndInit();
            tabPageWorkpieceB.ResumeLayout(false);
            tabPageSystemLog.ResumeLayout(false);
            tabPageSystemLog.PerformLayout();
            statusStrip1.ResumeLayout(false);
            statusStrip1.PerformLayout();
            menuStrip1.ResumeLayout(false);
            menuStrip1.PerformLayout();
            ResumeLayout(false);
            PerformLayout();

        }

        #endregion

        private System.Windows.Forms.TableLayoutPanel tableLayoutPanel1;
        private System.Windows.Forms.TableLayoutPanel tableLayoutPanel2;
        private System.Windows.Forms.TableLayoutPanel tableLayoutPanel3;
        private System.Windows.Forms.TableLayoutPanel tableLayoutPanel4;
        private System.Windows.Forms.TabPage tabPageWorkpieceB;
        private Common.Controls.BufferedDataGridView dgvWorkpieceB;
        private System.Windows.Forms.Label lblDiagnosticCycleB;
        private System.Windows.Forms.Label lblWorkpieceElapsedB;
        private System.Windows.Forms.DataGridViewTextBoxColumn columnBStepNo;
        private System.Windows.Forms.DataGridViewTextBoxColumn columnBHoleId;
        private System.Windows.Forms.DataGridViewTextBoxColumn columnBLane;
        private System.Windows.Forms.DataGridViewTextBoxColumn columnBElapsed;
        private System.Windows.Forms.DataGridViewTextBoxColumn columnBStatusA;
        private System.Windows.Forms.DataGridViewTextBoxColumn columnBStatusB;
        private System.Windows.Forms.DataGridViewTextBoxColumn columnBVisual;
        private System.Windows.Forms.DataGridViewTextBoxColumn columnBTiming;
        private System.Windows.Forms.DataGridViewTextBoxColumn columnBForce;
        private System.Windows.Forms.DataGridViewTextBoxColumn columnBSequence;
        private System.Windows.Forms.DataGridViewTextBoxColumn columnBReason;
        private System.Windows.Forms.DataGridViewTextBoxColumn columnBTakt;
        private System.Windows.Forms.TextBox txt_SystemLog;
        private System.Windows.Forms.TabPage tabPageSystemLog;
        private System.Windows.Forms.Panel panel1;
        private System.Windows.Forms.Label lbl_CurrentProjectName;
        private System.Windows.Forms.ToolStripMenuItem StartDetectionToolStripMenuItem;
        private System.Windows.Forms.ToolStripMenuItem StopDetectionToolStripMenuItem;
        private System.Windows.Forms.ToolStripMenuItem ManualWorkpieceCycleToolStripMenuItem;
        private System.Windows.Forms.ToolStripMenuItem ManualStartWorkpieceAToolStripMenuItem;
        private System.Windows.Forms.ToolStripMenuItem ManualEndWorkpieceAToolStripMenuItem;
        private System.Windows.Forms.ToolStripSeparator ManualWorkpieceSeparator;
        private System.Windows.Forms.ToolStripMenuItem ManualStartWorkpieceBToolStripMenuItem;
        private System.Windows.Forms.ToolStripMenuItem ManualEndWorkpieceBToolStripMenuItem;
        private System.Windows.Forms.ToolStripSeparator DetectionMenuSeparator;
        private System.Windows.Forms.ToolStripMenuItem Btn_CaptureSnapshot;
        private System.Windows.Forms.ToolStripMenuItem Btn_RecordVideo;
        private System.Windows.Forms.ToolStripMenuItem CaptureCamera12ToolStripMenuItem;
        private System.Windows.Forms.ToolStripMenuItem CaptureCamera34ToolStripMenuItem;
        private System.Windows.Forms.ToolStripMenuItem RecordCamera12ToolStripMenuItem;
        private System.Windows.Forms.ToolStripMenuItem RecordCamera34ToolStripMenuItem;
        private System.Windows.Forms.ToolStripMenuItem OfflineImageInferenceToolStripMenuItem;
        private System.Windows.Forms.ToolStripMenuItem OfflineVideoInferenceToolStripMenuItem;
        private System.Windows.Forms.ToolStripMenuItem OfflineDualVideoToolStripMenuItem;
        private System.Windows.Forms.ToolStripMenuItem OfflineDualVideo34ToolStripMenuItem;
        private System.Windows.Forms.ToolStripMenuItem StopOfflineVideoInferenceToolStripMenuItem;
        private System.Windows.Forms.ToolStripMenuItem ShowHoleStatusOverlayToolStripMenuItem;
        private System.Windows.Forms.TableLayoutPanel tableLayoutPanel6;
        private System.Windows.Forms.Panel panel2;
        private System.Windows.Forms.TabControl tabControl1;
        private System.Windows.Forms.TabPage tabPage1;
        private System.Windows.Forms.Panel panelHoleDiagnostics;
        private System.Windows.Forms.Label lblDiagnosticCycle;
        private System.Windows.Forms.Label lblWorkpieceElapsedA;
        private System.Windows.Forms.DataGridViewTextBoxColumn columnDiagnosticVisual;
        private System.Windows.Forms.DataGridViewTextBoxColumn columnDiagnosticTiming;
        private System.Windows.Forms.DataGridViewTextBoxColumn columnDiagnosticForce;
        private System.Windows.Forms.DataGridViewTextBoxColumn columnDiagnosticSequence;
        private System.Windows.Forms.DataGridViewTextBoxColumn columnDiagnosticReason;
        private System.Windows.Forms.DataGridViewTextBoxColumn columnDiagnosticTakt;
        private System.Windows.Forms.DataGridViewTextBoxColumn columnSopStepNo;
        private System.Windows.Forms.DataGridViewTextBoxColumn columnSopHoleId;
        private System.Windows.Forms.DataGridViewTextBoxColumn columnSopLane;
        private System.Windows.Forms.DataGridViewTextBoxColumn columnSopElapsed;
        private System.Windows.Forms.DataGridViewTextBoxColumn columnSopStatus;
        private System.Windows.Forms.DataGridViewTextBoxColumn columnSopStatusB;
        private System.Windows.Forms.Label lbl_CarModel;
        private System.Windows.Forms.Label lbl_ActionName;
        private System.Windows.Forms.Label lbl_ErrorCount;
        private System.Windows.Forms.Label label11;
        private System.Windows.Forms.Label lbl_NGCount;
        private System.Windows.Forms.Label label9;
        private System.Windows.Forms.Label lbl_OKCount;
        private System.Windows.Forms.Label label7;
        private System.Windows.Forms.StatusStrip statusStrip1;
        private System.Windows.Forms.ToolStripStatusLabel Ts_Camera;
        private System.Windows.Forms.ToolStripStatusLabel Ts_AidtResults;
        private System.Windows.Forms.ToolStripStatusLabel Ts_Plc1;
        private System.Windows.Forms.ToolStripStatusLabel Ts_Plc2;
        private System.Windows.Forms.ToolStripStatusLabel Ts_SoftwareVersion;
        private System.Windows.Forms.ToolStripStatusLabel Ts_AidtVersion;
        private System.Windows.Forms.TableLayoutPanel tableLayoutPanel8;
        private System.Windows.Forms.TableLayoutPanel tableLayoutPanel9;
        private System.Windows.Forms.TableLayoutPanel tableLayoutPanel10;
        private System.Windows.Forms.TableLayoutPanel tableLayoutPanel11;
        private System.Windows.Forms.TableLayoutPanel tableLayoutPanel12;
        private System.Windows.Forms.MenuStrip menuStrip1;
        private System.Windows.Forms.ToolStripMenuItem 相机操作ToolStripMenuItem;
        private System.Windows.Forms.ToolStripMenuItem 项目管理ToolStripMenuItem;
        private System.Windows.Forms.ToolStripMenuItem 行为编辑ToolStripMenuItem;
        private System.Windows.Forms.ToolStripMenuItem 数据统计ToolStripMenuItem;
        private System.Windows.Forms.ToolStripMenuItem 参数设置ToolStripMenuItem;
        private System.Windows.Forms.ToolStripMenuItem IoMonitorToolStripMenuItem;
        private Common.Controls.NativeVideoPictureBox pictureBox1;
        private Common.Controls.NativeVideoPictureBox pictureBox2;
        private Common.Controls.NativeVideoPictureBox pictureBox3;
        private Common.Controls.NativeVideoPictureBox pictureBox4;
        private System.Windows.Forms.Label lbl_Conclusion;
        private Common.Controls.BufferedDataGridView dgvWorkpieceA;
        private System.Windows.Forms.Timer dailyProductionStatisticsTimer;
    }
}

