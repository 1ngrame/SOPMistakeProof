using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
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
using RivetingActionEvent = SOPMistakeProofing.Core.Detection.Models.RivetingActionEvent;
using SopSequenceJudgeResult = SOPMistakeProofing.Core.Detection.Models.SopSequenceJudgeResult;

namespace SOPMistakeProofing
{
    public partial class FrmMain : Form
    {
        private string _currentProjectName;
        private AppRuntimeContext _runtimeContext;
        private readonly HikvisionPreviewService _camera1Preview = new HikvisionPreviewService();
        private readonly HikvisionPreviewService _camera2Preview = new HikvisionPreviewService();
        private YoloDotNetPersonDetector _personDetector;
        private Task _inferenceTask = Task.CompletedTask;
        private readonly object _inferenceQueueSync = new object();
        private DecodedVideoFrameEventArgs _latestCamera1Frame;
        private DecodedVideoFrameEventArgs _latestCamera2Frame;
        private int _latestCamera1Generation;
        private int _latestCamera2Generation;
        private int _detectionGeneration;
        private bool _inferenceWorkerRunning;
        private int _nextInferenceCameraIndex = 1;
        private int _camera1PersonCount = -1;
        private int _camera2PersonCount = -1;
        private int _lastCamera1PersonCount = -1;
        private int _lastCamera2PersonCount = -1;
        private bool _camera1Connected;
        private bool _camera2Connected;
        private double _latestInferenceMilliseconds;
        private double _currentDetectionFps;
        private readonly object _fpsSync = new object();
        private readonly Queue<long> _completedInferenceTicks = new Queue<long>();
        private readonly object _sopSequenceSync = new object();
        private SopSequenceStateMachine _sopSequenceStateMachine;
        private string _sopSequenceProjectName = string.Empty;
        private string _sopDefinitionKey = string.Empty;
        private int _sopSequenceVersion;
        private double _peakDetectionFps;
        private volatile bool _frameDetectionEnabled;

