using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using System.Windows.Forms.DataVisualization.Charting;
using SOPMistakeProofing.DAL;

namespace SOPMistakeProofing.Forms
{
    public partial class FrmStatistics : Form
    {
        private readonly BindingList<StatisticsRecord> _filteredRecords = new BindingList<StatisticsRecord>();
        private readonly BindingList<ProductionRecord> _workpieces = new BindingList<ProductionRecord>();

        /// <summary>初始化可查询真实 PLC 生产记录的统计窗口。</summary>
        public FrmStatistics()
        {
            InitializeComponent();
            InitializeStatisticsForm();
        }

        /// <summary>初始化时间区间和工位筛选，并加载本地区间内已完成的工件。</summary>
        private void InitializeStatisticsForm()
        {
            dtpStartDate.Value = DateTime.Today.AddDays(-6);
            dtpEndDate.Value = DateTime.Today.AddDays(1);

            dgvStatistics.AutoGenerateColumns = false;
            dgvStatistics.DataSource = _filteredRecords;
            dgvWorkpieces.AutoGenerateColumns = false;
            dgvWorkpieces.DataSource = _workpieces;
            cboSlot.Items.AddRange(new object[] { "全部工位", "A", "B" });
            cboSlot.SelectedIndex = 0;

            InitializeChart();
            QueryStatistics();
        }

        /// <summary>沿用现有暗色柱状图，将三种实际完工结果分组显示。</summary>
        private void InitializeChart()
        {
            chartStatistics.ChartAreas[0].AxisX.Interval = 1;
            chartStatistics.ChartAreas[0].AxisX.MajorGrid.Enabled = false;
            chartStatistics.ChartAreas[0].AxisY.MajorGrid.LineColor = Color.Gainsboro;
            chartStatistics.ChartAreas[0].BackColor = Color.Transparent;
            chartStatistics.Legends[0].Docking = Docking.Top;

            ConfigureSeries(chartStatistics.Series[0], Color.SeaGreen);
            ConfigureSeries(chartStatistics.Series[1], Color.IndianRed);
            ConfigureSeries(chartStatistics.Series[2], Color.Goldenrod);
        }

        /// <summary>配置柱图颜色与数量标签。</summary>
        private void ConfigureSeries(Series series, Color color)
        {
            series.ChartType = SeriesChartType.Column;
            series.BorderWidth = 2;
            series.Color = color;
            series.IsXValueIndexed = true;
            series.IsValueShownAsLabel = true;
            series.LabelForeColor = Color.FromArgb(225, 235, 242);
            series.LabelFormat = "0";
            series["PointWidth"] = "0.8";
        }

        /// <summary>按当前本地结束时间区间及筛选条件重新查询数据库。</summary>
        private void BtnQuery_Click(object sender, EventArgs e)
        {
            QueryStatistics();
        }

        /// <summary>恢复最近七个自然日和全部工位后重新查询。</summary>
        private void BtnReset_Click(object sender, EventArgs e)
        {
            dtpStartDate.Value = DateTime.Today.AddDays(-6);
            dtpEndDate.Value = DateTime.Today.AddDays(1);
            cboSlot.SelectedIndex = 0;
            QueryStatistics();
        }

