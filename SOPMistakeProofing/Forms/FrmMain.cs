using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Windows.Forms.DataVisualization.Charting;
using SOPMistakeProofing.DAL;
using SOPMistakeProofing.Common.Models;
using SOPMistakeProofing.Common.Services;
using SOPMistakeProofing.Core.Camera.Models;
using SOPMistakeProofing.Core.Camera.Services;
using SOPMistakeProofing.Core.Detection.Services;
using SOPMistakeProofing.Forms;

namespace SOPMistakeProofing
{
    public partial class FrmMain : Form
    {
        private string _currentProjectName;
        private AppRuntimeContext _runtimeContext;
        private readonly HikvisionPreviewService _cameraPreview = new HikvisionPreviewService();
        private YoloDotNetPersonDetector _personDetector;
        private Task _inferenceTask = Task.CompletedTask;
        private int _inferenceBusy;
        private int _lastPersonCount = -1;
        private readonly object _fpsSync = new object();
        private readonly Queue<long> _completedInferenceTicks = new Queue<long>();
        private double _peakDetectionFps;
        private volatile bool _frameDetectionEnabled;

        public FrmMain()
        {
            InitializeComponent();
            _cameraPreview.FrameSampled += CameraPreview_FrameSampled;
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
            _cameraPreview.FrameSampled -= CameraPreview_FrameSampled;
            StopFrameDetection(true);
            _cameraPreview.Dispose();
            if (_personDetector != null)
            {
                _personDetector.Dispose();
                _personDetector = null;
            }
            base.OnFormClosed(e);
        }

