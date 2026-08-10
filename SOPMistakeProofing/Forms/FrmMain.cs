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
using CameraStepEvidence = SOPMistakeProofing.Core.Detection.Models.CameraStepEvidence;
using CameraTriggerFrameWindow = SOPMistakeProofing.Core.Detection.Models.CameraTriggerFrameWindow;
using MultiCameraFusionResult = SOPMistakeProofing.Core.Detection.Models.MultiCameraFusionResult;
using ToolSignalEvent = SOPMistakeProofing.Core.Detection.Models.ToolSignalEvent;
using WorkpieceLocalizationResult = SOPMistakeProofing.Core.Detection.Models.WorkpieceLocalizationResult;
using FrameVisibilityResult = SOPMistakeProofing.Core.Detection.Models.FrameVisibilityResult;
using WorkpieceCycleResult = SOPMistakeProofing.Core.Detection.Models.WorkpieceCycleResult;
using WorkpieceCycleStatus = SOPMistakeProofing.Core.Detection.Models.WorkpieceCycleStatus;
using HslCommunication.ModBus;

namespace SOPMistakeProofing
{
    public partial class FrmMain : Form
    {
        private string _currentProjectName; // 当前加载的项目名称。
        private AppRuntimeContext _runtimeContext; // 当前项目、相机、检测和统计运行上下文。
        private readonly HikvisionPreviewService _camera1Preview = new HikvisionPreviewService(); // 兼容旧双相机流程的相机1预览服务。
        private readonly HikvisionPreviewService _camera2Preview = new HikvisionPreviewService(); // 兼容旧双相机流程的相机2预览服务。
        private AidtDetectionClient _aidtDetectionClient; // AIDT同步检测客户端。
        private Task _inferenceTask = Task.CompletedTask; // 兼容旧双相机流程的后台推理任务。
        private readonly object _inferenceQueueSync = new object(); // 最新帧队列和推理状态的同步锁。
        private DecodedVideoFrameEventArgs _latestCamera1Frame; // 相机1等待检测的最新帧。
        private DecodedVideoFrameEventArgs _latestCamera2Frame; // 相机2等待检测的最新帧。
        private int _latestCamera1Generation; // 相机1最新帧所属的检测代次。
        private int _latestCamera2Generation; // 相机2最新帧所属的检测代次。
        private int _detectionGeneration; // 用于丢弃停止或重启前旧结果的检测代次。
        private bool _inferenceWorkerRunning; // 兼容旧双相机推理消费者是否运行。
        private int _nextInferenceCameraIndex = 1; // 旧双相机流程下一台轮询相机编号。
        private int _camera1PersonCount = -1; // 相机1当前检测目标数量。
        private int _camera2PersonCount = -1; // 相机2当前检测目标数量。
        private int _lastCamera1PersonCount = -1; // 相机1上一次已记录的目标数量。
        private int _lastCamera2PersonCount = -1; // 相机2上一次已记录的目标数量。
        private bool _camera1Connected; // 兼容旧流程的相机1连接状态。
        private bool _camera2Connected; // 兼容旧流程的相机2连接状态。
        private double _latestInferenceMilliseconds; // 最近一帧完整检测耗时。
        private double _currentDetectionFps; // 最近一秒完成的总检测帧率。
        private readonly object _fpsSync = new object(); // FPS时间戳队列同步锁。
        private readonly Queue<long> _completedInferenceTicks = new Queue<long>(); // 最近一秒完成推理的时间戳。
        private readonly object _sopSequenceSync = new object(); // SOP状态机和工件周期状态同步锁。
        private SopSequenceStateMachine _sopSequenceStateMachine; // 兼容单工件流程的SOP状态机。
        private string _sopSequenceProjectName = string.Empty; // SOP状态机对应的项目名称。
        private string _sopDefinitionKey = string.Empty; // 当前SOP定义内容的变化标识。
        private int _sopSequenceVersion; // SOP状态机版本号。
        private double _peakDetectionFps; // 本次运行记录到的峰值总检测帧率。
        private volatile bool _frameDetectionEnabled; // 是否允许接收新帧进入检测队列。
        private readonly Dictionary<int, HikvisionPreviewService> _multiCameraPreviews = new Dictionary<int, HikvisionPreviewService>(); // 相机编号到预览服务的映射。
        private readonly Dictionary<HikvisionPreviewService, int> _multiCameraIndexes = new Dictionary<HikvisionPreviewService, int>(); // 预览服务到相机编号的反向映射。
        private readonly Dictionary<int, CameraFrameRingBuffer> _cameraFrameBuffers = new Dictionary<int, CameraFrameRingBuffer>(); // 各相机触发窗口所需的短时帧缓存。
        private readonly Dictionary<int, DecodedVideoFrameEventArgs> _multiLatestFrames = new Dictionary<int, DecodedVideoFrameEventArgs>(); // 各相机等待推理的最新帧槽位。
        private readonly Dictionary<int, int> _multiLatestFrameGenerations = new Dictionary<int, int>(); // 各最新帧对应的检测代次。
        private readonly Dictionary<int, bool> _multiCameraConnected = new Dictionary<int, bool>(); // 各相机当前连接状态。
        private readonly Dictionary<int, int> _multiCameraPersonCounts = new Dictionary<int, int>(); // 各相机当前检测目标数量。
        private readonly Dictionary<int, int> _multiLastPersonCounts = new Dictionary<int, int>(); // 各相机上一次已记录的目标数量。
        private readonly Dictionary<int, DateTime> _lastCameraFrameTimestamps = new Dictionary<int, DateTime>(); // 各相机最后收到解码帧的时间。
        private readonly Dictionary<int, WorkpieceLocalizationResult> _latestLocalizationResults = new Dictionary<int, WorkpieceLocalizationResult>(); // 各相机最新工件定位结果。
        private readonly Dictionary<int, WorkpieceLocalizationResult> _frozenLocalizationResults = new Dictionary<int, WorkpieceLocalizationResult>(); // 周期开始后冻结使用的工件定位结果。
        private readonly Dictionary<int, FrameVisibilityResult> _latestVisibilityResults = new Dictionary<int, FrameVisibilityResult>(); // 各相机最新视野有效性结果。
        private readonly Dictionary<string, SopSequenceStateMachine> _workpieceStateMachines = new Dictionary<string, SopSequenceStateMachine>(StringComparer.OrdinalIgnoreCase); // 工件位到独立SOP状态机的映射。
        private readonly Dictionary<string, MultiCameraFusionResult> _pendingFusionResults = new Dictionary<string, MultiCameraFusionResult>(StringComparer.OrdinalIgnoreCase); // 等待工具事件确认的多相机融合结果。
        private readonly Dictionary<string, WorkpieceCycleRuntimeState> _workpieceCycles = new Dictionary<string, WorkpieceCycleRuntimeState>(StringComparer.OrdinalIgnoreCase); // 各工件位整件周期运行状态。
        private readonly WorkpieceTranslationLocator _workpieceLocator = new WorkpieceTranslationLocator(); // 基于边缘角点计算工件平移的定位器。
        private readonly FrameVisibilityEvaluator _frameVisibilityEvaluator = new FrameVisibilityEvaluator(); // 桁架遮挡和画面有效性评估器。
        private readonly MultiCameraEvidenceFusionService _evidenceFusionService = new MultiCameraEvidenceFusionService(); // 双相机任意一路确认的证据融合服务。
        private readonly WorkpieceCycleEvaluationService _cycleEvaluationService = new WorkpieceCycleEvaluationService(); // 整件结束时的OK、NG、Invalid结算服务。
        private PictureBox[] _cameraPictureBoxes; // 相机编号顺序对应的四个画面控件。
        private Task _multiInferenceTask = Task.CompletedTask; // 四相机共享的后台推理任务。
        private bool _multiInferenceWorkerRunning; // 四相机共享推理消费者是否运行。
        private int _nextMultiInferenceCameraIndex = 1; // 四相机轮询的下一候选相机编号。
        private readonly Timer _cameraWatchdogTimer = new Timer(); // 检测相机断流的界面定时器。

        private readonly PlcVariables _plcVariables = new PlcVariables(); // PLC通讯参数和工件周期信号地址。
        private ModbusTcpNet _plcClient; // HSLCommunication Modbus TCP通讯客户端。
        private System.Threading.Timer _plcPollingTimer; // 在线程池中执行PLC读取的周期定时器。
        private int _plcPollingBusy; // 防止上一次PLC读取未结束时重复进入。
        private bool _plcConnected; // PLC客户端当前连接状态。
        private string _lastPlcError = string.Empty; // 最近一次已记录的PLC错误，避免重复刷屏。
        private bool? _lastWorkpieceAStartSignal; // 工件A开始地址的上一次读值。
        private bool? _lastWorkpieceAEndSignal; // 工件A结束地址的上一次读值。
        private bool? _lastWorkpieceBStartSignal; // 工件B开始地址的上一次读值。
        private bool? _lastWorkpieceBEndSignal; // 工件B结束地址的上一次读值。

        /// <summary>
        /// 保存一个工件从整件开始信号到结束信号之间的运行信息。
        /// </summary>
        private sealed class WorkpieceCycleRuntimeState
        {
            public bool IsActive { get; set; }

            public DateTime StartTimestamp { get; set; }

            public bool HasValidVisibility { get; set; }

            public bool HasActionEvaluation { get; set; }
        }

        public FrmMain()
        {
            InitializeComponent();
            InitializeMultiCameraRuntime();
            _camera1Preview.FrameSampled += Camera1Preview_FrameSampled;
            _camera2Preview.FrameSampled += Camera2Preview_FrameSampled;
            RuntimeContextService.CurrentProjectChanged += RuntimeContextService_CurrentProjectChanged;
            RuntimeContextService.RuntimeContextChanged += RuntimeContextService_RuntimeContextChanged;
            LoadCurrentProjectContext();
            InitializeWorkRateChart();
            UpdateWorkRateChart();
        }