        public FrmMain()
        {
            InitializeComponent();
            _camera1Preview.FrameSampled += Camera1Preview_FrameSampled;
            _camera2Preview.FrameSampled += Camera2Preview_FrameSampled;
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
            _camera1Preview.FrameSampled -= Camera1Preview_FrameSampled;
            _camera2Preview.FrameSampled -= Camera2Preview_FrameSampled;
            StopFrameDetection(true);
            _camera1Preview.Dispose();
            _camera2Preview.Dispose();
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
            _camera1Preview.StopPreview();
            _camera2Preview.StopPreview();
            _camera1Connected = false;
            _camera2Connected = false;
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
            var parameters = _runtimeContext == null
                ? new ProjectParameters()
                : _runtimeContext.CurrentProjectParameters;
            var camera1Configuration = parameters.CameraConfig ?? new HikCameraParameterInfo();
            var camera2Configuration = parameters.Camera2DeviceConfig ?? camera1Configuration.Clone();
            try
            {
                EnsurePersonDetectorInitialized();
                lock (_inferenceQueueSync)
                {
                    _frameDetectionEnabled = true;
                    _latestCamera1Frame = null;
                    _latestCamera2Frame = null;
                    _nextInferenceCameraIndex = 1;
                }

                _camera1Connected = false;
                _camera2Connected = false;
                var camera1Error = string.Empty;
                var camera2Error = string.Empty;
                try
                {
                    _camera1Preview.StartPreview(camera1Configuration, pictureBox1.Handle);
                    _camera1Connected = true;
                }
                catch (Exception exception)
                {
                    camera1Error = exception.Message;
                }

                if (AreSamePreviewSource(camera1Configuration, camera2Configuration))
                {
                    camera2Error = "未配置独立的相机2，当前配置与相机1完全相同。";
                }
                else
                {
                    try
                    {
                        _camera2Preview.StartPreview(camera2Configuration, pictureBox2.Handle);
                        _camera2Connected = true;
                    }
                    catch (Exception exception)
                    {
                        camera2Error = exception.Message;
                    }
                }

                if (!_camera1Connected && !_camera2Connected)
                {
                    throw new InvalidOperationException(
                        string.Format(
                            "两台相机均未连接成功。相机1：{0}；相机2：{1}",
                            string.IsNullOrWhiteSpace(camera1Error) ? "未知错误" : camera1Error,
                            string.IsNullOrWhiteSpace(camera2Error) ? "未知错误" : camera2Error));
                }

                RuntimeContextService.UpdateCurrentCameraState(state =>
                {
                    state.IsConnected = true;
                    state.CameraName = _camera1Connected && _camera2Connected
                        ? string.Format(
                            "相机1 {0}；相机2 {1}",
                            camera1Configuration.DeviceAddress,
                            camera2Configuration.DeviceAddress)
                        : _camera1Connected
                            ? "相机1 " + camera1Configuration.DeviceAddress
                            : "相机2 " + camera2Configuration.DeviceAddress;
                });

                var currentActionName = ResolveCurrentActionName();
                RuntimeContextService.StartDetection(currentActionName);
                if (_camera1Connected)
                {
                    AppendLog(string.Format("相机1 {0} 已显示在 pictureBox1。", camera1Configuration.DeviceAddress));
                }
                else
                {
                    AppendLog("相机1连接失败，已继续运行相机2：" + camera1Error);
                }

                if (_camera2Connected)
                {
                    AppendLog(string.Format("相机2 {0} 已显示在 pictureBox2。", camera2Configuration.DeviceAddress));
                }
                else
                {
                    AppendLog("相机2未连接，已继续运行相机1：" + camera2Error);
                }

                AppendLog(
                    _camera1Connected && _camera2Connected
                        ? "双相机YoloDotNet CUDA抽帧检测已启动，两路共享单推理工作线程并丢弃过期帧。"
                        : "当前以单相机容错模式运行YoloDotNet CUDA抽帧检测。");
                AppendLog(string.Format("启动检测：{0}", currentActionName));
                UpdateCameraStatusText();
            }
            catch (Exception ex)
            {
                StopFrameDetection(false);
                _camera1Preview.StopPreview();
                _camera2Preview.StopPreview();
                _camera1Connected = false;
                _camera2Connected = false;
                RuntimeContextService.UpdateCurrentCameraState(state =>
                {
                    state.IsConnected = false;
                    state.CameraName = string.Format(
                        "相机1 {0}；相机2 {1}",
                        camera1Configuration.DeviceAddress,
                        camera2Configuration.DeviceAddress);
                });
                AppendLog("启动双相机失败：" + ex.Message);
                MessageBox.Show(this, ex.Message, "双相机连接失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void Btn_Stop_Click(object sender, EventArgs e)
        {
            StopFrameDetection(false);
            _camera1Preview.StopPreview();
            _camera2Preview.StopPreview();
            _camera1Connected = false;
            _camera2Connected = false;
            RuntimeContextService.UpdateCurrentCameraState(state => state.IsConnected = false);
            RuntimeContextService.StopDetection();
            AppendLog("双相机实时预览和检测已停止。");
        }

        /// <summary>
        /// 将相机1抽样帧写入容量为1的最新帧槽，并唤醒共享推理工作线程。
        /// </summary>
        private void Camera1Preview_FrameSampled(object sender, DecodedVideoFrameEventArgs frame)
        {
            QueueFrameForDetection(1, frame);
        }

        /// <summary>
        /// 将相机2抽样帧写入容量为1的最新帧槽，并唤醒共享推理工作线程。
        /// </summary>
        private void Camera2Preview_FrameSampled(object sender, DecodedVideoFrameEventArgs frame)
        {
            QueueFrameForDetection(2, frame);
        }

        /// <summary>
        /// 原子替换指定相机的待处理帧，并确保同一时间只有一个GPU推理消费者。
        /// </summary>
        private void QueueFrameForDetection(int cameraIndex, DecodedVideoFrameEventArgs frame)
        {
            if (!_frameDetectionEnabled || _personDetector == null || frame == null)
            {
                return;
            }

            lock (_inferenceQueueSync)
            {
                if (!_frameDetectionEnabled)
                {
                    return;
                }

                if (cameraIndex == 1)
                {
                    _latestCamera1Frame = frame;
                    _latestCamera1Generation = _detectionGeneration;
                }
                else
                {
                    _latestCamera2Frame = frame;
                    _latestCamera2Generation = _detectionGeneration;
                }

                if (_inferenceWorkerRunning)
                {
                    return;
                }

                _inferenceWorkerRunning = true;
                _inferenceTask = Task.Run(ProcessLatestCameraFrames);
            }
        }

        /// <summary>
        /// 判断两份配置是否指向完全相同的设备、通道和码流，避免未配置相机2时重复打开相机1。
        /// </summary>
        private static bool AreSamePreviewSource(
            HikCameraParameterInfo camera1,
            HikCameraParameterInfo camera2)
        {
            return camera1 != null
                   && camera2 != null
                   && string.Equals(
                       camera1.DeviceAddress,
                       camera2.DeviceAddress,
                       StringComparison.OrdinalIgnoreCase)
                   && camera1.DevicePort == camera2.DevicePort
                   && camera1.Channel == camera2.Channel
                   && camera1.StreamType == camera2.StreamType;
        }

        /// <summary>
        /// 以轮询顺序串行处理两路最新帧，避免共享YoloDotNet会话并发并防止任一路积压。
        /// </summary>
        private void ProcessLatestCameraFrames()
        {
            while (true)
            {
                int cameraIndex;
                int frameGeneration;
                DecodedVideoFrameEventArgs frame;
                HikvisionPreviewService previewService;
                lock (_inferenceQueueSync)
                {
                    if (!_frameDetectionEnabled)
                    {
                        _latestCamera1Frame = null;
                        _latestCamera2Frame = null;
                        _inferenceWorkerRunning = false;
                        return;
                    }

                    var useCamera1 = _latestCamera1Frame != null
                                     && (_nextInferenceCameraIndex == 1 || _latestCamera2Frame == null);
                    if (useCamera1)
                    {
                        cameraIndex = 1;
                        frame = _latestCamera1Frame;
                        frameGeneration = _latestCamera1Generation;
                        _latestCamera1Frame = null;
                        _nextInferenceCameraIndex = 2;
                        previewService = _camera1Preview;
                    }
                    else if (_latestCamera2Frame != null)
                    {
                        cameraIndex = 2;
                        frame = _latestCamera2Frame;
                        frameGeneration = _latestCamera2Generation;
                        _latestCamera2Frame = null;
                        _nextInferenceCameraIndex = 1;
                        previewService = _camera2Preview;
                    }
                    else
                    {
                        _inferenceWorkerRunning = false;
                        return;
                    }
                }

                try
                {
                    var stopwatch = Stopwatch.StartNew();
                    var detections = _personDetector.DetectPerson(frame);
                    stopwatch.Stop();
                    bool resultIsCurrent;
                    lock (_inferenceQueueSync)
                    {
                        resultIsCurrent = _frameDetectionEnabled
                                          && frameGeneration == _detectionGeneration;
                    }

                    if (resultIsCurrent)
                    {
                        var currentFps = RecordCompletedInference();
                        previewService.UpdateDetectionOverlay(detections, frame.Width, frame.Height);
                        ReportDetectionStatus(
                            cameraIndex,
                            detections.Count,
                            stopwatch.Elapsed.TotalMilliseconds,
                            currentFps,
                            _peakDetectionFps);
                    }
                }
                catch (Exception exception)
                {
                    ReportDetectionError(string.Format("相机{0}：{1}", cameraIndex, exception.Message));
                }
            }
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
            lock (_inferenceQueueSync)
            {
                _frameDetectionEnabled = false;
                _detectionGeneration++;
                _latestCamera1Frame = null;
                _latestCamera2Frame = null;
            }

            _camera1Preview.ClearDetectionOverlay();
            _camera2Preview.ClearDetectionOverlay();
            _camera1PersonCount = -1;
            _camera2PersonCount = -1;
            _lastCamera1PersonCount = -1;
            _lastCamera2PersonCount = -1;
            _latestInferenceMilliseconds = 0D;
            _currentDetectionFps = 0D;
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
            int cameraIndex,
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
                new Action<int, int, double, double, double>(UpdateDetectionStatus),
                cameraIndex,
                personCount,
                elapsedMilliseconds,
                currentFps,
                peakFps);
        }

        /// <summary>
        /// 在UI线程显示最新person数量和单帧推理耗时。
        /// </summary>
        private void UpdateDetectionStatus(
            int cameraIndex,
            int personCount,
            double elapsedMilliseconds,
            double currentFps,
            double peakFps)
        {
            if (!_frameDetectionEnabled)
            {
                return;
            }

            if (cameraIndex == 1)
            {
                _camera1PersonCount = personCount;
            }
            else
            {
                _camera2PersonCount = personCount;
            }

            _latestInferenceMilliseconds = elapsedMilliseconds;
            _currentDetectionFps = currentFps;
            UpdateCameraStatusText();

            if (cameraIndex == 1 && personCount != _lastCamera1PersonCount)
            {
                _lastCamera1PersonCount = personCount;
                AppendLog(string.Format("相机1 YOLO检测到 person：{0} 个。", personCount));
            }
            else if (cameraIndex == 2 && personCount != _lastCamera2PersonCount)
            {
                _lastCamera2PersonCount = personCount;
                AppendLog(string.Format("相机2 YOLO检测到 person：{0} 个。", personCount));
            }
        }

        /// <summary>
        /// 根据两台相机的独立连接状态和最近推理结果刷新主界面状态栏。
        /// </summary>
        private void UpdateCameraStatusText()
        {
            var parameters = _runtimeContext == null
                ? new ProjectParameters()
                : _runtimeContext.CurrentProjectParameters;
            var camera1Address = parameters.CameraConfig == null
                ? string.Empty
                : parameters.CameraConfig.DeviceAddress;
            var camera2Address = parameters.Camera2DeviceConfig == null
                ? string.Empty
                : parameters.Camera2DeviceConfig.DeviceAddress;
            var camera1Status = _camera1Connected
                ? string.Format(
                    "{0} person:{1}",
                    camera1Address,
                    _camera1PersonCount < 0 ? "-" : _camera1PersonCount.ToString())
                : "未连接";
            var camera2Status = _camera2Connected
                ? string.Format(
                    "{0} person:{1}",
                    camera2Address,
                    _camera2PersonCount < 0 ? "-" : _camera2PersonCount.ToString())
                : "未连接";

            Ts_Camera.Text = string.Format(
                "C1 {0} | C2 {1} | CUDA {2:0.0} ms | 总FPS:{3:0.0} 峰值:{4:0.0}",
                camera1Status,
                camera2Status,
                _latestInferenceMilliseconds,
                _currentDetectionFps,
                _peakDetectionFps);
            Ts_Camera.BackColor = _camera1Connected && _camera2Connected
                ? Color.LightGreen
                : _camera1Connected || _camera2Connected
                    ? Color.Khaki
                    : Color.Red;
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
            var nextContext = context == null ? new AppRuntimeContext() : context.Clone();
            var projectChanged = !string.Equals(
                _currentProjectName,
                nextContext.CurrentProjectName,
                StringComparison.OrdinalIgnoreCase);
            _runtimeContext = nextContext;
            _currentProjectName = _runtimeContext.CurrentProjectName;
            lbl_CurrentProjectName.Text = string.IsNullOrWhiteSpace(_currentProjectName) ? "未设置" : _currentProjectName;
            RefreshSopSequenceIfNeeded(_runtimeContext.CurrentProjectParameters, projectChanged);
            ApplyProjectParametersToUi(_runtimeContext.CurrentProjectParameters);
            ApplyRuntimeStateToUi(_runtimeContext);

            if (writeLog)
            {
                AppendLog(string.Format("当前项目：{0}", lbl_CurrentProjectName.Text));
            }
        }

        /// <summary>
        /// 接收一次已完成的拉铆动作，交由当前项目的SOP顺序状态机判定并同步刷新行为列表。
        /// </summary>
        public SopSequenceJudgeResult ProcessCompletedRivetingAction(RivetingActionEvent actionEvent)
        {
            SopSequenceJudgeResult result;
            int sequenceVersion;
            lock (_sopSequenceSync)
            {
                if (_sopSequenceStateMachine == null)
                {
                    _sopSequenceStateMachine = new SopSequenceStateMachine(Enumerable.Empty<SopActionItem>());
                }

                result = _sopSequenceStateMachine.ProcessAction(actionEvent);
                sequenceVersion = _sopSequenceVersion;
            }

            if (InvokeRequired)
            {
                BeginInvoke(
                    new Action<SopSequenceJudgeResult, int>(ApplySopSequenceResultToUi),
                    result,
                    sequenceVersion);
            }
            else
            {
                ApplySopSequenceResultToUi(result, sequenceVersion);
            }

            return result;
        }

        /// <summary>
        /// 仅在项目或SOP定义发生变化时重建顺序状态机，避免普通运行状态刷新清除已完成标记。
        /// </summary>
        private void RefreshSopSequenceIfNeeded(ProjectParameters parameters, bool projectChanged)
        {
            var safeParameters = parameters ?? new ProjectParameters();
            var definitionKey = BuildSopDefinitionKey(safeParameters.SopActions);
            var definitionChanged = !string.Equals(_sopDefinitionKey, definitionKey, StringComparison.Ordinal);
            var sequenceProjectChanged = projectChanged
                                         || !string.Equals(
                                             _sopSequenceProjectName,
                                             _currentProjectName,
                                             StringComparison.OrdinalIgnoreCase);
            if (!sequenceProjectChanged && !definitionChanged)
            {
                return;
            }

            var actions = safeParameters.SopActions ?? new List<SopActionItem>();
            lock (_sopSequenceSync)
            {
                _sopSequenceStateMachine = new SopSequenceStateMachine(actions);
                _sopSequenceStateMachine.Reset();
                _sopSequenceProjectName = _currentProjectName ?? string.Empty;
                _sopDefinitionKey = definitionKey;
                _sopSequenceVersion++;
            }

            PopulateSopSequenceList(actions);
        }

        /// <summary>
        /// 生成可比较的SOP定义指纹，用于识别行为编辑保存后是否需要重置检测顺序。
        /// </summary>
        private string BuildSopDefinitionKey(IEnumerable<SopActionItem> actions)
        {
            if (actions == null)
            {
                return string.Empty;
            }

            return string.Join(
                "|",
                actions.Where(item => item != null)
                       .OrderBy(item => item.StepNo)
                       .Select(item =>
                       {
                           var roi = item.Roi ?? new HoleRoiDefinition();
                           return string.Join(
                               ",",
                               item.StepNo,
                               item.ActionName ?? string.Empty,
                               item.ActionType ?? string.Empty,
                               item.Enabled,
                               roi.HoleId ?? string.Empty,
                               roi.X,
                               roi.Y,
                               roi.Width,
                               roi.Height,
                               roi.AngleMin,
                               roi.AngleMax,
                               roi.MinStayMs);
                       }));
        }

        /// <summary>
        /// 按编辑器中的步骤顺序填充主界面SOP列表，并标识停用项、未配置项和当前待执行项。
        /// </summary>
        private void PopulateSopSequenceList(IEnumerable<SopActionItem> actions)
        {
            listView1.BeginUpdate();
            try
            {
                listView1.Items.Clear();
                foreach (var action in (actions ?? Enumerable.Empty<SopActionItem>())
                             .Where(item => item != null)
                             .OrderBy(item => item.StepNo))
                {
                    var roi = action.Roi ?? new HoleRoiDefinition();
                    var item = new ListViewItem(action.StepNo.ToString())
                    {
                        Tag = action.Clone()
                    };
                    item.SubItems.Add(action.ActionName ?? string.Empty);
                    item.SubItems.Add(string.IsNullOrWhiteSpace(roi.HoleId) ? "-" : roi.HoleId);
                    item.SubItems.Add("-");
                    item.SubItems.Add(GetInitialSopStatus(action));

                    if (!action.Enabled)
                    {
                        item.ForeColor = Color.Gray;
                    }
                    else if (!roi.IsConfigured)
                    {
                        item.ForeColor = Color.Goldenrod;
                    }

                    listView1.Items.Add(item);
                }

                HighlightCurrentSopStep();
            }
            finally
            {
                listView1.EndUpdate();
            }
        }

        /// <summary>
        /// 根据步骤启用状态和ROI配置情况返回列表的初始检测状态。
        /// </summary>
        private string GetInitialSopStatus(SopActionItem action)
        {
            if (action == null || !action.Enabled)
            {
                return "已停用";
            }

            return action.Roi != null && action.Roi.IsConfigured ? "待检测" : "ROI未配置";
        }

        /// <summary>
        /// 将顺序状态机的单步通过结果显示为绿色，并把下一有效步骤标记为当前步骤。
        /// </summary>
        private void ApplySopSequenceResultToUi(SopSequenceJudgeResult result, int sequenceVersion)
        {
            if (result == null || sequenceVersion != _sopSequenceVersion)
            {
                return;
            }

            if (result.IsOk)
            {
                var completedItem = FindSopSequenceItem(result.ExpectedStepNo, result.ActualHoleId);
                if (completedItem != null)
                {
                    completedItem.SubItems[3].Text = FormatActionDuration(result.ActionEvent);
                    completedItem.SubItems[4].Text = "已完成";
                    completedItem.ForeColor = Color.LightGreen;
                    completedItem.BackColor = Color.FromArgb(20, 64, 48);
                }

                HighlightCurrentSopStep();
            }
        }

        /// <summary>
        /// 按步骤号优先、孔位编号兜底查找与状态机结果对应的SOP列表行。
        /// </summary>
        private ListViewItem FindSopSequenceItem(int stepNo, string holeId)
        {
            foreach (ListViewItem item in listView1.Items)
            {
                var action = item.Tag as SopActionItem;
                if (action == null)
                {
                    continue;
                }

                if (stepNo > 0 && action.StepNo == stepNo)
                {
                    return item;
                }

                if (!string.IsNullOrWhiteSpace(holeId)
                    && string.Equals(action.HoleId, holeId, StringComparison.OrdinalIgnoreCase))
                {
                    return item;
                }
            }

            return null;
        }

        /// <summary>
        /// 将有效动作的起止耗时格式化为秒，缺少有效时间数据时显示占位符。
        /// </summary>
        private string FormatActionDuration(RivetingActionEvent actionEvent)
        {
            if (actionEvent == null
                || actionEvent.StartTime == DateTime.MinValue
                || actionEvent.EndTime == DateTime.MinValue
                || actionEvent.EndTime < actionEvent.StartTime)
            {
                return "-";
            }

            return string.Format("{0:0.000} s", actionEvent.DurationMilliseconds / 1000D);
        }

        /// <summary>
        /// 根据状态机当前位置突出显示下一条待检测步骤，同时保留已完成步骤的绿色状态。
        /// </summary>
        private void HighlightCurrentSopStep()
        {
            int currentStepNo;
            lock (_sopSequenceSync)
            {
                currentStepNo = _sopSequenceStateMachine == null ? 0 : _sopSequenceStateMachine.CurrentStepNo;
            }

            foreach (ListViewItem item in listView1.Items)
            {
                var action = item.Tag as SopActionItem;
                if (action == null || item.SubItems.Count < 5 || item.SubItems[4].Text == "已完成")
                {
                    continue;
                }

                item.BackColor = listView1.BackColor;
                if (!action.Enabled)
                {
                    item.ForeColor = Color.Gray;
                    item.SubItems[4].Text = "已停用";
                }
                else if (action.Roi == null || !action.Roi.IsConfigured)
                {
                    item.ForeColor = Color.Goldenrod;
                    item.SubItems[4].Text = "ROI未配置";
                }
                else if (action.StepNo == currentStepNo)
                {
                    item.ForeColor = Color.LightSkyBlue;
                    item.BackColor = Color.FromArgb(24, 50, 66);
                    item.SubItems[4].Text = "当前步骤";
                }
                else
                {
                    item.ForeColor = listView1.ForeColor;
                    item.SubItems[4].Text = "待检测";
                }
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

            if (cameraState.IsConnected && (_camera1Connected || _camera2Connected))
            {
                UpdateCameraStatusText();
            }
            else
            {
                Ts_Camera.Text = "相机未连接";
                Ts_Camera.BackColor = Color.Red;
            }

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
            using var frm = new FrmStatistics();
            frm.ShowDialog(this);
        }

    }
}