        private void RuntimeContextService_CurrentProjectChanged(AppRuntimeContext context)
        {
            StopFrameDetection(false);
            _cameraPreview.StopPreview();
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

        private void Btn_Config_Click(object sender, EventArgs e)
        {
            using (var frm = new FrmConfig(_currentProjectName))
            {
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
            var configuration = (_runtimeContext == null ? null : _runtimeContext.CurrentProjectParameters.CameraConfig)
                                ?? new HikCameraParameterInfo();
            try
            {
                EnsurePersonDetectorInitialized();
                _frameDetectionEnabled = true;
                _cameraPreview.StartPreview(configuration, pictureBox1.Handle);
                RuntimeContextService.UpdateCurrentCameraState(state =>
                {
                    state.IsConnected = true;
                    state.CameraName = configuration.DeviceAddress;
                });

                var currentActionName = ResolveCurrentActionName();
                RuntimeContextService.StartDetection(currentActionName);
                AppendLog(string.Format("相机 {0} 实时预览已启动。", configuration.DeviceAddress));
                AppendLog("YoloDotNet CUDA人员抽帧检测已启动，检测频率跟随相机与GPU实际吞吐。");
                AppendLog(string.Format("启动检测：{0}", currentActionName));
            }
            catch (Exception ex)
            {
                StopFrameDetection(false);
                RuntimeContextService.UpdateCurrentCameraState(state =>
                {
                    state.IsConnected = false;
                    state.CameraName = configuration.DeviceAddress;
                });
                AppendLog("启动相机失败：" + ex.Message);
                MessageBox.Show(this, ex.Message, "相机连接失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void Btn_Stop_Click(object sender, EventArgs e)
        {
            StopFrameDetection(false);
            _cameraPreview.StopPreview();
            RuntimeContextService.UpdateCurrentCameraState(state => state.IsConnected = false);
            RuntimeContextService.StopDetection();
            AppendLog("实时预览和检测已停止。");
        }

        /// <summary>
        /// 将PlayCtrl抽样帧提交到单任务推理通道；模型忙时直接丢弃新帧。
        /// </summary>
        private void CameraPreview_FrameSampled(object sender, DecodedVideoFrameEventArgs frame)
        {
            if (!_frameDetectionEnabled
                || _personDetector == null
                || Interlocked.CompareExchange(ref _inferenceBusy, 1, 0) != 0)
            {
                return;
            }

            _inferenceTask = Task.Run(() =>
            {
                try
                {
                    var stopwatch = Stopwatch.StartNew();
                    var detections = _personDetector.DetectPerson(frame);
                    stopwatch.Stop();
                    if (_frameDetectionEnabled)
                    {
                        var currentFps = RecordCompletedInference();
                        _cameraPreview.UpdateDetectionOverlay(detections, frame.Width, frame.Height);
                        ReportDetectionStatus(
                            detections.Count,
                            stopwatch.Elapsed.TotalMilliseconds,
                            currentFps,
                            _peakDetectionFps);
                    }
                }
                catch (Exception exception)
                {
                    ReportDetectionError(exception.Message);
                }
                finally
                {
                    Interlocked.Exchange(ref _inferenceBusy, 0);
                }
            });
        }

        /// <summary>
        /// 首次开始检测时加载输出目录中的YOLOv8n ONNX模型并完成预热。
        /// </summary>
        private void EnsurePersonDetectorInitialized()
        {
            if (_personDetector != null)
            {
                return;
            }

            var modelPath = Path.Combine(Application.StartupPath, "Models", "yolov8n.onnx");
            _personDetector = new YoloDotNetPersonDetector(modelPath, true, 0);
            AppendLog(
                string.Format(
                    "YOLOv8n COCO模型加载成功，YoloDotNet执行提供程序：{0}，当前类别：person。",
                    _personDetector.ExecutionProvider));
        }

        /// <summary>
        /// 停止接收新帧并清除检测框；关闭窗体时有限等待正在运行的推理结束。
        /// </summary>
        private void StopFrameDetection(bool waitForInference)
        {
            _frameDetectionEnabled = false;
            _cameraPreview.ClearDetectionOverlay();
            _lastPersonCount = -1;
            lock (_fpsSync)
            {
                _completedInferenceTicks.Clear();
                _peakDetectionFps = 0D;
            }
            if (!waitForInference || _inferenceTask == null)
            {
                return;
            }

            try
            {
                _inferenceTask.Wait(2000);
            }
            catch (AggregateException)
            {
                // 推理异常已经由后台任务转发到界面日志，关闭阶段不重复抛出。
            }
        }

        /// <summary>
        /// 将推理耗时和人员数量异步更新到主界面状态栏，并仅在数量变化时写日志。
        /// </summary>
        private void ReportDetectionStatus(
            int personCount,
            double elapsedMilliseconds,
            double currentFps,
            double peakFps)
        {
            if (IsDisposed || !IsHandleCreated)
            {
                return;
            }

            BeginInvoke(
                new Action<int, double, double, double>(UpdateDetectionStatus),
                personCount,
                elapsedMilliseconds,
                currentFps,
                peakFps);
        }

        /// <summary>
        /// 在UI线程显示最新person数量和单帧推理耗时。
        /// </summary>
        private void UpdateDetectionStatus(
            int personCount,
            double elapsedMilliseconds,
            double currentFps,
            double peakFps)
        {
            if (!_frameDetectionEnabled)
            {
                return;
            }

            var cameraName = _runtimeContext == null
                ? string.Empty
                : _runtimeContext.CurrentCameraState.CameraName;
            Ts_Camera.Text = string.Format(
                "相机已连接：{0} | CUDA | person：{1} | 推理：{2:0.0} ms | FPS：{3:0.0} | 峰值：{4:0.0}",
                cameraName,
                personCount,
                elapsedMilliseconds,
                currentFps,
                peakFps);
            if (personCount != _lastPersonCount)
            {
                _lastPersonCount = personCount;
                AppendLog(string.Format("YOLO检测到 person：{0} 个。", personCount));
            }
        }

        /// <summary>
        /// 记录完成帧并计算最近一秒的检测FPS，同时维护本次运行峰值。
        /// </summary>
        private double RecordCompletedInference()
        {
            var now = Stopwatch.GetTimestamp();
            var oneSecondAgo = now - Stopwatch.Frequency;
            lock (_fpsSync)
            {
                _completedInferenceTicks.Enqueue(now);
                while (_completedInferenceTicks.Count > 0
                       && _completedInferenceTicks.Peek() < oneSecondAgo)
                {
                    _completedInferenceTicks.Dequeue();
                }

                var currentFps = _completedInferenceTicks.Count;
                _peakDetectionFps = Math.Max(_peakDetectionFps, currentFps);
                return currentFps;
            }
        }

        /// <summary>
        /// 将后台推理异常安全转发到UI日志，避免终止相机解码线程。
        /// </summary>
        private void ReportDetectionError(string message)
        {
            if (IsDisposed || !IsHandleCreated)
            {
                return;
            }

            BeginInvoke(new Action<string>(AppendDetectionError), message);
        }

        /// <summary>
        /// 在UI线程记录一次YOLO推理错误。
        /// </summary>
        private void AppendDetectionError(string message)
        {
            AppendLog("YOLO抽帧检测失败：" + message);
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
