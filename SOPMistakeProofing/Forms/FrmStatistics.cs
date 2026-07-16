using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using System.Windows.Forms.DataVisualization.Charting;

namespace SOPMistakeProofing.Forms
{
    public partial class FrmStatistics : Form
    {
        private readonly BindingList<StatisticsRecord> _filteredRecords = new BindingList<StatisticsRecord>();
        private List<StatisticsRecord> _allRecords = new List<StatisticsRecord>();

        public FrmStatistics()
        {
            InitializeComponent();
            InitializeStatisticsForm();
        }

        private void InitializeStatisticsForm()
        {
            cboShift.Items.AddRange(new object[] { "全部班次", "白班", "夜班" });
            cboShift.SelectedIndex = 0;

            dtpStartDate.Value = DateTime.Today.AddDays(-6);
            dtpEndDate.Value = DateTime.Today;

            dgvStatistics.AutoGenerateColumns = false;
            dgvStatistics.DataSource = _filteredRecords;

            InitializeChart();
            LoadDemoStatistics();

            btnQuery.Click += BtnQuery_Click;
            btnReset.Click += BtnReset_Click;
            btnClose.Click += BtnClose_Click;

            QueryStatistics();
        }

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

        private void ConfigureSeries(Series series, Color color)
        {
            series.ChartType = SeriesChartType.Column;
            series.BorderWidth = 2;
            series.Color = color;
            series.IsValueShownAsLabel = true;
        }

        private void LoadDemoStatistics()
        {
            var random = new Random();
            var shifts = new[] { "白班", "夜班" };
            var startDate = DateTime.Today.AddDays(-14);

            _allRecords = new List<StatisticsRecord>();

            for (var day = 0; day < 15; day++)
            {
                var currentDate = startDate.AddDays(day);
                foreach (var shift in shifts)
                {
                    var okCount = random.Next(60, 120);
                    var ngCount = random.Next(5, 25);
                    var errorCount = random.Next(0, 8);

                    _allRecords.Add(new StatisticsRecord
                    {
                        WorkDate = currentDate,
                        ShiftName = shift,
                        OkCount = okCount,
                        NgCount = ngCount,
                        ErrorCount = errorCount
                    });
                }
            }
        }

        private void BtnQuery_Click(object sender, EventArgs e)
        {
            QueryStatistics();
        }

        private void BtnReset_Click(object sender, EventArgs e)
        {
            dtpStartDate.Value = DateTime.Today.AddDays(-6);
            dtpEndDate.Value = DateTime.Today;
            cboShift.SelectedIndex = 0;
            QueryStatistics();
        }

        private void BtnClose_Click(object sender, EventArgs e)
        {
            DialogResult = DialogResult.Cancel;
            Close();
        }

        private void QueryStatistics()
        {
            var startDate = dtpStartDate.Value.Date;
            var endDate = dtpEndDate.Value.Date;

            if (startDate > endDate)
            {
                MessageBox.Show(this, "开始日期不能大于结束日期。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var selectedShift = cboShift.Text;
            var records = _allRecords
                .Where(item => item.WorkDate.Date >= startDate && item.WorkDate.Date <= endDate)
                .Where(item => selectedShift == "全部班次" || item.ShiftName == selectedShift)
                .OrderBy(item => item.WorkDate)
                .ThenBy(item => item.ShiftName)
                .ToList();

            _filteredRecords.Clear();
            foreach (var record in records)
            {
                _filteredRecords.Add(record);
            }

            RefreshSummary(records);
            RefreshChart(records);
        }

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
                .GroupBy(item => new { item.WorkDate.Date, item.ShiftName })
                .Select(group => new
                {
                    Category = string.Format("{0:MM-dd}\n{1}", group.Key.Date, group.Key.ShiftName),
                    OkCount = group.Sum(item => item.OkCount),
                    NgCount = group.Sum(item => item.NgCount),
                    ErrorCount = group.Sum(item => item.ErrorCount)
                })
                .OrderBy(item => item.Category)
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

            public string ShiftName { get; set; }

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
