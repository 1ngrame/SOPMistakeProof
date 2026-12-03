namespace SOPMistakeProofing.Forms
{
    partial class FrmStatistics
    {
        private System.ComponentModel.IContainer components = null;

        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        private void InitializeComponent()
        {
            System.Windows.Forms.DataVisualization.Charting.ChartArea chartArea1 = new System.Windows.Forms.DataVisualization.Charting.ChartArea();
            System.Windows.Forms.DataVisualization.Charting.Legend legend1 = new System.Windows.Forms.DataVisualization.Charting.Legend();
            System.Windows.Forms.DataVisualization.Charting.Series series1 = new System.Windows.Forms.DataVisualization.Charting.Series();
            System.Windows.Forms.DataVisualization.Charting.Series series2 = new System.Windows.Forms.DataVisualization.Charting.Series();
            System.Windows.Forms.DataVisualization.Charting.Series series3 = new System.Windows.Forms.DataVisualization.Charting.Series();
            System.Windows.Forms.DataGridViewCellStyle dataGridViewCellStyle1 = new System.Windows.Forms.DataGridViewCellStyle();
            System.Windows.Forms.DataGridViewCellStyle dataGridViewCellStyle2 = new System.Windows.Forms.DataGridViewCellStyle();
            this.panelFilter = new System.Windows.Forms.Panel();
            this.btnReset = new System.Windows.Forms.Button();
            this.btnQuery = new System.Windows.Forms.Button();
            this.dtpEndDate = new System.Windows.Forms.DateTimePicker();
            this.label2 = new System.Windows.Forms.Label();
            this.dtpStartDate = new System.Windows.Forms.DateTimePicker();
            this.label1 = new System.Windows.Forms.Label();
            this.splitContainer1 = new System.Windows.Forms.SplitContainer();
            this.groupBoxChart = new System.Windows.Forms.GroupBox();
            this.chartStatistics = new System.Windows.Forms.DataVisualization.Charting.Chart();
            this.groupBoxSummary = new System.Windows.Forms.GroupBox();
            this.tableLayoutPanel1 = new System.Windows.Forms.TableLayoutPanel();
            this.lblOkRate = new System.Windows.Forms.Label();
            this.lblErrorCount = new System.Windows.Forms.Label();
            this.lblNgCount = new System.Windows.Forms.Label();
            this.lblOkCount = new System.Windows.Forms.Label();
            this.lblTotalCount = new System.Windows.Forms.Label();
            this.label10 = new System.Windows.Forms.Label();
            this.label9 = new System.Windows.Forms.Label();
            this.label8 = new System.Windows.Forms.Label();
            this.label7 = new System.Windows.Forms.Label();
            this.label6 = new System.Windows.Forms.Label();
            this.groupBoxList = new System.Windows.Forms.GroupBox();
            this.dgvStatistics = new System.Windows.Forms.DataGridView();
            this.colDate = new System.Windows.Forms.DataGridViewTextBoxColumn();
            this.colTotal = new System.Windows.Forms.DataGridViewTextBoxColumn();
            this.colOk = new System.Windows.Forms.DataGridViewTextBoxColumn();
            this.colNg = new System.Windows.Forms.DataGridViewTextBoxColumn();
            this.colError = new System.Windows.Forms.DataGridViewTextBoxColumn();
            this.colOkRate = new System.Windows.Forms.DataGridViewTextBoxColumn();
            this.cboSlot = new System.Windows.Forms.ComboBox();
            this.lblSlot = new System.Windows.Forms.Label();
            this.lblQueryNote = new System.Windows.Forms.Label();
            this.tabDetails = new System.Windows.Forms.TabControl();
            this.tabSummary = new System.Windows.Forms.TabPage();
            this.tabWorkpieces = new System.Windows.Forms.TabPage();
            this.dgvWorkpieces = new System.Windows.Forms.DataGridView();
            this.colSlot = new System.Windows.Forms.DataGridViewTextBoxColumn();
            this.colAverage = new System.Windows.Forms.DataGridViewTextBoxColumn();
            this.colMinimum = new System.Windows.Forms.DataGridViewTextBoxColumn();
            this.colMaximum = new System.Windows.Forms.DataGridViewTextBoxColumn();
            this.detailSlot = new System.Windows.Forms.DataGridViewTextBoxColumn();
            this.detailNumber = new System.Windows.Forms.DataGridViewTextBoxColumn();
            this.detailProject = new System.Windows.Forms.DataGridViewTextBoxColumn();
            this.detailStart = new System.Windows.Forms.DataGridViewTextBoxColumn();
            this.detailEnd = new System.Windows.Forms.DataGridViewTextBoxColumn();
            this.detailDuration = new System.Windows.Forms.DataGridViewTextBoxColumn();
            this.detailStatus = new System.Windows.Forms.DataGridViewTextBoxColumn();
            this.detailReason = new System.Windows.Forms.DataGridViewTextBoxColumn();
            this.panelFilter.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.splitContainer1)).BeginInit();
            this.splitContainer1.Panel1.SuspendLayout();
            this.splitContainer1.Panel2.SuspendLayout();
            this.splitContainer1.SuspendLayout();
            this.groupBoxChart.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.chartStatistics)).BeginInit();
            this.groupBoxSummary.SuspendLayout();
            this.tableLayoutPanel1.SuspendLayout();
            this.groupBoxList.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)(this.dgvStatistics)).BeginInit();
            this.SuspendLayout();
            //
            // panelFilter
            //
            this.panelFilter.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(14)))), ((int)(((byte)(37)))), ((int)(((byte)(51)))));
            this.panelFilter.Controls.Add(this.cboSlot);
            this.panelFilter.Controls.Add(this.lblSlot);
            this.panelFilter.Controls.Add(this.lblQueryNote);
            this.panelFilter.Controls.Add(this.btnReset);
            this.panelFilter.Controls.Add(this.btnQuery);
            this.panelFilter.Controls.Add(this.dtpEndDate);
            this.panelFilter.Controls.Add(this.label2);
            this.panelFilter.Controls.Add(this.dtpStartDate);
            this.panelFilter.Controls.Add(this.label1);
            this.panelFilter.Dock = System.Windows.Forms.DockStyle.Top;
            this.panelFilter.Location = new System.Drawing.Point(0, 0);
            this.panelFilter.Name = "panelFilter";
            this.panelFilter.Padding = new System.Windows.Forms.Padding(14, 13, 14, 13);
            this.panelFilter.Size = new System.Drawing.Size(1307, 96);
            this.panelFilter.TabIndex = 0;
            //
            // btnReset
            //
            this.btnReset.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(27)))), ((int)(((byte)(43)))), ((int)(((byte)(56)))));
            this.btnReset.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.btnReset.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(225)))), ((int)(((byte)(235)))), ((int)(((byte)(242)))));
            this.btnReset.Location = new System.Drawing.Point(885, 17);
            this.btnReset.Name = "btnReset";
            this.btnReset.Size = new System.Drawing.Size(99, 36);
            this.btnReset.TabIndex = 6;
            this.btnReset.Text = "重置";
            this.btnReset.UseVisualStyleBackColor = false;
            this.btnReset.Click += new System.EventHandler(this.BtnReset_Click);
            // 
            // btnQuery
            // 
            this.btnQuery.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(35)))), ((int)(((byte)(106)))), ((int)(((byte)(140)))));
            this.btnQuery.FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this.btnQuery.ForeColor = System.Drawing.Color.White;
            this.btnQuery.Location = new System.Drawing.Point(779, 17);
            this.btnQuery.Name = "btnQuery";
            this.btnQuery.Size = new System.Drawing.Size(99, 36);
            this.btnQuery.TabIndex = 5;
            this.btnQuery.Text = "查询";
            this.btnQuery.UseVisualStyleBackColor = false;
            this.btnQuery.Click += new System.EventHandler(this.BtnQuery_Click);
            // 
            // dtpEndDate
            // 
            this.dtpEndDate.Location = new System.Drawing.Point(347, 21);
            this.dtpEndDate.Format = System.Windows.Forms.DateTimePickerFormat.Custom;
            this.dtpEndDate.CustomFormat = "yyyy-MM-dd HH:mm:ss";
            this.dtpEndDate.Name = "dtpEndDate";
            this.dtpEndDate.Size = new System.Drawing.Size(213, 24);
            this.dtpEndDate.TabIndex = 3;
            // 
            // label2
            // 
            this.label2.AutoSize = true;
            this.label2.Location = new System.Drawing.Point(317, 26);
            this.label2.Name = "label2";
            this.label2.Size = new System.Drawing.Size(23, 20);
            this.label2.TabIndex = 2;
            this.label2.Text = "至";
            // 
            // dtpStartDate
            // 
            this.dtpStartDate.Location = new System.Drawing.Point(94, 21);
            this.dtpStartDate.Format = System.Windows.Forms.DateTimePickerFormat.Custom;
            this.dtpStartDate.CustomFormat = "yyyy-MM-dd HH:mm:ss";
            this.dtpStartDate.Name = "dtpStartDate";
            this.dtpStartDate.Size = new System.Drawing.Size(213, 24);
            this.dtpStartDate.TabIndex = 1;
            // 
            // label1
            // 
            this.label1.AutoSize = true;
            this.label1.Location = new System.Drawing.Point(17, 26);
            this.label1.Name = "label1";
            this.label1.Size = new System.Drawing.Size(51, 20);
            this.label1.TabIndex = 0;
            this.label1.Text = "结束时间：";
            // 
            // splitContainer1
            // 
            this.splitContainer1.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(10)))), ((int)(((byte)(22)))), ((int)(((byte)(31)))));
            this.splitContainer1.Dock = System.Windows.Forms.DockStyle.Fill;
            this.splitContainer1.Location = new System.Drawing.Point(0, 96);
            this.splitContainer1.Name = "splitContainer1";
            this.splitContainer1.Orientation = System.Windows.Forms.Orientation.Horizontal;
            // 
            // splitContainer1.Panel1
            // 
            this.splitContainer1.Panel1.Controls.Add(this.groupBoxChart);
            this.splitContainer1.Panel1.Controls.Add(this.groupBoxSummary);
            // 
            // splitContainer1.Panel2
            // 
            this.splitContainer1.Panel2.Controls.Add(this.groupBoxList);
            this.splitContainer1.Size = new System.Drawing.Size(1307, 643);
            this.splitContainer1.SplitterDistance = 260;
            this.splitContainer1.TabIndex = 1;
            //
            // groupBoxChart
            //
            this.groupBoxChart.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(18)))), ((int)(((byte)(32)))), ((int)(((byte)(43)))));
            this.groupBoxChart.Controls.Add(this.chartStatistics);
            this.groupBoxChart.Dock = System.Windows.Forms.DockStyle.Fill;
            this.groupBoxChart.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(225)))), ((int)(((byte)(235)))), ((int)(((byte)(242)))));
            this.groupBoxChart.Location = new System.Drawing.Point(433, 0);
            this.groupBoxChart.Name = "groupBoxChart";
            this.groupBoxChart.Padding = new System.Windows.Forms.Padding(14, 13, 14, 13);
            this.groupBoxChart.Size = new System.Drawing.Size(874, 260);
            this.groupBoxChart.TabIndex = 1;
            this.groupBoxChart.TabStop = false;
            this.groupBoxChart.Text = "趋势统计";
            //
            // chartStatistics
            //
            this.chartStatistics.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(18)))), ((int)(((byte)(35)))), ((int)(((byte)(47)))));
            chartArea1.AxisX.LabelStyle.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(168)))), ((int)(((byte)(188)))), ((int)(((byte)(201)))));
            chartArea1.AxisY.LabelStyle.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(168)))), ((int)(((byte)(188)))), ((int)(((byte)(201)))));
            chartArea1.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(18)))), ((int)(((byte)(35)))), ((int)(((byte)(47)))));
            chartArea1.Name = "ChartArea1";
            this.chartStatistics.ChartAreas.Add(chartArea1);
            this.chartStatistics.Dock = System.Windows.Forms.DockStyle.Fill;
            legend1.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(18)))), ((int)(((byte)(35)))), ((int)(((byte)(47)))));
            legend1.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(225)))), ((int)(((byte)(235)))), ((int)(((byte)(242)))));
            legend1.Name = "Legend1";
            this.chartStatistics.Legends.Add(legend1);
            this.chartStatistics.Location = new System.Drawing.Point(14, 30);
            this.chartStatistics.Name = "chartStatistics";
            series1.ChartArea = "ChartArea1";
            series1.Legend = "Legend1";
            series1.Name = "合格 OK";
            series2.ChartArea = "ChartArea1";
            series2.Legend = "Legend1";
            series2.Name = "不合格 NG";
            series3.ChartArea = "ChartArea1";
            series3.Legend = "Legend1";
            series3.Name = "无效 Invalid";
            this.chartStatistics.Series.Add(series1);
            this.chartStatistics.Series.Add(series2);
            this.chartStatistics.Series.Add(series3);
            this.chartStatistics.Size = new System.Drawing.Size(846, 217);
            this.chartStatistics.TabIndex = 0;
            this.chartStatistics.Text = "chartStatistics";
            //
            // groupBoxSummary
            // 
            this.groupBoxSummary.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(18)))), ((int)(((byte)(32)))), ((int)(((byte)(43)))));
            this.groupBoxSummary.Controls.Add(this.tableLayoutPanel1);
            this.groupBoxSummary.Dock = System.Windows.Forms.DockStyle.Left;
            this.groupBoxSummary.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(225)))), ((int)(((byte)(235)))), ((int)(((byte)(242)))));
            this.groupBoxSummary.Location = new System.Drawing.Point(0, 0);
            this.groupBoxSummary.Name = "groupBoxSummary";
            this.groupBoxSummary.Padding = new System.Windows.Forms.Padding(14, 13, 14, 13);
            this.groupBoxSummary.Size = new System.Drawing.Size(433, 260);
            this.groupBoxSummary.TabIndex = 0;
            this.groupBoxSummary.TabStop = false;
            this.groupBoxSummary.Text = "汇总统计";
            // 
            // tableLayoutPanel1
            // 
            this.tableLayoutPanel1.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(18)))), ((int)(((byte)(32)))), ((int)(((byte)(43)))));
            this.tableLayoutPanel1.ColumnCount = 2;
            this.tableLayoutPanel1.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 48F));
            this.tableLayoutPanel1.ColumnStyles.Add(new System.Windows.Forms.ColumnStyle(System.Windows.Forms.SizeType.Percent, 52F));
            this.tableLayoutPanel1.Controls.Add(this.lblOkRate, 1, 4);
            this.tableLayoutPanel1.Controls.Add(this.lblErrorCount, 1, 3);
            this.tableLayoutPanel1.Controls.Add(this.lblNgCount, 1, 2);
            this.tableLayoutPanel1.Controls.Add(this.lblOkCount, 1, 1);
            this.tableLayoutPanel1.Controls.Add(this.lblTotalCount, 1, 0);
            this.tableLayoutPanel1.Controls.Add(this.label10, 0, 4);
            this.tableLayoutPanel1.Controls.Add(this.label9, 0, 3);
            this.tableLayoutPanel1.Controls.Add(this.label8, 0, 2);
            this.tableLayoutPanel1.Controls.Add(this.label7, 0, 1);
            this.tableLayoutPanel1.Controls.Add(this.label6, 0, 0);
            this.tableLayoutPanel1.Dock = System.Windows.Forms.DockStyle.Fill;
            this.tableLayoutPanel1.Location = new System.Drawing.Point(14, 30);
            this.tableLayoutPanel1.Name = "tableLayoutPanel1";
            this.tableLayoutPanel1.RowCount = 5;
            this.tableLayoutPanel1.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 20F));
            this.tableLayoutPanel1.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 20F));
            this.tableLayoutPanel1.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 20F));
            this.tableLayoutPanel1.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 20F));
            this.tableLayoutPanel1.RowStyles.Add(new System.Windows.Forms.RowStyle(System.Windows.Forms.SizeType.Percent, 20F));
            this.tableLayoutPanel1.Size = new System.Drawing.Size(405, 217);
            this.tableLayoutPanel1.TabIndex = 0;
            // 
            // lblOkRate
            // 
            this.lblOkRate.AutoSize = true;
            this.lblOkRate.Dock = System.Windows.Forms.DockStyle.Fill;
            this.lblOkRate.Font = new System.Drawing.Font("微软雅黑", 10.5F, System.Drawing.FontStyle.Bold);
            this.lblOkRate.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(92)))), ((int)(((byte)(199)))), ((int)(((byte)(214)))));
            this.lblOkRate.Location = new System.Drawing.Point(197, 172);
            this.lblOkRate.Name = "lblOkRate";
            this.lblOkRate.Size = new System.Drawing.Size(205, 45);
            this.lblOkRate.TabIndex = 9;
            this.lblOkRate.Text = "0.00%";
            this.lblOkRate.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            // 
            // lblErrorCount
            // 
            this.lblErrorCount.AutoSize = true;
            this.lblErrorCount.Dock = System.Windows.Forms.DockStyle.Fill;
            this.lblErrorCount.Font = new System.Drawing.Font("微软雅黑", 10.5F, System.Drawing.FontStyle.Bold);
            this.lblErrorCount.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(232)))), ((int)(((byte)(178)))), ((int)(((byte)(72)))));
            this.lblErrorCount.Location = new System.Drawing.Point(197, 129);
            this.lblErrorCount.Name = "lblErrorCount";
            this.lblErrorCount.Size = new System.Drawing.Size(205, 43);
            this.lblErrorCount.TabIndex = 8;
            this.lblErrorCount.Text = "0";
            this.lblErrorCount.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            // 
            // lblNgCount
            // 
            this.lblNgCount.AutoSize = true;
            this.lblNgCount.Dock = System.Windows.Forms.DockStyle.Fill;
            this.lblNgCount.Font = new System.Drawing.Font("微软雅黑", 10.5F, System.Drawing.FontStyle.Bold);
            this.lblNgCount.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(239)))), ((int)(((byte)(91)))), ((int)(((byte)(91)))));
            this.lblNgCount.Location = new System.Drawing.Point(197, 86);
            this.lblNgCount.Name = "lblNgCount";
            this.lblNgCount.Size = new System.Drawing.Size(205, 43);
            this.lblNgCount.TabIndex = 7;
            this.lblNgCount.Text = "0";
            this.lblNgCount.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            // 
            // lblOkCount
            // 
            this.lblOkCount.AutoSize = true;
            this.lblOkCount.Dock = System.Windows.Forms.DockStyle.Fill;
            this.lblOkCount.Font = new System.Drawing.Font("微软雅黑", 10.5F, System.Drawing.FontStyle.Bold);
            this.lblOkCount.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(73)))), ((int)(((byte)(190)))), ((int)(((byte)(137)))));
            this.lblOkCount.Location = new System.Drawing.Point(197, 43);
            this.lblOkCount.Name = "lblOkCount";
            this.lblOkCount.Size = new System.Drawing.Size(205, 43);
            this.lblOkCount.TabIndex = 6;
            this.lblOkCount.Text = "0";
            this.lblOkCount.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            // 
            // lblTotalCount
            // 
            this.lblTotalCount.AutoSize = true;
            this.lblTotalCount.Dock = System.Windows.Forms.DockStyle.Fill;
            this.lblTotalCount.Font = new System.Drawing.Font("微软雅黑", 10.5F, System.Drawing.FontStyle.Bold);
            this.lblTotalCount.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(225)))), ((int)(((byte)(235)))), ((int)(((byte)(242)))));
            this.lblTotalCount.Location = new System.Drawing.Point(197, 0);
            this.lblTotalCount.Name = "lblTotalCount";
            this.lblTotalCount.Size = new System.Drawing.Size(205, 43);
            this.lblTotalCount.TabIndex = 5;
            this.lblTotalCount.Text = "0";
            this.lblTotalCount.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            // 
            // label10
            // 
            this.label10.AutoSize = true;
            this.label10.Dock = System.Windows.Forms.DockStyle.Fill;
            this.label10.Location = new System.Drawing.Point(3, 172);
            this.label10.Name = "label10";
            this.label10.Size = new System.Drawing.Size(188, 45);
            this.label10.TabIndex = 4;
            this.label10.Text = "合格率";
            this.label10.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            // 
            // label9
            // 
            this.label9.AutoSize = true;
            this.label9.Dock = System.Windows.Forms.DockStyle.Fill;
            this.label9.Location = new System.Drawing.Point(3, 129);
            this.label9.Name = "label9";
            this.label9.Size = new System.Drawing.Size(188, 43);
            this.label9.TabIndex = 3;
            this.label9.Text = "无效 Invalid";
            this.label9.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            // 
            // label8
            // 
            this.label8.AutoSize = true;
            this.label8.Dock = System.Windows.Forms.DockStyle.Fill;
            this.label8.Location = new System.Drawing.Point(3, 86);
            this.label8.Name = "label8";
            this.label8.Size = new System.Drawing.Size(188, 43);
            this.label8.TabIndex = 2;
            this.label8.Text = "不合格 NG";
            this.label8.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            // 
            // label7
            // 
            this.label7.AutoSize = true;
            this.label7.Dock = System.Windows.Forms.DockStyle.Fill;
            this.label7.Location = new System.Drawing.Point(3, 43);
            this.label7.Name = "label7";
            this.label7.Size = new System.Drawing.Size(188, 43);
            this.label7.TabIndex = 1;
            this.label7.Text = "合格 OK";
            this.label7.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            // 
            // label6
            // 
            this.label6.AutoSize = true;
            this.label6.Dock = System.Windows.Forms.DockStyle.Fill;
            this.label6.Location = new System.Drawing.Point(3, 0);
            this.label6.Name = "label6";
            this.label6.Size = new System.Drawing.Size(188, 43);
            this.label6.TabIndex = 0;
            this.label6.Text = "完成工件数";
            this.label6.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            // 
            // groupBoxList
            // 
            this.groupBoxList.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(18)))), ((int)(((byte)(32)))), ((int)(((byte)(43)))));
            this.groupBoxList.Controls.Add(this.tabDetails);
            this.groupBoxList.Dock = System.Windows.Forms.DockStyle.Fill;
            this.groupBoxList.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(225)))), ((int)(((byte)(235)))), ((int)(((byte)(242)))));
            this.groupBoxList.Location = new System.Drawing.Point(0, 0);
            this.groupBoxList.Name = "groupBoxList";
            this.groupBoxList.Padding = new System.Windows.Forms.Padding(14, 13, 14, 13);
            this.groupBoxList.Size = new System.Drawing.Size(1307, 406);
            this.groupBoxList.TabIndex = 0;
            this.groupBoxList.TabStop = false;
            this.groupBoxList.Text = "明细列表";
            // 
            // dgvStatistics
            // 
            this.dgvStatistics.AllowUserToAddRows = false;
            this.dgvStatistics.AllowUserToDeleteRows = false;
            this.dgvStatistics.AllowUserToResizeRows = false;
            this.dgvStatistics.AutoSizeColumnsMode = System.Windows.Forms.DataGridViewAutoSizeColumnsMode.Fill;
            this.dgvStatistics.BackgroundColor = System.Drawing.Color.FromArgb(((int)(((byte)(12)))), ((int)(((byte)(24)))), ((int)(((byte)(33)))));
            dataGridViewCellStyle1.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(27)))), ((int)(((byte)(43)))), ((int)(((byte)(56)))));
            dataGridViewCellStyle1.Font = new System.Drawing.Font("Microsoft YaHei UI", 10F);
            dataGridViewCellStyle1.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(225)))), ((int)(((byte)(235)))), ((int)(((byte)(242)))));
            this.dgvStatistics.ColumnHeadersDefaultCellStyle = dataGridViewCellStyle1;
            this.dgvStatistics.ColumnHeadersHeightSizeMode = System.Windows.Forms.DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            this.dgvStatistics.Columns.AddRange(new System.Windows.Forms.DataGridViewColumn[] {
            this.colDate,
            this.colSlot,
            this.colTotal,
            this.colOk,
            this.colNg,
            this.colError,
            this.colOkRate,
            this.colAverage,
            this.colMinimum,
            this.colMaximum});
            dataGridViewCellStyle2.Alignment = System.Windows.Forms.DataGridViewContentAlignment.MiddleLeft;
            dataGridViewCellStyle2.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(18)))), ((int)(((byte)(32)))), ((int)(((byte)(43)))));
            dataGridViewCellStyle2.Font = new System.Drawing.Font("Microsoft YaHei UI", 10F);
            dataGridViewCellStyle2.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(225)))), ((int)(((byte)(235)))), ((int)(((byte)(242)))));
            dataGridViewCellStyle2.SelectionBackColor = System.Drawing.Color.FromArgb(((int)(((byte)(35)))), ((int)(((byte)(92)))), ((int)(((byte)(119)))));
            dataGridViewCellStyle2.SelectionForeColor = System.Drawing.Color.White;
            dataGridViewCellStyle2.WrapMode = System.Windows.Forms.DataGridViewTriState.False;
            this.dgvStatistics.DefaultCellStyle = dataGridViewCellStyle2;
            this.dgvStatistics.Dock = System.Windows.Forms.DockStyle.Fill;
            this.dgvStatistics.EnableHeadersVisualStyles = false;
            this.dgvStatistics.GridColor = System.Drawing.Color.FromArgb(((int)(((byte)(45)))), ((int)(((byte)(64)))), ((int)(((byte)(77)))));
            this.dgvStatistics.Location = new System.Drawing.Point(14, 30);
            this.dgvStatistics.MultiSelect = false;
            this.dgvStatistics.Name = "dgvStatistics";
            this.dgvStatistics.ReadOnly = true;
            this.dgvStatistics.RowHeadersVisible = false;
            this.dgvStatistics.RowTemplate.Height = 23;
            this.dgvStatistics.SelectionMode = System.Windows.Forms.DataGridViewSelectionMode.FullRowSelect;
            this.dgvStatistics.Size = new System.Drawing.Size(1279, 363);
            this.dgvStatistics.TabIndex = 0;
            // 
            // colDate
            // 
            this.colDate.DataPropertyName = "DisplayDate";
            this.colDate.HeaderText = "日期";
            this.colDate.Name = "colDate";
            this.colDate.ReadOnly = true;
            // 
            // colTotal
            // 
            this.colTotal.DataPropertyName = "TotalCount";
            this.colTotal.HeaderText = "完成工件数";
            this.colTotal.Name = "colTotal";
            this.colTotal.ReadOnly = true;
            // 
            // colOk
            // 
            this.colOk.DataPropertyName = "OkCount";
            this.colOk.HeaderText = "合格 OK";
            this.colOk.Name = "colOk";
            this.colOk.ReadOnly = true;
            // 
            // colNg
            // 
            this.colNg.DataPropertyName = "NgCount";
            this.colNg.HeaderText = "不合格 NG";
            this.colNg.Name = "colNg";
            this.colNg.ReadOnly = true;
            // 
            // colError
            // 
            this.colError.DataPropertyName = "ErrorCount";
            this.colError.HeaderText = "无效 Invalid";
            this.colError.Name = "colError";
            this.colError.ReadOnly = true;
            // 
            // colOkRate
            // 
            this.colOkRate.DataPropertyName = "OkRateText";
            this.colOkRate.HeaderText = "合格率";
            this.colOkRate.Name = "colOkRate";
            this.colOkRate.ReadOnly = true;
            // 
            // 工位与查询口径说明，保留在 Designer 中供维护。
            this.cboSlot.BackColor = System.Drawing.Color.FromArgb(12, 24, 33);
            this.cboSlot.ForeColor = System.Drawing.Color.FromArgb(225, 235, 242);
            this.cboSlot.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            this.cboSlot.Location = new System.Drawing.Point(637, 21);
            this.cboSlot.Size = new System.Drawing.Size(120, 27);
            this.cboSlot.Name = "cboSlot";
            this.cboSlot.TabIndex = 4;
            this.lblSlot.AutoSize = true;
            this.lblSlot.Location = new System.Drawing.Point(579, 26);
            this.lblSlot.Text = "工位：";
            this.lblSlot.Name = "lblSlot";
            this.lblQueryNote.AutoSize = true;
            this.lblQueryNote.Location = new System.Drawing.Point(17, 64);
            this.lblQueryNote.ForeColor = System.Drawing.Color.FromArgb(168, 188, 201);
            this.lblQueryNote.Text = "仅 PLC 在线完成工件；按结束时间查询 [开始, 结束)，本地时间；按工件结束的自然日和工位汇总。";
            this.lblQueryNote.Name = "lblQueryNote";
            this.tabDetails.Dock = System.Windows.Forms.DockStyle.Fill;
            this.tabDetails.Name = "tabDetails";
            this.tabDetails.Controls.Add(this.tabSummary);
            this.tabDetails.Controls.Add(this.tabWorkpieces);
            this.tabSummary.Name = "tabSummary";
            this.tabSummary.Text = "日期汇总";
            this.tabSummary.BackColor = System.Drawing.Color.FromArgb(18, 32, 43);
            this.tabSummary.Controls.Add(this.dgvStatistics);
            this.tabWorkpieces.Name = "tabWorkpieces";
            this.tabWorkpieces.Text = "每件节拍明细";
            this.tabWorkpieces.BackColor = System.Drawing.Color.FromArgb(18, 32, 43);
            this.tabWorkpieces.Controls.Add(this.dgvWorkpieces);
            this.dgvWorkpieces.Name = "dgvWorkpieces";
            this.dgvWorkpieces.Dock = System.Windows.Forms.DockStyle.Fill;
            this.dgvWorkpieces.AllowUserToAddRows = false;
            this.dgvWorkpieces.AllowUserToDeleteRows = false;
            this.dgvWorkpieces.AllowUserToResizeRows = false;
            this.dgvWorkpieces.AutoGenerateColumns = false;
            this.dgvWorkpieces.BackgroundColor = System.Drawing.Color.FromArgb(12, 24, 33);
            this.dgvWorkpieces.ColumnHeadersDefaultCellStyle = dataGridViewCellStyle1;
            this.dgvWorkpieces.DefaultCellStyle = dataGridViewCellStyle2;
            this.dgvWorkpieces.ColumnHeadersHeightSizeMode = System.Windows.Forms.DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            this.dgvWorkpieces.EnableHeadersVisualStyles = false;
            this.dgvWorkpieces.GridColor = System.Drawing.Color.FromArgb(45, 64, 77);
            this.dgvWorkpieces.ReadOnly = true;
            this.dgvWorkpieces.RowHeadersVisible = false;
            this.dgvWorkpieces.MultiSelect = false;
            this.dgvWorkpieces.SelectionMode = System.Windows.Forms.DataGridViewSelectionMode.FullRowSelect;
            this.dgvWorkpieces.RowTemplate.Height = 26;
            this.detailSlot.Name = "detailSlot";
            this.detailSlot.DataPropertyName = "SlotId";
            this.detailSlot.HeaderText = "工位";
            this.detailSlot.Width = 55;
            this.detailSlot.ReadOnly = true;
            this.detailSlot.SortMode = System.Windows.Forms.DataGridViewColumnSortMode.NotSortable;
            this.detailNumber.Name = "detailNumber";
            this.detailNumber.DataPropertyName = "WorkpieceNumber";
            this.detailNumber.HeaderText = "工件 SN";
            this.detailNumber.Width = 150;
            this.detailNumber.ReadOnly = true;
            this.detailNumber.SortMode = System.Windows.Forms.DataGridViewColumnSortMode.NotSortable;
            this.detailProject.Name = "detailProject";
            this.detailProject.DataPropertyName = "ProjectName";
            this.detailProject.HeaderText = "项目";
            this.detailProject.Width = 100;
            this.detailProject.ReadOnly = true;
            this.detailProject.SortMode = System.Windows.Forms.DataGridViewColumnSortMode.NotSortable;
            this.detailStart.Name = "detailStart";
            this.detailStart.DataPropertyName = "StartTimeText";
            this.detailStart.HeaderText = "开始时间";
            this.detailStart.Width = 190;
            this.detailStart.ReadOnly = true;
            this.detailStart.SortMode = System.Windows.Forms.DataGridViewColumnSortMode.NotSortable;
            this.detailEnd.Name = "detailEnd";
            this.detailEnd.DataPropertyName = "EndTimeText";
            this.detailEnd.HeaderText = "结束时间";
            this.detailEnd.Width = 190;
            this.detailEnd.ReadOnly = true;
            this.detailEnd.SortMode = System.Windows.Forms.DataGridViewColumnSortMode.NotSortable;
            this.detailDuration.Name = "detailDuration";
            this.detailDuration.DataPropertyName = "DurationSeconds";
            this.detailDuration.HeaderText = "节拍(秒)";
            this.detailDuration.Width = 90;
            this.detailDuration.ReadOnly = true;
            this.detailDuration.SortMode = System.Windows.Forms.DataGridViewColumnSortMode.NotSortable;
            this.detailStatus.Name = "detailStatus";
            this.detailStatus.DataPropertyName = "Status";
            this.detailStatus.HeaderText = "结果";
            this.detailStatus.Width = 70;
            this.detailStatus.ReadOnly = true;
            this.detailStatus.SortMode = System.Windows.Forms.DataGridViewColumnSortMode.NotSortable;
            this.detailReason.Name = "detailReason";
            this.detailReason.DataPropertyName = "Reason";
            this.detailReason.HeaderText = "原因";
            this.detailReason.Width = 250;
            this.detailReason.ReadOnly = true;
            this.detailReason.SortMode = System.Windows.Forms.DataGridViewColumnSortMode.NotSortable;
            this.detailDuration.DefaultCellStyle.Format = "F3";
            this.dgvWorkpieces.Columns.AddRange(new System.Windows.Forms.DataGridViewColumn[] { this.detailSlot, this.detailNumber, this.detailProject, this.detailStart, this.detailEnd, this.detailDuration, this.detailStatus, this.detailReason });
            this.colSlot.Name = "colSlot";
            this.colSlot.DataPropertyName = "SlotId";
            this.colSlot.HeaderText = "工位";
            this.colSlot.ReadOnly = true;
            this.colAverage.Name = "colAverage";
            this.colAverage.DataPropertyName = "AverageSeconds";
            this.colAverage.HeaderText = "平均节拍(秒)";
            this.colAverage.ReadOnly = true;
            this.colAverage.DefaultCellStyle.Format = "F3";
            this.colMinimum.Name = "colMinimum";
            this.colMinimum.DataPropertyName = "MinimumSeconds";
            this.colMinimum.HeaderText = "最短节拍(秒)";
            this.colMinimum.ReadOnly = true;
            this.colMinimum.DefaultCellStyle.Format = "F3";
            this.colMaximum.Name = "colMaximum";
            this.colMaximum.DataPropertyName = "MaximumSeconds";
            this.colMaximum.HeaderText = "最长节拍(秒)";
            this.colMaximum.ReadOnly = true;
            this.colMaximum.DefaultCellStyle.Format = "F3";
            // FrmStatistics
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(8F, 19F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(10)))), ((int)(((byte)(22)))), ((int)(((byte)(31)))));
            this.ClientSize = new System.Drawing.Size(1307, 739);
            this.Controls.Add(this.splitContainer1);
            this.Controls.Add(this.panelFilter);
            this.Font = new System.Drawing.Font("Microsoft YaHei UI", 10F);
            this.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(225)))), ((int)(((byte)(235)))), ((int)(((byte)(242)))));
            this.MinimumSize = new System.Drawing.Size(1220, 640);
            this.Name = "FrmStatistics";
            this.StartPosition = System.Windows.Forms.FormStartPosition.CenterParent;
            this.Text = "数据统计";
            this.panelFilter.ResumeLayout(false);
            this.panelFilter.PerformLayout();
            this.splitContainer1.Panel1.ResumeLayout(false);
            this.splitContainer1.Panel2.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)(this.splitContainer1)).EndInit();
            this.splitContainer1.ResumeLayout(false);
            this.groupBoxChart.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)(this.chartStatistics)).EndInit();
            this.groupBoxSummary.ResumeLayout(false);
            this.tableLayoutPanel1.ResumeLayout(false);
            this.tableLayoutPanel1.PerformLayout();
            this.groupBoxList.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)(this.dgvStatistics)).EndInit();
            this.ResumeLayout(false);

        }

        #endregion

        private System.Windows.Forms.ComboBox cboSlot;
        private System.Windows.Forms.Label lblSlot;
        private System.Windows.Forms.Label lblQueryNote;
        private System.Windows.Forms.TabControl tabDetails;
        private System.Windows.Forms.TabPage tabSummary;
        private System.Windows.Forms.TabPage tabWorkpieces;
        private System.Windows.Forms.DataGridView dgvWorkpieces;
        private System.Windows.Forms.DataGridViewTextBoxColumn colSlot;
        private System.Windows.Forms.DataGridViewTextBoxColumn colAverage;
        private System.Windows.Forms.DataGridViewTextBoxColumn colMinimum;
        private System.Windows.Forms.DataGridViewTextBoxColumn colMaximum;
        private System.Windows.Forms.DataGridViewTextBoxColumn detailSlot;
        private System.Windows.Forms.DataGridViewTextBoxColumn detailNumber;
        private System.Windows.Forms.DataGridViewTextBoxColumn detailProject;
        private System.Windows.Forms.DataGridViewTextBoxColumn detailStart;
        private System.Windows.Forms.DataGridViewTextBoxColumn detailEnd;
        private System.Windows.Forms.DataGridViewTextBoxColumn detailDuration;
        private System.Windows.Forms.DataGridViewTextBoxColumn detailStatus;
        private System.Windows.Forms.DataGridViewTextBoxColumn detailReason;
        private System.Windows.Forms.Panel panelFilter;
        private System.Windows.Forms.Button btnReset;
        private System.Windows.Forms.Button btnQuery;
        private System.Windows.Forms.DateTimePicker dtpEndDate;
        private System.Windows.Forms.Label label2;
        private System.Windows.Forms.DateTimePicker dtpStartDate;
        private System.Windows.Forms.Label label1;
        private System.Windows.Forms.SplitContainer splitContainer1;
        private System.Windows.Forms.GroupBox groupBoxSummary;
        private System.Windows.Forms.TableLayoutPanel tableLayoutPanel1;
        private System.Windows.Forms.Label lblOkRate;
        private System.Windows.Forms.Label lblErrorCount;
        private System.Windows.Forms.Label lblNgCount;
        private System.Windows.Forms.Label lblOkCount;
        private System.Windows.Forms.Label lblTotalCount;
        private System.Windows.Forms.Label label10;
        private System.Windows.Forms.Label label9;
        private System.Windows.Forms.Label label8;
        private System.Windows.Forms.Label label7;
        private System.Windows.Forms.Label label6;
        private System.Windows.Forms.GroupBox groupBoxChart;
        private System.Windows.Forms.DataVisualization.Charting.Chart chartStatistics;
        private System.Windows.Forms.GroupBox groupBoxList;
        private System.Windows.Forms.DataGridView dgvStatistics;
        private System.Windows.Forms.DataGridViewTextBoxColumn colDate;
        private System.Windows.Forms.DataGridViewTextBoxColumn colTotal;
        private System.Windows.Forms.DataGridViewTextBoxColumn colOk;
        private System.Windows.Forms.DataGridViewTextBoxColumn colNg;
        private System.Windows.Forms.DataGridViewTextBoxColumn colError;
        private System.Windows.Forms.DataGridViewTextBoxColumn colOkRate;
    }
}