        /// <summary>
        /// 主界面首次显示后按配置初始化PLC通讯，确保日志控件已经创建。
        /// </summary>
        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            InitializePlcCommunication();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            StopPlcCommunication();
            RuntimeContextService.CurrentProjectChanged -= RuntimeContextService_CurrentProjectChanged;
            RuntimeContextService.RuntimeContextChanged -= RuntimeContextService_RuntimeContextChanged;
            _camera1Preview.FrameSampled -= Camera1Preview_FrameSampled;
            _camera2Preview.FrameSampled -= Camera2Preview_FrameSampled;
            StopMultiCameraRuntime(true);
            _cameraWatchdogTimer.Tick -= CameraWatchdogTimer_Tick;
            _cameraWatchdogTimer.Dispose();
            foreach (var preview in _multiCameraPreviews.Values)
            {
                preview.FrameSampled -= MultiCameraPreview_FrameSampled;
                preview.Dispose();
            }
            StopFrameDetection(true);
            _camera1Preview.Dispose();
            _camera2Preview.Dispose();
            if (_aidtDetectionClient != null)
            {
                _aidtDetectionClient.Dispose();
                _aidtDetectionClient = null;
            }
            base.OnFormClosed(e);
        }

        /// <summary>
        /// 校验PLC配置并创建HSLCommunication客户端；配置未完成时仅保留框架，不建立连接。
        /// </summary>
        private void InitializePlcCommunication()
        {
            if (!_plcVariables.Enabled)
            {
                AppendLog("PLC轮询框架已就绪，当前未启用通讯。");
                return;
            }
            if (string.IsNullOrWhiteSpace(_plcVariables.IpAddress) || !HasConfiguredPlcSignal())
            {
                AppendLog("PLC通讯未启动：请先配置IP地址和至少一个工件周期信号地址。");
                return;
            }

            _plcClient = new ModbusTcpNet(_plcVariables.IpAddress, _plcVariables.Port, _plcVariables.Station);
            var interval = Math.Max(50, _plcVariables.PollIntervalMilliseconds);
            _plcPollingTimer = new System.Threading.Timer(PollPlcSignals, null, 0, interval);
            AppendLog(string.Format("PLC轮询已启动：{0}:{1}，周期{2}ms。", _plcVariables.IpAddress, _plcVariables.Port, interval));
        }

        /// <summary>
        /// 判断是否至少配置了一个可读取的工件开始或结束信号地址。
        /// </summary>
        private bool HasConfiguredPlcSignal()
        {
            return !string.IsNullOrWhiteSpace(_plcVariables.WorkpieceAStartAddress)
                   || !string.IsNullOrWhiteSpace(_plcVariables.WorkpieceAEndAddress)
                   || !string.IsNullOrWhiteSpace(_plcVariables.WorkpieceBStartAddress)
                   || !string.IsNullOrWhiteSpace(_plcVariables.WorkpieceBEndAddress);
        }

        /// <summary>
        /// 在线程池中串行连接PLC并读取四个整件周期信号，避免阻塞界面线程。
        /// </summary>
        private void PollPlcSignals(object state)
        {
            if (System.Threading.Interlocked.Exchange(ref _plcPollingBusy, 1) != 0)
            {
                return;
            }

            try
            {
                if (!EnsurePlcConnected())
                {
                    return;
                }

                PollPlcSignal(
                    _plcVariables.WorkpieceAStartAddress,
                    "工件A开始",
                    ref _lastWorkpieceAStartSignal,
                    () => RegisterWorkpieceStartSignal("A", DateTime.UtcNow));
                PollPlcSignal(
                    _plcVariables.WorkpieceAEndAddress,
                    "工件A结束",
                    ref _lastWorkpieceAEndSignal,
                    () => RegisterWorkpieceEndSignal("A", DateTime.UtcNow));
                PollPlcSignal(
                    _plcVariables.WorkpieceBStartAddress,
                    "工件B开始",
                    ref _lastWorkpieceBStartSignal,
                    () => RegisterWorkpieceStartSignal("B", DateTime.UtcNow));
                PollPlcSignal(
                    _plcVariables.WorkpieceBEndAddress,
                    "工件B结束",
                    ref _lastWorkpieceBEndSignal,
                    () => RegisterWorkpieceEndSignal("B", DateTime.UtcNow));
            }
            catch (Exception exception)
            {
                _plcConnected = false;
                ReportPlcError("PLC轮询异常：" + exception.Message);
            }
            finally
            {
                System.Threading.Interlocked.Exchange(ref _plcPollingBusy, 0);
            }
        }

        /// <summary>
        /// 在需要时连接PLC，并把重复的连接错误合并为一条日志。
        /// </summary>
        private bool EnsurePlcConnected()
        {
            if (_plcConnected)
            {
                return true;
            }

            var result = _plcClient.ConnectServer();
            if (!result.IsSuccess)
            {
                ReportPlcError("PLC连接失败：" + result.Message);
                return false;
            }

            _plcConnected = true;
            _lastPlcError = string.Empty;
            AppendLogThreadSafe("PLC连接成功。");
            return true;
        }

        /// <summary>
        /// 读取一个布尔地址，仅在读值发生变化且进入有效电平时触发对应周期动作。
        /// </summary>
        private void PollPlcSignal(string address, string signalName, ref bool? previousValue, Action activeAction)
        {
            if (string.IsNullOrWhiteSpace(address))
            {
                return;
            }

            var result = _plcClient.ReadBool(address.Trim());
            if (!result.IsSuccess)
            {
                ReportPlcError(string.Format("读取{0}信号失败：{1}", signalName, result.Message));
                return;
            }

            var currentValue = result.Content;
            if (!previousValue.HasValue)
            {
                previousValue = currentValue;
                AppendLogThreadSafe(string.Format("{0}信号初始值：{1}。", signalName, currentValue));
                return;
            }
            if (previousValue.Value == currentValue)
            {
                return;
            }

            previousValue = currentValue;
            AppendLogThreadSafe(string.Format("{0}信号变化为：{1}。", signalName, currentValue));
            if (currentValue == _plcVariables.ActiveValue)
            {
                activeAction();
            }
        }

        /// <summary>
        /// 仅在PLC错误内容变化时写入日志，防止高频轮询重复输出相同错误。
        /// </summary>
        private void ReportPlcError(string message)
        {
            if (string.Equals(_lastPlcError, message, StringComparison.Ordinal))
            {
                return;
            }

            _lastPlcError = message;
            AppendLogThreadSafe(message);
        }

        /// <summary>
        /// 停止PLC轮询并关闭HSLCommunication连接，供窗体退出时安全释放资源。
        /// </summary>
        private void StopPlcCommunication()
        {
            if (_plcPollingTimer != null)
            {
                _plcPollingTimer.Dispose();
                _plcPollingTimer = null;
            }
            if (_plcClient != null)
            {
                _plcClient.ConnectClose();
                _plcClient = null;
            }

            _plcConnected = false;
        }