        /// <summary>读取真实已结束工件，按结束本地自然日与工位汇总；失败清除旧结果并明确显示错误。</summary>
        private void QueryStatistics()
        {
            var startDate = DateTime.SpecifyKind(dtpStartDate.Value, DateTimeKind.Local);
            var endDate = DateTime.SpecifyKind(dtpEndDate.Value, DateTimeKind.Local);
            if (startDate >= endDate)
            {
                MessageBox.Show(this, "结束时间必须晚于开始时间（结束时刻不包含在区间内）。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            _filteredRecords.Clear();
            _workpieces.Clear();
            try
            {
                var workpieces = new ProductionRecordRepository().Query(startDate.ToUniversalTime(), endDate.ToUniversalTime(),
                    cboSlot.SelectedIndex > 0 ? cboSlot.Text : null);
                var records = workpieces.GroupBy(item => new { WorkDate = item.EndTimestampUtc.ToLocalTime().Date, item.SlotId })
                    .Select(group => new StatisticsRecord
                    {
                        WorkDate = group.Key.WorkDate, SlotId = group.Key.SlotId,
                        OkCount = group.Count(item => item.Status == "OK"),
                        NgCount = group.Count(item => item.Status == "NG"),
                        ErrorCount = group.Count(item => item.Status == "Invalid"),
                        AverageSeconds = group.Average(item => item.DurationSeconds),
                        MinimumSeconds = group.Min(item => item.DurationSeconds),
                        MaximumSeconds = group.Max(item => item.DurationSeconds)
                    }).OrderBy(item => item.WorkDate)
                    .ThenBy(item => item.SlotId).ToList();
                foreach (var record in records) _filteredRecords.Add(record);
                foreach (var workpiece in workpieces) _workpieces.Add(workpiece);
                RefreshSummary(records);
                RefreshChart(records);
                double averageSeconds = workpieces.Count == 0 ? 0 : workpieces.Average(item => item.DurationSeconds);
                groupBoxList.Text = string.Format("真实完工记录：{0} 件 | 平均节拍 {1:F3} 秒", workpieces.Count, averageSeconds);
            }
            catch (Exception ex)
            {
                RefreshSummary(new List<StatisticsRecord>());
                RefreshChart(new List<StatisticsRecord>());
                groupBoxList.Text = "查询失败，当前数据不可用";
                lblTotalCount.Text = lblOkCount.Text = lblNgCount.Text = lblErrorCount.Text = lblOkRate.Text = "--";
                MessageBox.Show(this, "生产记录查询失败：" + ex.Message, "数据库错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        /// <summary>汇总查询区间内的实际完工数量和合格率，空库显示零。</summary>
        private void RefreshSummary(List<StatisticsRecord> records)
        {
            var totalCount = records.Sum(item => item.TotalCount);
            var okCount = records.Sum(item => item.OkCount);
            var ngCount = records.Sum(item => item.NgCount);
            var errorCount = records.Sum(item => item.ErrorCount);
            var okRate = totalCount == 0 ? 0D : (double)okCount / totalCount;

            lblTotalCount.Text = totalCount.ToString();
            lblOkCount.Text = okCount.ToString();
            lblNgCount.Text = ngCount.ToString();
            lblErrorCount.Text = errorCount.ToString();
            lblOkRate.Text = okRate.ToString("P2");
        }

        /// <summary>按结束本地自然日汇总当前筛选结果，清空旧柱图避免残留历史查询数据。</summary>
        private void RefreshChart(List<StatisticsRecord> records)
        {
            foreach (var series in chartStatistics.Series)
            {
                series.Points.Clear();
            }

            if (records.Count == 0)
            {
                return;
            }

            var grouped = records
                .GroupBy(item => item.WorkDate.Date)
                .Select(group => new
                {
                    Category = group.Key.ToString("yyyy-MM-dd"),
                    OkCount = group.Sum(item => item.OkCount),
                    NgCount = group.Sum(item => item.NgCount),
                    ErrorCount = group.Sum(item => item.ErrorCount)
                })
                .ToList();

            foreach (var item in grouped)
            {
                chartStatistics.Series[0].Points.AddXY(item.Category, item.OkCount);
                chartStatistics.Series[1].Points.AddXY(item.Category, item.NgCount);
                chartStatistics.Series[2].Points.AddXY(item.Category, item.ErrorCount);
            }
        }

        public class StatisticsRecord
        {
            public DateTime WorkDate { get; set; }

            public string SlotId { get; set; }

            public double AverageSeconds { get; set; }

            public double MinimumSeconds { get; set; }

            public double MaximumSeconds { get; set; }

            public int OkCount { get; set; }

            public int NgCount { get; set; }

            public int ErrorCount { get; set; }

            public int TotalCount
            {
                get { return OkCount + NgCount + ErrorCount; }
            }

            public string DisplayDate
            {
                get { return WorkDate.ToString("yyyy-MM-dd"); }
            }

            public string OkRateText
            {
                get { return TotalCount == 0 ? "0.00%" : ((double)OkCount / TotalCount).ToString("P2"); }
            }
        }
    }
}
