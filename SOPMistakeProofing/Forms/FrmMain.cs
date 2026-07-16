using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using System.Windows.Forms.DataVisualization.Charting;
using SOPMistakeProofing.DAL;
using SOPMistakeProofing.Common.Models;
using SOPMistakeProofing.Common.Services;
using SOPMistakeProofing.Forms;

namespace SOPMistakeProofing
{
    public partial class FrmMain : Form
    {
        private string _currentProjectName;
        private AppRuntimeContext _runtimeContext;

        public FrmMain()
        {
            InitializeComponent();
            Btn_ActionEdit.Click += Btn_ActionEdit_Click;
            Btn_CameraConfig.Click += Btn_CameraConfig_Click;
            Btn_ProjectManage.Click += OpenProjectManageDialog;
            Btn_SwitchProject.Click += OpenProjectManageDialog;
            Btn_Start.Click += Btn_Start_Click;
            Btn_Stop.Click += Btn_Stop_Click;
            Chk_UseInsp.CheckedChanged += Chk_UseInsp_CheckedChanged;
            button5.Click += Button5_Click;
            RuntimeContextService.CurrentProjectChanged += RuntimeContextService_CurrentProjectChanged;
            RuntimeContextService.RuntimeContextChanged += RuntimeContextService_RuntimeContextChanged;
            LoadCurrentProjectContext();
            InitializeWorkRateChart();
            UpdateWorkRateChart();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            RuntimeContextService.CurrentProjectChanged -= RuntimeContextService_CurrentProjectChanged;
            RuntimeContextService.RuntimeContextChanged -= RuntimeContextService_RuntimeContextChanged;
            base.OnFormClosed(e);
        }

        private void RuntimeContextService_CurrentProjectChanged(AppRuntimeContext context)
        {
            ApplyRuntimeContext(context, true);
        }

        private void RuntimeContextService_RuntimeContextChanged(AppRuntimeContext context)
        {
            ApplyRuntimeContext(context, false);
        }

        private void Btn_ActionEdit_Click(object sender, EventArgs e)
        {
            using (var frm = new FrmActionEdit(_currentProjectName))
            {
                frm.ShowDialog(this);
            }
        }

        private void Button5_Click(object sender, EventArgs e)
        {
            using (var frm = new FrmConfig(_currentProjectName))
            {
                frm.ShowDialog(this);
            }
        }

        private void Btn_CameraConfig_Click(object sender, EventArgs e)
        {
            using (var frm = new FrmCameraSet(_currentProjectName))
            {
                var cameraParameters = _runtimeContext == null ? new HikCameraParameterInfo() : _runtimeContext.CurrentProjectParameters.CameraConfig.Clone();
                if (string.IsNullOrWhiteSpace(cameraParameters.CameraName) || cameraParameters.CameraName == "当前未连接")
                {
                    cameraParameters.CameraName = "HikCamera-01";
                }

                frm.LoadCameraParameters(cameraParameters);
                frm.ExposureTimeChangedDelegate = value => AppendLog(string.Format("曝光时间修改为：{0}", value));
                frm.GainChangedDelegate = value => AppendLog(string.Format("增益修改为：{0}", value));
                frm.TriggerModeChangedDelegate = mode => AppendLog(string.Format("触发模式修改为：{0}", mode == HikTriggerMode.Continuous ? "连续模式" : "触发模式"));

                frm.ShowDialog(this);
            }
        }

        private void OpenProjectManageDialog(object sender, EventArgs e)
        {
            using (var frm = new FrmProjectManage())
            {
                if (frm.ShowDialog(this) != DialogResult.OK)
                {
                    LoadCurrentProjectContext(false);
                }
            }
        }

        private void Btn_Start_Click(object sender, EventArgs e)
        {
            var currentActionName = ResolveCurrentActionName();
            RuntimeContextService.StartDetection(currentActionName);
            AppendLog(string.Format("启动检测：{0}", currentActionName));
        }

        private void Btn_Stop_Click(object sender, EventArgs e)
        {
            RuntimeContextService.StopDetection();
            AppendLog("停止检测");
        }

        private void Chk_UseInsp_CheckedChanged(object sender, EventArgs e)
        {
            RuntimeContextService.SetInspectionEnabled(Chk_UseInsp.Checked);
        }

        private void LoadCurrentProjectContext()
        {
            LoadCurrentProjectContext(true);
        }

        private void LoadCurrentProjectContext(bool writeLog)
        {
            var context = RuntimeContextService.Reload();
            ApplyRuntimeContext(context, writeLog);
        }

        private void ApplyRuntimeContext(AppRuntimeContext context, bool writeLog)
        {
            _runtimeContext = context == null ? new AppRuntimeContext() : context.Clone();
            _currentProjectName = _runtimeContext.CurrentProjectName;
            lbl_CurrentProjectName.Text = string.IsNullOrWhiteSpace(_currentProjectName) ? "未设置" : _currentProjectName;
            ApplyProjectParametersToUi(_runtimeContext.CurrentProjectParameters);
            ApplyRuntimeStateToUi(_runtimeContext);

            if (writeLog)
            {
                AppendLog(string.Format("当前项目：{0}", lbl_CurrentProjectName.Text));
            }
        }