        private void RuntimeContextService_CurrentProjectChanged(AppRuntimeContext context)
        {
            StopMultiCameraRuntime(false);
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
        /// 原子替换指定相机的待处理帧，并确保同一时间只有一个AIDT推理消费者。
        /// </summary>
        private void QueueFrameForDetection(int cameraIndex, DecodedVideoFrameEventArgs frame)
        {
            if (!_frameDetectionEnabled || _aidtDetectionClient == null || frame == null)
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
        /// 以轮询顺序串行处理两路最新帧，避免共享AIDT长连接并发并防止任一路积压。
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
                    var detections = _aidtDetectionClient.Detect(frame);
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
        /// 创建四个独立相机预览实例、循环帧缓存和统一解码帧回调。
        /// </summary>
        private void InitializeMultiCameraRuntime()
        {
            _cameraPictureBoxes = new[] { pictureBox1, pictureBox2, pictureBox3, pictureBox4 };
            for (var cameraIndex = 1; cameraIndex <= 4; cameraIndex++)
            {
                var preview = new HikvisionPreviewService();
                preview.FrameSampled += MultiCameraPreview_FrameSampled;
                _multiCameraPreviews[cameraIndex] = preview;
                _multiCameraIndexes[preview] = cameraIndex;
                _cameraFrameBuffers[cameraIndex] = new CameraFrameRingBuffer(TimeSpan.FromSeconds(2), 120);
                _multiCameraConnected[cameraIndex] = false;
                _multiCameraPersonCounts[cameraIndex] = -1;
                _multiLastPersonCounts[cameraIndex] = -1;
                _lastCameraFrameTimestamps[cameraIndex] = DateTime.MinValue;
            }

            _cameraWatchdogTimer.Interval = 1000;
            _cameraWatchdogTimer.Tick += CameraWatchdogTimer_Tick;
            ConfigureCameraGrid(new[] { 1, 2 });
        }

        /// <summary>
        /// 始终保持CAM1-CAM4四宫格位置固定；未连接相机的窗口保留为空白画面。
        /// </summary>
        private void ConfigureCameraGrid(IEnumerable<int> cameraIndexes)
        {
            tableLayoutPanel3.SuspendLayout();
            try
            {
                for (var index = 0; index < _cameraPictureBoxes.Length; index++)
                {
                    _cameraPictureBoxes[index].Visible = true;
                }
            }
            finally
            {
                tableLayoutPanel3.ResumeLayout(true);
            }
        }

        /// <summary>
        /// 校验2路/4路拓扑，逐台启动相机，并仅保留两台相机均在线的工件实例。
        /// </summary>
        private void Btn_StartMultiCamera_Click(object sender, EventArgs e)
        {
            var parameters = _runtimeContext == null
                ? new ProjectParameters()
                : _runtimeContext.CurrentProjectParameters.Clone();
            ProjectConfigurationNormalizer.Normalize(parameters);
            var topologyErrors = ProjectConfigurationNormalizer.ValidateProductionTopology(parameters);
            if (topologyErrors.Count > 0)
            {
                MessageBox.Show(this, string.Join(Environment.NewLine, topologyErrors), "相机配置不完整", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var enabledCameras = parameters.Cameras
                .Where(item => item != null && item.Enabled)
                .OrderBy(item => GetCameraIndex(item.CameraId))
                .ToList();
            var connectionErrors = new Dictionary<int, string>();
            try
            {
                StopMultiCameraRuntime(false);
                EnsureAidtDetectionClientInitialized();
                ConfigureCameraGrid(enabledCameras.Select(item => GetCameraIndex(item.CameraId)));
                RefreshWorkpieceStateMachines(parameters);
                lock (_inferenceQueueSync)
                {
                    _frameDetectionEnabled = true;
                    _multiLatestFrames.Clear();
                    _multiLatestFrameGenerations.Clear();
                    _nextMultiInferenceCameraIndex = 1;
                }

                foreach (var camera in enabledCameras)
                {
                    var cameraIndex = GetCameraIndex(camera.CameraId);
                    try
                    {
                        _multiCameraPreviews[cameraIndex].StartPreview(camera.Device, _cameraPictureBoxes[cameraIndex - 1].Handle);
                        _multiCameraConnected[cameraIndex] = true;
                        _lastCameraFrameTimestamps[cameraIndex] = DateTime.UtcNow;
                        AppendLog(string.Format("{0}已连接并显示在pictureBox{1}。", camera.DisplayName, cameraIndex));
                    }
                    catch (Exception exception)
                    {
                        _multiCameraConnected[cameraIndex] = false;
                        connectionErrors[cameraIndex] = exception.Message;
                        AppendLog(string.Format("{0}连接失败：{1}", camera.DisplayName, exception.Message));
                    }
                }

                var runningWorkpieces = StopIncompleteWorkpieces(parameters, connectionErrors);
                if (runningWorkpieces.Count == 0)
                {
                    throw new InvalidOperationException("没有工件具备完整的双相机连接，无法开始检测。");
                }
                ConfigureCameraGrid(enabledCameras
                    .Select(item => GetCameraIndex(item.CameraId))
                    .Where(index => _multiCameraConnected[index]));

                RuntimeContextService.UpdateCurrentCameraState(state =>
                {
                    state.IsConnected = true;
                    state.CameraName = string.Join("；", runningWorkpieces.Select(item => "工件" + item + "双相机在线"));
                });
                RuntimeContextService.StartDetection(ResolveCurrentActionName());
                _cameraWatchdogTimer.Start();
                AppendLog(string.Format("多相机预览已启动：{0}，等待对应工件开始信号后执行抽帧推理。",
                    string.Join("、", runningWorkpieces.Select(item => "工件" + item))));
                UpdateMultiCameraStatusText();
                UpdateMediaButtonState();
            }
            catch (Exception exception)
            {
                StopMultiCameraRuntime(false);
                RuntimeContextService.UpdateCurrentCameraState(state => state.IsConnected = false);
                RuntimeContextService.StopDetection();
                AppendLog("启动多相机检测失败：" + exception.Message);
                MessageBox.Show(this, exception.Message, "多相机连接失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        /// <summary>
        /// 停止全部相机、清空触发缓存并结束当前双工件检测任务。
        /// </summary>
        private void Btn_StopMultiCamera_Click(object sender, EventArgs e)
        {
            StopMultiCameraRuntime(false, true);
            RuntimeContextService.UpdateCurrentCameraState(state => state.IsConnected = false);
            RuntimeContextService.StopDetection();
            AppendLog("多相机实时预览和检测已停止。");
        }

        /// <summary>
        /// 将所有已连接相机的当前原始画面分别抓拍为 BMP 文件。
        /// </summary>
        private void Btn_CaptureSnapshot_Click(object sender, EventArgs e)
        {
            var connectedIndexes = GetConnectedCameraIndexes();
            if (connectedIndexes.Count == 0)
            {
                MessageBox.Show(this, "当前没有正在预览的相机。", "抓拍", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var directory = CreateMediaDirectory("Snapshots");
            var timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");
            var savedFiles = new List<string>();
            var errors = new List<string>();
            foreach (var cameraIndex in connectedIndexes)
            {
                var filePath = Path.Combine(directory, string.Format("{0}_CAM{1}.bmp", timestamp, cameraIndex));
                try
                {
                    savedFiles.Add(_multiCameraPreviews[cameraIndex].CaptureSnapshot(filePath));
                }
                catch (Exception exception)
                {
                    errors.Add(string.Format("CAM{0}: {1}", cameraIndex, exception.Message));
                }
            }

            if (savedFiles.Count > 0)
            {
                AppendLog(string.Format("抓拍完成：{0} 张，目录：{1}", savedFiles.Count, directory));
            }
            if (errors.Count > 0)
            {
                AppendLog("部分相机抓拍失败：" + string.Join("；", errors));
            }

            var message = savedFiles.Count > 0
                ? string.Format("已保存 {0} 张图像到：{1}", savedFiles.Count, directory)
                : "抓拍失败：" + string.Join(Environment.NewLine, errors);
            MessageBox.Show(this, message, "抓拍", MessageBoxButtons.OK,
                savedFiles.Count > 0 ? MessageBoxIcon.Information : MessageBoxIcon.Error);
        }

        /// <summary>
        /// 在所有已连接相机之间统一切换开始录像和停止录像状态。
        /// </summary>
        private void Btn_RecordVideo_Click(object sender, EventArgs e)
        {
            if (_multiCameraPreviews.Values.Any(preview => preview.IsRecording))
            {
                StopAllCameraRecordings(true);
                UpdateMediaButtonState();
                return;
            }

            var connectedIndexes = GetConnectedCameraIndexes();
            if (connectedIndexes.Count == 0)
            {
                MessageBox.Show(this, "当前没有正在预览的相机。", "录像", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var directory = CreateMediaDirectory("Recordings");
            var timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            var startedIndexes = new List<int>();
            try
            {
                foreach (var cameraIndex in connectedIndexes)
                {
                    var filePath = Path.Combine(directory, string.Format("{0}_CAM{1}.mp4", timestamp, cameraIndex));
                    _multiCameraPreviews[cameraIndex].StartRecording(filePath);
                    startedIndexes.Add(cameraIndex);
                }

                AppendLog(string.Format("录像已开始：{0} 路相机，目录：{1}", startedIndexes.Count, directory));
            }
            catch (Exception exception)
            {
                foreach (var cameraIndex in startedIndexes)
                {
                    try
                    {
                        _multiCameraPreviews[cameraIndex].StopRecording();
                    }
                    catch (Exception rollbackException)
                    {
                        AppendLog(string.Format("CAM{0} 回滚录像失败：{1}", cameraIndex, rollbackException.Message));
                    }
                }

                AppendLog("开始录像失败：" + exception.Message);
                MessageBox.Show(this, exception.Message, "录像失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                UpdateMediaButtonState();
            }
        }

        /// <summary>
        /// 返回当前处于实时预览状态的相机编号，并保持编号升序。
        /// </summary>
        private List<int> GetConnectedCameraIndexes()
        {
            return _multiCameraConnected
                .Where(pair => pair.Value && _multiCameraPreviews[pair.Key].IsPreviewing)
                .Select(pair => pair.Key)
                .OrderBy(index => index)
                .ToList();
        }

        /// <summary>
        /// 创建按日期归档的本地媒体目录，避免抓拍和录像文件集中在程序根目录。
        /// </summary>
        private static string CreateMediaDirectory(string category)
        {
            var directory = Path.Combine(Application.StartupPath, "Media", category, DateTime.Now.ToString("yyyyMMdd"));
            Directory.CreateDirectory(directory);
            return directory;
        }

        /// <summary>
        /// 停止所有正在录像的相机并逐路记录文件路径，确保停止预览前完成 MP4 封装。
        /// </summary>
        private void StopAllCameraRecordings(bool writeLog)
        {
            foreach (var pair in _multiCameraPreviews.OrderBy(item => item.Key))
            {
                if (!pair.Value.IsRecording)
                {
                    continue;
                }

                try
                {
                    var filePath = pair.Value.StopRecording();
                    if (writeLog)
                    {
                        AppendLog(string.Format("CAM{0} 录像已保存：{1}", pair.Key, filePath));
                    }
                }
                catch (Exception exception)
                {
                    AppendLog(string.Format("CAM{0} 停止录像失败：{1}", pair.Key, exception.Message));
                }
            }
        }

        /// <summary>
        /// 根据相机连接和录像状态同步抓拍、录像按钮的可用状态与文字。
        /// </summary>
        private void UpdateMediaButtonState()
        {
            var anyConnected = _multiCameraConnected.Values.Any(value => value);
            var anyRecording = _multiCameraPreviews.Values.Any(preview => preview.IsRecording);
            Btn_CaptureSnapshot.Enabled = anyConnected;
            Btn_RecordVideo.Enabled = anyConnected || anyRecording;
            Btn_RecordVideo.Text = anyRecording ? "停止录像" : "开始录像";
        }

        /// <summary>
        /// 模拟工件A整件开始信号，用于在PLC接入前验证周期内抽帧检测流程。
        /// </summary>
        private void Btn_TestWorkpieceAStart_Click(object sender, EventArgs e)
        {
            RegisterWorkpieceStartSignal("A", DateTime.UtcNow);
            UpdateWorkpieceATestButtonState();
        }

        /// <summary>
        /// 模拟工件A整件结束信号，用于结算当前测试周期并停止该工件抽帧检测。
        /// </summary>
        private void Btn_TestWorkpieceAEnd_Click(object sender, EventArgs e)
        {
            RegisterWorkpieceEndSignal("A", DateTime.UtcNow);
            UpdateWorkpieceATestButtonState();
        }

        /// <summary>
        /// 当某个工件的任意一台相机连接失败时停止该工件的两路预览，但不影响另一个工件。
        /// </summary>
        private List<string> StopIncompleteWorkpieces(
            ProjectParameters parameters,
            IDictionary<int, string> connectionErrors)
        {
            var running = new List<string>();
            foreach (var workpiece in parameters.WorkpieceSlots.Where(item => item != null && item.Enabled))
            {
                var assigned = parameters.Cameras
                    .Where(camera => camera != null
                                     && camera.Enabled
                                     && string.Equals(camera.WorkpieceSlotId, workpiece.SlotId, StringComparison.OrdinalIgnoreCase))
                    .ToList();
                var allConnected = assigned.Count == 2 && assigned.All(camera => _multiCameraConnected[GetCameraIndex(camera.CameraId)]);
                if (allConnected)
                {
                    running.Add(workpiece.SlotId);
                    continue;
                }

                foreach (var camera in assigned)
                {
                    var cameraIndex = GetCameraIndex(camera.CameraId);
                    _multiCameraPreviews[cameraIndex].StopPreview();
                    _multiCameraConnected[cameraIndex] = false;
                }

                var details = string.Join("；", assigned.Select(camera =>
                {
                    var index = GetCameraIndex(camera.CameraId);
                    return connectionErrors.ContainsKey(index)
                        ? string.Format("{0}:{1}", camera.CameraId, connectionErrors[index])
                        : camera.CameraId + ":已停止";
                }));
                AppendLog(string.Format("工件{0}双相机不完整，已停止该工件：{1}", workpiece.SlotId, details));
            }

            return running;
        }

        /// <summary>
        /// 将任意一路解码帧写入对应循环缓存，并唤醒共享AIDT最新帧消费者。
        /// </summary>
        private void MultiCameraPreview_FrameSampled(object sender, DecodedVideoFrameEventArgs frame)
        {
            var preview = sender as HikvisionPreviewService;
            int cameraIndex;
            if (preview == null || frame == null || !_multiCameraIndexes.TryGetValue(preview, out cameraIndex))
            {
                return;
            }

            _cameraFrameBuffers[cameraIndex].Add(frame);
            lock (_inferenceQueueSync)
            {
                _lastCameraFrameTimestamps[cameraIndex] = frame.Timestamp;
            }
            QueueMultiCameraFrameForDetection(cameraIndex, frame);
        }

        /// <summary>
        /// 原子替换指定相机的最新帧，保证连续视频不会在AIDT队列中积压。
        /// </summary>
        private void QueueMultiCameraFrameForDetection(int cameraIndex, DecodedVideoFrameEventArgs frame)
        {
            if (!_frameDetectionEnabled || _aidtDetectionClient == null || !IsCameraWorkpieceCycleActive(cameraIndex))
            {
                return;
            }

            lock (_inferenceQueueSync)
            {
                _multiLatestFrames[cameraIndex] = frame;
                _multiLatestFrameGenerations[cameraIndex] = _detectionGeneration;
                if (_multiInferenceWorkerRunning)
                {
                    return;
                }

                _multiInferenceWorkerRunning = true;
                _multiInferenceTask = Task.Run(ProcessLatestMultiCameraFrames);
            }
        }

        /// <summary>
        /// 轮询处理最多四路最新帧，同时更新AIDT目标框和工件角点定位结果。
        /// </summary>
        private void ProcessLatestMultiCameraFrames()
        {
            while (true)
            {
                int cameraIndex;
                int generation;
                DecodedVideoFrameEventArgs frame;
                lock (_inferenceQueueSync)
                {
                    if (!_frameDetectionEnabled || !TryTakeNextMultiCameraFrame(out cameraIndex, out frame, out generation))
                    {
                        _multiInferenceWorkerRunning = false;
                        return;
                    }
                }

                try
                {
                    var stopwatch = Stopwatch.StartNew();
                    var detections = _aidtDetectionClient.Detect(frame);
                    var camera = FindConfiguredCamera(cameraIndex);
                    var localization = GetOrLocateWorkpiece(cameraIndex, frame, camera);
                    var visibility = EvaluateCurrentCameraVisibility(camera, frame, localization);
                    stopwatch.Stop();
                    lock (_inferenceQueueSync)
                    {
                        if (!_frameDetectionEnabled
                            || generation != _detectionGeneration
                            || !IsCameraWorkpieceCycleActive(cameraIndex))
                        {
                            continue;
                        }
                        _latestLocalizationResults[cameraIndex] = localization;
                        _latestVisibilityResults[cameraIndex] = visibility;
                    }
                    if (camera != null)
                    {
                        RecordWorkpieceVisibility(camera.WorkpieceSlotId, visibility);
                    }

                    _multiCameraPreviews[cameraIndex].UpdateDetectionOverlay(detections, frame.Width, frame.Height);
                    ReportMultiCameraDetectionStatus(cameraIndex, detections.Count, stopwatch.Elapsed.TotalMilliseconds, localization);
                }
                catch (Exception exception)
                {
                    ReportDetectionError(string.Format("相机{0}：{1}", cameraIndex, exception.Message));
                }
            }
        }

        /// <summary>
        /// 按轮询顺序取出一台相机的最新帧，并从槽位中立即移除该帧。
        /// </summary>
        private bool TryTakeNextMultiCameraFrame(
            out int cameraIndex,
            out DecodedVideoFrameEventArgs frame,
            out int generation)
        {
            for (var offset = 0; offset < 4; offset++)
            {
                var candidate = ((_nextMultiInferenceCameraIndex - 1 + offset) % 4) + 1;
                DecodedVideoFrameEventArgs candidateFrame;
                if (!_multiLatestFrames.TryGetValue(candidate, out candidateFrame) || candidateFrame == null)
                {
                    continue;
                }

                cameraIndex = candidate;
                frame = candidateFrame;
                generation = _multiLatestFrameGenerations.ContainsKey(candidate)
                    ? _multiLatestFrameGenerations[candidate]
                    : _detectionGeneration;
                _multiLatestFrames.Remove(candidate);
                _multiLatestFrameGenerations.Remove(candidate);
                _nextMultiInferenceCameraIndex = candidate % 4 + 1;
                return true;
            }

            cameraIndex = 0;
            frame = null;
            generation = 0;
            return false;
        }

        /// <summary>
        /// 将四路AIDT耗时、目标数量和定位状态安全更新到UI线程。
        /// </summary>
        private void ReportMultiCameraDetectionStatus(
            int cameraIndex,
            int personCount,
            double elapsedMilliseconds,
            WorkpieceLocalizationResult localization)
        {
            if (IsDisposed || !IsHandleCreated)
            {
                return;
            }

            BeginInvoke(new Action(() =>
            {
                _multiCameraPersonCounts[cameraIndex] = personCount;
                _latestInferenceMilliseconds = elapsedMilliseconds;
                _currentDetectionFps = RecordCompletedInference();
                UpdateMultiCameraStatusText();
                if (_multiLastPersonCounts[cameraIndex] != personCount)
                {
                    _multiLastPersonCounts[cameraIndex] = personCount;
                    AppendLog(string.Format("相机{0} AIDT返回目标：{1}个；定位：{2}", cameraIndex, personCount, localization.Reason));
                }
            }));
        }

        /// <summary>
        /// 根据当前工件步骤的动态ROI判断该相机画面是否被遮挡或缺少有效纹理。
        /// </summary>
        private FrameVisibilityResult EvaluateCurrentCameraVisibility(
            CameraSlotDefinition camera,
            DecodedVideoFrameEventArgs frame,
            WorkpieceLocalizationResult localization)
        {
            if (camera == null || localization == null || !localization.IsValid)
            {
                return new FrameVisibilityResult
                {
                    IsValid = false,
                    Reason = localization == null ? "工件尚未定位。" : localization.Reason
                };
            }

            IReadOnlyList<SopActionItem> currentSteps = Array.Empty<SopActionItem>();
            lock (_sopSequenceSync)
            {
                SopSequenceStateMachine machine;
                if (_workpieceStateMachines.TryGetValue(camera.WorkpieceSlotId ?? string.Empty, out machine))
                {
                    currentSteps = machine.CurrentSteps;
                }
            }
            if (currentSteps.Count == 0)
            {
                return new FrameVisibilityResult { IsValid = true, Reason = "当前工件没有待执行步骤。" };
            }

            var observations = currentSteps
                .Select(step => step.GetCameraObservation(camera.CameraId, false))
                .Where(observation => observation != null
                    && observation.Enabled
                    && observation.Roi != null
                    && observation.Roi.IsConfigured)
                .ToList();
            if (observations.Count == 0)
            {
                return new FrameVisibilityResult { IsValid = false, Reason = "两条通路的当前步骤均未配置该相机ROI。" };
            }

            FrameVisibilityResult firstInvalid = null;
            foreach (var observation in observations)
            {
                var dynamicRoi = DynamicRoiTransformer.Translate(observation.Roi, localization.OffsetX, localization.OffsetY);
                var result = _frameVisibilityEvaluator.Evaluate(frame, dynamicRoi);
                if (result.IsValid)
                {
                    return result;
                }
                firstInvalid = firstInvalid ?? result;
            }
            return firstInvalid ?? new FrameVisibilityResult { IsValid = false, Reason = "当前相机未获得有效画面。" };
        }

        /// <summary>
        /// 首次定位成功后冻结本件工件的平移量，避免连续推理重复执行大范围角点搜索。
        /// </summary>
        private WorkpieceLocalizationResult GetOrLocateWorkpiece(
            int cameraIndex,
            DecodedVideoFrameEventArgs frame,
            CameraSlotDefinition camera)
        {
            WorkpieceLocalizationResult frozen;
            lock (_inferenceQueueSync)
            {
                if (_frozenLocalizationResults.TryGetValue(cameraIndex, out frozen) && frozen.IsValid)
                {
                    return frozen;
                }
            }

            var located = _workpieceLocator.Locate(frame, camera == null ? null : camera.Localization);
            if (located.IsValid)
            {
                lock (_inferenceQueueSync)
                {
                    _frozenLocalizationResults[cameraIndex] = located;
                }
            }
            return located;
        }

        /// <summary>
        /// 新工件上料或人工复位时清除所属两台相机的冻结定位，下一帧将重新搜索角点。
        /// </summary>
        public void ResetWorkpieceLocalization(string workpieceSlotId)
        {
            var parameters = _runtimeContext == null ? new ProjectParameters() : _runtimeContext.CurrentProjectParameters;
            lock (_inferenceQueueSync)
            {
                foreach (var camera in parameters.Cameras.Where(item => item != null
                    && string.Equals(item.WorkpieceSlotId, workpieceSlotId, StringComparison.OrdinalIgnoreCase)))
                {
                    var cameraIndex = GetCameraIndex(camera.CameraId);
                    _frozenLocalizationResults.Remove(cameraIndex);
                    _latestLocalizationResults.Remove(cameraIndex);
                    _latestVisibilityResults.Remove(cameraIndex);
                }
            }
            AppendLogThreadSafe(string.Format("工件{0}定位已重置，等待双相机重新定位。", workpieceSlotId));
        }

        /// <summary>
        /// 汇总所有启用相机的连接、工件归属、AIDT目标数量和定位状态。
        /// </summary>
        private void UpdateMultiCameraStatusText()
        {
            var parameters = _runtimeContext == null ? new ProjectParameters() : _runtimeContext.CurrentProjectParameters.Clone();
            ProjectConfigurationNormalizer.Normalize(parameters);
            var parts = new List<string>();
            foreach (var camera in parameters.Cameras.Where(item => item != null && item.Enabled).OrderBy(item => GetCameraIndex(item.CameraId)))
            {
                var index = GetCameraIndex(camera.CameraId);
                var connected = _multiCameraConnected.ContainsKey(index) && _multiCameraConnected[index];
                var personCount = _multiCameraPersonCounts.ContainsKey(index) ? _multiCameraPersonCounts[index] : -1;
                WorkpieceLocalizationResult localization;
                FrameVisibilityResult visibility;
                bool hasLocalization;
                bool hasVisibility;
                lock (_inferenceQueueSync)
                {
                    hasLocalization = _latestLocalizationResults.TryGetValue(index, out localization);
                    hasVisibility = _latestVisibilityResults.TryGetValue(index, out visibility);
                }
                var localizationText = hasLocalization
                    ? (localization.IsValid
                        ? (hasVisibility && visibility.IsValid ? "可判定" : "遮挡/ROI无效")
                        : "遮挡/未定位")
                    : "LOC-";
                var cycleText = IsWorkpieceCycleActive(camera.WorkpieceSlotId) ? "周期中" : "等待开始";
                parts.Add(string.Format("C{0}/工件{1} {2} {3} D:{4} {5}", index, camera.WorkpieceSlotId,
                    connected ? "在线" : "离线", cycleText, personCount < 0 ? "-" : personCount.ToString(), localizationText));
            }

            Ts_Camera.Text = string.Format("{0} | AIDT {1:0.0}ms 总FPS:{2:0.0} 峰值:{3:0.0}",
                string.Join(" | ", parts), _latestInferenceMilliseconds, _currentDetectionFps, _peakDetectionFps);
            var enabledIndexes = parameters.Cameras.Where(item => item != null && item.Enabled).Select(item => GetCameraIndex(item.CameraId)).ToList();
            Ts_Camera.BackColor = enabledIndexes.Count > 0 && enabledIndexes.All(index => _multiCameraConnected[index])
                ? Color.LightGreen
                : enabledIndexes.Any(index => _multiCameraConnected[index]) ? Color.Khaki : Color.Red;
        }

        /// <summary>
        /// 停止四路预览和共享推理消费者，并可在手动停止时保留各相机最后一帧。
        /// </summary>
        private void StopMultiCameraRuntime(bool waitForInference, bool preserveLastFrame = false)
        {
            _cameraWatchdogTimer.Stop();
            StopAllCameraRecordings(true);
            lock (_inferenceQueueSync)
            {
                _frameDetectionEnabled = false;
                _detectionGeneration++;
                _multiLatestFrames.Clear();
                _multiLatestFrameGenerations.Clear();
            }

            foreach (var pair in _multiCameraPreviews)
            {
                pair.Value.ClearDetectionOverlay();
                pair.Value.StopPreview(preserveLastFrame);
                _multiCameraConnected[pair.Key] = false;
                _multiCameraPersonCounts[pair.Key] = -1;
                _multiLastPersonCounts[pair.Key] = -1;
                _lastCameraFrameTimestamps[pair.Key] = DateTime.MinValue;
                _cameraFrameBuffers[pair.Key].Clear();
            }
            _latestLocalizationResults.Clear();
            _frozenLocalizationResults.Clear();
            _latestVisibilityResults.Clear();
            _pendingFusionResults.Clear();
            lock (_sopSequenceSync)
            {
                foreach (var cycle in _workpieceCycles.Values)
                {
                    cycle.IsActive = false;
                }
            }

            if (waitForInference && _multiInferenceTask != null)
            {
                try
                {
                    _multiInferenceTask.Wait(2000);
                }
                catch (AggregateException)
                {
                    // 后台推理异常已写入日志，关闭阶段不重复抛出。
                }
            }
            UpdateMediaButtonState();
        }

        /// <summary>
        /// 定时检查已连接相机是否持续产出解码帧，发现断流后只停止其所属工件。
        /// </summary>
        private void CameraWatchdogTimer_Tick(object sender, EventArgs e)
        {
            if (!_frameDetectionEnabled)
            {
                return;
            }

            var now = DateTime.UtcNow;
            List<int> timedOut;
            lock (_inferenceQueueSync)
            {
                timedOut = _multiCameraConnected
                    .Where(pair => pair.Value
                                   && _lastCameraFrameTimestamps[pair.Key] != DateTime.MinValue
                                   && now - _lastCameraFrameTimestamps[pair.Key] > TimeSpan.FromSeconds(3))
                    .Select(pair => pair.Key)
                    .ToList();
            }
            foreach (var cameraIndex in timedOut)
            {
                StopWorkpieceForCamera(cameraIndex, "超过3秒未收到解码帧");
            }
        }

        /// <summary>
        /// 相机断线时停止同一工件的两路预览，并保持另一个工件继续运行。
        /// </summary>
        private void StopWorkpieceForCamera(int cameraIndex, string reason)
        {
            var failedCamera = FindConfiguredCamera(cameraIndex);
            if (failedCamera == null)
            {
                return;
            }

            AbortWorkpieceCycle(failedCamera.WorkpieceSlotId, reason);
            var parameters = _runtimeContext.CurrentProjectParameters;
            var assigned = parameters.Cameras.Where(camera => camera != null
                && camera.Enabled
                && string.Equals(camera.WorkpieceSlotId, failedCamera.WorkpieceSlotId, StringComparison.OrdinalIgnoreCase));
            foreach (var camera in assigned)
            {
                var assignedIndex = GetCameraIndex(camera.CameraId);
                _multiCameraPreviews[assignedIndex].StopPreview();
                _multiCameraConnected[assignedIndex] = false;
            }

            AppendLog(string.Format("工件{0}因{1}停止：相机{2} {3}。", failedCamera.WorkpieceSlotId, reason, cameraIndex, failedCamera.Device.DeviceAddress));
            UpdateMultiCameraStatusText();
            if (!_multiCameraConnected.Values.Any(value => value))
            {
                _cameraWatchdogTimer.Stop();
                RuntimeContextService.StopDetection();
            }
        }

        /// <summary>
        /// 相机故障时把正在运行的工件周期终止为Invalid；没有活动周期时不重复计数。
        /// </summary>
        private void AbortWorkpieceCycle(string workpieceSlotId, string reason)
        {
            WorkpieceCycleRuntimeState cycle;
            lock (_sopSequenceSync)
            {
                if (!_workpieceCycles.TryGetValue(workpieceSlotId ?? string.Empty, out cycle) || !cycle.IsActive)
                {
                    return;
                }
                cycle.IsActive = false;
            }

            var result = new WorkpieceCycleResult
            {
                Accepted = true,
                WorkpieceSlotId = workpieceSlotId,
                StartTimestamp = cycle.StartTimestamp,
                EndTimestamp = DateTime.UtcNow,
                Status = WorkpieceCycleStatus.Invalid,
                Reason = "工件周期因相机异常终止：" + reason
            };
            ApplyWorkpieceCycleResultToUiThreadSafe(result);
            RecordWorkpieceCycleStatistics(result);
            AppendLogThreadSafe(string.Format("工件{0}周期异常终止：{1}", workpieceSlotId, reason));
        }

        /// <summary>
        /// 根据CAM1至CAM4编号返回固定画面槽位索引。
        /// </summary>
        private static int GetCameraIndex(string cameraId)
        {
            int index;
            var normalizedId = string.IsNullOrWhiteSpace(cameraId) ? string.Empty : cameraId.Trim().ToUpperInvariant();
            if (string.IsNullOrWhiteSpace(cameraId)
                || !normalizedId.StartsWith("CAM", StringComparison.Ordinal)
                || !int.TryParse(normalizedId.Substring(3), out index)
                || index < 1
                || index > 4)
            {
                throw new InvalidOperationException("相机编号必须为CAM1至CAM4。");
            }
            return index;
        }

        /// <summary>
        /// 从当前项目中取得指定画面槽位的相机配置。
        /// </summary>
        private CameraSlotDefinition FindConfiguredCamera(int cameraIndex)
        {
            var parameters = _runtimeContext == null ? null : _runtimeContext.CurrentProjectParameters;
            return parameters == null
                ? null
                : ProjectConfigurationNormalizer.FindCamera(parameters, "CAM" + cameraIndex);
        }

        /// <summary>
        /// 为启用的工件A、B分别创建独立SOP状态机，但复用同一项目的步骤模板。
        /// </summary>
        private void RefreshWorkpieceStateMachines(ProjectParameters parameters)
        {
            lock (_sopSequenceSync)
            {
                _workpieceStateMachines.Clear();
                _workpieceCycles.Clear();
                foreach (var workpiece in parameters.WorkpieceSlots.Where(item => item != null && item.Enabled))
                {
                    var stateMachine = new SopSequenceStateMachine(parameters.SopActions);
                    stateMachine.Reset();
                    _workpieceStateMachines[workpiece.SlotId] = stateMachine;
                    _workpieceCycles[workpiece.SlotId] = new WorkpieceCycleRuntimeState();
                }
                _sopSequenceVersion++;
            }

            PopulateSopSequenceList(parameters.SopActions);
            HighlightCurrentWorkpieceSteps();
        }

        /// <summary>
        /// 接收整件开始信号，独立重置目标工件的SOP、帧缓存和工件定位并开启周期内推理。
        /// </summary>
        public bool RegisterWorkpieceStartSignal(string workpieceSlotId, DateTime timestamp)
        {
            var slotId = NormalizeWorkpieceSlotId(workpieceSlotId);
            if (!RuntimeContextService.CurrentDetectionState.IsRunning)
            {
                AppendLogThreadSafe(string.Format("工件{0}开始信号被拒绝：相机检测尚未启动。", slotId));
                return false;
            }

            var parameters = _runtimeContext == null ? new ProjectParameters() : _runtimeContext.CurrentProjectParameters.Clone();
            ProjectConfigurationNormalizer.Normalize(parameters);
            if (!HasCompleteOnlineCameraPair(parameters, slotId))
            {
                AppendLogThreadSafe(string.Format("工件{0}开始信号被拒绝：所属双相机未全部在线。", slotId));
                return false;
            }

            var startTimestamp = NormalizeUtcTimestamp(timestamp);
            lock (_sopSequenceSync)
            {
                var machine = GetWorkpieceStateMachine(slotId);
                WorkpieceCycleRuntimeState existing;
                if (_workpieceCycles.TryGetValue(slotId, out existing) && existing.IsActive)
                {
                    AppendLogThreadSafe(string.Format("工件{0}重复开始信号已忽略，当前周期仍在运行。", slotId));
                    return false;
                }

                machine.Reset();
                if (machine.CurrentSteps.Count == 0)
                {
                    AppendLogThreadSafe(string.Format("工件{0}开始信号被拒绝：没有可执行的SOP步骤。", slotId));
                    return false;
                }
                _workpieceCycles[slotId] = new WorkpieceCycleRuntimeState
                {
                    IsActive = true,
                    StartTimestamp = startTimestamp,
                    HasValidVisibility = false,
                    HasActionEvaluation = false
                };
                foreach (var eventId in _pendingFusionResults
                             .Where(pair => string.Equals(pair.Value.WorkpieceSlotId, slotId, StringComparison.OrdinalIgnoreCase))
                             .Select(pair => pair.Key)
                             .ToList())
                {
                    _pendingFusionResults.Remove(eventId);
                }
            }

            ResetWorkpieceCycleCameraState(parameters, slotId, true);
            ResetWorkpieceSopUiThreadSafe(slotId);
            AppendLogThreadSafe(string.Format("工件{0}周期开始，SOP与工件定位已重置，周期内抽帧推理已启用。", slotId));
            return true;
        }

        /// <summary>
        /// 接收整件结束信号，按SOP完成度和周期内画面有效性结算OK、NG或Invalid。
        /// </summary>
        public WorkpieceCycleResult RegisterWorkpieceEndSignal(string workpieceSlotId, DateTime timestamp)
        {
            var slotId = NormalizeWorkpieceSlotId(workpieceSlotId);
            WorkpieceCycleRuntimeState cycle;
            bool sequenceCompleted;
            string pendingHoleId;
            lock (_sopSequenceSync)
            {
                if (!_workpieceCycles.TryGetValue(slotId, out cycle) || !cycle.IsActive)
                {
                    var rejected = new WorkpieceCycleResult
                    {
                        Accepted = false,
                        WorkpieceSlotId = slotId,
                        EndTimestamp = NormalizeUtcTimestamp(timestamp),
                        Status = WorkpieceCycleStatus.Invalid,
                        Reason = "没有运行中的工件周期，结束信号已忽略。"
                    };
                    AppendLogThreadSafe(string.Format("工件{0}结束信号已忽略：{1}", slotId, rejected.Reason));
                    return rejected;
                }

                var machine = GetWorkpieceStateMachine(slotId);
                cycle.IsActive = false;
                sequenceCompleted = machine.IsCompleted;
                pendingHoleId = string.Join(",", machine.GetPendingHoleIds());
            }

            var endTimestamp = NormalizeUtcTimestamp(timestamp);
            var result = _cycleEvaluationService.Evaluate(
                slotId,
                cycle.StartTimestamp,
                endTimestamp,
                sequenceCompleted,
                cycle.HasValidVisibility,
                cycle.HasActionEvaluation,
                pendingHoleId);
            var parameters = _runtimeContext == null ? new ProjectParameters() : _runtimeContext.CurrentProjectParameters.Clone();
            ResetWorkpieceCycleCameraState(parameters, slotId, false);
            ApplyWorkpieceCycleResultToUiThreadSafe(result);
            RecordWorkpieceCycleStatistics(result);
            AppendLogThreadSafe(string.Format("工件{0}周期结束：{1}，{2}", slotId, result.Status, result.Reason));
            return result;
        }

        /// <summary>
        /// 规范工件位编号并拒绝当前系统未定义的工件位。
        /// </summary>
        private static string NormalizeWorkpieceSlotId(string workpieceSlotId)
        {
            var slotId = string.IsNullOrWhiteSpace(workpieceSlotId)
                ? string.Empty
                : workpieceSlotId.Trim().ToUpperInvariant();
            if (slotId != "A" && slotId != "B")
            {
                throw new ArgumentException("工件位编号必须为A或B。", nameof(workpieceSlotId));
            }
            return slotId;
        }

        /// <summary>
        /// 判断指定工件是否绑定两台相机且两台相机当前均在线。
        /// </summary>
        private bool HasCompleteOnlineCameraPair(ProjectParameters parameters, string workpieceSlotId)
        {
            var indexes = (parameters ?? new ProjectParameters()).Cameras
                .Where(camera => camera != null
                                 && camera.Enabled
                                 && string.Equals(camera.WorkpieceSlotId, workpieceSlotId, StringComparison.OrdinalIgnoreCase))
                .Select(camera => GetCameraIndex(camera.CameraId))
                .ToList();
            lock (_inferenceQueueSync)
            {
                return indexes.Count == 2
                       && indexes.All(index => _multiCameraConnected.ContainsKey(index) && _multiCameraConnected[index]);
            }
        }

        /// <summary>
        /// 返回工件周期是否处于活动状态，用于只在整件开始和结束信号之间执行推理。
        /// </summary>
        private bool IsWorkpieceCycleActive(string workpieceSlotId)
        {
            lock (_sopSequenceSync)
            {
                WorkpieceCycleRuntimeState cycle;
                return _workpieceCycles.TryGetValue(workpieceSlotId ?? string.Empty, out cycle) && cycle.IsActive;
            }
        }

        /// <summary>
        /// 根据相机检测和工件A周期状态切换两个临时测试按钮的可用性。
        /// </summary>
        private void UpdateWorkpieceATestButtonState()
        {
            var detectionRunning = RuntimeContextService.CurrentDetectionState.IsRunning;
            var cycleActive = IsWorkpieceCycleActive("A");
            Btn_TestWorkpieceAStart.Enabled = detectionRunning && !cycleActive;
            Btn_TestWorkpieceAEnd.Enabled = detectionRunning && cycleActive;
        }

        /// <summary>
        /// 根据相机归属判断其工件周期是否允许抽帧推理。
        /// </summary>
        private bool IsCameraWorkpieceCycleActive(int cameraIndex)
        {
            var camera = FindConfiguredCamera(cameraIndex);
            return camera != null && IsWorkpieceCycleActive(camera.WorkpieceSlotId);
        }

        /// <summary>
        /// 清理指定工件的待推理帧、定位和可见性状态，开始周期时同时清空历史帧缓存。
        /// </summary>
        private void ResetWorkpieceCycleCameraState(ProjectParameters parameters, string workpieceSlotId, bool clearFrameBuffers)
        {
            var indexes = (parameters ?? new ProjectParameters()).Cameras
                .Where(camera => camera != null
                                 && string.Equals(camera.WorkpieceSlotId, workpieceSlotId, StringComparison.OrdinalIgnoreCase))
                .Select(camera => GetCameraIndex(camera.CameraId))
                .ToList();
            lock (_inferenceQueueSync)
            {
                foreach (var index in indexes)
                {
                    _multiLatestFrames.Remove(index);
                    _multiLatestFrameGenerations.Remove(index);
                    _frozenLocalizationResults.Remove(index);
                    _latestLocalizationResults.Remove(index);
                    _latestVisibilityResults.Remove(index);
                    _multiCameraPersonCounts[index] = -1;
                    _multiLastPersonCounts[index] = -1;
                    if (clearFrameBuffers)
                    {
                        _cameraFrameBuffers[index].Clear();
                    }
                }
            }
            foreach (var index in indexes)
            {
                _multiCameraPreviews[index].ClearDetectionOverlay();
            }
        }

        /// <summary>
        /// 记录活动周期内至少一次有效画面，为整件结束时区分漏拉和证据不足提供依据。
        /// </summary>
        private void RecordWorkpieceVisibility(string workpieceSlotId, FrameVisibilityResult visibility)
        {
            if (visibility == null || !visibility.IsValid)
            {
                return;
            }
            lock (_sopSequenceSync)
            {
                WorkpieceCycleRuntimeState cycle;
                if (_workpieceCycles.TryGetValue(workpieceSlotId ?? string.Empty, out cycle) && cycle.IsActive)
                {
                    cycle.HasValidVisibility = true;
                }
            }
        }

        /// <summary>
        /// 接收独立拉铆枪开始信号，并按枪编号路由到工件A或B。
        /// </summary>
        public ToolSignalEvent RegisterToolStartSignal(string toolId, DateTime timestamp)
        {
            var parameters = _runtimeContext == null ? new ProjectParameters() : _runtimeContext.CurrentProjectParameters.Clone();
            ProjectConfigurationNormalizer.Normalize(parameters);
            var workpiece = parameters.WorkpieceSlots.FirstOrDefault(item => item != null
                && item.Enabled
                && string.Equals(item.ToolId, toolId, StringComparison.OrdinalIgnoreCase));
            if (workpiece == null)
            {
                throw new InvalidOperationException("未找到拉铆枪对应的工件位：" + toolId);
            }

            var assignedIndexes = parameters.Cameras
                .Where(camera => camera != null
                                 && camera.Enabled
                                 && string.Equals(camera.WorkpieceSlotId, workpiece.SlotId, StringComparison.OrdinalIgnoreCase))
                .Select(camera => GetCameraIndex(camera.CameraId))
                .ToList();
            if (assignedIndexes.Count != 2 || assignedIndexes.Any(index => !_multiCameraConnected[index]))
            {
                throw new InvalidOperationException(string.Format("工件{0}双相机未全部在线，枪信号已拒绝。", workpiece.SlotId));
            }
            if (!IsWorkpieceCycleActive(workpiece.SlotId))
            {
                throw new InvalidOperationException(string.Format("工件{0}尚未收到整件开始信号，枪信号已拒绝。", workpiece.SlotId));
            }

            var signal = new ToolSignalEvent
            {
                EventId = Guid.NewGuid().ToString("N"),
                ToolId = toolId,
                WorkpieceSlotId = workpiece.SlotId,
                Timestamp = NormalizeUtcTimestamp(timestamp),
                IsStartSignal = true
            };
            AppendLogThreadSafe(string.Format("收到{0}开始信号，事件{1}已路由到工件{2}。", toolId, signal.EventId, workpiece.SlotId));
            return signal;
        }

        /// <summary>
        /// 等待触发后帧到齐，再从工件绑定的两台相机中提取前后3至5帧证据窗口。
        /// </summary>
        public async Task<IReadOnlyList<CameraTriggerFrameWindow>> CaptureToolTriggerFramesAsync(
            ToolSignalEvent signal,
            int beforeMilliseconds = 200,
            int afterMilliseconds = 300,
            int maximumFramesPerCamera = 5)
        {
            if (signal == null || !signal.IsStartSignal)
            {
                throw new ArgumentException("必须提供有效的拉铆枪开始信号。", nameof(signal));
            }

            var remaining = signal.Timestamp.AddMilliseconds(Math.Max(0, afterMilliseconds)) - DateTime.UtcNow;
            if (remaining > TimeSpan.Zero)
            {
                await Task.Delay(remaining).ConfigureAwait(false);
            }

            var parameters = _runtimeContext == null ? new ProjectParameters() : _runtimeContext.CurrentProjectParameters.Clone();
            ProjectConfigurationNormalizer.Normalize(parameters);
            var cameras = parameters.Cameras.Where(camera => camera != null
                && camera.Enabled
                && string.Equals(camera.WorkpieceSlotId, signal.WorkpieceSlotId, StringComparison.OrdinalIgnoreCase));
            var windows = new List<CameraTriggerFrameWindow>();
            foreach (var camera in cameras)
            {
                var index = GetCameraIndex(camera.CameraId);
                windows.Add(new CameraTriggerFrameWindow
                {
                    CameraId = camera.CameraId,
                    TriggerTimestamp = signal.Timestamp,
                    Frames = _cameraFrameBuffers[index].GetWindow(
                        signal.Timestamp,
                        TimeSpan.FromMilliseconds(Math.Max(0, beforeMilliseconds)),
                        TimeSpan.FromMilliseconds(Math.Max(0, afterMilliseconds)),
                        Math.Max(3, maximumFramesPerCamera))
                });
            }
            return windows;
        }

        /// <summary>
        /// 融合双相机视觉证据，并仅在视觉通过且拉铆枪完成信号正常时推进对应工件SOP。
        /// </summary>
        public MultiCameraFusionResult SubmitCompletedToolEvidence(
            ToolSignalEvent startSignal,
            IEnumerable<CameraStepEvidence> evidence,
            DateTime completionTimestamp,
            bool cycleOk)
        {
            if (startSignal == null || string.IsNullOrWhiteSpace(startSignal.EventId))
            {
                throw new ArgumentException("枪开始事件不能为空。", nameof(startSignal));
            }
            if (!IsWorkpieceCycleActive(startSignal.WorkpieceSlotId))
            {
                throw new InvalidOperationException(string.Format("工件{0}当前没有活动周期，视觉证据已拒绝。", startSignal.WorkpieceSlotId));
            }

            List<SopActionItem> currentSteps;
            lock (_sopSequenceSync)
            {
                var machine = GetWorkpieceStateMachine(startSignal.WorkpieceSlotId);
                currentSteps = machine.CurrentSteps.Select(step => step.Clone()).ToList();
            }
            var evidenceItems = (evidence ?? Enumerable.Empty<CameraStepEvidence>()).Where(item => item != null).ToList();
            var evidenceHoleId = evidenceItems
                .Where(item => item.Status == Core.Detection.Models.CameraEvidenceStatus.Pass)
                .OrderByDescending(item => item.Confidence)
                .Select(item => item.HoleId)
                .FirstOrDefault(holeId => !string.IsNullOrWhiteSpace(holeId));
            var expectedHoleId = !string.IsNullOrWhiteSpace(evidenceHoleId)
                ? evidenceHoleId
                : currentSteps.Count == 1 ? currentSteps[0].HoleId : string.Empty;
            var parameters = _runtimeContext == null ? new ProjectParameters() : _runtimeContext.CurrentProjectParameters;
            foreach (var camera in parameters.Cameras.Where(item => item != null
                && item.Enabled
                && string.Equals(item.WorkpieceSlotId, startSignal.WorkpieceSlotId, StringComparison.OrdinalIgnoreCase)))
            {
                var index = GetCameraIndex(camera.CameraId);
                if (!_multiCameraConnected[index]
                    && evidenceItems.All(item => !string.Equals(item.CameraId, camera.CameraId, StringComparison.OrdinalIgnoreCase)
                        || item.Status != Core.Detection.Models.CameraEvidenceStatus.Offline))
                {
                    evidenceItems.Add(new CameraStepEvidence
                    {
                        EventId = startSignal.EventId,
                        WorkpieceSlotId = startSignal.WorkpieceSlotId,
                        CameraId = camera.CameraId,
                        Timestamp = DateTime.UtcNow,
                        Status = Core.Detection.Models.CameraEvidenceStatus.Offline,
                        Reason = "相机在枪周期完成前离线。"
                    });
                }
            }
            var fusion = _evidenceFusionService.Fuse(startSignal.EventId, startSignal.WorkpieceSlotId, expectedHoleId, evidenceItems);
            lock (_sopSequenceSync)
            {
                WorkpieceCycleRuntimeState cycle;
                if (!_workpieceCycles.TryGetValue(startSignal.WorkpieceSlotId ?? string.Empty, out cycle) || !cycle.IsActive)
                {
                    throw new InvalidOperationException(string.Format("工件{0}周期已结束，视觉证据已拒绝。", startSignal.WorkpieceSlotId));
                }
                cycle.HasActionEvaluation = true;
                MultiCameraFusionResult existing;
                if (_pendingFusionResults.TryGetValue(startSignal.EventId, out existing))
                {
                    return existing;
                }
                _pendingFusionResults[startSignal.EventId] = fusion;
            }

            if (fusion.Status != Core.Detection.Models.CameraEvidenceStatus.Pass || !cycleOk)
            {
                AppendLogThreadSafe(string.Format("工件{0}事件{1}未推进SOP：{2}", startSignal.WorkpieceSlotId, startSignal.EventId,
                    cycleOk ? fusion.Reason : "拉铆枪完成信号为NG"));
                return fusion;
            }

            var endTime = NormalizeUtcTimestamp(completionTimestamp);
            var actionEvent = new RivetingActionEvent
            {
                HoleId = fusion.HoleId,
                StepNo = currentSteps
                    .Where(step => string.Equals(step.HoleId, fusion.HoleId, StringComparison.OrdinalIgnoreCase))
                    .Select(step => step.StepNo)
                    .FirstOrDefault(),
                StartTime = startSignal.Timestamp,
                GunStartTime = startSignal.Timestamp,
                GunStopTime = endTime,
                EndTime = endTime,
                IsValid = true,
                Message = fusion.Reason
            };
            ProcessCompletedRivetingAction(startSignal.WorkpieceSlotId, actionEvent);
            return fusion;
        }

        /// <summary>
        /// 将一次有效动作只提交到指定工件的独立状态机，并更新对应状态列。
        /// </summary>
        public SopSequenceJudgeResult ProcessCompletedRivetingAction(string workpieceSlotId, RivetingActionEvent actionEvent)
        {
            SopSequenceJudgeResult result;
            int sequenceVersion;
            lock (_sopSequenceSync)
            {
                WorkpieceCycleRuntimeState cycle;
                if (!_workpieceCycles.TryGetValue(workpieceSlotId ?? string.Empty, out cycle) || !cycle.IsActive)
                {
                    throw new InvalidOperationException(string.Format("工件{0}当前没有活动周期，拉铆动作已拒绝。", workpieceSlotId));
                }
                cycle.HasActionEvaluation = true;
                var machine = GetWorkpieceStateMachine(workpieceSlotId);
                result = machine.ProcessAction(actionEvent);
                sequenceVersion = _sopSequenceVersion;
            }

            if (InvokeRequired)
            {
                BeginInvoke(new Action<string, SopSequenceJudgeResult, int>(ApplyWorkpieceSopResultToUi),
                    workpieceSlotId, result, sequenceVersion);
            }
            else
            {
                ApplyWorkpieceSopResultToUi(workpieceSlotId, result, sequenceVersion);
            }
            return result;
        }

        /// <summary>
        /// 返回指定工件的状态机；配置缺失时创建空状态机以安全拒绝动作。
        /// </summary>
        private SopSequenceStateMachine GetWorkpieceStateMachine(string workpieceSlotId)
        {
            SopSequenceStateMachine machine;
            if (!_workpieceStateMachines.TryGetValue(workpieceSlotId ?? string.Empty, out machine))
            {
                machine = new SopSequenceStateMachine(Enumerable.Empty<SopActionItem>());
                _workpieceStateMachines[workpieceSlotId ?? string.Empty] = machine;
            }
            return machine;
        }

        /// <summary>
        /// 将A或B工件的单步结果写入独立状态列，并保持另一工件进度不变。
        /// </summary>
        private void ApplyWorkpieceSopResultToUi(string workpieceSlotId, SopSequenceJudgeResult result, int sequenceVersion)
        {
            if (result == null || sequenceVersion != _sopSequenceVersion)
            {
                return;
            }

            var statusColumn = string.Equals(workpieceSlotId, "B", StringComparison.OrdinalIgnoreCase) ? 5 : 4;
            if (result.IsOk)
            {
                var completedItem = FindSopSequenceItem(result.ExpectedStepNo, result.ActualHoleId);
                if (completedItem != null && completedItem.SubItems.Count > statusColumn)
                {
                    completedItem.SubItems[3].Text = FormatActionDuration(result.ActionEvent);
                    completedItem.SubItems[statusColumn].Text = "已完成";
                }
            }
            else
            {
                AppendLog(string.Format("工件{0}：{1}", workpieceSlotId, result.Message));
            }

            HighlightCurrentWorkpieceSteps();
        }

        /// <summary>
        /// 在UI线程清除指定工件上一周期的完成标记，并显示新周期第一步。
        /// </summary>
        private void ResetWorkpieceSopUiThreadSafe(string workpieceSlotId)
        {
            if (IsDisposed || !IsHandleCreated)
            {
                return;
            }
            if (InvokeRequired)
            {
                BeginInvoke(new Action<string>(ResetWorkpieceSopUiThreadSafe), workpieceSlotId);
                return;
            }

            var columnIndex = string.Equals(workpieceSlotId, "B", StringComparison.OrdinalIgnoreCase) ? 5 : 4;
            foreach (ListViewItem item in listView1.Items)
            {
                while (item.SubItems.Count <= columnIndex)
                {
                    item.SubItems.Add("-");
                }
                item.SubItems[columnIndex].Text = string.Empty;
            }
            HighlightCurrentWorkpieceSteps();
            UpdateMultiCameraStatusText();
        }

        /// <summary>
        /// 在UI线程显示一个工件的整件结算结果，不改动另一个工件的状态列。
        /// </summary>
        private void ApplyWorkpieceCycleResultToUiThreadSafe(WorkpieceCycleResult result)
        {
            if (result == null || IsDisposed || !IsHandleCreated)
            {
                return;
            }
            if (InvokeRequired)
            {
                BeginInvoke(new Action<WorkpieceCycleResult>(ApplyWorkpieceCycleResultToUiThreadSafe), result);
                return;
            }

            var columnIndex = string.Equals(result.WorkpieceSlotId, "B", StringComparison.OrdinalIgnoreCase) ? 5 : 4;
            var unfinishedText = result.Status == WorkpieceCycleStatus.Invalid ? "检测异常" : "未完成";
            foreach (ListViewItem item in listView1.Items)
            {
                var action = item.Tag as SopActionItem;
                if (item.SubItems.Count <= columnIndex || item.SubItems[columnIndex].Text == "已完成")
                {
                    continue;
                }
                if (action == null || !action.Enabled || !HasObservationForWorkpiece(action, result.WorkpieceSlotId))
                {
                    continue;
                }
                item.SubItems[columnIndex].Text = result.Status == WorkpieceCycleStatus.Ok ? "已完成" : unfinishedText;
            }
            UpdateMultiCameraStatusText();
        }

        /// <summary>
        /// 在UI线程把一次被接受的整件结算计入OK、NG或检测异常统计。
        /// </summary>
        private void RecordWorkpieceCycleStatistics(WorkpieceCycleResult result)
        {
            if (result == null || !result.Accepted || IsDisposed || !IsHandleCreated)
            {
                return;
            }
            if (InvokeRequired)
            {
                BeginInvoke(new Action<WorkpieceCycleResult>(RecordWorkpieceCycleStatistics), result);
                return;
            }

            RuntimeContextService.UpdateCurrentStatisticsState(state =>
            {
                if (result.Status == WorkpieceCycleStatus.Ok)
                {
                    state.OkCount++;
                }
                else if (result.Status == WorkpieceCycleStatus.Ng)
                {
                    state.NgCount++;
                }
                else
                {
                    state.ErrorCount++;
                }
            });
        }

        /// <summary>
        /// 分别突出显示工件A、B的下一步骤，并保留双方已经完成的状态。
        /// </summary>
        private void HighlightCurrentWorkpieceSteps()
        {
            HashSet<int> currentA;
            HashSet<int> currentB;
            bool activeA;
            bool activeB;
            lock (_sopSequenceSync)
            {
                SopSequenceStateMachine machineA;
                SopSequenceStateMachine machineB;
                WorkpieceCycleRuntimeState cycleA;
                WorkpieceCycleRuntimeState cycleB;
                currentA = _workpieceStateMachines.TryGetValue("A", out machineA)
                    ? new HashSet<int>(machineA.CurrentSteps.Select(step => step.StepNo))
                    : new HashSet<int>();
                currentB = _workpieceStateMachines.TryGetValue("B", out machineB)
                    ? new HashSet<int>(machineB.CurrentSteps.Select(step => step.StepNo))
                    : new HashSet<int>();
                activeA = _workpieceCycles.TryGetValue("A", out cycleA) && cycleA.IsActive;
                activeB = _workpieceCycles.TryGetValue("B", out cycleB) && cycleB.IsActive;
            }

            foreach (ListViewItem item in listView1.Items)
            {
                var action = item.Tag as SopActionItem;
                if (action == null)
                {
                    continue;
                }

                while (item.SubItems.Count < 6)
                {
                    item.SubItems.Add("-");
                }
                UpdateWorkpieceStepCell(item, 4, action, currentA, "A", activeA);
                UpdateWorkpieceStepCell(item, 5, action, currentB, "B", activeB);
            }
        }

        /// <summary>
        /// 更新一个工件状态单元格，不覆盖已经完成的步骤。
        /// </summary>
        private static void UpdateWorkpieceStepCell(
            ListViewItem item,
            int columnIndex,
            SopActionItem action,
            ISet<int> currentStepNumbers,
            string slotId,
            bool cycleActive)
        {
            if (item.SubItems[columnIndex].Text == "已完成")
            {
                return;
            }

            if (!action.Enabled)
            {
                item.SubItems[columnIndex].Text = "已停用";
            }
            else if (!HasObservationForWorkpiece(action, slotId))
            {
                item.SubItems[columnIndex].Text = "ROI未配置";
            }
            else if (!cycleActive)
            {
                item.SubItems[columnIndex].Text = "等待开始";
            }
            else
            {
                item.SubItems[columnIndex].Text = currentStepNumbers.Contains(action.StepNo) ? "当前步骤" : "待检测";
            }
        }

        /// <summary>
        /// 判断当前步骤是否至少配置了属于指定工件的一路相机ROI。
        /// </summary>
        private static bool HasObservationForWorkpiece(SopActionItem action, string slotId)
        {
            if (action == null)
            {
                return false;
            }

            var cameraIds = string.Equals(slotId, "B", StringComparison.OrdinalIgnoreCase)
                ? new[] { "CAM3", "CAM4" }
                : new[] { "CAM1", "CAM2" };
            return action.CameraObservations != null
                   && action.CameraObservations.Any(observation => observation != null
                       && observation.Enabled
                       && cameraIds.Contains(observation.CameraId, StringComparer.OrdinalIgnoreCase)
                       && observation.Roi != null
                       && observation.Roi.IsConfigured);
        }

        /// <summary>
        /// 将外部IO传入的本地或未指定时间统一转换为UTC，保证与相机采集时间戳可比较。
        /// </summary>
        private static DateTime NormalizeUtcTimestamp(DateTime timestamp)
        {
            if (timestamp == DateTime.MinValue)
            {
                return DateTime.UtcNow;
            }

            return timestamp.Kind == DateTimeKind.Utc ? timestamp : timestamp.ToUniversalTime();
        }

        /// <summary>
        /// 首次开始检测时连接本机AIDT接收端，并复用一个长连接处理多路相机帧。
        /// </summary>
        private void EnsureAidtDetectionClientInitialized()
        {
            if (_aidtDetectionClient != null)
            {
                return;
            }

            _aidtDetectionClient = new AidtDetectionClient(
                "127.0.0.1:50071",
                "builtin-connectivity-test");
            AppendLog(
                string.Format(
                    "AIDT检测连接成功：{0}；当前使用官方receiver_test随机假框，仅用于联调。",
                    _aidtDetectionClient.ExecutionProvider));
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
        /// 将AIDT耗时和目标数量异步更新到主界面状态栏，并仅在数量变化时写日志。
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
        /// 在UI线程显示最新AIDT目标数量和单帧推理耗时。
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
                AppendLog(string.Format("相机1 AIDT返回目标：{0} 个。", personCount));
            }
            else if (cameraIndex == 2 && personCount != _lastCamera2PersonCount)
            {
                _lastCamera2PersonCount = personCount;
                AppendLog(string.Format("相机2 AIDT返回目标：{0} 个。", personCount));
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
                    "{0} target:{1}",
                    camera1Address,
                    _camera1PersonCount < 0 ? "-" : _camera1PersonCount.ToString())
                : "未连接";
            var camera2Status = _camera2Connected
                ? string.Format(
                    "{0} target:{1}",
                    camera2Address,
                    _camera2PersonCount < 0 ? "-" : _camera2PersonCount.ToString())
                : "未连接";

            Ts_Camera.Text = string.Format(
                "C1 {0} | C2 {1} | AIDT {2:0.0} ms | 总FPS:{3:0.0} 峰值:{4:0.0}",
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
        /// 在UI线程记录一次AIDT推理错误。
        /// </summary>
        private void AppendDetectionError(string message)
        {
            AppendLog("AIDT抽帧检测失败：" + message);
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
            ProjectConfigurationNormalizer.Normalize(_runtimeContext.CurrentProjectParameters);
            lbl_CurrentProjectName.Text = string.IsNullOrWhiteSpace(_currentProjectName) ? "未设置" : _currentProjectName;
            RefreshSopSequenceIfNeeded(_runtimeContext.CurrentProjectParameters, projectChanged);
            if (projectChanged || _workpieceStateMachines.Count == 0)
            {
                RefreshWorkpieceStateMachines(_runtimeContext.CurrentProjectParameters);
            }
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
                               item.LaneId,
                               item.LaneOrder,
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
                    var item = new ListViewItem(string.Format("{0}-{1}", action.LaneId, action.LaneOrder))
                    {
                        Tag = action.Clone()
                    };
                    item.SubItems.Add(action.ActionName ?? string.Empty);
                    item.SubItems.Add(string.IsNullOrWhiteSpace(roi.HoleId) ? "-" : roi.HoleId);
                    item.SubItems.Add("-");
                    item.SubItems.Add(GetInitialSopStatus(action));
                    item.SubItems.Add(GetInitialSopStatus(action));

                    if (!action.Enabled)
                    {
                        item.ForeColor = Color.Gray;
                    }
                    else if (!HasAnyConfiguredObservation(action))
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

            return HasAnyConfiguredObservation(action) ? "待检测" : "ROI未配置";
        }

        /// <summary>
        /// 判断步骤是否至少具有一路启用且已配置的相机ROI。
        /// </summary>
        private static bool HasAnyConfiguredObservation(SopActionItem action)
        {
            return action != null
                   && ((action.Roi != null && action.Roi.IsConfigured)
                       || (action.CameraObservations != null
                           && action.CameraObservations.Any(observation => observation != null
                               && observation.Enabled
                               && observation.Roi != null
                               && observation.Roi.IsConfigured)));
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
            HashSet<int> currentStepNumbers;
            lock (_sopSequenceSync)
            {
                currentStepNumbers = _sopSequenceStateMachine == null
                    ? new HashSet<int>()
                    : new HashSet<int>(_sopSequenceStateMachine.CurrentSteps.Select(step => step.StepNo));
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
                else if (!HasAnyConfiguredObservation(action))
                {
                    item.ForeColor = Color.Goldenrod;
                    item.SubItems[4].Text = "ROI未配置";
                }
                else if (currentStepNumbers.Contains(action.StepNo))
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

        /// <summary>
        /// 将外部IO线程产生的日志安全转发到主界面线程。
        /// </summary>
        private void AppendLogThreadSafe(string message)
        {
            if (IsDisposed || !IsHandleCreated)
            {
                return;
            }

            if (InvokeRequired)
            {
                BeginInvoke(new Action<string>(AppendLog), message);
                return;
            }
            AppendLog(message);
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
            UpdateWorkpieceATestButtonState();
            UpdateMediaButtonState();
            Chk_UseInsp.Checked = detectionState.IsInspectionEnabled;
            lbl_ActionName.Text = detectionState.IsRunning ? detectionState.CurrentActionName : BuildActionSummary(context.CurrentProjectParameters);

            if (cameraState.IsConnected && _multiCameraConnected.Values.Any(value => value))
            {
                UpdateMultiCameraStatusText();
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

        private void 项目管理ToolStripMenuItem_Click(object sender, EventArgs e)
        {
            using (var frm = new FrmProjectManage())
            {
                if (frm.ShowDialog(this) != DialogResult.OK)
                {
                    LoadCurrentProjectContext(false);
                }
            }
        }

        private void 行为编辑ToolStripMenuItem_Click(object sender, EventArgs e)
        {
            using (var frm = new FrmActionEdit(_currentProjectName))
            {
                frm.ShowDialog(this);
            }
        }

        private void 数据统计ToolStripMenuItem_Click(object sender, EventArgs e)
        {
            using var frm = new FrmStatistics();
            frm.ShowDialog(this);
        }

        private void 参数设置ToolStripMenuItem_Click(object sender, EventArgs e)
        {
            using (var frm = new FrmConfig(_currentProjectName))
            {
                frm.ShowDialog(this);
            }
        }
    }
}