        private void AppendLog(string message)
        {
            if (string.IsNullOrWhiteSpace(message))
            {
                return;
            }

            txt_Log.AppendText(message + Environment.NewLine);
            LogHelper.Info(message);
        }

        private void ApplyProjectParametersToUi(ProjectParameters parameters)
        {
            var safeParameters = parameters ?? new ProjectParameters();
            if (_runtimeContext == null || _runtimeContext.CurrentDetectionState == null || string.IsNullOrWhiteSpace(_runtimeContext.CurrentDetectionState.CurrentActionName))
            {
                lbl_ActionName.Text = BuildActionSummary(safeParameters);
            }
        }

        private void ApplyRuntimeStateToUi(AppRuntimeContext context)
        {
            var detectionState = context.CurrentDetectionState ?? new DetectionRuntimeState();
            var cameraState = context.CurrentCameraState ?? new CameraRuntimeState();
            var statisticsState = context.CurrentStatisticsState ?? new StatisticsRuntimeState();

            Btn_Start.Enabled = !detectionState.IsRunning;
            Btn_Stop.Enabled = detectionState.IsRunning;
            Chk_UseInsp.Checked = detectionState.IsInspectionEnabled;
            lbl_ActionName.Text = detectionState.IsRunning ? detectionState.CurrentActionName : BuildActionSummary(context.CurrentProjectParameters);

            Ts_Camera.Text = cameraState.IsConnected ? string.Format("相机已连接：{0}", cameraState.CameraName) : "相机未连接";
            Ts_Camera.BackColor = cameraState.IsConnected ? Color.LightGreen : Color.Red;

            lbl_OKCount.Text = statisticsState.OkCount.ToString();
            lbl_NGCount.Text = statisticsState.NgCount.ToString();
            lbl_ErrorCount.Text = statisticsState.ErrorCount.ToString();
            lbl_TotalCount.Text = statisticsState.TotalCount.ToString();
            UpdateWorkRateChart();
        }

        private string BuildActionSummary(ProjectParameters parameters)
        {
            var actions = (parameters ?? new ProjectParameters()).SopActions ?? new List<SopActionItem>();
            if (actions.Count == 0)
            {
                return "未配置SOP";
            }

            var enabledCount = actions.Count(item => item.Enabled);
            return string.Format("已配置{0}个SOP步骤，启用{1}个", actions.Count, enabledCount);
        }

        private string ResolveCurrentActionName()
        {
            var parameters = _runtimeContext == null ? new ProjectParameters() : _runtimeContext.CurrentProjectParameters;
            var action = parameters.SopActions.FirstOrDefault(item => item.Enabled) ?? parameters.SopActions.FirstOrDefault();
            return action == null ? "未配置SOP" : action.ActionName;
        }

        private void InitializeWorkRateChart()
        {
            var series = chart1.Series[0];
            series.ChartType = SeriesChartType.Pie;
            series.IsValueShownAsLabel = true;
            series.Label = "#PERCENT{P1}";
            series.LegendText = "#AXISLABEL";
            series["PieLabelStyle"] = "Outside";
            series["PieLineColor"] = "Black";

            chart1.Legends[0].Enabled = false;
            chart1.ChartAreas[0].BackColor = Color.Transparent;
            chart1.Palette = ChartColorPalette.BrightPastel;
        }

        private void UpdateWorkRateChart()
        {
            var okCount = ParseCount(lbl_OKCount.Text);
            var ngCount = ParseCount(lbl_NGCount.Text);
            var errorCount = ParseCount(lbl_ErrorCount.Text);
            var totalCount = okCount + ngCount + errorCount;
            lbl_TotalCount.Text = totalCount.ToString();

            var series = chart1.Series[0];
            series.Points.Clear();

            if (totalCount <= 0)
            {
                var pointIndex = series.Points.AddXY("暂无数据", 1);
                series.Points[pointIndex].Label = "0.0%";
                series.Points[pointIndex].LegendText = "暂无数据";
                series.Points[pointIndex].Color = Color.LightGray;
                return;
            }

            var okPointIndex = series.Points.AddXY("正确作业", okCount);
            series.Points[okPointIndex].Color = Color.SeaGreen;
            series.Points[okPointIndex].ToolTip = string.Format("正确作业: {0}/{1}", okCount, totalCount);

            if (ngCount > 0)
            {
                var ngPointIndex = series.Points.AddXY("错误作业", ngCount);
                series.Points[ngPointIndex].Color = Color.IndianRed;
                series.Points[ngPointIndex].ToolTip = string.Format("错误作业: {0}/{1}", ngCount, totalCount);
            }

            if (errorCount > 0)
            {
                var errorPointIndex = series.Points.AddXY("检测异常", errorCount);
                series.Points[errorPointIndex].Color = Color.Goldenrod;
                series.Points[errorPointIndex].ToolTip = string.Format("检测异常: {0}/{1}", errorCount, totalCount);
            }
        }

        private int ParseCount(string text)
        {
            int value;
            return int.TryParse(text, out value) ? value : 0;
        }

        private void Btn_Data_Click(object sender, EventArgs e)
        {
            using (var frm = new FrmStatistics())
            {
                frm.ShowDialog(this);
            }
        }

        private void Btn_ProjectManage_Click(object sender, EventArgs e)
        {

        }
    }
}
