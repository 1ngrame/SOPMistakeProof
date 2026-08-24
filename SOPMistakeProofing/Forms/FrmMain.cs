using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Windows.Forms.DataVisualization.Charting;
using SOPMistakeProofing.DAL;
using SOPMistakeProofing.Common.Controls;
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
using AidtSopBusinessState = SOPMistakeProofing.Core.Detection.Models.AidtSopBusinessState;
using AidtSopHoleBusinessState = SOPMistakeProofing.Core.Detection.Models.AidtSopHoleBusinessState;
using AidtMappedHoleState = SOPMistakeProofing.Core.Detection.Models.AidtMappedHoleState;
using YoloDetectionBox = SOPMistakeProofing.Core.Detection.Models.YoloDetectionBox;
using HslCommunication.Profinet.Siemens;

namespace SOPMistakeProofing
{
    public partial class FrmMain : Form
    {
        private string _currentProjectName; // 当前加载的项目名称。
        private AppRuntimeContext _runtimeContext; // 当前项目、相机、检测和统计运行上下文。
        private readonly HikvisionPreviewService _camera1Preview = new HikvisionPreviewService(); // 兼容旧双相机流程的相机1预览服务。
        private readonly HikvisionPreviewService _camera2Preview = new HikvisionPreviewService(); // 兼容旧双相机流程的相机2预览服务。
        private readonly Dictionary<int, AidtDetectionClient> _aidtDetectionClients = new Dictionary<int, AidtDetectionClient>(); // 四路相机各自独立的AIDT同步检测客户端。
        private readonly AidtFrameCorrelationStore _aidtFrameCorrelationStore = new AidtFrameCorrelationStore(); // request_id到原始YV12帧的短时关联缓存。
        private readonly Dictionary<string, AidtOriginalFrameReference> _latestAidtOriginalFrames = new Dictionary<string, AidtOriginalFrameReference>(StringComparer.OrdinalIgnoreCase); // 各相机完整SOP结果最近关联成功的原图。
        private readonly Dictionary<string, AidtSopBusinessState> _latestAidtBusinessStates = new Dictionary<string, AidtSopBusinessState>(StringComparer.OrdinalIgnoreCase); // 设备A和设备B最近一次完整业务状态。
        private readonly Dictionary<string, string> _lastAidtMonitorErrors = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); // 各设备最近一次监听错误，避免断线时重复刷日志。
        private readonly Dictionary<string, IReadOnlyDictionary<string, IReadOnlyList<PointF>>> _latestLiveHolePolygons = new Dictionary<string, IReadOnlyDictionary<string, IReadOnlyList<PointF>>>(StringComparer.OrdinalIgnoreCase); // 各相机由参考ROI映射到当前画面的孔位多边形。
        private readonly Dictionary<string, IReadOnlyList<PointF>> _latestLiveWorkpiecePolygons = new Dictionary<string, IReadOnlyList<PointF>>(StringComparer.OrdinalIgnoreCase); // 各相机四角点形成的工件有效边界。
        private readonly HashSet<string> _lockedSynchronousMappedPolygonCameras = new HashSet<string>(StringComparer.OrdinalIgnoreCase); // 离线工件首次四点映射成功后锁定，避免基准点短时误检使孔号漂移。
        private readonly Dictionary<string, string> _lastSynchronousGunTipDiagnostics = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); // 各相机最近一次同步枪嘴诊断，避免重复刷屏。
        private readonly Dictionary<string, string> _latestGunTipHoleIds = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); // 各相机当前枪嘴命中的项目孔位。
        private readonly Dictionary<string, string> _lastCoordinateMappingMessages = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); // 抑制重复输出相同定位状态。
        private AidtSopResultMonitor _aidtSopResultMonitor; // 双设备完整SOP结果、重同步和游标持久化监听器。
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
        private readonly Dictionary<int, long> _lastDetectionEnqueueTicks = new Dictionary<int, long>(); // 各相机上一次进入在线推理队列的单调时钟时间戳。
        private readonly Dictionary<int, bool> _multiCameraConnected = new Dictionary<int, bool>(); // 各相机当前连接状态。
        private readonly Dictionary<int, int> _multiCameraPersonCounts = new Dictionary<int, int>(); // 各相机当前检测目标数量。
        private readonly Dictionary<int, int> _multiLastPersonCounts = new Dictionary<int, int>(); // 各相机上一次已记录的目标数量。
        private readonly Dictionary<int, DateTime> _lastCameraFrameTimestamps = new Dictionary<int, DateTime>(); // 各相机最后收到解码帧的时间。
        private readonly Dictionary<int, WorkpieceLocalizationResult> _latestLocalizationResults = new Dictionary<int, WorkpieceLocalizationResult>(); // 各相机最新工件定位结果。
        private readonly Dictionary<int, WorkpieceLocalizationResult> _frozenLocalizationResults = new Dictionary<int, WorkpieceLocalizationResult>(); // 周期开始后冻结使用的工件定位结果。
        private readonly Dictionary<int, FrameVisibilityResult> _latestVisibilityResults = new Dictionary<int, FrameVisibilityResult>(); // 各相机最新视野有效性结果。
        private readonly object _cameraViewportSync = new object(); // 相机源分辨率在解码线程与界面线程之间的同步锁。
        private readonly Dictionary<int, Size> _cameraSourceSizes = new Dictionary<int, Size>(); // 各通道最近一帧的真实宽高，用于等比例预览。
        private readonly HashSet<int> _visibleCameraIndexes = new HashSet<int>(); // 当前布局中实际显示的相机窗口编号。
        private readonly Dictionary<string, SopSequenceStateMachine> _workpieceStateMachines = new Dictionary<string, SopSequenceStateMachine>(StringComparer.OrdinalIgnoreCase); // 工件位到独立SOP状态机的映射。
        private readonly Dictionary<string, MultiCameraFusionResult> _pendingFusionResults = new Dictionary<string, MultiCameraFusionResult>(StringComparer.OrdinalIgnoreCase); // 等待工具事件确认的多相机融合结果。
        private readonly Dictionary<string, WorkpieceCycleRuntimeState> _workpieceCycles = new Dictionary<string, WorkpieceCycleRuntimeState>(StringComparer.OrdinalIgnoreCase); // 各工件位整件周期运行状态。
        private readonly object _automaticCaptureSync = new object(); // 无PLC自动到位和离开判定的跨相机同步锁。
        private readonly Dictionary<string, AutomaticCaptureRuntimeState> _automaticCaptureStates = new Dictionary<string, AutomaticCaptureRuntimeState>(StringComparer.OrdinalIgnoreCase); // 各工件位自动采集状态。
        private readonly Dictionary<string, OfflineTipSequenceState> _onlineTipSequenceStates = new Dictionary<string, OfflineTipSequenceState>(StringComparer.OrdinalIgnoreCase); // 各工件位基于枪嘴停留的在线通路证据。
        private readonly FrameVisibilityEvaluator _frameVisibilityEvaluator = new FrameVisibilityEvaluator(); // 桁架遮挡和画面有效性评估器。
        private readonly MultiCameraEvidenceFusionService _evidenceFusionService = new MultiCameraEvidenceFusionService(); // 双相机任意一路确认的证据融合服务。
        private readonly WorkpieceCycleEvaluationService _cycleEvaluationService = new WorkpieceCycleEvaluationService(); // 整件结束时的OK、NG、Invalid结算服务。
        private readonly IWorkResultStatisticsRepository _workResultStatisticsRepository = new InMemoryWorkResultStatisticsRepository(); // 当前会话作业明细仓储，可替换为数据库实现。
        private PictureBox[] _cameraPictureBoxes; // 相机编号顺序对应的四个画面控件。
        private readonly Dictionary<int, Task> _multiInferenceTasks = new Dictionary<int, Task>(); // 四路相机各自独立的后台推理任务。
        private readonly HashSet<int> _multiInferenceWorkersRunning = new HashSet<int>(); // 当前正在运行推理消费者的相机编号。
        private readonly Dictionary<int, int> _multiInferenceWorkerGenerations = new Dictionary<int, int>(); // 各相机推理任务所属检测代次。
        private int _onlineDetectionSampleIntervalMilliseconds = 200; // 在线模式每台相机进入推理队列的最小间隔。
        private readonly Timer _cameraWatchdogTimer = new Timer(); // 检测相机断流的界面定时器。
        private const float AutomaticCornerTrackingTolerancePixels = 120F; // 工件到位后角点允许相对冻结位置波动的最大距离。

        /// <summary>保存单套PLC客户端、轮询状态及其内部视觉周期路由。</summary>
        private sealed class PlcConnectionRuntime
        {
            /// <summary>创建一套独立PLC运行通道，并固定其内部视觉周期和相机组。</summary>
            public PlcConnectionRuntime(string displayName, string workpieceSlotId, params int[] cameraIndexes)
            {
                DisplayName = displayName;
                WorkpieceSlotId = workpieceSlotId;
                CameraIndexes = Array.AsReadOnly(cameraIndexes ?? Array.Empty<int>());
            }

            public string DisplayName { get; }
            public string WorkpieceSlotId { get; }
            public IReadOnlyList<int> CameraIndexes { get; }
            public PlcVariables Variables { get; set; } = new PlcVariables();
            public SiemensS7Net Client { get; set; }
            public object SyncRoot { get; } = new object();
            public System.Threading.Timer PollingTimer { get; set; }
            public int PollingBusy;
            public bool Connected;
            public string LastError { get; set; } = string.Empty;
            public string LastCarModel { get; set; } = string.Empty;
            public bool? LastStartSignal;
            public bool? LastEndSignal;
        }

        private readonly PlcConnectionRuntime _plc1Runtime = new PlcConnectionRuntime("PLC1", "A", 1, 2); // PLC1只驱动CAM1和CAM2。
        private readonly PlcConnectionRuntime _plc2Runtime = new PlcConnectionRuntime("PLC2", "B", 3, 4); // PLC2只驱动CAM3和CAM4。
        private SoftwareRunMode _runMode = SoftwareRunMode.Online; // 当前项目正在使用的在线或离线运行模式。
        private string _runtimeIntegrationKey = string.Empty; // 用于识别运行模式或PLC配置是否发生变化。
        private bool _mainFormShown; // 标记窗体已显示，可安全启动后台PLC轮询。
        private readonly OfflineVideoPlaybackService _offlineVideoPlayer = new OfflineVideoPlaybackService(); // 本地录像播放和抽帧服务。
        private readonly OfflineVideoPlaybackService _offlineVideoPlayer2 = new OfflineVideoPlaybackService(); // 双视频模式下独立播放CAM2录像。
        private readonly object _offlineVideoSync = new object(); // 离线视频有界队列和后台推理状态的同步锁。
        private const int OfflineInferenceQueueCapacity = 12; // 每路最多缓存约2.4秒抽帧，限制内存且吸收AIDT短时抖动。
        private readonly Dictionary<int, Queue<DecodedVideoFrameEventArgs>> _offlineFrameQueues
            = new Dictionary<int, Queue<DecodedVideoFrameEventArgs>>(); // 各离线相机独立的有界先进先出推理队列。
        private readonly Dictionary<int, Task> _offlineDetectionTasks = new Dictionary<int, Task>(); // 离线视频每路独立的后台检测任务。
        private readonly HashSet<int> _offlineDetectionWorkersRunning = new HashSet<int>(); // 当前正在消费离线帧队列的相机编号。
        private readonly Dictionary<int, int> _offlineDetectionWorkerGenerations = new Dictionary<int, int>(); // 各离线推理任务所属测试代次。
        private bool _offlineVideoTestRunning; // 当前是否处于离线虚拟检测模式。
        private bool _offlineUseAidtInference; // 当前离线视频是否调用AIDT SOP服务。
        private int _offlineAidtCameraIndex = 1; // 当前离线视频对应的AIDT相机通路和显示窗口。
        private int _offlinePrimaryCameraIndex = 1; // 双视频模式第一播放器对应的相机编号。
        private int _offlineSecondaryCameraIndex = 2; // 双视频模式第二播放器对应的相机编号。
        private int _offlineLastDetectionCount = -1; // 最近一次离线AIDT目标数量，用于减少重复日志。
        private readonly HashSet<int> _offlineRawResponseLoggedCameras = new HashSet<int>(); // 每次离线诊断仅记录各相机首个同步回执字段。
        private readonly HashSet<int> _offlineGunResponseLoggedCameras = new HashSet<int>(); // 每次离线诊断仅记录各相机首个枪嘴原始回执。
        private readonly HashSet<int> _offlineMissingGunKeypointLoggedCameras = new HashSet<int>(); // 每次离线测试仅提示一次旧AIDT回执缺少枪嘴关键点。
        private readonly HashSet<int> _offlineLowDetectionConfidenceLoggedCameras = new HashSet<int>(); // 每次离线测试每路仅提示一次低目标框置信度铆枪被过滤。
        private readonly HashSet<int> _offlineLowKeypointConfidenceLoggedCameras = new HashSet<int>(); // 每次离线测试每路仅提示一次低关键点置信度枪嘴被过滤。
        private readonly HashSet<int> _offlineOutsideBoundaryGunTipLoggedCameras = new HashSet<int>(); // 每次离线测试每路仅提示一次工件边界外枪嘴被过滤。
        private int _offlineVideoGeneration; // 隔离停止或重启前仍在退出的旧检测任务。
        private bool _offlineDualVideoMode; // 标记当前是否为CAM1和CAM2同步离线闭环测试。
        private readonly HashSet<int> _offlineEndedCameras = new HashSet<int>(); // 记录双视频模式下已经播放结束的相机。
        private bool _preserveOfflineClosedLoopResult; // 双视频结束后冻结最后有效孔位状态，避免AIDT清空源时覆盖界面。
        private bool _offlineCompletionPending; // 两段视频结束后等待并行推理槽排空再结算。
        private OfflineTipSequenceState _offlineTipSequenceState; // 双视频离线测试完全由枪嘴十字点驱动的本地SOP状态。
        private readonly Dictionary<string, AidtUiCycleTimingState> _aidtUiCycleTimings
            = new Dictionary<string, AidtUiCycleTimingState>(StringComparer.OrdinalIgnoreCase); // 设备A/B当前周期的逐孔耗时。
        private readonly bool _startDefaultDualOfflineTestOnShown; // 命令行现场验证模式显示主窗体后自动启动双视频。
        private readonly string[] _startupOfflineVideoPaths; // 命令行验证时指定的两段视频，避免默认目录有其他视频时无法启动。

        /// <summary>记录一个设备周期内每个孔位首次确认的间隔耗时。</summary>
        private sealed class AidtUiCycleTimingState
        {
            public bool IsActive { get; set; }

            public DateTime StartedAtUtc { get; set; }

            public DateTime LastConfirmedAtUtc { get; set; }

            public int LastConfirmedCount { get; set; }

            public Dictionary<int, TimeSpan> ElapsedBySequence { get; private set; }
                = new Dictionary<int, TimeSpan>();

            public HashSet<int> ObservedConfirmedSequences { get; private set; }
                = new HashSet<int>();

            public HashSet<int> SynchronizedWithoutElapsedSequences { get; private set; }
                = new HashSet<int>();
        }

        /// <summary>保存双相机枪嘴十字点驱动的本地离线SOP进度。</summary>
        private sealed class OfflineTipSequenceState
        {
            public IReadOnlyList<SopActionItem> OrderedActions { get; set; } = Array.Empty<SopActionItem>();

            public SopSequenceStateMachine SequenceMachine { get; set; }

            public Dictionary<string, TipHoldState> HoldsByHole { get; } = new Dictionary<string, TipHoldState>(StringComparer.OrdinalIgnoreCase);

            public Dictionary<string, TimeSpan> CameraTimelineOffsets { get; } = new Dictionary<string, TimeSpan>(StringComparer.OrdinalIgnoreCase);

            public Dictionary<string, string> LastRequestIdsByCameraHole { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            public Dictionary<int, DateTime> StepStartedAtByLane { get; } = new Dictionary<int, DateTime>();

            public string LastOutOfOrderKey { get; set; } = string.Empty;

            public HashSet<string> CompletedHoleIds { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            public HashSet<string> SequenceErrorHoleIds { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        }

        /// <summary>记录单台相机在一个孔位内连续停留的起止帧时间。</summary>
        private sealed class TipHoldState
        {
            public string HoleId { get; set; } = string.Empty;

            public DateTime StartedAt { get; set; }

            public DateTime LastSeenAt { get; set; }

            public int ObservationCount { get; set; }

            public HashSet<string> CameraIds { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>
        /// 保存一个工件从整件开始信号到结束信号之间的运行信息。
        /// </summary>
        private sealed class WorkpieceCycleRuntimeState
        {
            public bool IsActive { get; set; }

            public DateTime StartTimestamp { get; set; }

            public bool HasValidVisibility { get; set; }

            public bool HasActionEvaluation { get; set; }

            public bool HasSequenceError { get; set; }
        }

        /// <summary>
        /// 保存单台相机最近一次四角点检测结果，供双相机到位和离开判定融合。
        /// </summary>
        private sealed class AutomaticCornerObservation
        {
            public DateTime TimestampUtc { get; set; }

            public IReadOnlyList<PointF> Corners { get; set; } = Array.Empty<PointF>();
        }

        /// <summary>
        /// 保存一个工件位的无PLC自动采集生命周期以及到位时冻结的角点位置。
        /// </summary>
        private sealed class AutomaticCaptureRuntimeState
        {
            public Dictionary<int, AutomaticCornerObservation> Observations { get; }
                = new Dictionary<int, AutomaticCornerObservation>();

            public Dictionary<int, IReadOnlyList<PointF>> ExpectedCorners { get; }
                = new Dictionary<int, IReadOnlyList<PointF>>();

            public bool StartPending { get; set; }

            public bool EndPending { get; set; }

            public bool IsAutomaticCycle { get; set; }

            public DateTime StartedAtUtc { get; set; }

            public DateTime? AllCornersMissingSinceUtc { get; set; }
        }

        /// <summary>
        /// 为主菜单和下拉菜单提供一致的工业深色背景，避免选中项变为白底。
        /// </summary>
        private sealed class IndustrialMenuColorTable : ProfessionalColorTable
        {
            public override Color ToolStripDropDownBackground => Color.FromArgb(18, 35, 47);

            public override Color MenuItemSelected => Color.FromArgb(35, 106, 140);

            public override Color MenuItemSelectedGradientBegin => Color.FromArgb(35, 106, 140);

            public override Color MenuItemSelectedGradientEnd => Color.FromArgb(35, 106, 140);

            public override Color MenuItemBorder => Color.FromArgb(92, 199, 214);

            public override Color MenuItemPressedGradientBegin => Color.FromArgb(35, 106, 140);

            public override Color MenuItemPressedGradientMiddle => Color.FromArgb(35, 106, 140);

            public override Color MenuItemPressedGradientEnd => Color.FromArgb(35, 106, 140);

            public override Color ImageMarginGradientBegin => Color.FromArgb(18, 35, 47);

            public override Color ImageMarginGradientMiddle => Color.FromArgb(18, 35, 47);

            public override Color ImageMarginGradientEnd => Color.FromArgb(18, 35, 47);

            public override Color SeparatorDark => Color.FromArgb(45, 64, 77);

            public override Color SeparatorLight => Color.FromArgb(45, 64, 77);

            public override Color MenuStripGradientBegin => Color.FromArgb(14, 37, 51);

            public override Color MenuStripGradientEnd => Color.FromArgb(14, 37, 51);
        }

        /// <summary>创建正常登录后使用的主界面。</summary>
        public FrmMain() : this(false)
        {
        }

        /// <summary>创建主界面，并可选择在显示后自动启动本地双视频闭环测试。</summary>
        internal FrmMain(bool startDefaultDualOfflineTestOnShown)
            : this(startDefaultDualOfflineTestOnShown, null)
        {
        }

        /// <summary>创建可指定双视频路径的诊断主界面。</summary>
        internal FrmMain(bool startDefaultDualOfflineTestOnShown, IEnumerable<string> startupOfflineVideoPaths)
        {
            _startDefaultDualOfflineTestOnShown = startDefaultDualOfflineTestOnShown;
            _startupOfflineVideoPaths = (startupOfflineVideoPaths ?? Enumerable.Empty<string>()).ToArray();
            InitializeComponent();
            menuStrip1.Renderer = new ToolStripProfessionalRenderer(new IndustrialMenuColorTable());
            InitializeMultiCameraRuntime();
            _camera1Preview.FrameSampled += Camera1Preview_FrameSampled;
            _camera2Preview.FrameSampled += Camera2Preview_FrameSampled;
            _offlineVideoPlayer.FrameSampled += OfflineVideoPlayer_FrameSampled;
            _offlineVideoPlayer.PlaybackEnded += OfflineVideoPlayer_PlaybackEnded;
            _offlineVideoPlayer2.FrameSampled += OfflineVideoPlayer_FrameSampled;
            _offlineVideoPlayer2.PlaybackEnded += OfflineVideoPlayer_PlaybackEnded;
            RuntimeContextService.CurrentProjectChanged += RuntimeContextService_CurrentProjectChanged;
            RuntimeContextService.RuntimeContextChanged += RuntimeContextService_RuntimeContextChanged;
            LoadCurrentProjectContext();
            InitializeWorkRateChart();
            UpdateWorkRateChart();
        }

        /// <summary>
        /// 主界面首次显示后只登录已启用相机，并按在线模式初始化PLC通讯。
        /// </summary>
        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            _mainFormShown = true;
            UpdateRunModeButtonState();
            StartAidtSopResultMonitoring();
            if (_startDefaultDualOfflineTestOnShown)
            {
                BeginInvoke(new Action(StartDefaultDualOfflineTestFromStartup));
                return;
            }
            BeginInvoke(new Action(InitializeCameraPreviewsOnStartup));
            if (_runMode == SoftwareRunMode.Online)
            {
                InitializePlcCommunication();
            }
        }

        /// <summary>诊断模式优先使用命令行双视频，未指定时才从默认video目录取得。</summary>
        private async void StartDefaultDualOfflineTestFromStartup()
        {
            try
            {
                var videoFiles = _startupOfflineVideoPaths.Length == 2
                    ? _startupOfflineVideoPaths
                    : Directory.GetFiles(ResolveDefaultOfflineVideoDirectory())
                        .Where(path => new[] { ".mp4", ".avi", ".dav", ".mkv", ".mov" }
                            .Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase))
                        .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
                        .ToArray();
                if (videoFiles.Length != 2)
                {
                    throw new InvalidOperationException(string.Format(
                        "诊断模式要求默认video目录中恰好有2段视频，当前找到{0}段。",
                        videoFiles.Length));
                }
                await StartDualOfflineAidtVideoInferenceAsync(videoFiles[0], videoFiles[1]);
            }
            catch (Exception exception)
            {
                StopOfflineVideoTest(false, true);
                Ts_Camera.Text = "双视频诊断启动失败";
                AppendLog("启动双视频诊断失败：" + exception.Message);
            }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            StopAidtSopResultMonitoring();
            StopPlcCommunication();
            StopOfflineVideoTest(true);
            _offlineVideoPlayer.FrameSampled -= OfflineVideoPlayer_FrameSampled;
            _offlineVideoPlayer.PlaybackEnded -= OfflineVideoPlayer_PlaybackEnded;
            _offlineVideoPlayer.Dispose();
            _offlineVideoPlayer2.FrameSampled -= OfflineVideoPlayer_FrameSampled;
            _offlineVideoPlayer2.PlaybackEnded -= OfflineVideoPlayer_PlaybackEnded;
            _offlineVideoPlayer2.Dispose();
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
            foreach (var client in _aidtDetectionClients.Values)
            {
                client.Dispose();
            }
            _aidtDetectionClients.Clear();
            _aidtFrameCorrelationStore.Clear();
            base.OnFormClosed(e);
        }

        /// <summary>
        /// 启动设备A和设备B完整结果监听，并把两个设备的游标分别保存到本地应用数据目录。
        /// </summary>
        private void StartAidtSopResultMonitoring()
        {
            if (_aidtSopResultMonitor != null)
            {
                return;
            }

            var checkpointDirectory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "SOPMistakeProofing",
                "AidtSop",
                "FeedCheckpoints");
            _aidtSopResultMonitor = new AidtSopResultMonitor(checkpointDirectory);
            _aidtSopResultMonitor.StateChanged += AidtSopResultMonitor_StateChanged;
            _aidtSopResultMonitor.MonitorFailed += AidtSopResultMonitor_MonitorFailed;
            _aidtSopResultMonitor.Start();
            AppendLog("AIDT完整SOP结果监听已启动：设备A 56001，设备B 56002。");
        }

        /// <summary>停止双设备结果监听并释放本机HTTP连接。</summary>
        private void StopAidtSopResultMonitoring()
        {
            var monitor = _aidtSopResultMonitor;
            _aidtSopResultMonitor = null;
            if (monitor == null)
            {
                return;
            }

            monitor.StateChanged -= AidtSopResultMonitor_StateChanged;
            monitor.MonitorFailed -= AidtSopResultMonitor_MonitorFailed;
            monitor.Dispose();
        }

        /// <summary>把后台收到的完整设备状态安全转发到UI线程。</summary>
        private void AidtSopResultMonitor_StateChanged(object sender, AidtSopBusinessStateEventArgs e)
        {
            if (e == null || e.State == null || IsDisposed || !IsHandleCreated)
            {
                return;
            }
            BeginInvoke(new Action<AidtSopBusinessState>(ApplyAidtSopBusinessState), e.State);
        }

        /// <summary>仅在错误内容变化时记录设备监听异常，后台任务会自动重试并重新读取快照。</summary>
        private void AidtSopResultMonitor_MonitorFailed(object sender, AidtSopMonitorErrorEventArgs e)
        {
            if (e == null || e.Exception == null)
            {
                return;
            }

            var message = e.Exception.Message;
            lock (_lastAidtMonitorErrors)
            {
                string previous;
                if (_lastAidtMonitorErrors.TryGetValue(e.DeviceId, out previous)
                    && string.Equals(previous, message, StringComparison.Ordinal))
                {
                    return;
                }
                _lastAidtMonitorErrors[e.DeviceId] = message;
            }
            AppendLogThreadSafe(string.Format("AIDT {0}完整结果监听异常，将自动重同步：{1}", e.DeviceId, message));
            if (!IsDisposed && IsHandleCreated)
            {
                BeginInvoke(new Action<string>(ShowAidtMonitorDisconnected), e.DeviceId);
            }
        }

        /// <summary>在对应工件状态列显示AIDT断开，避免无结果时仍误显示为待检测。</summary>
        private void ShowAidtMonitorDisconnected(string deviceId)
        {
            var statusColumn = string.Equals(deviceId, "device_b", StringComparison.OrdinalIgnoreCase) ? 5 : 4;
            foreach (ListViewItem item in listView1.Items)
            {
                while (item.SubItems.Count <= statusColumn)
                {
                    item.SubItems.Add("-");
                }
                if (!string.Equals(item.SubItems[statusColumn].Text, "已完成", StringComparison.Ordinal))
                {
                    item.SubItems[statusColumn].Text = "AIDT未连接";
                    item.SubItems[statusColumn].ForeColor = Color.OrangeRed;
                }
            }
        }

        /// <summary>
        /// 以request_id关联原图并提取几何与枪嘴信息；不读取AIDT孔位完成状态或顺序进度。
        /// </summary>
        private void ApplyAidtSopBusinessState(AidtSopBusinessState state)
        {
            if (state == null || string.IsNullOrWhiteSpace(state.DeviceId))
            {
                return;
            }
            if (_preserveOfflineClosedLoopResult
                && string.Equals(state.DeviceId, "device_a", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            lock (_lastAidtMonitorErrors)
            {
                _lastAidtMonitorErrors.Remove(state.DeviceId);
            }
            CorrelateAidtOriginalFrames(state);
            ApplyAidtReferenceCoordinateMapping(state);
            _latestAidtBusinessStates[state.DeviceId] = state;
        }

        /// <summary>按每台相机完整结果中的request_id查找本次结果对应的原始视频帧。</summary>
        private void CorrelateAidtOriginalFrames(AidtSopBusinessState state)
        {
            foreach (var pair in state.CameraRequestIds)
            {
                AidtOriginalFrameReference frameReference;
                if (!string.IsNullOrWhiteSpace(pair.Value)
                    && _aidtFrameCorrelationStore.TryGet(pair.Value, out frameReference))
                {
                    _latestAidtOriginalFrames[pair.Key] = frameReference;
                }
            }
        }

        /// <summary>
        /// 使用AIDT当前帧四角点把项目参考ROI转换到实际图，并判断枪嘴命中的本地SOP孔位。
        /// </summary>
        private void ApplyAidtReferenceCoordinateMapping(AidtSopBusinessState state)
        {
            if (state == null || state.CameraMappings == null)
            {
                return;
            }
            if (_offlineVideoTestRunning && _offlineUseAidtInference)
            {
                return;
            }
            var parameters = _runtimeContext == null ? new ProjectParameters() : _runtimeContext.CurrentProjectParameters;
            foreach (var pair in state.CameraMappings)
            {
                var cameraResult = pair.Value;
                var cameraId = NormalizeAidtCameraId(pair.Key);
                var camera = ProjectConfigurationNormalizer.FindCamera(parameters, cameraId);
                var referencePoints = camera == null || camera.Localization == null
                    ? new List<ImagePointDefinition>()
                    : camera.Localization.ReferenceCorners ?? new List<ImagePointDefinition>();

                AidtOriginalFrameReference correlatedFrame;
                if (cameraResult == null
                    || !cameraResult.Available
                    || !cameraResult.Fresh
                    || !cameraResult.Online
                    || !cameraResult.MappingValid
                    || string.IsNullOrWhiteSpace(cameraResult.RequestId)
                    || !_aidtFrameCorrelationStore.TryGet(cameraResult.RequestId, out correlatedFrame))
                {
                    ClearInvalidCoordinateMapping(cameraId, "AIDT当前帧定位无效或request_id未关联原图。");
                    continue;
                }
                var polygons = new Dictionary<string, IReadOnlyList<PointF>>(StringComparer.OrdinalIgnoreCase);
                var liveHoles = cameraResult.MappedHoles
                    .Where(hole => hole != null && hole.Polygon != null && hole.Polygon.Count >= 3)
                    .ToList();
                if (liveHoles.Count > 0)
                {
                    var referenceHoles = parameters.SopActions
                        .Where(item => item != null && item.Enabled)
                        .Select(item => new { Action = item, Observation = item.GetCameraObservation(cameraId, false) })
                        .Where(item => item.Observation != null && item.Observation.Enabled
                                       && item.Observation.Roi != null && item.Observation.Roi.IsConfigured)
                        .Select(item => new KeyValuePair<string, PointF>(item.Action.HoleId, new PointF(
                            item.Observation.Roi.X + item.Observation.Roi.Width / 2F,
                            item.Observation.Roi.Y + item.Observation.Roi.Height / 2F)))
                        .ToList();
                    IReadOnlyDictionary<string, AidtMappedHoleState> assignments;
                    double averageResidual;
                    double maximumResidual;
                    string assignmentReason;
                    if (!GeometricHoleAssignment.TryAssign(referenceHoles, liveHoles, out assignments,
                            out averageResidual, out maximumResidual, out assignmentReason))
                    {
                        ClearInvalidCoordinateMapping(cameraId, assignmentReason);
                        continue;
                    }
                    foreach (var assignment in assignments)
                    {
                        polygons[assignment.Key] = assignment.Value.Polygon;
                    }
                    ReportCoordinateMappingMessage(cameraId, string.Format(
                        "本地孔号纯几何匹配完成：{0}个孔位，平均残差={1:0.000}，最大残差={2:0.000}。",
                        polygons.Count, averageResidual, maximumResidual));
                }
                else
                {
                    ReferenceToLiveCoordinateMapper mapper;
                    var reason = string.Empty;
                    if (referencePoints.Count != 4
                        || cameraResult.JdPoints.Count != 4
                        || !ReferenceToLiveCoordinateMapper.TryCreate(
                            referencePoints.Select(point => new PointF(point.X, point.Y)).ToList(),
                            cameraResult.JdPoints,
                            out mapper,
                            out reason))
                    {
                        ClearInvalidCoordinateMapping(cameraId,
                            referencePoints.Count != 4 || cameraResult.JdPoints.Count != 4
                                ? "AIDT未返回映射孔位，且本地四点单应数据不完整。"
                                : reason);
                        continue;
                    }
                    foreach (var action in parameters.SopActions.Where(item => item != null && item.Enabled))
                    {
                        var observation = action.GetCameraObservation(cameraId, false);
                        IReadOnlyList<PointF> polygon;
                        if (observation != null
                            && observation.Enabled
                            && mapper.TryTransformRoi(observation.Roi, out polygon))
                        {
                            polygons[action.HoleId] = polygon;
                        }
                    }
                }
                _latestLiveHolePolygons[cameraId] = polygons;

                var workpiecePolygon = OrderWorkpieceCorners(cameraResult.JdPoints);
                if (workpiecePolygon.Count == 4)
                {
                    _latestLiveWorkpiecePolygons[cameraId] = workpiecePolygon;
                }
                else
                {
                    _latestLiveWorkpiecePolygons.Remove(cameraId);
                }

                var minimumDetectionConfidence = parameters.ProductionConfig.GunDetectionMinimumConfidence;
                var boundaryTolerance = parameters.ProductionConfig.WorkpieceBoundaryTolerancePixels;
                var tools = cameraResult.ToolDetections
                    .Where(item => item.Score >= minimumDetectionConfidence
                                   && workpiecePolygon.Count == 4
                                   && IsPointWithinExpandedQuadrilateral(workpiecePolygon, item.Tip, boundaryTolerance))
                    .OrderByDescending(item => item.Score)
                    .ToList();
                var bestTool = tools.FirstOrDefault();
                if (!_offlineVideoTestRunning || !_offlineUseAidtInference)
                {
                    UpdateGunTipCrosshair(cameraId, bestTool == null ? (PointF?)null : bestTool.Tip,
                        correlatedFrame.Frame.Width, correlatedFrame.Frame.Height);
                    var matchedHoleIds = new List<string>();
                    foreach (var tool in tools)
                    {
                        var matchedHoleId = polygons.FirstOrDefault(item => ReferenceToLiveCoordinateMapper.Contains(item.Value, tool.Tip)).Key ?? string.Empty;
                        if (!string.IsNullOrWhiteSpace(matchedHoleId))
                        {
                            matchedHoleIds.Add(matchedHoleId);
                            ProcessMappedGunTipObservation(cameraId, cameraResult.RequestId, matchedHoleId, correlatedFrame.Frame.Timestamp);
                        }
                    }
                    _latestGunTipHoleIds[cameraId] = string.Join(",", matchedHoleIds.Distinct(StringComparer.OrdinalIgnoreCase));
                    ReportCoordinateMappingState(cameraId, polygons.Count, matchedHoleIds.FirstOrDefault() ?? string.Empty, bestTool == null ? (PointF?)null : bestTool.Tip);
                }
            }
        }

        /// <summary>把AIDT枪嘴十字点同步到当前相机的在线或离线视频叠加层。</summary>
        private void UpdateGunTipCrosshair(string cameraId, PointF? gunTip, int sourceWidth, int sourceHeight)
        {
            int cameraIndex;
            if (!int.TryParse((cameraId ?? string.Empty).Replace("CAM", string.Empty), out cameraIndex))
            {
                return;
            }
            if (_offlineVideoTestRunning && cameraIndex <= 2)
            {
                var player = _offlineDualVideoMode && cameraIndex == 2 ? _offlineVideoPlayer2 : _offlineVideoPlayer;
                player.UpdateGunTipOverlay(gunTip, sourceWidth, sourceHeight);
                return;
            }

            HikvisionPreviewService preview;
            if (_multiCameraPreviews.TryGetValue(cameraIndex, out preview))
            {
                preview.UpdateGunTipOverlay(gunTip, sourceWidth, sourceHeight);
            }
            if (cameraIndex == 1)
            {
                _camera1Preview.UpdateGunTipOverlay(gunTip, sourceWidth, sourceHeight);
            }
            else if (cameraIndex == 2)
            {
                _camera2Preview.UpdateGunTipOverlay(gunTip, sourceWidth, sourceHeight);
            }
        }

        /// <summary>按孔位所属通路独立累计枪嘴停留，同一孔位可由任意相机提供证据。</summary>
        private void ProcessOfflineTipSequence(string cameraId, string requestId, string matchedHoleId, DateTime timestamp)
        {
            var state = _offlineTipSequenceState;
            if (!_offlineDualVideoMode || state == null || state.SequenceMachine == null || state.SequenceMachine.IsCompleted)
            {
                return;
            }
            timestamp = NormalizeOfflineTipTimestamp(state, cameraId, timestamp);
            if (string.IsNullOrWhiteSpace(matchedHoleId))
            {
                return;
            }
            ProcessTipHoldObservation(state, state.SequenceMachine, cameraId, requestId, matchedHoleId, timestamp, true, string.Empty);
        }

        /// <summary>把各视频自身时间戳换算到CAM1公共时间轴，确保跨相机耗时和证据融合一致。</summary>
        private static DateTime NormalizeOfflineTipTimestamp(
            OfflineTipSequenceState state,
            string cameraId,
            DateTime timestamp)
        {
            TimeSpan offset;
            return state.CameraTimelineOffsets.TryGetValue(cameraId, out offset)
                ? timestamp + offset
                : timestamp;
        }

        /// <summary>将同一孔位的双相机证据来源格式化为界面显示文本。</summary>
        private static string FormatTipEvidenceCameras(TipHoldState hold)
        {
            return hold == null || hold.CameraIds.Count == 0
                ? "未知相机"
                : string.Join("+", hold.CameraIds.OrderBy(item => item, StringComparer.OrdinalIgnoreCase));
        }

        /// <summary>累计一个枪嘴对孔位的连续停留，达标后仅推进该孔位所属通路。</summary>
        private void ProcessTipHoldObservation(
            OfflineTipSequenceState state,
            SopSequenceStateMachine sequenceMachine,
            string cameraId,
            string requestId,
            string holeId,
            DateTime timestamp,
            bool offline,
            string workpieceSlotId)
        {
            var action = state.OrderedActions.FirstOrDefault(item =>
                string.Equals(item.HoleId, holeId, StringComparison.OrdinalIgnoreCase));
            if (action == null)
            {
                return;
            }
            var requestKey = cameraId + "|" + holeId;
            string previousRequestId;
            if (state.LastRequestIdsByCameraHole.TryGetValue(requestKey, out previousRequestId)
                && string.Equals(previousRequestId, requestId, StringComparison.Ordinal))
            {
                return;
            }
            state.LastRequestIdsByCameraHole[requestKey] = requestId;

            DateTime stepStartedAt;
            if (!state.StepStartedAtByLane.TryGetValue(action.LaneId, out stepStartedAt))
            {
                state.StepStartedAtByLane[action.LaneId] = timestamp;
            }

            TipHoldState hold;
            var holdBreakMilliseconds = Math.Max(
                1200,
                ResolveTipMinimumStayMilliseconds(action, cameraId) + 800);
            if (!state.HoldsByHole.TryGetValue(holeId, out hold)
                || timestamp - hold.LastSeenAt > TimeSpan.FromMilliseconds(holdBreakMilliseconds))
            {
                hold = new TipHoldState
                {
                    HoleId = holeId,
                    StartedAt = timestamp,
                    LastSeenAt = timestamp,
                    ObservationCount = 1
                };
                hold.CameraIds.Add(cameraId);
                state.HoldsByHole[holeId] = hold;
                return;
            }
            hold.StartedAt = timestamp < hold.StartedAt ? timestamp : hold.StartedAt;
            hold.LastSeenAt = timestamp > hold.LastSeenAt ? timestamp : hold.LastSeenAt;
            hold.ObservationCount++;
            hold.CameraIds.Add(cameraId);
            var requiredStay = hold.CameraIds
                .Select(id => ResolveTipMinimumStayMilliseconds(action, id))
                .DefaultIfEmpty(800)
                .Min();
            var evidenceIntervalMilliseconds = offline
                ? OfflineVideoPlaybackService.SampleIntervalMilliseconds
                : Math.Max(1, _onlineDetectionSampleIntervalMilliseconds);
            if (!HasSatisfiedTipHold(
                    hold.ObservationCount,
                    hold.StartedAt,
                    hold.LastSeenAt,
                    requiredStay,
                    evidenceIntervalMilliseconds)
                || state.CompletedHoleIds.Contains(holeId))
            {
                return;
            }

            var expected = sequenceMachine.GetCurrentStep(action.LaneId);
            TipHoldState expectedHold;
            if (expected != null
                && !string.Equals(expected.HoleId, holeId, StringComparison.OrdinalIgnoreCase)
                && state.HoldsByHole.TryGetValue(expected.HoleId, out expectedHold)
                && timestamp - expectedHold.LastSeenAt <= TimeSpan.FromMilliseconds(holdBreakMilliseconds))
            {
                // 另一相机仍在观察当前孔时等待其补齐停留证据，避免异步回执把紧邻两步误判为乱序。
                return;
            }
            var result = sequenceMachine.ProcessAction(new RivetingActionEvent
            {
                HoleId = holeId,
                StepNo = action.StepNo,
                StartTime = hold.StartedAt,
                GunStartTime = hold.StartedAt,
                GunStopTime = hold.LastSeenAt,
                EndTime = hold.LastSeenAt,
                IsValid = true,
                Message = "枪嘴进入孔位并连续停留达标。"
            });
            if (result.IsOk)
            {
                state.CompletedHoleIds.Add(holeId);
                state.StepStartedAtByLane[action.LaneId] = timestamp;
                if (offline)
                {
                    CompleteOfflineTipStep(state, action, result, FormatTipEvidenceCameras(hold), timestamp);
                }
                else
                {
                    ApplyOnlineTipSequenceResult(workpieceSlotId, state, result);
                }
                return;
            }

            if (result.IsNg)
            {
                state.SequenceErrorHoleIds.Add(holeId);
                foreach (var skippedHoleId in result.SkippedHoleIds)
                {
                    state.SequenceErrorHoleIds.Add(skippedHoleId);
                }
                if (result.ActionAccepted)
                {
                    state.CompletedHoleIds.Add(holeId);
                    state.StepStartedAtByLane[action.LaneId] = timestamp;
                    if (offline)
                    {
                        foreach (var skippedHoleId in result.SkippedHoleIds)
                        {
                            var skippedItem = listView1.Items.Cast<ListViewItem>().FirstOrDefault(row =>
                                string.Equals((row.Tag as SopActionItem)?.HoleId, skippedHoleId, StringComparison.OrdinalIgnoreCase));
                            if (skippedItem == null)
                            {
                                continue;
                            }
                            while (skippedItem.SubItems.Count <= 4)
                            {
                                skippedItem.SubItems.Add("-");
                            }
                            skippedItem.SubItems[4].Text = "漏检";
                            skippedItem.SubItems[4].ForeColor = Color.OrangeRed;
                        }
                        var item = listView1.Items.Cast<ListViewItem>().FirstOrDefault(row =>
                            string.Equals((row.Tag as SopActionItem)?.HoleId, action.HoleId, StringComparison.OrdinalIgnoreCase));
                        if (item != null)
                        {
                            while (item.SubItems.Count <= 4)
                            {
                                item.SubItems.Add("-");
                            }
                            item.SubItems[4].Text = "顺序异常(" + FormatTipEvidenceCameras(hold) + ")";
                            item.SubItems[4].ForeColor = Color.OrangeRed;
                        }
                        Ts_Camera.Text = string.Format(
                            "本地枪嘴SOP {0}/{1} | {2}",
                            state.CompletedHoleIds.Count,
                            state.OrderedActions.Count,
                            FormatCurrentLaneSteps(sequenceMachine));
                    }
                    else
                    {
                        ApplyOnlineTipSequenceResult(workpieceSlotId, state, result);
                    }
                }
            }
            var outOfOrderKey = string.Format("{0}:{1}:{2}", result.LaneId, result.ExpectedHoleId, holeId);
            if (!string.Equals(state.LastOutOfOrderKey, outOfOrderKey, StringComparison.Ordinal))
            {
                state.LastOutOfOrderKey = outOfOrderKey;
                AppendLog((offline ? "本地" : "在线") + "枪嘴SOP：" + result.Message);
            }
            if (!offline && !result.ActionAccepted)
            {
                ApplyOnlineTipSequenceResult(workpieceSlotId, state, result);
            }
        }

        /// <summary>按抽帧覆盖区间判断停留达标，并要求至少两次独立观察以排除单帧误检。</summary>
        internal static bool HasSatisfiedTipHold(
            int observationCount,
            DateTime startedAt,
            DateTime lastSeenAt,
            int requiredStayMilliseconds,
            int sampleIntervalMilliseconds)
        {
            if (observationCount < 2 || lastSeenAt < startedAt)
            {
                return false;
            }
            var observedSpan = (lastSeenAt - startedAt).TotalMilliseconds;
            var coveredSpan = observedSpan + Math.Max(1, sampleIntervalMilliseconds);
            return coveredSpan >= Math.Max(100, requiredStayMilliseconds);
        }

        /// <summary>读取当前相机孔位的最短停留时间，缺少相机配置时回退到动作主ROI。</summary>
        private static int ResolveTipMinimumStayMilliseconds(SopActionItem action, string cameraId)
        {
            var observation = action == null ? null : action.GetCameraObservation(cameraId, false);
            var milliseconds = observation != null && observation.Roi != null
                ? observation.Roi.MinStayMs
                : action == null || action.Roi == null ? 800 : action.Roi.MinStayMs;
            return Math.Max(100, milliseconds);
        }

        /// <summary>完成一个本地枪嘴步骤，更新对应通路的耗时和下一期望孔位。</summary>
        private void CompleteOfflineTipStep(OfflineTipSequenceState state, SopActionItem action, SopSequenceJudgeResult result, string cameraId, DateTime timestamp)
        {
            var elapsed = result.ActionEvent == null
                ? TimeSpan.Zero
                : result.ActionEvent.EndTime - result.ActionEvent.StartTime;
            var item = listView1.Items.Cast<ListViewItem>().FirstOrDefault(row =>
                string.Equals((row.Tag as SopActionItem)?.HoleId, action.HoleId, StringComparison.OrdinalIgnoreCase));
            if (item != null)
            {
                while (item.SubItems.Count <= 4)
                {
                    item.SubItems.Add("-");
                }
                item.SubItems[3].Text = FormatAidtActionElapsed(elapsed < TimeSpan.Zero ? TimeSpan.Zero : elapsed);
                item.SubItems[4].Text = "已完成(" + cameraId + ")";
                item.SubItems[4].ForeColor = Color.LimeGreen;
            }

            state.LastOutOfOrderKey = string.Empty;
            AppendLog(string.Format("本地枪嘴SOP：通路{0}的{1}已完成，总进度{2}/{3}，来源={4}，停留={5}。",
                result.LaneId,
                action.HoleId,
                state.CompletedHoleIds.Count,
                state.OrderedActions.Count,
                cameraId,
                FormatAidtActionElapsed(elapsed)));

            if (state.SequenceMachine.IsCompleted)
            {
                _preserveOfflineClosedLoopResult = true;
                Ts_Camera.Text = state.SequenceErrorHoleIds.Count == 0
                    ? string.Format("本地枪嘴SOP闭环OK | {0}/{0}", state.OrderedActions.Count)
                    : string.Format("本地枪嘴SOP闭环NG | 顺序异常{0}孔", state.SequenceErrorHoleIds.Count);
                AppendLog(state.SequenceErrorHoleIds.Count == 0
                    ? "双视频本地枪嘴SOP闭环OK：所有步骤均由十字交叉点和本地停留状态机完成。"
                    : string.Format("双视频本地枪嘴SOP闭环NG：顺序异常孔位={0}。", string.Join("、", state.SequenceErrorHoleIds)));
                return;
            }

            foreach (var next in state.SequenceMachine.CurrentSteps)
            {
                var nextItem = listView1.Items.Cast<ListViewItem>().FirstOrDefault(row =>
                    string.Equals((row.Tag as SopActionItem)?.HoleId, next.HoleId, StringComparison.OrdinalIgnoreCase));
                if (nextItem == null)
                {
                    continue;
                }
                while (nextItem.SubItems.Count <= 4) nextItem.SubItems.Add("-");
                nextItem.SubItems[4].Text = "通路" + next.LaneId + "当前";
                nextItem.SubItems[4].ForeColor = Color.Gold;
            }
            Ts_Camera.Text = string.Format("本地枪嘴SOP {0}/{1} | {2}",
                state.CompletedHoleIds.Count,
                state.OrderedActions.Count,
                FormatCurrentLaneSteps(state.SequenceMachine));
        }

        /// <summary>将AIDT的cam1至cam4结果键统一转换成项目使用的CAM1至CAM4编号。</summary>
        private static string NormalizeAidtCameraId(string cameraId)
        {
            return string.IsNullOrWhiteSpace(cameraId) ? string.Empty : cameraId.Trim().ToUpperInvariant();
        }

        /// <summary>定位无效时立即清除该相机上一帧映射，防止遮挡后沿用陈旧孔位。</summary>
        private void ClearInvalidCoordinateMapping(string cameraId, string reason)
        {
            _latestLiveHolePolygons.Remove(cameraId);
            _latestLiveWorkpiecePolygons.Remove(cameraId);
            _lockedSynchronousMappedPolygonCameras.Remove(cameraId);
            _latestGunTipHoleIds.Remove(cameraId);
            if (_offlineTipSequenceState != null)
            {
                foreach (var hold in _offlineTipSequenceState.HoldsByHole.Values)
                {
                    hold.CameraIds.Remove(cameraId);
                }
            }
            UpdateGunTipCrosshair(cameraId, null, 0, 0);
            ReportCoordinateMappingMessage(cameraId, "定位无效：" + reason);
        }

        /// <summary>仅在映射数量或枪嘴命中孔位变化时输出坐标转换状态。</summary>
        private void ReportCoordinateMappingState(string cameraId, int mappedCount, string holeId, PointF? tip)
        {
            var message = string.IsNullOrWhiteSpace(holeId)
                ? string.Format("坐标映射有效：{0}个孔位，枪嘴未进入孔位ROI。", mappedCount)
                : string.Format("坐标映射有效：{0}个孔位，枪嘴({1:0.0},{2:0.0})对应{3}。",
                    mappedCount, tip.Value.X, tip.Value.Y, holeId);
            ReportCoordinateMappingMessage(cameraId, message);
        }

        /// <summary>抑制重复定位日志，并把变化后的状态显示在检测日志中。</summary>
        private void ReportCoordinateMappingMessage(string cameraId, string message)
        {
            string previous;
            if (_lastCoordinateMappingMessages.TryGetValue(cameraId, out previous)
                && string.Equals(previous, message, StringComparison.Ordinal))
            {
                return;
            }
            _lastCoordinateMappingMessages[cameraId] = message;
            AppendLog(string.Format("{0} {1}", cameraId, message));
        }

        /// <summary>返回指定相机最近一帧经坐标转换后枪嘴命中的本地SOP孔位。</summary>
        public bool TryGetLatestMappedGunHole(string cameraId, out string holeId)
        {
            return _latestGunTipHoleIds.TryGetValue(NormalizeAidtCameraId(cameraId), out holeId)
                   && !string.IsNullOrWhiteSpace(holeId);
        }

        /// <summary>优先使用通路顺序作为AIDT的1到54物理孔位序号，旧数据回退到步骤号。</summary>
        private static int ResolveAidtPhysicalSequence(SopActionItem action)
        {
            return AidtProjectHoleMap.ResolveSequence(action);
        }

        /// <summary>创建或取得设备当前UI计时周期；确认数回退表示AIDT开始了新工件周期。</summary>
        private AidtUiCycleTimingState GetOrCreateAidtUiCycleTiming(AidtSopBusinessState state)
        {
            AidtUiCycleTimingState timing;
            if (!_aidtUiCycleTimings.TryGetValue(state.DeviceId, out timing))
            {
                if (state.ConfirmedCount == 0)
                {
                    return BeginAidtUiCycle(state.DeviceId, DateTime.UtcNow);
                }
                timing = new AidtUiCycleTimingState
                {
                    IsActive = false,
                    StartedAtUtc = DateTime.UtcNow,
                    LastConfirmedAtUtc = DateTime.UtcNow,
                    LastConfirmedCount = state.ConfirmedCount
                };
                _aidtUiCycleTimings[state.DeviceId] = timing;
            }
            else if (state.ConfirmedCount < timing.LastConfirmedCount)
            {
                timing = BeginAidtUiCycle(state.DeviceId, DateTime.UtcNow);
            }
            return timing;
        }

        /// <summary>重置一个设备的逐孔计时，并返回新的UI周期状态。</summary>
        private AidtUiCycleTimingState BeginAidtUiCycle(string deviceId, DateTime startedAtUtc)
        {
            var timing = new AidtUiCycleTimingState
            {
                IsActive = true,
                StartedAtUtc = startedAtUtc,
                LastConfirmedAtUtc = startedAtUtc
            };
            _aidtUiCycleTimings[deviceId ?? string.Empty] = timing;
            return timing;
        }

        /// <summary>把单个拉铆动作间隔格式化为秒，保留两位小数。</summary>
        private static string FormatAidtActionElapsed(TimeSpan elapsed)
        {
            return string.Format("{0:0.00}s", Math.Max(0D, elapsed.TotalSeconds));
        }

        /// <summary>把AIDT孔位状态转换为主界面设备A或设备B状态单元格文本。</summary>
        private static string FormatAidtHoleBusinessStatus(AidtSopHoleBusinessState hole, bool deviceReady, bool isExpected)
        {
            if (hole.DeviceConfirmed)
            {
                return string.Equals(hole.Status, "out_of_order", StringComparison.OrdinalIgnoreCase)
                    ? "已完成/乱序"
                    : "已完成";
            }
            if (!deviceReady)
            {
                return "结果未就绪";
            }
            if (string.Equals(hole.Status, "out_of_order", StringComparison.OrdinalIgnoreCase))
            {
                return "顺序错误";
            }
            if (string.Equals(hole.Status, "missed", StringComparison.OrdinalIgnoreCase))
            {
                return "漏铆";
            }
            if (isExpected || string.Equals(hole.Status, "expected", StringComparison.OrdinalIgnoreCase))
            {
                return "当前步骤";
            }
            return "待检测";
        }

        /// <summary>使用颜色区分已确认、当前步骤和业务异常，同时保持右下角列表原布局。</summary>
        private static Color ResolveAidtHoleStatusColor(AidtSopHoleBusinessState hole, bool deviceReady, bool isExpected)
        {
            if (hole.DeviceConfirmed)
            {
                return string.Equals(hole.Status, "out_of_order", StringComparison.OrdinalIgnoreCase)
                    ? Color.OrangeRed
                    : Color.LightGreen;
            }
            if (!deviceReady)
            {
                return Color.DarkOrange;
            }
            if (string.Equals(hole.Status, "out_of_order", StringComparison.OrdinalIgnoreCase)
                || string.Equals(hole.Status, "missed", StringComparison.OrdinalIgnoreCase))
            {
                return Color.OrangeRed;
            }
            return isExpected || string.Equals(hole.Status, "expected", StringComparison.OrdinalIgnoreCase)
                ? Color.Gold
                : Color.FromArgb(225, 235, 242);
        }

        /// <summary>输出本次确认事件、确认相机和下一步骤，并把右下角列表滚动到当前待执行孔位。</summary>
        private void OutputAidtStepFlow(
            AidtSopBusinessState state,
            IReadOnlyList<AidtSopHoleBusinessState> newlyConfirmed,
            AidtUiCycleTimingState timing)
        {
            if (newlyConfirmed.Count == 1)
            {
                var hole = newlyConfirmed[0];
                var cameras = hole.ConfirmedBy.Count == 0 ? "未知相机" : string.Join("+", hole.ConfirmedBy);
                TimeSpan elapsed;
                var elapsedText = timing.ElapsedBySequence.TryGetValue(hole.Sequence, out elapsed)
                    ? FormatAidtActionElapsed(elapsed)
                    : "耗时不可还原";
                AppendLog(string.Format(
                    "AIDT步骤输出：第{0}步已完成，确认来源={1}，本步耗时={2}。",
                    hole.Sequence,
                    cameras,
                    elapsedText));
            }
            else if (newlyConfirmed.Count > 1)
            {
                AppendLog(string.Format(
                    "AIDT步骤同步：快照同时出现{0}个已确认孔位（{1}），无法从快照还原各步独立耗时。",
                    newlyConfirmed.Count,
                    string.Join(",", newlyConfirmed.Select(hole => hole.Sequence))));
            }

            if (!state.ExpectedSequence.HasValue)
            {
                return;
            }
            var expectedSequence = state.ExpectedSequence.Value;
            var expectedItem = listView1.Items.Cast<ListViewItem>()
                .FirstOrDefault(item => ResolveAidtPhysicalSequence(item.Tag as SopActionItem) == expectedSequence);
            if (expectedItem != null)
            {
                expectedItem.EnsureVisible();
                var holeId = expectedItem.SubItems.Count > 2 ? expectedItem.SubItems[2].Text : "-";
                Ts_Camera.Text = string.Format(
                    "当前第{0}/54步 | 孔位{1} | AIDT进度{2}",
                    expectedSequence,
                    holeId,
                    string.IsNullOrWhiteSpace(state.ProgressText) ? state.ConfirmedCount + "/54" : state.ProgressText);
            }
        }

        /// <summary>
        /// 校验两套PLC配置并分别创建HSLCommunication客户端；任一套未启用时不影响另一套。
        /// </summary>
        private void InitializePlcCommunication()
        {
            StopPlcCommunication();
            if (_runMode != SoftwareRunMode.Online)
            {
                UpdatePlcConnectionStatus(_plc1Runtime);
                UpdatePlcConnectionStatus(_plc2Runtime);
                AppendLog("当前为离线模式，不连接PLC。");
                return;
            }

            StartPlcConnection(_plc1Runtime);
            StartPlcConnection(_plc2Runtime);
            if (!_plc1Runtime.Variables.Enabled && !_plc2Runtime.Variables.Enabled)
            {
                AppendLog("双PLC轮询框架已就绪，当前两套通讯均未启用。");
            }
        }

        /// <summary>根据单套PLC参数创建客户端和独立轮询定时器，配置不完整时仅记录提示。</summary>
        private void StartPlcConnection(PlcConnectionRuntime runtime)
        {
            var variables = runtime.Variables ?? new PlcVariables();
            if (!variables.Enabled)
            {
                UpdatePlcConnectionStatus(runtime);
                return;
            }
            if (string.IsNullOrWhiteSpace(variables.IpAddress) || !HasConfiguredPlcSignal(variables))
            {
                UpdatePlcConnectionStatus(runtime);
                AppendLog(string.Format("{0}通讯未启动：请配置IP地址、开始地址和结束地址。", runtime.DisplayName));
                return;
            }

            runtime.Client = new SiemensS7Net(SiemensPLCS.S1500, variables.IpAddress)
            {
                Port = variables.Port <= 0 ? 102 : variables.Port,
                Rack = variables.Rack,
                Slot = variables.Slot,
                ConnectTimeOut = Math.Max(500, variables.ConnectTimeoutMilliseconds)
            };
            var interval = Math.Max(50, variables.PollIntervalMilliseconds);
            runtime.PollingTimer = new System.Threading.Timer(PollPlcSignals, runtime, 0, interval);
            AppendLog(string.Format("{0} S7-1500轮询已启动：{1}:{2}，Rack={3}，Slot={4}，周期{5}ms。",
                runtime.DisplayName,
                variables.IpAddress,
                variables.Port,
                variables.Rack,
                variables.Slot,
                interval));
        }

        /// <summary>
        /// 判断单套PLC是否已配置完整的开始和结束信号地址。
        /// </summary>
        private static bool HasConfiguredPlcSignal(PlcVariables variables)
        {
            return variables != null
                   && !string.IsNullOrWhiteSpace(variables.StartWorkAddress)
                   && !string.IsNullOrWhiteSpace(variables.EndWorkAddress);
        }

        /// <summary>
        /// 在线程池中轮询指定PLC的通用开始和结束信号，并路由到其独立视觉周期。
        /// </summary>
        private void PollPlcSignals(object state)
        {
            var runtime = state as PlcConnectionRuntime;
            if (runtime == null || System.Threading.Interlocked.Exchange(ref runtime.PollingBusy, 1) != 0)
            {
                return;
            }

            try
            {
                var startWork = false;
                var endWork = false;
                var carModel = string.Empty;
                lock (runtime.SyncRoot)
                {
                    if (_runMode != SoftwareRunMode.Online || runtime.Client == null || !EnsurePlcConnected(runtime))
                    {
                        return;
                    }

                    startWork = PollPlcSignal(
                        runtime,
                        runtime.Variables.StartWorkAddress,
                        runtime.DisplayName + "开始",
                        ref runtime.LastStartSignal);
                    endWork = PollPlcSignal(
                        runtime,
                        runtime.Variables.EndWorkAddress,
                        runtime.DisplayName + "结束",
                        ref runtime.LastEndSignal);
                    if (startWork)
                    {
                        carModel = ReadPlcCarModel(runtime);
                        runtime.LastCarModel = carModel;
                    }
                }

                var timestamp = DateTime.UtcNow;
                if (startWork)
                {
                    UpdateCarModelDisplay(runtime);
                    RegisterWorkpieceStartSignal(runtime.WorkpieceSlotId, timestamp);
                }
                if (endWork)
                {
                    RegisterWorkpieceEndSignal(runtime.WorkpieceSlotId, timestamp);
                }
            }
            catch (Exception exception)
            {
                runtime.Connected = false;
                UpdatePlcConnectionStatus(runtime);
                ReportPlcError(runtime, "轮询异常：" + exception.Message);
            }
            finally
            {
                System.Threading.Interlocked.Exchange(ref runtime.PollingBusy, 0);
            }
        }

        /// <summary>
        /// 在需要时连接指定PLC，并把该通道重复的连接错误合并为一条日志。
        /// </summary>
        private bool EnsurePlcConnected(PlcConnectionRuntime runtime)
        {
            if (runtime.Connected)
            {
                return true;
            }

            var result = runtime.Client.ConnectServer();
            if (!result.IsSuccess)
            {
                runtime.Connected = false;
                UpdatePlcConnectionStatus(runtime);
                ReportPlcError(runtime, "连接失败：" + result.Message);
                return false;
            }

            runtime.Connected = true;
            runtime.LastError = string.Empty;
            UpdatePlcConnectionStatus(runtime);
            AppendLogThreadSafe(runtime.DisplayName + "连接成功。");
            return true;
        }

        /// <summary>读取PLC中的西门子String[20]车型；读取失败时保留周期开始事件并显示失败状态。</summary>
        private string ReadPlcCarModel(PlcConnectionRuntime runtime)
        {
            const ushort maximumLength = 20;
            var address = runtime.Variables == null ? string.Empty : runtime.Variables.CarModelAddress;
            if (string.IsNullOrWhiteSpace(address))
            {
                AppendLogThreadSafe(runtime.DisplayName + "车型地址未配置。");
                return "未配置";
            }

            var result = runtime.Client.Read(address.Trim(), maximumLength + 2);
            if (!result.IsSuccess)
            {
                AppendLogThreadSafe(string.Format("{0}车型读取失败：{1}", runtime.DisplayName, result.Message));
                return "读取失败";
            }

            try
            {
                var model = DecodeSiemensString(result.Content, maximumLength);
                return string.IsNullOrWhiteSpace(model) ? "空" : model;
            }
            catch (InvalidOperationException exception)
            {
                AppendLogThreadSafe(string.Format("{0}车型解析失败：{1}", runtime.DisplayName, exception.Message));
                return "解析失败";
            }
        }

        /// <summary>按最大长度、当前长度和正文三段结构解析西门子S7 String缓冲区。</summary>
        internal static string DecodeSiemensString(byte[] buffer, int configuredMaximumLength)
        {
            if (buffer == null || buffer.Length < 2)
            {
                throw new InvalidOperationException("S7 String缓冲区不足2字节。");
            }

            var maximumLength = Math.Min(configuredMaximumLength, buffer[0]);
            var currentLength = buffer[1];
            if (currentLength > maximumLength || currentLength > buffer.Length - 2)
            {
                throw new InvalidOperationException("S7 String长度头无效。");
            }

            return Encoding.ASCII.GetString(buffer, 2, currentLength).TrimEnd('\0', ' ');
        }

        /// <summary>把PLC连接状态更新到底部状态栏，并显示固定的相机绑定关系。</summary>
        private void UpdatePlcConnectionStatus(PlcConnectionRuntime runtime)
        {
            if (IsDisposed)
            {
                return;
            }
            if (InvokeRequired)
            {
                BeginInvoke(new Action<PlcConnectionRuntime>(UpdatePlcConnectionStatus), runtime);
                return;
            }

            var label = ReferenceEquals(runtime, _plc1Runtime) ? Ts_Plc1 : Ts_Plc2;
            var binding = ReferenceEquals(runtime, _plc1Runtime) ? "CAM1+CAM2" : "CAM3+CAM4";
            if (_runMode != SoftwareRunMode.Online)
            {
                label.Text = string.Format("{0}({1})：离线模式", runtime.DisplayName, binding);
                label.BackColor = Color.DimGray;
                label.ForeColor = ResolveReadableStatusTextColor(label.BackColor);
            }
            else if (runtime.Variables == null || !runtime.Variables.Enabled)
            {
                label.Text = string.Format("{0}({1})：未启用", runtime.DisplayName, binding);
                label.BackColor = Color.DimGray;
                label.ForeColor = ResolveReadableStatusTextColor(label.BackColor);
            }
            else
            {
                label.Text = string.Format("{0}({1})：{2}", runtime.DisplayName, binding, runtime.Connected ? "OK" : "NG");
                label.BackColor = runtime.Connected ? Color.Green : Color.Red;
                label.ForeColor = ResolveReadableStatusTextColor(label.BackColor);
            }
        }

        /// <summary>
        /// 根据状态背景亮度返回高对比度文字颜色，避免浅绿色或浅黄色背景上的白字不可读。
        /// </summary>
        internal static Color ResolveReadableStatusTextColor(Color background)
        {
            var luminance = 0.299D * background.R
                            + 0.587D * background.G
                            + 0.114D * background.B;
            return luminance >= 150D ? Color.FromArgb(14, 37, 51) : Color.White;
        }

        /// <summary>在原识别复选框位置显示最近收到开始信号的PLC车型。</summary>
        private void UpdateCarModelDisplay(PlcConnectionRuntime runtime)
        {
            if (IsDisposed)
            {
                return;
            }
            if (InvokeRequired)
            {
                BeginInvoke(new Action<PlcConnectionRuntime>(UpdateCarModelDisplay), runtime);
                return;
            }

            lbl_CarModel.Text = string.Format("{0}车型：{1}", runtime.DisplayName, runtime.LastCarModel);
        }

        /// <summary>
        /// 从指定PLC读取一个布尔地址，并在读值变化且进入有效电平时返回true。
        /// </summary>
        private bool PollPlcSignal(
            PlcConnectionRuntime runtime,
            string address,
            string signalName,
            ref bool? previousValue)
        {
            if (string.IsNullOrWhiteSpace(address))
            {
                return false;
            }

            var result = runtime.Client.ReadBool(address.Trim());
            if (!result.IsSuccess)
            {
                runtime.Connected = false;
                runtime.Client.ConnectClose();
                throw new InvalidOperationException(string.Format("读取{0}信号失败：{1}", signalName, result.Message));
            }

            var currentValue = result.Content;
            if (!previousValue.HasValue)
            {
                previousValue = currentValue;
                AppendLogThreadSafe(string.Format("{0}信号初始值：{1}。", signalName, currentValue));
                return false;
            }
            if (previousValue.Value == currentValue)
            {
                return false;
            }

            previousValue = currentValue;
            AppendLogThreadSafe(string.Format("{0}信号变化为：{1}。", signalName, currentValue));
            return currentValue == runtime.Variables.ActiveValue;
        }

        /// <summary>
        /// 仅在指定PLC错误内容变化时写入日志，防止高频轮询重复输出相同错误。
        /// </summary>
        private void ReportPlcError(PlcConnectionRuntime runtime, string message)
        {
            if (string.Equals(runtime.LastError, message, StringComparison.Ordinal))
            {
                return;
            }

            runtime.LastError = message;
            UpdatePlcConnectionStatus(runtime);
            AppendLogThreadSafe(runtime.DisplayName + message);
        }

        /// <summary>
        /// 停止两套PLC轮询并关闭各自HSLCommunication连接。
        /// </summary>
        private void StopPlcCommunication()
        {
            StopPlcConnection(_plc1Runtime);
            StopPlcConnection(_plc2Runtime);
        }

        /// <summary>停止指定PLC的定时器和客户端，并清除边沿检测缓存。</summary>
        private void StopPlcConnection(PlcConnectionRuntime runtime)
        {
            if (runtime.PollingTimer != null)
            {
                runtime.PollingTimer.Dispose();
                runtime.PollingTimer = null;
            }
            lock (runtime.SyncRoot)
            {
                if (runtime.Client != null)
                {
                    runtime.Client.ConnectClose();
                    runtime.Client = null;
                }

                runtime.Connected = false;
                runtime.LastError = string.Empty;
                runtime.LastStartSignal = null;
                runtime.LastEndSignal = null;
            }
            UpdatePlcConnectionStatus(runtime);
        }

        private void RuntimeContextService_CurrentProjectChanged(AppRuntimeContext context)
        {
            StopPlcCommunication();
            _runtimeIntegrationKey = string.Empty;
            StopOfflineVideoTest(false);
            StopMultiCameraRuntime(false);
            foreach (var preview in _multiCameraPreviews.Values)
            {
                preview.StopPreview();
            }
            StopFrameDetection(false);
            _camera1Preview.StopPreview();
            _camera2Preview.StopPreview();
            _camera1Connected = false;
            _camera2Connected = false;
            ApplyRuntimeContext(context, true);
            RefreshCurrentProjectStatistics();
            if (_mainFormShown && !IsDisposed)
            {
                BeginInvoke(new Action(InitializeCameraPreviewsOnStartup));
            }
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
            if (!_frameDetectionEnabled || !_aidtDetectionClients.ContainsKey(cameraIndex) || frame == null)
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
                    var detectionClient = GetAidtDetectionClient(cameraIndex);
                    var detections = FilterDetectionsByCameraWorkAreaX(
                        cameraIndex,
                        detectionClient.Detect(frame, requestId =>
                            _aidtFrameCorrelationStore.Track("cam" + cameraIndex, requestId, frame)));
                    stopwatch.Stop();
                    bool resultIsCurrent;
                    lock (_inferenceQueueSync)
                    {
                        resultIsCurrent = _frameDetectionEnabled
                                          && frameGeneration == _detectionGeneration;
                    }

                    if (resultIsCurrent)
                    {
                        ApplySynchronousGunTipDetection(cameraIndex, detectionClient.LastRequestId, frame, detections);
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

        /// <summary>按启用相机数量切换单组双画面或双组四宫格，并隐藏未启用相机窗口。</summary>
        private void ConfigureCameraGrid(IEnumerable<int> cameraIndexes)
        {
            var visibleIndexes = new HashSet<int>((cameraIndexes ?? Enumerable.Empty<int>())
                .Where(index => index >= 1 && index <= 4)
                .Distinct());
            _visibleCameraIndexes.Clear();
            _visibleCameraIndexes.UnionWith(visibleIndexes);
            tableLayoutPanel3.SuspendLayout();
            try
            {
                for (var index = 0; index < _cameraPictureBoxes.Length; index++)
                {
                    var pictureBox = _cameraPictureBoxes[index];
                    var cameraIndex = index + 1;
                    pictureBox.Visible = visibleIndexes.Contains(cameraIndex);
                    pictureBox.Dock = DockStyle.None;
                    pictureBox.Anchor = AnchorStyles.None;
                    pictureBox.SizeMode = PictureBoxSizeMode.Zoom;
                    tableLayoutPanel3.SetColumnSpan(pictureBox, 1);
                    tableLayoutPanel3.SetRowSpan(pictureBox, 1);
                    tableLayoutPanel3.SetColumn(pictureBox, index % 2);
                    tableLayoutPanel3.SetRow(pictureBox, index / 2);
                }

                if (visibleIndexes.Count == 2)
                {
                    var row = 0;
                    foreach (var cameraIndex in visibleIndexes.OrderBy(index => index))
                    {
                        var pictureBox = _cameraPictureBoxes[cameraIndex - 1];
                        tableLayoutPanel3.SetColumn(pictureBox, 0);
                        tableLayoutPanel3.SetRow(pictureBox, row++);
                        tableLayoutPanel3.SetColumnSpan(pictureBox, 2);
                    }
                }
                else if (visibleIndexes.Count == 1)
                {
                    var pictureBox = _cameraPictureBoxes[visibleIndexes.Single() - 1];
                    tableLayoutPanel3.SetColumn(pictureBox, 0);
                    tableLayoutPanel3.SetRow(pictureBox, 0);
                    tableLayoutPanel3.SetColumnSpan(pictureBox, 2);
                    tableLayoutPanel3.SetRowSpan(pictureBox, 2);
                }
            }
            finally
            {
                tableLayoutPanel3.ResumeLayout(true);
            }
            ApplyVisibleCameraAspectRatios();
        }

        /// <summary>主预览区尺寸变化时重新计算可见相机窗口大小，持续保持源图宽高比。</summary>
        private void TableLayoutPanel3_Resize(object sender, EventArgs e)
        {
            ApplyVisibleCameraAspectRatios();
        }

        /// <summary>根据已缓存的真实帧尺寸调整当前可见窗口；首帧前默认使用16:9。</summary>
        private void ApplyVisibleCameraAspectRatios()
        {
            if (_cameraPictureBoxes == null || tableLayoutPanel3.ClientSize.Width <= 0 || tableLayoutPanel3.ClientSize.Height <= 0)
            {
                return;
            }

            foreach (var cameraIndex in _visibleCameraIndexes.ToList())
            {
                ApplyCameraAspectRatio(cameraIndex);
            }
        }

        /// <summary>把指定PictureBox在所属表格单元中按源图比例居中，剩余区域自然留黑。</summary>
        private void ApplyCameraAspectRatio(int cameraIndex)
        {
            if (cameraIndex < 1 || cameraIndex > 4 || _cameraPictureBoxes == null)
            {
                return;
            }

            var pictureBox = _cameraPictureBoxes[cameraIndex - 1];
            var position = tableLayoutPanel3.GetPositionFromControl(pictureBox);
            var columnWidths = tableLayoutPanel3.GetColumnWidths();
            var rowHeights = tableLayoutPanel3.GetRowHeights();
            var columnSpan = tableLayoutPanel3.GetColumnSpan(pictureBox);
            var rowSpan = tableLayoutPanel3.GetRowSpan(pictureBox);
            if (position.Column < 0 || position.Row < 0
                || position.Column + columnSpan > columnWidths.Length
                || position.Row + rowSpan > rowHeights.Length)
            {
                return;
            }

            var availableWidth = columnWidths.Skip(position.Column).Take(columnSpan).Sum() - pictureBox.Margin.Horizontal;
            var availableHeight = rowHeights.Skip(position.Row).Take(rowSpan).Sum() - pictureBox.Margin.Vertical;
            Size sourceSize;
            lock (_cameraViewportSync)
            {
                if (!_cameraSourceSizes.TryGetValue(cameraIndex, out sourceSize))
                {
                    sourceSize = new Size(16, 9);
                }
            }
            pictureBox.Size = CalculateAspectFitSize(availableWidth, availableHeight, sourceSize.Width, sourceSize.Height);
        }

        /// <summary>计算图像完整装入容器且不改变宽高比时的最大显示尺寸。</summary>
        internal static Size CalculateAspectFitSize(int containerWidth, int containerHeight, int sourceWidth, int sourceHeight)
        {
            if (containerWidth <= 0 || containerHeight <= 0 || sourceWidth <= 0 || sourceHeight <= 0)
            {
                return Size.Empty;
            }

            var scale = Math.Min(containerWidth / (double)sourceWidth, containerHeight / (double)sourceHeight);
            return new Size(
                Math.Max(1, (int)Math.Floor(sourceWidth * scale)),
                Math.Max(1, (int)Math.Floor(sourceHeight * scale)));
        }

        /// <summary>仅在通道真实分辨率变化时刷新对应预览窗口比例，避免逐帧触发布局。</summary>
        private void UpdateCameraSourceSize(int cameraIndex, int width, int height)
        {
            if (cameraIndex < 1 || cameraIndex > 4 || width <= 0 || height <= 0)
            {
                return;
            }

            var nextSize = new Size(width, height);
            lock (_cameraViewportSync)
            {
                Size currentSize;
                if (_cameraSourceSizes.TryGetValue(cameraIndex, out currentSize) && currentSize == nextSize)
                {
                    return;
                }
                _cameraSourceSizes[cameraIndex] = nextSize;
            }

            if (IsDisposed || !IsHandleCreated)
            {
                return;
            }
            if (InvokeRequired)
            {
                BeginInvoke(new Action<int>(ApplyCameraAspectRatioIfVisible), cameraIndex);
                return;
            }
            ApplyCameraAspectRatioIfVisible(cameraIndex);
        }

        /// <summary>仅在指定通道属于当前布局时应用其最新宽高比。</summary>
        private void ApplyCameraAspectRatioIfVisible(int cameraIndex)
        {
            if (_visibleCameraIndexes.Contains(cameraIndex))
            {
                ApplyCameraAspectRatio(cameraIndex);
            }
        }

        /// <summary>
        /// 窗体显示后只登录项目中已启用的相机，不申请码流、不显示预览也不启动检测。
        /// </summary>
        private void InitializeCameraPreviewsOnStartup()
        {
            if (IsDisposed)
            {
                return;
            }

            var parameters = _runtimeContext == null
                ? new ProjectParameters()
                : _runtimeContext.CurrentProjectParameters.Clone();
            ProjectConfigurationNormalizer.Normalize(parameters);
            var connectionErrors = EnsureConfiguredCameraConnections(parameters, "初始化");
            var connectedCount = parameters.Cameras.Count(camera => camera != null
                && camera.Enabled
                && IsCameraConnected(GetCameraIndex(camera.CameraId)));
            RuntimeContextService.UpdateCurrentCameraState(state =>
            {
                state.IsConnected = connectedCount > 0;
                state.CameraName = connectedCount > 0 ? string.Format("{0}台相机已登录，等待开始取流", connectedCount) : "相机未连接";
            });
            UpdateCameraConnectionStatus(parameters);
            if (connectionErrors.Count > 0)
            {
                AppendLog(string.Format("相机初始化完成：成功{0}台，失败{1}台。", connectedCount, connectionErrors.Count));
            }
        }

        /// <summary>
        /// 登录所有已启用相机但不启动实时码流，返回登录失败的相机编号和原因。
        /// </summary>
        private Dictionary<int, string> EnsureConfiguredCameraConnections(ProjectParameters parameters, string operationName)
        {
            var errors = new Dictionary<int, string>();
            var enabledCameras = parameters.Cameras
                .Where(item => item != null && item.Enabled)
                .OrderBy(item => GetCameraIndex(item.CameraId))
                .ToList();
            ConfigureCameraGrid(enabledCameras.Select(item => GetCameraIndex(item.CameraId)));
            foreach (var camera in enabledCameras)
            {
                var cameraIndex = GetCameraIndex(camera.CameraId);
                try
                {
                    _multiCameraPreviews[cameraIndex].Connect(camera.Device);
                    AppendLog(string.Format("{0}：{1}登录成功，等待开始取流。", operationName, camera.DisplayName));
                }
                catch (Exception exception)
                {
                    errors[cameraIndex] = exception.Message;
                    AppendLog(string.Format("{0}：{1}登录失败：{2}", operationName, camera.DisplayName, exception.Message));
                }
                UpdateCameraConnectionStatus(parameters);
            }
            return errors;
        }

        /// <summary>
        /// 连接指定范围内已启用且尚未预览的相机；未指定范围时处理全部启用相机。
        /// </summary>
        private Dictionary<int, string> EnsureConfiguredCameraPreviews(
            ProjectParameters parameters,
            string operationName,
            IEnumerable<int> requestedCameraIndexes = null)
        {
            var errors = new Dictionary<int, string>();
            var requestedIndexes = requestedCameraIndexes == null
                ? null
                : new HashSet<int>(requestedCameraIndexes);
            var enabledCameras = parameters.Cameras
                .Where(item => item != null
                               && item.Enabled
                               && (requestedIndexes == null || requestedIndexes.Contains(GetCameraIndex(item.CameraId))))
                .OrderBy(item => GetCameraIndex(item.CameraId))
                .ToList();
            ConfigureCameraGrid(parameters.Cameras
                .Where(item => item != null && item.Enabled)
                .Select(item => GetCameraIndex(item.CameraId)));
            Ts_Camera.Text = string.Format("正在{0}相机...", operationName);
            Ts_Camera.BackColor = Color.Khaki;
            Ts_Camera.ForeColor = ResolveReadableStatusTextColor(Ts_Camera.BackColor);
            foreach (var camera in enabledCameras)
            {
                var cameraIndex = GetCameraIndex(camera.CameraId);
                if (IsCameraOnline(cameraIndex))
                {
                    continue;
                }

                try
                {
                    var staticImage = _cameraPictureBoxes[cameraIndex - 1].Image;
                    _cameraPictureBoxes[cameraIndex - 1].Image = null;
                    staticImage?.Dispose();
                    _multiCameraPreviews[cameraIndex].StartPreview(camera.Device, _cameraPictureBoxes[cameraIndex - 1].Handle);
                    _multiCameraConnected[cameraIndex] = true;
                    _lastCameraFrameTimestamps[cameraIndex] = DateTime.UtcNow;
                    AppendLog(string.Format("{0}：{1}已开始取流并显示在pictureBox{2}。", operationName, camera.DisplayName, cameraIndex));
                }
                catch (Exception exception)
                {
                    _multiCameraConnected[cameraIndex] = false;
                    errors[cameraIndex] = exception.Message;
                    AppendLog(string.Format("{0}：{1}连接失败：{2}", operationName, camera.DisplayName, exception.Message));
                }
                UpdateCameraConnectionStatus(parameters);
            }
            return errors;
        }

        /// <summary>
        /// 在底部状态栏区分相机未连接、已登录等待取流和正在取流三种状态。
        /// </summary>
        private void UpdateCameraConnectionStatus(ProjectParameters parameters)
        {
            var enabledIndexes = parameters.Cameras
                .Where(item => item != null && item.Enabled)
                .Select(item => GetCameraIndex(item.CameraId))
                .OrderBy(index => index)
                .ToList();
            Ts_Camera.Text = enabledIndexes.Count == 0
                ? "未启用相机"
                : string.Join(" | ", enabledIndexes.Select(index => string.Format(
                    "CAM{0} {1}",
                    index,
                    IsCameraOnline(index) ? "▶ 取流中" : IsCameraConnected(index) ? "● 已连接" : "× 未连接")));
            var connectedCount = enabledIndexes.Count(IsCameraConnected);
            Ts_Camera.BackColor = connectedCount == enabledIndexes.Count && connectedCount > 0
                ? Color.LightGreen
                : connectedCount > 0 ? Color.Khaki : Color.Red;
            Ts_Camera.ForeColor = ResolveReadableStatusTextColor(Ts_Camera.BackColor);
        }

        /// <summary>
        /// 校验2路/4路拓扑，逐台启动相机，并仅保留两台相机均在线的工件实例。
        /// </summary>
        private void Btn_StartMultiCamera_Click(object sender, EventArgs e)
        {
            if (_runMode == SoftwareRunMode.Offline)
            {
                StartOfflineCameraPreview();
                return;
            }

            StopOfflineVideoTest(false);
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
                EnsureAidtDetectionClientsInitialized();
                ConfigureCameraGrid(enabledCameras.Select(item => GetCameraIndex(item.CameraId)));
                RefreshWorkpieceStateMachines(parameters);
                connectionErrors = EnsureConfiguredCameraPreviews(parameters, "开始检测");
                lock (_inferenceQueueSync)
                {
                    _onlineDetectionSampleIntervalMilliseconds = parameters.ProductionConfig.DetectionSampleIntervalMilliseconds;
                    _frameDetectionEnabled = true;
                    _multiLatestFrames.Clear();
                    _multiLatestFrameGenerations.Clear();
                    _lastDetectionEnqueueTicks.Clear();
                    _multiInferenceTasks.Clear();
                    _multiInferenceWorkersRunning.Clear();
                    _multiInferenceWorkerGenerations.Clear();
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
                AppendLog(string.Format("多相机预览已启动：{0}。",
                    string.Join("、", runningWorkpieces.Select(item => "工件" + item))));
                AppendLog(string.Format("在线抽帧间隔：每台相机{0}ms。", _onlineDetectionSampleIntervalMilliseconds));
                if (parameters.ProductionConfig.AutomaticWorkpieceCaptureEnabled)
                {
                    AppendLog(string.Format(
                        "无PLC自动采集：等待时每{0}秒检测一次；双相机均为4个角点时开始；双相机角点全失持续{1}秒或录像达到{2}分钟时结束。",
                        parameters.ProductionConfig.AutomaticPresenceCheckIntervalSeconds,
                        parameters.ProductionConfig.AutomaticDepartureConfirmationSeconds,
                        parameters.ProductionConfig.MaximumAutomaticRecordingMinutes));
                }
                AppendLog(string.Format(
                    "枪嘴过滤：目标框置信度≥{0:0.00}，关键点置信度≥{1:0.00}，工件四角点边界外扩{2}px。",
                    parameters.ProductionConfig.GunDetectionMinimumConfidence,
                    parameters.ProductionConfig.GunKeypointMinimumConfidence,
                    parameters.ProductionConfig.WorkpieceBoundaryTolerancePixels));
                foreach (var camera in enabledCameras.Where(item => item.WorkAreaMinimumX > 0 || item.WorkAreaMaximumX > 0))
                {
                    AppendLog(string.Format(
                        "{0}检测工作区域：X最小值={1}，X最大值={2}（0表示该侧不限）。",
                        camera.CameraId,
                        camera.WorkAreaMinimumX,
                        camera.WorkAreaMaximumX));
                }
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
        /// 离线模式下连接所有已启用的真实相机，仅显示主码流预览，不连接PLC或启动抽帧推理。
        /// </summary>
        private void StartOfflineCameraPreview()
        {
            StopPlcCommunication();
            StopOfflineVideoTest(false);
            var parameters = _runtimeContext == null
                ? new ProjectParameters()
                : _runtimeContext.CurrentProjectParameters.Clone();
            ProjectConfigurationNormalizer.Normalize(parameters);
            var enabledCameras = parameters.Cameras
                .Where(item => item != null && item.Enabled)
                .OrderBy(item => GetCameraIndex(item.CameraId))
                .ToList();
            if (enabledCameras.Count == 0)
            {
                MessageBox.Show(this, "当前项目没有启用的相机。", "离线预览", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                ConfigureCameraGrid(enabledCameras.Select(item => GetCameraIndex(item.CameraId)));
                lock (_inferenceQueueSync)
                {
                    _frameDetectionEnabled = false;
                    _multiLatestFrames.Clear();
                    _multiLatestFrameGenerations.Clear();
                    _lastDetectionEnqueueTicks.Clear();
                }

                EnsureConfiguredCameraPreviews(parameters, "离线预览");
                var connectedIndexes = enabledCameras
                    .Select(camera => GetCameraIndex(camera.CameraId))
                    .Where(IsCameraOnline)
                    .ToList();

                if (connectedIndexes.Count == 0)
                {
                    throw new InvalidOperationException("所有已启用相机均连接失败，无法开始离线预览。");
                }

                RuntimeContextService.UpdateCurrentCameraState(state =>
                {
                    state.IsConnected = true;
                    state.CameraName = string.Join("；", connectedIndexes.Select(index => "CAM" + index + "离线预览"));
                });
                RuntimeContextService.StartDetection("离线相机预览");
                Ts_Camera.Text = string.Format("离线预览 | 已连接{0}台 | 不执行抽帧推理", connectedIndexes.Count);
                AppendLog("离线模式仅显示真实相机主码流，不连接PLC、不执行抽帧推理。");
                UpdateMediaButtonState();
            }
            catch (Exception exception)
            {
                StopMultiCameraRuntime(false);
                RuntimeContextService.UpdateCurrentCameraState(state => state.IsConnected = false);
                RuntimeContextService.StopDetection();
                AppendLog("启动离线相机预览失败：" + exception.Message);
                MessageBox.Show(this, exception.Message, "离线预览失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        /// <summary>
        /// 停止全部相机、清空触发缓存并结束当前双工件检测任务。
        /// </summary>
        private void Btn_StopMultiCamera_Click(object sender, EventArgs e)
        {
            if (_offlineVideoTestRunning)
            {
                StopOfflineVideoTest(false, true);
                return;
            }
            StopMultiCameraRuntime(false, true);
            UpdateRuntimeCameraConnectionState();
            RuntimeContextService.StopDetection();
            AppendLog(_runMode == SoftwareRunMode.Offline
                ? "离线相机预览已停止。"
                : "多相机实时预览和检测已停止。");
        }

        /// <summary>
        /// 在停止当前运行任务后切换在线/离线模式，并将选择保存到当前项目。
        /// </summary>
        private void Btn_OfflineVideoTest_Click(object sender, EventArgs e)
        {
            StopOfflineVideoTest(false);
            StopMultiCameraRuntime(false, true);
            RuntimeContextService.UpdateCurrentCameraState(state => state.IsConnected = false);
            RuntimeContextService.StopDetection();
            var nextMode = _runMode == SoftwareRunMode.Online
                ? SoftwareRunMode.Offline
                : SoftwareRunMode.Online;
            RuntimeContextService.UpdateCurrentProjectParameters(parameters =>
            {
                parameters.RuntimeMode = parameters.RuntimeMode ?? new RuntimeModeConfig();
                parameters.RuntimeMode.Mode = nextMode;
            });
            AppendLog(nextMode == SoftwareRunMode.Online
                ? "已切换到在线模式：启动时连接真实相机和S7-1500。"
                : "已切换到离线模式：启动时仅预览真实相机主码流，PLC和抽帧推理保持停止。");
        }

        /// <summary>选择单张本地图片并固定通过CAM1 AIDT通道执行一次通用诊断检测。</summary>
        private async void OfflineImageInferenceToolStripMenuItem_Click(object sender, EventArgs e)
        {
            const int cameraIndex = 1;

            using (var dialog = new OpenFileDialog
            {
                Title = string.Format("选择CAM{0}离线检测图片", cameraIndex),
                Filter = "图片文件|*.jpg;*.jpeg;*.png;*.bmp;*.tif;*.tiff|所有文件|*.*",
                CheckFileExists = true,
                Multiselect = false,
                RestoreDirectory = true
            })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }

                try
                {
                    StopOfflineVideoTest(false);
                    StopMultiCameraRuntime(false, true);
                    RuntimeContextService.StopDetection();
                    EnsureAidtDetectionClientsInitialized();
                    ConfigureCameraGrid(new[] { cameraIndex });
                    Ts_Camera.Text = string.Format("CAM{0}离线读图 / AIDT检测中...", cameraIndex);
                    Ts_Camera.BackColor = Color.Khaki;
                    Ts_Camera.ForeColor = ResolveReadableStatusTextColor(Ts_Camera.BackColor);

                    using (var inputBitmap = LoadOfflineDetectionBitmap(dialog.FileName))
                    {
                        UpdateCameraSourceSize(cameraIndex, inputBitmap.Width, inputBitmap.Height);
                        var client = GetAidtDetectionClient(cameraIndex);
                        var stopwatch = Stopwatch.StartNew();
                        var detections = await Task.Run(() => client.Detect(inputBitmap));
                        stopwatch.Stop();
                        var resultBitmap = DrawOfflineImageDetections(inputBitmap, detections);
                        var target = _cameraPictureBoxes[cameraIndex - 1];
                        foreach (var pictureBox in _cameraPictureBoxes.Where(pictureBox => !ReferenceEquals(pictureBox, target)))
                        {
                            var hiddenImage = pictureBox.Image;
                            pictureBox.Image = null;
                            hiddenImage?.Dispose();
                        }
                        var previousImage = target.Image;
                        target.SizeMode = PictureBoxSizeMode.Zoom;
                        target.Image = resultBitmap;
                        previousImage?.Dispose();

                        var keypointCount = detections.Count(detection => detection != null && detection.Keypoint.HasValue);
                        Ts_Camera.Text = string.Format(
                            "CAM{0}离线读图 | 目标{1} | 关键点{2} | {3:0.0}ms",
                            cameraIndex,
                            detections.Count,
                            keypointCount,
                            stopwatch.Elapsed.TotalMilliseconds);
                        Ts_Camera.BackColor = Color.Green;
                        Ts_Camera.ForeColor = ResolveReadableStatusTextColor(Ts_Camera.BackColor);
                        AppendLog(string.Format(
                            "CAM{0}离线读图检测完成：文件={1}，request_id={2}，目标={3}，关键点={4}，耗时={5:0.0}ms。",
                            cameraIndex,
                            dialog.FileName,
                            client.LastRequestId,
                            detections.Count,
                            keypointCount,
                            stopwatch.Elapsed.TotalMilliseconds));
                        var response = client.LastRawResponse ?? string.Empty;
                        AppendLog("AIDT离线读图回执：" + (response.Length <= 2000 ? response : response.Substring(0, 2000) + "...(已截断)"));
                    }
                }
                catch (Exception exception)
                {
                    Ts_Camera.Text = string.Format("CAM{0}离线读图失败", cameraIndex);
                    Ts_Camera.BackColor = Color.Red;
                    Ts_Camera.ForeColor = ResolveReadableStatusTextColor(Ts_Camera.BackColor);
                    AppendLog(string.Format("CAM{0}离线读图检测失败：{1}", cameraIndex, exception.Message));
                    MessageBox.Show(this, exception.Message, "离线读图检测失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                finally
                {
                    UpdateCameraOperationMenuItems();
                }
            }
        }

        /// <summary>无文件锁地加载图片，并统一转换为AIDT需要的24位BGR像素格式。</summary>
        private static Bitmap LoadOfflineDetectionBitmap(string filePath)
        {
            using (var source = Image.FromFile(filePath))
            {
                var bitmap = new Bitmap(source.Width, source.Height, PixelFormat.Format24bppRgb);
                using (var graphics = Graphics.FromImage(bitmap))
                {
                    graphics.DrawImage(source, new Rectangle(0, 0, bitmap.Width, bitmap.Height));
                }
                return bitmap;
            }
        }

        /// <summary>在离线图片副本上绘制AIDT检测框及keypoints十字点，不写入原始图片。</summary>
        private static Bitmap DrawOfflineImageDetections(
            Bitmap source,
            IReadOnlyList<YoloDetectionBox> detections)
        {
            var result = new Bitmap(source);
            using (var graphics = Graphics.FromImage(result))
            using (var labelFont = new Font("微软雅黑", Math.Max(9F, source.Width / 140F), FontStyle.Bold))
            {
                graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                var lineWidth = Math.Max(2F, source.Width / 800F);
                foreach (var detection in detections ?? Array.Empty<YoloDetectionBox>())
                {
                    if (detection == null)
                    {
                        continue;
                    }

                    var isTool = string.Equals(detection.Label, "maoqiang", StringComparison.OrdinalIgnoreCase);
                    var color = isTool ? Color.OrangeRed : Color.DeepSkyBlue;
                    using (var pen = new Pen(color, lineWidth))
                    {
                        graphics.DrawRectangle(
                            pen,
                            detection.Bounds.X,
                            detection.Bounds.Y,
                            detection.Bounds.Width,
                            detection.Bounds.Height);
                        if (detection.Keypoint.HasValue)
                        {
                            var point = detection.Keypoint.Value;
                            var halfLength = Math.Max(8F, source.Width / 100F);
                            graphics.DrawLine(pen, point.X - halfLength, point.Y, point.X + halfLength, point.Y);
                            graphics.DrawLine(pen, point.X, point.Y - halfLength, point.X, point.Y + halfLength);
                        }
                    }

                    if (!isTool)
                    {
                        var label = string.Format("{0} {1:0.00}", detection.Label, detection.Confidence);
                        var labelSize = graphics.MeasureString(label, labelFont);
                        var labelTop = Math.Max(0F, detection.Bounds.Top - labelSize.Height);
                        using (var background = new SolidBrush(Color.FromArgb(180, color)))
                        using (var foreground = new SolidBrush(Color.White))
                        {
                            graphics.FillRectangle(background, detection.Bounds.Left, labelTop, labelSize.Width, labelSize.Height);
                            graphics.DrawString(label, labelFont, foreground, detection.Bounds.Left, labelTop);
                        }
                    }
                }
            }
            return result;
        }

        /// <summary>
        /// 根据菜单Tag选择PLC1的CAM1/2或PLC2的CAM3/4录像，并启动同步离线闭环测试。
        /// </summary>
        private async void OfflineDualVideoToolStripMenuItem_Click(object sender, EventArgs e)
        {
            var item = sender as ToolStripMenuItem;
            var firstCameraIndex = item != null && item.Tag != null && int.TryParse(item.Tag.ToString(), out var taggedIndex)
                ? taggedIndex
                : 1;
            var secondCameraIndex = firstCameraIndex + 1;
            string firstVideoPath;
            using (var firstCameraDialog = new OpenFileDialog
            {
                Title = string.Format("第1步：选择CAM{0}检测视频", firstCameraIndex),
                Filter = "视频文件|*.mp4;*.avi;*.dav;*.mkv;*.mov|所有文件|*.*",
                CheckFileExists = true,
                Multiselect = false,
                RestoreDirectory = true,
                InitialDirectory = ResolveDefaultOfflineVideoDirectory()
            })
            {
                if (firstCameraDialog.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }
                firstVideoPath = firstCameraDialog.FileName;
            }

            string secondVideoPath;
            using (var secondCameraDialog = new OpenFileDialog
            {
                Title = string.Format("第2步：选择CAM{0}检测视频", secondCameraIndex),
                Filter = "视频文件|*.mp4;*.avi;*.dav;*.mkv;*.mov|所有文件|*.*",
                CheckFileExists = true,
                Multiselect = false,
                RestoreDirectory = true,
                InitialDirectory = Path.GetDirectoryName(firstVideoPath) ?? ResolveDefaultOfflineVideoDirectory()
            })
            {
                if (secondCameraDialog.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }
                secondVideoPath = secondCameraDialog.FileName;
            }

            try
            {
                await StartDualOfflineAidtVideoInferenceAsync(
                    firstVideoPath,
                    secondVideoPath,
                    firstCameraIndex,
                    secondCameraIndex);
            }
            catch (Exception exception)
            {
                StopOfflineVideoTest(false, true);
                AppendLog("启动双视频同步测试失败：" + exception.Message);
                MessageBox.Show(this, exception.Message, "双视频同步测试失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        /// <summary>
        /// 按当前配方的启用孔位启动两个视频，并分别送入对应的AIDT Runtime。
        /// </summary>
        private Task StartDualOfflineAidtVideoInferenceAsync(
            string camera1VideoPath,
            string camera2VideoPath,
            int firstCameraIndex = 1,
            int secondCameraIndex = 2)
        {
            if (firstCameraIndex < 1 || firstCameraIndex > 4
                || secondCameraIndex != firstCameraIndex + 1
                || firstCameraIndex != 1 && firstCameraIndex != 3)
            {
                throw new ArgumentOutOfRangeException(nameof(firstCameraIndex), "双视频检测只支持CAM1+CAM2或CAM3+CAM4。");
            }
            var parameters = _runtimeContext == null
                ? new ProjectParameters()
                : _runtimeContext.CurrentProjectParameters.Clone();
            var orderedActions = parameters.SopActions
                .Where(action => action != null && action.Enabled)
                .OrderBy(action => action.StepNo)
                .Select(action => action.Clone())
                .ToList();
            if (orderedActions.Count == 0)
            {
                throw new InvalidOperationException("当前SOP配方没有启用的孔位，无法启动双视频验证。");
            }
            ValidateReferenceCoordinateConfiguration(parameters, new[]
            {
                "CAM" + firstCameraIndex,
                "CAM" + secondCameraIndex
            });

            StopPlcCommunication();
            StopMultiCameraRuntime(false, true);
            RuntimeContextService.UpdateCurrentCameraState(state => state.IsConnected = false);
            RuntimeContextService.StopDetection();
            EnsureAidtDetectionClientsInitialized();
            PrepareOfflinePlaybackLayout(firstCameraIndex, secondCameraIndex);

            int generation;
            lock (_offlineVideoSync)
            {
                _offlineVideoGeneration++;
                generation = _offlineVideoGeneration;
                _offlineFrameQueues.Clear();
                _offlineVideoTestRunning = true;
                _offlineUseAidtInference = true;
                _offlineDualVideoMode = true;
                _offlineAidtCameraIndex = firstCameraIndex;
                _offlinePrimaryCameraIndex = firstCameraIndex;
                _offlineSecondaryCameraIndex = secondCameraIndex;
                _offlineLastDetectionCount = -1;
                _offlineRawResponseLoggedCameras.Clear();
                _offlineGunResponseLoggedCameras.Clear();
                _offlineMissingGunKeypointLoggedCameras.Clear();
                _offlineLowDetectionConfidenceLoggedCameras.Clear();
                _offlineLowKeypointConfidenceLoggedCameras.Clear();
                _offlineOutsideBoundaryGunTipLoggedCameras.Clear();
                _lastSynchronousGunTipDiagnostics.Clear();
                _latestLiveHolePolygons.Clear();
                _latestLiveWorkpiecePolygons.Clear();
                _lockedSynchronousMappedPolygonCameras.Clear();
                _offlineEndedCameras.Clear();
                _preserveOfflineClosedLoopResult = false;
                _offlineCompletionPending = false;
                _offlineDetectionTasks.Clear();
                _offlineDetectionWorkersRunning.Clear();
                _offlineDetectionWorkerGenerations.Clear();
                _offlineTipSequenceState = new OfflineTipSequenceState
                {
                    OrderedActions = orderedActions,
                    SequenceMachine = new SopSequenceStateMachine(orderedActions)
                };
                _offlineTipSequenceState.CameraTimelineOffsets["CAM" + firstCameraIndex] = TimeSpan.Zero;
                _offlineTipSequenceState.CameraTimelineOffsets["CAM" + secondCameraIndex] = TimeSpan.Zero;
            }
            _latestAidtBusinessStates.Remove("device_a");
            ResetOfflineClosedLoopStatus();
            SetOfflineNativeRendering(firstCameraIndex, true);
            _offlineVideoPlayer.Start(camera1VideoPath, _cameraPictureBoxes[firstCameraIndex - 1].Handle);
            lock (_offlineVideoSync)
            {
                if (!_offlineVideoTestRunning || generation != _offlineVideoGeneration)
                {
                    return Task.CompletedTask;
                }
            }
            SetOfflineNativeRendering(secondCameraIndex, true);
            _offlineVideoPlayer2.Start(camera2VideoPath, _cameraPictureBoxes[secondCameraIndex - 1].Handle);
            RuntimeContextService.StartDetection(string.Format(
                "CAM{0}+CAM{1}双视频同步AIDT闭环检测",
                firstCameraIndex,
                secondCameraIndex));
            UpdateRunModeButtonState();
            UpdateCameraOperationMenuItems();
            Ts_Camera.Text = string.Format(
                "CAM{0}+CAM{1}同步AIDT检测中",
                firstCameraIndex,
                secondCameraIndex);
            AppendLog(string.Format("双视频同步闭环已启动：CAM{0}={1}", firstCameraIndex, camera1VideoPath));
            AppendLog(string.Format("双视频同步闭环：CAM{0}={1}", secondCameraIndex, camera2VideoPath));
            AppendLog("双视频使用相同时间轴直接启动，不再应用固定延时补偿。");
            AppendLog("双视频按原始速度播放，每200ms抽帧送入每路独立有界队列；AIDT短时抖动不丢证据，队列满时丢弃最旧帧保护原生画面。");
            AppendLog(string.Format(
                "离线枪嘴过滤：目标框置信度≥{0:0.00}，关键点置信度≥{1:0.00}，工件四角点边界外扩{2}px。",
                parameters.ProductionConfig.GunDetectionMinimumConfidence,
                parameters.ProductionConfig.GunKeypointMinimumConfidence,
                parameters.ProductionConfig.WorkpieceBoundaryTolerancePixels));
            return Task.CompletedTask;
        }

        /// <summary>把工件A状态列重置为待检测，作为一次新的双视频闭环周期。</summary>
        private void ResetOfflineClosedLoopStatus()
        {
            foreach (ListViewItem item in listView1.Items)
            {
                while (item.SubItems.Count <= 4)
                {
                    item.SubItems.Add("-");
                }
                item.SubItems[3].Text = "-";
                item.SubItems[4].Text = "待检测";
                item.SubItems[4].ForeColor = listView1.ForeColor;
            }
            var first = _offlineTipSequenceState == null || _offlineTipSequenceState.OrderedActions.Count == 0
                ? null
                : _offlineTipSequenceState.OrderedActions[0];
            var firstItem = listView1.Items.Cast<ListViewItem>().FirstOrDefault(item =>
                string.Equals((item.Tag as SopActionItem)?.HoleId, first?.HoleId, StringComparison.OrdinalIgnoreCase));
            if (firstItem != null)
            {
                firstItem.SubItems[4].Text = "当前步骤";
                firstItem.SubItems[4].ForeColor = Color.Gold;
                firstItem.EnsureVisible();
            }
        }

        /// <summary>
        /// 从菜单停止当前双视频离线检测，并按当前运行模式恢复PLC通信。
        /// </summary>
        private void StopOfflineVideoInferenceToolStripMenuItem_Click(object sender, EventArgs e)
        {
            StopOfflineVideoTest(false, true);
        }

        /// <summary>清除离线读图残留，并按即将播放的双相机通道重新建立双窗口布局。</summary>
        private void PrepareOfflinePlaybackLayout(params int[] cameraIndexes)
        {
            foreach (var pictureBox in _cameraPictureBoxes)
            {
                (pictureBox as NativeVideoPictureBox)?.EndNativeRendering();
                var staticImage = pictureBox.Image;
                pictureBox.Image = null;
                staticImage?.Dispose();
            }
            ConfigureCameraGrid(cameraIndexes ?? Array.Empty<int>());
        }

        /// <summary>切换指定预览窗口的原生视频绘制保护，避免PictureBox背景重绘覆盖PlayCtrl画面。</summary>
        private void SetOfflineNativeRendering(int cameraIndex, bool active)
        {
            if (cameraIndex < 1 || cameraIndex > 4 || _cameraPictureBoxes == null)
            {
                return;
            }
            var videoSurface = _cameraPictureBoxes[cameraIndex - 1] as NativeVideoPictureBox;
            if (videoSurface == null)
            {
                return;
            }
            if (active)
            {
                videoSurface.BeginNativeRendering();
            }
            else
            {
                videoSurface.EndNativeRendering();
            }
        }

        /// <summary>
        /// 从程序目录或当前目录向上查找仓库video文件夹，找不到时回退到当前目录。
        /// </summary>
        private static string ResolveDefaultOfflineVideoDirectory()
        {
            foreach (var startPath in new[] { Application.StartupPath, Environment.CurrentDirectory })
            {
                var directory = new DirectoryInfo(startPath);
                while (directory != null)
                {
                    var videoPath = Path.Combine(directory.FullName, "video");
                    if (Directory.Exists(videoPath))
                    {
                        return videoPath;
                    }
                    directory = directory.Parent;
                }
            }
            return Environment.CurrentDirectory;
        }

        /// <summary>检测开始前确认每台目标相机都已按固定顺序配置四个参考基准点。</summary>
        private static void ValidateReferenceCoordinateConfiguration(ProjectParameters parameters, IEnumerable<string> cameraIds)
        {
            ProjectConfigurationNormalizer.Normalize(parameters);
            foreach (var cameraId in cameraIds)
            {
                var camera = ProjectConfigurationNormalizer.FindCamera(parameters, cameraId);
                var corners = camera == null || camera.Localization == null
                    ? null
                    : camera.Localization.ReferenceCorners;
                if (corners == null || corners.Count != 4)
                {
                    throw new InvalidOperationException(cameraId + "尚未在SOP编辑界面设置4个基准点（左上、右上、右下、左下）。");
                }
            }
        }

        /// <summary>将离线抽帧写入每路有界队列并唤醒后台推理，队列满时丢弃最旧帧以保护播放流畅度。</summary>
        private void OfflineVideoPlayer_FrameSampled(object sender, DecodedVideoFrameEventArgs frame)
        {
            lock (_offlineVideoSync)
            {
                if (!_offlineVideoTestRunning)
                {
                    return;
                }
                var cameraIndex = _offlineDualVideoMode
                    ? (ReferenceEquals(sender, _offlineVideoPlayer2)
                        ? _offlineSecondaryCameraIndex
                        : _offlinePrimaryCameraIndex)
                    : _offlineAidtCameraIndex;
                UpdateCameraSourceSize(cameraIndex, frame.Width, frame.Height);
                Queue<DecodedVideoFrameEventArgs> frameQueue;
                if (!_offlineFrameQueues.TryGetValue(cameraIndex, out frameQueue))
                {
                    frameQueue = new Queue<DecodedVideoFrameEventArgs>();
                    _offlineFrameQueues[cameraIndex] = frameQueue;
                }
                if (frameQueue.Count >= OfflineInferenceQueueCapacity)
                {
                    frameQueue.Dequeue();
                }
                frameQueue.Enqueue(frame);
                if (_offlineDetectionWorkersRunning.Contains(cameraIndex))
                {
                    return;
                }
                var generation = _offlineVideoGeneration;
                _offlineDetectionWorkersRunning.Add(cameraIndex);
                _offlineDetectionWorkerGenerations[cameraIndex] = generation;
                _offlineDetectionTasks[cameraIndex] = Task.Run(
                    () => ProcessOfflineVideoFrames(cameraIndex, generation));
            }
        }

        /// <summary>按采样顺序独立消费指定相机的离线帧队列，避免AIDT短时抖动覆盖孔位证据。</summary>
        private void ProcessOfflineVideoFrames(int cameraIndex, int generation)
        {
            while (true)
            {
                DecodedVideoFrameEventArgs frame;
                lock (_offlineVideoSync)
                {
                    int activeGeneration;
                    if (generation != _offlineVideoGeneration
                        || !_offlineDetectionWorkerGenerations.TryGetValue(cameraIndex, out activeGeneration)
                        || activeGeneration != generation)
                    {
                        return;
                    }
                    Queue<DecodedVideoFrameEventArgs> frameQueue;
                    if (!_offlineVideoTestRunning
                        || !_offlineFrameQueues.TryGetValue(cameraIndex, out frameQueue)
                        || frameQueue.Count == 0)
                    {
                        ReleaseOfflineInferenceWorker(cameraIndex, generation);
                        return;
                    }
                    frame = frameQueue.Dequeue();
                }

                ProcessOfflineAidtFrame(frame, cameraIndex, generation);
            }
        }

        /// <summary>仅释放同一测试代次的离线推理任务，避免停止后旧任务干扰新测试。</summary>
        private void ReleaseOfflineInferenceWorker(int cameraIndex, int generation)
        {
            int activeGeneration;
            if (_offlineDetectionWorkerGenerations.TryGetValue(cameraIndex, out activeGeneration)
                && activeGeneration == generation)
            {
                _offlineDetectionWorkersRunning.Remove(cameraIndex);
                _offlineDetectionWorkerGenerations.Remove(cameraIndex);
                _offlineDetectionTasks.Remove(cameraIndex);
            }
        }

        /// <summary>
        /// 将一帧离线视频发送到AIDT，并把对应request_id的返回框、耗时和完成帧率更新到界面。
        /// </summary>
        private void ProcessOfflineAidtFrame(DecodedVideoFrameEventArgs frame, int cameraIndex, int generation)
        {
            try
            {
                var detectionClient = GetAidtDetectionClient(cameraIndex);
                var stopwatch = Stopwatch.StartNew();
                var detections = FilterDetectionsByCameraWorkAreaX(
                    cameraIndex,
                    detectionClient.Detect(frame, requestId =>
                        _aidtFrameCorrelationStore.Track("cam" + cameraIndex, requestId, frame)));
                LogFirstOfflineAidtRawResponse(cameraIndex, detectionClient.LastRawResponse);
                LogFirstOfflineAidtGunResponse(cameraIndex, detectionClient.LastRawResponse);
                stopwatch.Stop();
                lock (_offlineVideoSync)
                {
                    if (!_offlineVideoTestRunning
                        || !_offlineUseAidtInference
                        || generation != _offlineVideoGeneration)
                    {
                        return;
                    }
                }
                ApplySynchronousGunTipDetection(cameraIndex, detectionClient.LastRequestId, frame, detections);
                var player = _offlineDualVideoMode && cameraIndex == _offlineSecondaryCameraIndex
                    ? _offlineVideoPlayer2
                    : _offlineVideoPlayer;
                player.UpdateDetectionOverlay(detections, frame.Width, frame.Height);
                var currentFps = RecordCompletedInference();
                ReportOfflineAidtDetectionStatus(
                    cameraIndex,
                    detections.Count,
                    stopwatch.Elapsed.TotalMilliseconds,
                    currentFps,
                    detectionClient.LastRequestId);
            }
            catch (Exception exception)
            {
                ReportOfflineAidtFailure(cameraIndex, generation, exception.Message);
            }
        }

        /// <summary>读取AIDT铆枪keypoints真实坐标作为十字点，并在UI线程执行显示与本地孔位判断。</summary>
        private void ApplySynchronousGunTipDetection(
            int cameraIndex,
            string requestId,
            DecodedVideoFrameEventArgs frame,
            IReadOnlyList<YoloDetectionBox> detections)
        {
            if (InvokeRequired)
            {
                BeginInvoke(new Action(() => ApplySynchronousGunTipDetection(
                    cameraIndex, requestId, frame, detections)));
                return;
            }
            if (frame != null)
            {
                TryUpdateSynchronousMappedHolePolygons(cameraIndex, detections);
            }
            var detectedGuns = (detections ?? Array.Empty<YoloDetectionBox>())
                .Where(item => item != null && string.Equals(item.Label, "maoqiang", StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(item => item.Confidence)
                .ToList();
            var parameters = _runtimeContext == null ? new ProjectParameters() : _runtimeContext.CurrentProjectParameters;
            var minimumDetectionConfidence = parameters.ProductionConfig.GunDetectionMinimumConfidence;
            var minimumKeypointConfidence = parameters.ProductionConfig.GunKeypointMinimumConfidence;
            var gunTips = SelectSynchronousGunTips(
                detectedGuns,
                minimumDetectionConfidence,
                minimumKeypointConfidence);
            if (gunTips.Count == 0 || frame == null)
            {
                var detectionConfidenceCount = detectedGuns.Count(item => item.Confidence >= minimumDetectionConfidence);
                var keypointCount = detectedGuns.Count(item => item.Confidence >= minimumDetectionConfidence && item.Keypoint.HasValue);
                if (detectedGuns.Count > detectionConfidenceCount
                    && _offlineLowDetectionConfidenceLoggedCameras.Add(cameraIndex))
                {
                    AppendLog(string.Format(
                        "CAM{0} 已过滤目标框置信度低于 {1:0.00} 的铆枪检测。",
                        cameraIndex,
                        minimumDetectionConfidence));
                }
                if (keypointCount > 0 && _offlineLowKeypointConfidenceLoggedCameras.Add(cameraIndex))
                {
                    AppendLog(string.Format(
                        "CAM{0} 已过滤关键点置信度低于 {1:0.00} 的铆枪检测。",
                        cameraIndex,
                        minimumKeypointConfidence));
                }
                else if (detectionConfidenceCount > 0 && _offlineMissingGunKeypointLoggedCameras.Add(cameraIndex))
                {
                    AppendLog(string.Format(
                        "CAM{0} AIDT检测到铆枪但回执缺少keypoints；该帧仅显示检测框，不参与SOP判断。",
                        cameraIndex));
                }
                return;
            }
            if (detectedGuns.Any(item => item.Confidence < minimumDetectionConfidence)
                && _offlineLowDetectionConfidenceLoggedCameras.Add(cameraIndex))
            {
                AppendLog(string.Format(
                    "CAM{0} 已过滤目标框置信度低于 {1:0.00} 的铆枪检测。",
                    cameraIndex,
                    minimumDetectionConfidence));
            }
            if (detectedGuns.Count(item => item.Confidence >= minimumDetectionConfidence && item.Keypoint.HasValue) > gunTips.Count
                && _offlineLowKeypointConfidenceLoggedCameras.Add(cameraIndex))
            {
                AppendLog(string.Format(
                    "CAM{0} 已过滤关键点置信度低于 {1:0.00} 的铆枪检测。",
                    cameraIndex,
                    minimumKeypointConfidence));
            }
            var cameraId = "CAM" + cameraIndex;
            IReadOnlyList<PointF> workpiecePolygon;
            if (!_latestLiveWorkpiecePolygons.TryGetValue(cameraId, out workpiecePolygon)
                || workpiecePolygon == null
                || workpiecePolygon.Count != 4)
            {
                return;
            }
            var boundaryTolerance = parameters.ProductionConfig.WorkpieceBoundaryTolerancePixels;
            var acceptedGunTips = gunTips
                .Where(tip => IsPointWithinExpandedQuadrilateral(workpiecePolygon, tip, boundaryTolerance))
                .ToList();
            if (acceptedGunTips.Count < gunTips.Count
                && _offlineOutsideBoundaryGunTipLoggedCameras.Add(cameraIndex))
            {
                AppendLog(string.Format(
                    "CAM{0} 已过滤工件四角点边界外超过 {1}px 的枪嘴关键点。",
                    cameraIndex,
                    boundaryTolerance));
            }
            if (acceptedGunTips.Count == 0)
            {
                UpdateGunTipCrosshair(cameraId, null, frame.Width, frame.Height);
                return;
            }
            ApplySynchronousGunTipPoints(
                cameraIndex,
                requestId,
                frame.Timestamp,
                frame.Width,
                frame.Height,
                acceptedGunTips);
        }

        /// <summary>按目标框和关键点双置信度返回同一帧内所有有效枪嘴，避免低质量检测参与SOP。</summary>
        internal static IReadOnlyList<PointF> SelectSynchronousGunTips(
            IEnumerable<YoloDetectionBox> detections,
            double minimumDetectionConfidence = 0D,
            double minimumKeypointConfidence = 0D)
        {
            return (detections ?? Enumerable.Empty<YoloDetectionBox>())
                .Where(item => item != null
                               && item.Keypoint.HasValue
                               && item.Confidence >= minimumDetectionConfidence
                               && item.KeypointConfidence >= minimumKeypointConfidence
                               && string.Equals(item.Label, "maoqiang", StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(item => item.KeypointConfidence)
                .ThenByDescending(item => item.Confidence)
                .Select(item => item.Keypoint.Value)
                .ToList();
        }

        /// <summary>
        /// 按当前相机配置的原图X坐标范围过滤AIDT结果，再交给角点映射和枪嘴判断。
        /// </summary>
        private IReadOnlyList<YoloDetectionBox> FilterDetectionsByCameraWorkAreaX(
            int cameraIndex,
            IEnumerable<YoloDetectionBox> detections)
        {
            var camera = FindConfiguredCamera(cameraIndex);
            return camera == null
                ? (detections ?? Enumerable.Empty<YoloDetectionBox>()).Where(item => item != null).ToList()
                : FilterDetectionsByWorkAreaX(
                    detections,
                    camera.WorkAreaMinimumX,
                    camera.WorkAreaMaximumX);
        }

        /// <summary>
        /// 使用关键点X坐标过滤目标；无关键点目标使用检测框中心X坐标，0边界表示该侧不限。
        /// </summary>
        internal static IReadOnlyList<YoloDetectionBox> FilterDetectionsByWorkAreaX(
            IEnumerable<YoloDetectionBox> detections,
            int minimumX,
            int maximumX)
        {
            var safeMinimumX = Math.Max(0, minimumX);
            var safeMaximumX = Math.Max(0, maximumX);
            if (safeMaximumX > 0 && safeMinimumX > safeMaximumX)
            {
                var swappedMinimumX = safeMaximumX;
                safeMaximumX = safeMinimumX;
                safeMinimumX = swappedMinimumX;
            }

            return (detections ?? Enumerable.Empty<YoloDetectionBox>())
                .Where(item => item != null)
                .Where(item =>
                {
                    var x = item.Keypoint.HasValue
                        ? item.Keypoint.Value.X
                        : item.Bounds.Left + item.Bounds.Width / 2F;
                    return (safeMinimumX == 0 || x >= safeMinimumX)
                           && (safeMaximumX == 0 || x <= safeMaximumX);
                })
                .ToList();
        }

        /// <summary>显示置信度最高的枪嘴，并让同一帧的所有枪嘴都参与孔位判断。</summary>
        private void ApplySynchronousGunTipPoints(
            int cameraIndex,
            string requestId,
            DateTime timestamp,
            int sourceWidth,
            int sourceHeight,
            IReadOnlyList<PointF> tips)
        {
            if (tips == null || tips.Count == 0)
            {
                return;
            }
            UpdateGunTipCrosshair("CAM" + cameraIndex, tips[0], sourceWidth, sourceHeight);
            foreach (var tip in tips)
            {
                ApplySynchronousGunTipPoint(cameraIndex, requestId, timestamp, sourceWidth, sourceHeight, tip, false);
            }
        }

        /// <summary>用当前帧4个AIDT基准点建立单应变换，并将本地参考图ROI按原孔号映射到实图。</summary>
        private void TryUpdateSynchronousMappedHolePolygons(
            int cameraIndex,
            IReadOnlyList<YoloDetectionBox> detections)
        {
            var cameraId = "CAM" + cameraIndex;
            if (_lockedSynchronousMappedPolygonCameras.Contains(cameraId))
            {
                return;
            }
            var parameters = _runtimeContext == null ? new ProjectParameters() : _runtimeContext.CurrentProjectParameters;
            var camera = ProjectConfigurationNormalizer.FindCamera(parameters, cameraId);
            var referenceCorners = camera == null || camera.Localization == null
                ? new List<ImagePointDefinition>()
                : camera.Localization.ReferenceCorners ?? new List<ImagePointDefinition>();
            if (referenceCorners.Count != 4)
            {
                return;
            }

            var uniqueJdCenters = new List<PointF>();
            foreach (var detection in (detections ?? Array.Empty<YoloDetectionBox>())
                         .Where(item => item != null
                                        && item.Keypoint.HasValue
                                        && string.Equals(item.Label, "jd", StringComparison.OrdinalIgnoreCase))
                         .OrderByDescending(item => item.KeypointConfidence)
                         .ThenByDescending(item => item.Confidence))
            {
                var center = detection.Keypoint.Value;
                if (uniqueJdCenters.All(existing => Math.Sqrt(
                        Math.Pow(existing.X - center.X, 2D) + Math.Pow(existing.Y - center.Y, 2D)) >= 40D))
                {
                    uniqueJdCenters.Add(center);
                }
            }
            if (uniqueJdCenters.Count != 4)
            {
                return;
            }

            var liveCorners = OrderWorkpieceCorners(uniqueJdCenters);
            ReferenceToLiveCoordinateMapper mapper;
            string reason;
            if (!ReferenceToLiveCoordinateMapper.TryCreate(
                    referenceCorners.Select(point => new PointF(point.X, point.Y)).ToList(),
                    liveCorners,
                    out mapper,
                    out reason))
            {
                return;
            }

            var polygons = new Dictionary<string, IReadOnlyList<PointF>>(StringComparer.OrdinalIgnoreCase);
            foreach (var action in parameters.SopActions.Where(item => item != null && item.Enabled))
            {
                var observation = action.GetCameraObservation(cameraId, false);
                IReadOnlyList<PointF> polygon;
                if (observation != null
                    && observation.Enabled
                    && mapper.TryTransformRoi(observation.Roi, out polygon))
                {
                    polygons[action.HoleId] = polygon;
                }
            }
            if (polygons.Count > 0)
            {
                _latestLiveHolePolygons[cameraId] = polygons;
                _latestLiveWorkpiecePolygons[cameraId] = liveCorners;
                _lockedSynchronousMappedPolygonCameras.Add(cameraId);
            }
        }

        /// <summary>把四个无序角点整理为左上、右上、右下、左下，供映射和工件边界过滤共用。</summary>
        private static IReadOnlyList<PointF> OrderWorkpieceCorners(IEnumerable<PointF> points)
        {
            var corners = (points ?? Enumerable.Empty<PointF>()).ToList();
            if (corners.Count != 4)
            {
                return Array.Empty<PointF>();
            }
            var top = corners.OrderBy(point => point.Y).Take(2).OrderBy(point => point.X).ToArray();
            var bottom = corners.OrderByDescending(point => point.Y).Take(2).OrderBy(point => point.X).ToArray();
            return new[] { top[0], top[1], bottom[1], bottom[0] };
        }

        /// <summary>判断关键点是否位于工件四边形内部或距其边缘不超过指定容差。</summary>
        internal static bool IsPointWithinExpandedQuadrilateral(
            IReadOnlyList<PointF> polygon,
            PointF point,
            double tolerancePixels)
        {
            if (polygon == null || polygon.Count < 3)
            {
                return false;
            }
            if (ReferenceToLiveCoordinateMapper.Contains(polygon, point))
            {
                return true;
            }
            var tolerance = Math.Max(0D, tolerancePixels);
            for (var index = 0; index < polygon.Count; index++)
            {
                var first = polygon[index];
                var second = polygon[(index + 1) % polygon.Count];
                if (DistanceToLineSegment(point, first, second) <= tolerance)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>计算图像点到线段的最短像素距离。</summary>
        private static double DistanceToLineSegment(PointF point, PointF first, PointF second)
        {
            var segmentX = second.X - first.X;
            var segmentY = second.Y - first.Y;
            var squaredLength = segmentX * segmentX + segmentY * segmentY;
            if (squaredLength <= double.Epsilon)
            {
                return Distance(point, first);
            }
            double ratio = ((point.X - first.X) * segmentX + (point.Y - first.Y) * segmentY) / squaredLength;
            ratio = Math.Max(0D, Math.Min(1D, ratio));
            var projection = new PointF(
                (float)(first.X + ratio * segmentX),
                (float)(first.Y + ratio * segmentY));
            return Distance(point, projection);
        }

        /// <summary>显示单帧枪嘴十字点，并仅用该点命中当前相机映射后的本地孔位多边形。</summary>
        private void ApplySynchronousGunTipPoint(
            int cameraIndex,
            string requestId,
            DateTime timestamp,
            int sourceWidth,
            int sourceHeight,
            PointF tip,
            bool updateCrosshair = true)
        {
            if (IsDisposed || !_offlineVideoTestRunning && !_frameDetectionEnabled)
            {
                return;
            }
            var cameraId = "CAM" + cameraIndex;
            if (updateCrosshair)
            {
                UpdateGunTipCrosshair(cameraId, tip, sourceWidth, sourceHeight);
            }
            IReadOnlyDictionary<string, IReadOnlyList<PointF>> polygons;
            if (!_latestLiveHolePolygons.TryGetValue(cameraId, out polygons))
            {
                return;
            }
            var roiRadius = Math.Max(1, (_runtimeContext == null
                ? new ProjectParameters()
                : _runtimeContext.CurrentProjectParameters).ProductionConfig.HoleRoiRadiusPixels);
            string nearestHoleId;
            double nearestDistance;
            var matchedHoleId = MatchGunTipToMappedHole(polygons, tip, roiRadius, out nearestHoleId, out nearestDistance);
            _latestGunTipHoleIds[cameraId] = matchedHoleId;
            var diagnostic = string.Format("同步十字点({0:0.0},{1:0.0})，命中={2}，最近={3}，中心距={4:0.0}px。",
                tip.X,
                tip.Y,
                string.IsNullOrWhiteSpace(matchedHoleId) ? "无" : matchedHoleId,
                string.IsNullOrWhiteSpace(nearestHoleId) ? "无" : nearestHoleId,
                nearestDistance);
            var diagnosticKey = (string.IsNullOrWhiteSpace(matchedHoleId) ? "-" : matchedHoleId)
                                + "|"
                                + (string.IsNullOrWhiteSpace(nearestHoleId) ? "-" : nearestHoleId);
            string previousDiagnostic;
            if (!_lastSynchronousGunTipDiagnostics.TryGetValue(cameraId, out previousDiagnostic)
                || !string.Equals(previousDiagnostic, diagnosticKey, StringComparison.Ordinal))
            {
                _lastSynchronousGunTipDiagnostics[cameraId] = diagnosticKey;
                AppendLog(cameraId + " " + diagnostic);
            }
            ReportCoordinateMappingState(cameraId, polygons.Count, matchedHoleId, tip);
            ProcessMappedGunTipObservation(cameraId, requestId, matchedHoleId, timestamp);
        }

        /// <summary>将已匹配的枪嘴孔位路由到离线测试或当前在线工件周期。</summary>
        private void ProcessMappedGunTipObservation(string cameraId, string requestId, string matchedHoleId, DateTime timestamp)
        {
            if (string.IsNullOrWhiteSpace(matchedHoleId))
            {
                return;
            }
            if (_offlineDualVideoMode)
            {
                ProcessOfflineTipSequence(cameraId, requestId, matchedHoleId, timestamp);
                return;
            }
            ProcessOnlineTipSequence(cameraId, requestId, matchedHoleId, timestamp);
        }

        /// <summary>在活动工件周期内累计枪嘴停留，不再依赖铆枪开始或完成信号。</summary>
        private void ProcessOnlineTipSequence(string cameraId, string requestId, string matchedHoleId, DateTime timestamp)
        {
            var parameters = _runtimeContext == null ? new ProjectParameters() : _runtimeContext.CurrentProjectParameters;
            var camera = ProjectConfigurationNormalizer.FindCamera(parameters, cameraId);
            var workpieceSlotId = camera == null ? string.Empty : camera.WorkpieceSlotId;
            if (string.IsNullOrWhiteSpace(workpieceSlotId))
            {
                return;
            }

            lock (_sopSequenceSync)
            {
                WorkpieceCycleRuntimeState cycle;
                if (!_workpieceCycles.TryGetValue(workpieceSlotId, out cycle) || !cycle.IsActive)
                {
                    return;
                }
                OfflineTipSequenceState state;
                if (!_onlineTipSequenceStates.TryGetValue(workpieceSlotId, out state))
                {
                    state = new OfflineTipSequenceState
                    {
                        OrderedActions = parameters.SopActions
                            .Where(action => action != null && action.Enabled)
                            .Select(action => action.Clone())
                            .ToList(),
                        SequenceMachine = GetWorkpieceStateMachine(workpieceSlotId)
                    };
                    _onlineTipSequenceStates[workpieceSlotId] = state;
                }
                ProcessTipHoldObservation(
                    state,
                    state.SequenceMachine,
                    cameraId,
                    requestId,
                    matchedHoleId,
                    NormalizeUtcTimestamp(timestamp),
                    false,
                    workpieceSlotId);
            }
        }

        /// <summary>把在线枪嘴停留结果写入工件周期和现有SOP列表。</summary>
        private void ApplyOnlineTipSequenceResult(
            string workpieceSlotId,
            OfflineTipSequenceState state,
            SopSequenceJudgeResult result)
        {
            WorkpieceCycleRuntimeState cycle;
            if (_workpieceCycles.TryGetValue(workpieceSlotId, out cycle))
            {
                cycle.HasActionEvaluation = true;
                cycle.HasSequenceError = cycle.HasSequenceError || result.IsNg || state.SequenceErrorHoleIds.Count > 0;
            }
            ApplyWorkpieceSopResultToUi(workpieceSlotId, result, _sopSequenceVersion);
            AppendLog(string.Format("工件{0}枪嘴停留判定：{1}", workpieceSlotId, result.Message));
        }

        /// <summary>格式化每条通路当前等待的孔位，供离线状态栏显示。</summary>
        private static string FormatCurrentLaneSteps(SopSequenceStateMachine sequenceMachine)
        {
            if (sequenceMachine == null)
            {
                return "无有效SOP";
            }
            var steps = sequenceMachine.CurrentSteps
                .Select(step => string.Format("通路{0}:{1}", step.LaneId, step.HoleId))
                .ToList();
            return steps.Count == 0 ? "已完成" : string.Join(" | ", steps);
        }

        /// <summary>以枪嘴十字点匹配映射孔位；结合相邻孔距自适应补偿单应映射的局部残差。</summary>
        private static string MatchGunTipToMappedHole(
            IReadOnlyDictionary<string, IReadOnlyList<PointF>> polygons,
            PointF tip,
            int roiRadius,
            out string nearestHoleId,
            out double nearestDistance)
        {
            nearestHoleId = string.Empty;
            nearestDistance = double.PositiveInfinity;
            var centers = new Dictionary<string, PointF>(StringComparer.OrdinalIgnoreCase);
            var containingHoleIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var pair in polygons)
            {
                if (pair.Value == null || pair.Value.Count == 0)
                {
                    continue;
                }
                var centerX = pair.Value.Average(point => point.X);
                var centerY = pair.Value.Average(point => point.Y);
                centers[pair.Key] = new PointF(centerX, centerY);
                var dx = tip.X - centerX;
                var dy = tip.Y - centerY;
                var distance = Math.Sqrt(dx * dx + dy * dy);
                if (distance < nearestDistance)
                {
                    nearestDistance = distance;
                    nearestHoleId = pair.Key;
                }
                if (ReferenceToLiveCoordinateMapper.Contains(pair.Value, tip)
                    || Math.Abs(dx) <= roiRadius && Math.Abs(dy) <= roiRadius)
                {
                    containingHoleIds.Add(pair.Key);
                }
            }
            if (containingHoleIds.Count > 0)
            {
                return containingHoleIds.OrderBy(holeId => Distance(tip, centers[holeId])).First();
            }
            if (string.IsNullOrWhiteSpace(nearestHoleId) || centers.Count < 2)
            {
                return string.Empty;
            }

            var nearestHoleKey = nearestHoleId;
            var nearestCenter = centers[nearestHoleKey];
            var localHoleSpacing = centers
                .Where(pair => !string.Equals(pair.Key, nearestHoleKey, StringComparison.OrdinalIgnoreCase))
                .Min(pair => Distance(nearestCenter, pair.Value));
            var adaptiveTolerance = Math.Min(60D, Math.Max(roiRadius, localHoleSpacing * 0.80D));
            return nearestDistance <= adaptiveTolerance ? nearestHoleId : string.Empty;
        }

        /// <summary>计算两个图像点之间的欧氏距离。</summary>
        private static double Distance(PointF first, PointF second)
        {
            var dx = first.X - second.X;
            var dy = first.Y - second.Y;
            return Math.Sqrt(dx * dx + dy * dy);
        }

        /// <summary>每次离线测试为每台相机记录一次同步回执，便于核对是否包含枪嘴关键点字段。</summary>
        private void LogFirstOfflineAidtRawResponse(int cameraIndex, string rawResponse)
        {
            lock (_offlineVideoSync)
            {
                if (_offlineRawResponseLoggedCameras.Contains(cameraIndex))
                {
                    return;
                }
                _offlineRawResponseLoggedCameras.Add(cameraIndex);
            }
            AppendLog(string.Format("CAM{0} AIDT同步回执字段诊断：{1}", cameraIndex,
                string.IsNullOrWhiteSpace(rawResponse) ? "<empty>" : rawResponse));
        }

        /// <summary>记录首个包含枪嘴类别或关键点字段的同步回执，核对AIDT客户端十字点来源。</summary>
        private void LogFirstOfflineAidtGunResponse(int cameraIndex, string rawResponse)
        {
            if (string.IsNullOrWhiteSpace(rawResponse)
                || (rawResponse.IndexOf("maoqiang", StringComparison.OrdinalIgnoreCase) < 0
                    && rawResponse.IndexOf("tip_xy", StringComparison.OrdinalIgnoreCase) < 0
                    && rawResponse.IndexOf("keypoint", StringComparison.OrdinalIgnoreCase) < 0))
            {
                return;
            }
            lock (_offlineVideoSync)
            {
                if (_offlineGunResponseLoggedCameras.Contains(cameraIndex))
                {
                    return;
                }
                _offlineGunResponseLoggedCameras.Add(cameraIndex);
            }
            AppendLog(string.Format("CAM{0} AIDT首个枪嘴同步回执：{1}", cameraIndex, rawResponse));
        }

        /// <summary>
        /// 在首次离线AIDT异常后停止播放和推理，并在状态栏与日志显示可诊断原因。
        /// </summary>
        private void ReportOfflineAidtFailure(int cameraIndex, int generation, string message)
        {
            lock (_offlineVideoSync)
            {
                if (!_offlineVideoTestRunning
                    || !_offlineUseAidtInference
                    || generation != _offlineVideoGeneration)
                {
                    return;
                }
                _offlineUseAidtInference = false;
            }
            if (IsDisposed || !IsHandleCreated)
            {
                return;
            }

            BeginInvoke(new Action(() =>
            {
                lock (_offlineVideoSync)
                {
                    if (!_offlineVideoTestRunning || generation != _offlineVideoGeneration)
                    {
                        return;
                    }
                }
                StopOfflineVideoTest(false, true);
                Ts_Camera.Text = string.Format("CAM{0}离线检测失败", cameraIndex);
                AppendLog(string.Format("CAM{0}离线AIDT检测失败：{1}", cameraIndex, message));
            }));
        }

        /// <summary>
        /// 在UI线程显示离线AIDT目标数量、单帧耗时、处理帧率和对应请求编号。
        /// </summary>
        private void ReportOfflineAidtDetectionStatus(
            int cameraIndex,
            int detectionCount,
            double elapsedMilliseconds,
            double currentFps,
            string requestId)
        {
            if (IsDisposed || !IsHandleCreated)
            {
                return;
            }

            BeginInvoke(new Action(() =>
            {
                if (!_offlineVideoTestRunning
                    || !_offlineUseAidtInference
                    || (!_offlineDualVideoMode && cameraIndex != _offlineAidtCameraIndex))
                {
                    return;
                }

                _latestInferenceMilliseconds = elapsedMilliseconds;
                _currentDetectionFps = currentFps;
                var localCompleted = _offlineTipSequenceState == null ? 0 : _offlineTipSequenceState.CompletedHoleIds.Count;
                var localTotal = _offlineTipSequenceState == null ? 54 : _offlineTipSequenceState.OrderedActions.Count;
                var localCurrent = _offlineTipSequenceState == null
                    ? "-"
                    : FormatCurrentLaneSteps(_offlineTipSequenceState.SequenceMachine);
                Ts_Camera.Text = _offlineDualVideoMode
                    ? string.Format("本地枪嘴SOP {0}/{1} | 当前{2} | CAM{3} | {4:0.0} FPS",
                        localCompleted, localTotal, localCurrent, cameraIndex, currentFps)
                    : string.Format("CAM{0}离线AIDT | target:{1} | {2:0.0}ms | {3:0.0} FPS", cameraIndex, detectionCount, elapsedMilliseconds, currentFps);
                if (_offlineLastDetectionCount != detectionCount)
                {
                    _offlineLastDetectionCount = detectionCount;
                    AppendLog(string.Format("CAM{0}离线AIDT返回目标：{1}个；request_id={2}。", cameraIndex, detectionCount, requestId));
                }
            }));
        }

        /// <summary>接收PlayCtrl文件结束通知，并切回未运行状态。</summary>
        private void OfflineVideoPlayer_PlaybackEnded(object sender, EventArgs e)
        {
            if (IsDisposed || !IsHandleCreated)
            {
                return;
            }
            var cameraIndex = ReferenceEquals(sender, _offlineVideoPlayer2)
                ? _offlineSecondaryCameraIndex
                : _offlinePrimaryCameraIndex;
            BeginInvoke(new Action<int>(HandleOfflineVideoPlaybackEnded), cameraIndex);
        }

        /// <summary>双视频等待两路都结束，单视频则立即停止并结算当前结果。</summary>
        private void HandleOfflineVideoPlaybackEnded(int cameraIndex)
        {
            if (!_offlineVideoTestRunning)
            {
                return;
            }
            if (_offlineDualVideoMode)
            {
                _offlineEndedCameras.Add(cameraIndex);
                AppendLog(string.Format("CAM{0}离线视频播放完成，等待另一相机。", cameraIndex));
                if (_offlineEndedCameras.Count < 2)
                {
                    return;
                }
                BeginCompleteDualOfflineAfterInferenceDrain();
                return;
            }
            StopOfflineVideoTest(false, true, _offlineDualVideoMode);
            AppendLog("离线视频播放完成，抽帧推理已停止。");
        }

        /// <summary>两段视频均结束后启动一次后台等待，确保最后的并行推理结果先进入UI状态机。</summary>
        private void BeginCompleteDualOfflineAfterInferenceDrain()
        {
            int generation;
            lock (_offlineVideoSync)
            {
                if (_offlineCompletionPending)
                {
                    return;
                }
                _offlineCompletionPending = true;
                generation = _offlineVideoGeneration;
            }
            Task.Run(() => WaitForOfflineInferenceDrain(generation));
        }

        /// <summary>有限等待两路有界帧队列和推理任务排空，再通知UI线程结算离线闭环。</summary>
        private void WaitForOfflineInferenceDrain(int generation)
        {
            var timeout = Stopwatch.StartNew();
            while (timeout.Elapsed < TimeSpan.FromSeconds(10))
            {
                bool drained;
                lock (_offlineVideoSync)
                {
                    if (!_offlineVideoTestRunning || generation != _offlineVideoGeneration)
                    {
                        return;
                    }
                    drained = _offlineFrameQueues.Values.All(queue => queue.Count == 0)
                              && _offlineDetectionWorkersRunning.Count == 0;
                }
                if (drained)
                {
                    break;
                }
                System.Threading.Thread.Sleep(20);
            }
            if (!IsDisposed && IsHandleCreated)
            {
                BeginInvoke(new Action<int>(CompleteDualOfflineAfterInferenceDrain), generation);
            }
        }

        /// <summary>在UI线程应用所有已排队枪嘴结果并冻结最终54孔闭环状态。</summary>
        private void CompleteDualOfflineAfterInferenceDrain(int generation)
        {
            lock (_offlineVideoSync)
            {
                if (!_offlineVideoTestRunning || generation != _offlineVideoGeneration)
                {
                    return;
                }
                _preserveOfflineClosedLoopResult = true;
            }
            CompleteDualOfflineClosedLoop();
            StopOfflineVideoTest(false, true, true);
            AppendLog("离线视频播放完成，并行抽帧推理已排空并停止。");
        }

        /// <summary>仅依据枪嘴十字点和本地SOP状态机结算双视频离线闭环。</summary>
        private void CompleteDualOfflineClosedLoop()
        {
            var state = _offlineTipSequenceState;
            if (state == null || state.OrderedActions.Count == 0)
            {
                Ts_Camera.Text = "本地枪嘴SOP无有效状态";
                AppendLog("双视频已结束，但本地枪嘴SOP状态未初始化，结果为Invalid。");
                return;
            }
            if (state.SequenceMachine != null && state.SequenceMachine.IsCompleted)
            {
                Ts_Camera.Text = state.SequenceErrorHoleIds.Count == 0
                    ? string.Format("本地枪嘴SOP闭环OK | {0}/{0}", state.OrderedActions.Count)
                    : string.Format("本地枪嘴SOP闭环NG | 顺序异常{0}孔", state.SequenceErrorHoleIds.Count);
                AppendLog(state.SequenceErrorHoleIds.Count == 0
                    ? "双视频同步离线测试闭环OK：全部项目孔位均由枪嘴十字点和本地状态机确认。"
                    : string.Format("双视频同步离线测试闭环NG：顺序异常孔位={0}。", string.Join("、", state.SequenceErrorHoleIds)));
                return;
            }
            var pending = state.SequenceMachine == null
                ? "无有效SOP"
                : FormatCurrentLaneSteps(state.SequenceMachine);
            var pendingHoleIds = state.SequenceMachine == null
                ? Array.Empty<string>()
                : state.SequenceMachine.GetPendingHoleIds().ToArray();
            var pendingHoleText = pendingHoleIds.Length == 0 ? "无" : string.Join("、", pendingHoleIds);
            Ts_Camera.Text = string.Format("本地枪嘴SOP未完成 | {0}/{1} | {2}",
                state.CompletedHoleIds.Count, state.OrderedActions.Count, pending);
            AppendLog(string.Format("双视频同步离线测试未闭环：本地完成{0}/{1}，未命中孔位={2}，当前等待{3}。",
                state.CompletedHoleIds.Count, state.OrderedActions.Count, pendingHoleText, pending));
        }

        /// <summary>停止离线播放、清空有界帧队列并恢复主界面运行状态。</summary>
        private void StopOfflineVideoTest(bool formClosing, bool restartOnlinePlc = false, bool preserveStatus = false)
        {
            var wasRunning = _offlineVideoTestRunning;
            Task[] inferenceTasks;
            lock (_offlineVideoSync)
            {
                _offlineVideoGeneration++;
                _offlineVideoTestRunning = false;
                _offlineUseAidtInference = false;
                _offlineLastDetectionCount = -1;
                _offlineFrameQueues.Clear();
                _offlineDualVideoMode = false;
                _offlinePrimaryCameraIndex = 1;
                _offlineSecondaryCameraIndex = 2;
                _offlineEndedCameras.Clear();
                _offlineCompletionPending = false;
                inferenceTasks = _offlineDetectionTasks.Values.ToArray();
                _offlineDetectionTasks.Clear();
                _offlineDetectionWorkersRunning.Clear();
                _offlineDetectionWorkerGenerations.Clear();
                if (!preserveStatus)
                {
                    _preserveOfflineClosedLoopResult = false;
                    _offlineTipSequenceState = null;
                }
            }
            _offlineVideoPlayer.Stop();
            _offlineVideoPlayer2.Stop();
            for (var cameraIndex = 1; cameraIndex <= 4; cameraIndex++)
            {
                SetOfflineNativeRendering(cameraIndex, false);
            }
            if (formClosing && inferenceTasks.Length > 0)
            {
                try
                {
                    Task.WaitAll(inferenceTasks, 3000);
                }
                catch (AggregateException)
                {
                    // 后台推理异常已进入检测日志，关闭阶段不重复抛出。
                }
            }
            _aidtFrameCorrelationStore.Clear();
            if (formClosing || IsDisposed)
            {
                return;
            }
            if (wasRunning)
            {
                RuntimeContextService.StopDetection();
                if (!preserveStatus)
                {
                    Ts_Camera.Text = "离线测试已停止";
                }
                AppendLog("离线视频抽帧推理已停止。");
            }
            UpdateRunModeButtonState();
            UpdateCameraOperationMenuItems();
            if (restartOnlinePlc && _runMode == SoftwareRunMode.Online)
            {
                InitializePlcCommunication();
            }
        }

        /// <summary>根据当前模式和运行状态刷新模式切换按钮及启动按钮。</summary>
        private void UpdateRunModeButtonState()
        {
            Btn_OfflineVideoTest.Text = _runMode == SoftwareRunMode.Online ? "模式:在线" : "模式:离线";
            Btn_OfflineVideoTest.BackColor = _runMode == SoftwareRunMode.Online
                ? Color.FromArgb(31, 122, 89)
                : Color.FromArgb(176, 125, 42);
            Btn_Start.Enabled = !_offlineVideoTestRunning
                                && (_runtimeContext == null
                                    || _runtimeContext.CurrentDetectionState == null
                                    || !_runtimeContext.CurrentDetectionState.IsRunning);
            UpdateWorkpieceATestButtonState();
        }

        /// <summary>
        /// 打开相机操作菜单前，按照四路相机的实时连接和录像状态刷新子菜单。
        /// </summary>
        private void CameraOperationToolStripMenuItem_DropDownOpening(object sender, EventArgs e)
        {
            UpdateCameraOperationMenuItems();
        }

        /// <summary>
        /// 从抓拍子菜单读取相机组起始编号，并同步保存CAM1/2或CAM3/4的当前原始画面。
        /// </summary>
        private void CaptureCameraPairToolStripMenuItem_Click(object sender, EventArgs e)
        {
            var menuItem = sender as ToolStripMenuItem;
            if (menuItem == null || !(menuItem.Tag is int firstCameraIndex))
            {
                return;
            }

            CaptureSynchronizedCameraPair(firstCameraIndex);
        }

        /// <summary>
        /// 并行保存同组两台在线相机的最新解码画面；任一路失败时删除本批次另一张图片，避免留下单边证据。
        /// </summary>
        private void CaptureSynchronizedCameraPair(int firstCameraIndex)
        {
            var cameraIndexes = new[] { firstCameraIndex, firstCameraIndex + 1 };
            if (firstCameraIndex != 1 && firstCameraIndex != 3)
            {
                return;
            }
            if (cameraIndexes.Any(index => !IsCameraOnline(index)))
            {
                UpdateCameraOperationMenuItems();
                AppendLog(string.Format("CAM{0}+CAM{1}同步抓拍未执行：两台相机必须同时在线。",
                    cameraIndexes[0], cameraIndexes[1]));
                return;
            }

            var parameters = _runtimeContext == null ? new ProjectParameters() : _runtimeContext.CurrentProjectParameters;
            var directory = CreateMediaDirectory(parameters.ProductionConfig.SaveImagePath, "Snapshots");
            var batchTimestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");
            var savedFiles = new Dictionary<int, string>();
            var savedFilesSync = new object();
            try
            {
                Parallel.ForEach(cameraIndexes, cameraIndex =>
                {
                    var filePath = Path.Combine(directory, string.Format("{0}_CAM{1}.bmp", batchTimestamp, cameraIndex));
                    var savedFile = _multiCameraPreviews[cameraIndex].CaptureSnapshot(filePath);
                    lock (savedFilesSync)
                    {
                        savedFiles[cameraIndex] = savedFile;
                    }
                });

                foreach (var pair in savedFiles.OrderBy(item => item.Key))
                {
                    AppendLog(string.Format("CAM{0}同步抓拍完成：{1}", pair.Key, pair.Value));
                }
                MessageBox.Show(this,
                    string.Format("CAM{0}+CAM{1}同步抓拍完成，图片已保存到：{2}",
                        cameraIndexes[0], cameraIndexes[1], directory),
                    "同步抓拍",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            }
            catch (Exception exception)
            {
                foreach (var filePath in savedFiles.Values.Where(File.Exists))
                {
                    try
                    {
                        File.Delete(filePath);
                    }
                    catch (Exception rollbackException)
                    {
                        AppendLog("同步抓拍回滚删除失败：" + rollbackException.Message);
                    }
                }
                var message = exception is AggregateException aggregateException
                    ? string.Join("；", aggregateException.Flatten().InnerExceptions.Select(item => item.Message))
                    : exception.Message;
                AppendLog(string.Format("CAM{0}+CAM{1}同步抓拍失败：{2}",
                    cameraIndexes[0], cameraIndexes[1], message));
                MessageBox.Show(this, message, "同步抓拍失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        /// <summary>
        /// 从录像子菜单读取相机组起始编号，并同步切换CAM1/2或CAM3/4的录像状态。
        /// </summary>
        private void RecordCameraPairToolStripMenuItem_Click(object sender, EventArgs e)
        {
            var menuItem = sender as ToolStripMenuItem;
            if (menuItem == null || !(menuItem.Tag is int firstCameraIndex))
            {
                return;
            }

            ToggleSynchronizedCameraPairRecording(firstCameraIndex);
        }

        /// <summary>
        /// 同步开始或停止相邻的两台相机；状态不一致时统一停止两路并恢复成可再次同步启动的状态。
        /// </summary>
        private void ToggleSynchronizedCameraPairRecording(int firstCameraIndex)
        {
            var cameraIndexes = new[] { firstCameraIndex, firstCameraIndex + 1 };
            if (firstCameraIndex != 1 && firstCameraIndex != 3)
            {
                return;
            }

            try
            {
                if (cameraIndexes.Any(index => _multiCameraPreviews[index].IsRecording))
                {
                    StopSynchronizedCameraPairRecording(cameraIndexes);
                }
                else
                {
                    if (cameraIndexes.Any(index => !IsCameraOnline(index)))
                    {
                        AppendLog(string.Format("CAM{0}+CAM{1}同步录像未启动：两台相机必须同时在线。",
                            cameraIndexes[0], cameraIndexes[1]));
                        return;
                    }

                    StartSynchronizedCameraPairRecording(cameraIndexes);
                }
            }
            catch (Exception exception)
            {
                AppendLog(string.Format("CAM{0}+CAM{1}同步录像操作失败：{2}",
                    cameraIndexes[0], cameraIndexes[1], exception.Message));
                MessageBox.Show(this, exception.Message, "录像失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                UpdateMediaButtonState();
            }
        }

        /// <summary>
        /// 使用同一批次时间戳并行调用两路SDK录像接口；任一路失败时立即停止已启动通道，避免留下单边录像。
        /// </summary>
        private void StartSynchronizedCameraPairRecording(IReadOnlyList<int> cameraIndexes)
        {
            var parameters = _runtimeContext == null ? new ProjectParameters() : _runtimeContext.CurrentProjectParameters;
            var directory = CreateMediaDirectory(parameters.ProductionConfig.SaveVideoPath, "Recordings");
            var batchTimestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");
            var startedIndexes = new List<int>();
            var startedSync = new object();
            try
            {
                Parallel.ForEach(cameraIndexes, cameraIndex =>
                {
                    var filePath = Path.Combine(directory, string.Format("{0}_CAM{1}.mp4", batchTimestamp, cameraIndex));
                    _multiCameraPreviews[cameraIndex].StartRecording(filePath);
                    lock (startedSync)
                    {
                        startedIndexes.Add(cameraIndex);
                    }
                });
            }
            catch (AggregateException exception)
            {
                foreach (var cameraIndex in startedIndexes)
                {
                    try
                    {
                        _multiCameraPreviews[cameraIndex].StopRecording();
                    }
                    catch (Exception rollbackException)
                    {
                        AppendLog(string.Format("CAM{0}同步录像回滚失败：{1}", cameraIndex, rollbackException.Message));
                    }
                }

                throw new InvalidOperationException(
                    "同步启动失败：" + string.Join("；", exception.Flatten().InnerExceptions.Select(item => item.Message)),
                    exception);
            }

            AppendLog(string.Format("CAM{0}+CAM{1}同步录像已开始，批次时间：{2}。",
                cameraIndexes[0], cameraIndexes[1], batchTimestamp));
        }

        /// <summary>
        /// 并行停止并封装同组两路录像，分别记录文件路径；单路失败不会阻止另一条录像完成封装。
        /// </summary>
        private void StopSynchronizedCameraPairRecording(IReadOnlyList<int> cameraIndexes)
        {
            var savedFiles = new Dictionary<int, string>();
            var savedFilesSync = new object();
            AggregateException stopException = null;
            try
            {
                Parallel.ForEach(cameraIndexes, cameraIndex =>
                {
                    var preview = _multiCameraPreviews[cameraIndex];
                    if (!preview.IsRecording)
                    {
                        return;
                    }

                    var filePath = preview.StopRecording();
                    lock (savedFilesSync)
                    {
                        savedFiles[cameraIndex] = filePath;
                    }
                });
            }
            catch (AggregateException exception)
            {
                stopException = exception.Flatten();
            }

            foreach (var pair in savedFiles.OrderBy(item => item.Key))
            {
                AppendLog(string.Format("CAM{0}录像已保存：{1}", pair.Key, pair.Value));
            }
            if (stopException != null)
            {
                throw new InvalidOperationException(
                    "同步停止失败：" + string.Join("；", stopException.InnerExceptions.Select(item => item.Message)),
                    stopException);
            }
        }

        /// <summary>
        /// 使用用户配置的根目录创建日期归档目录；配置为空时回退到软件目录下的媒体分类目录。
        /// </summary>
        private static string CreateMediaDirectory(string configuredRoot, string fallbackCategory)
        {
            var directory = BuildDatedMediaDirectoryPath(configuredRoot, fallbackCategory, DateTime.Now);
            Directory.CreateDirectory(directory);
            return directory;
        }

        /// <summary>解析用户配置的媒体根目录并追加日期子目录，供抓图、录像和自动测试共用。</summary>
        internal static string BuildDatedMediaDirectoryPath(
            string configuredRoot,
            string fallbackCategory,
            DateTime localTime)
        {
            var rootDirectory = string.IsNullOrWhiteSpace(configuredRoot)
                ? Path.Combine(Application.StartupPath, "Media", fallbackCategory ?? string.Empty)
                : configuredRoot.Trim();
            if (!Path.IsPathRooted(rootDirectory))
            {
                rootDirectory = Path.GetFullPath(Path.Combine(Application.StartupPath, rootDirectory));
            }
            return Path.Combine(rootDirectory, localTime.ToString("yyyyMMdd"));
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
            Btn_CaptureSnapshot.Enabled = true;
            Btn_CaptureSnapshot.ForeColor = Color.White;
            Btn_RecordVideo.Enabled = true;
            Btn_RecordVideo.ForeColor = Color.White;
            Btn_RecordVideo.Text = "开始录像";
            UpdateCameraOperationMenuItems();
        }

        /// <summary>
        /// 判断指定相机是否已连接且仍处于实时预览状态。
        /// </summary>
        private bool IsCameraOnline(int cameraIndex)
        {
            bool connected;
            HikvisionPreviewService preview;
            return _multiCameraConnected.TryGetValue(cameraIndex, out connected)
                   && connected
                   && _multiCameraPreviews.TryGetValue(cameraIndex, out preview)
                   && preview.IsPreviewing;
        }

        /// <summary>
        /// 判断指定相机是否已完成SDK登录，不要求实时码流已经启动。
        /// </summary>
        private bool IsCameraConnected(int cameraIndex)
        {
            HikvisionPreviewService preview;
            return _multiCameraPreviews.TryGetValue(cameraIndex, out preview) && preview.IsConnected;
        }

        /// <summary>
        /// 将当前SDK登录数量同步到运行时状态，停止取流后仍保留相机已连接标记。
        /// </summary>
        private void UpdateRuntimeCameraConnectionState()
        {
            var connectedIndexes = _multiCameraPreviews
                .Where(pair => pair.Value.IsConnected)
                .Select(pair => pair.Key)
                .OrderBy(index => index)
                .ToList();
            RuntimeContextService.UpdateCurrentCameraState(state =>
            {
                state.IsConnected = connectedIndexes.Count > 0;
                state.CameraName = connectedIndexes.Count == 0
                    ? "相机未连接"
                    : string.Format("{0}台相机已登录，等待开始取流", connectedIndexes.Count);
            });
        }

        /// <summary>
        /// 根据四路相机状态设置CAM1/2、CAM3/4两组同步抓拍和同步录像菜单状态。
        /// </summary>
        private void UpdateCameraOperationMenuItems()
        {
            var camera12Online = IsCameraOnline(1) && IsCameraOnline(2);
            CaptureCamera12ToolStripMenuItem.Enabled = camera12Online;
            CaptureCamera12ToolStripMenuItem.ForeColor = camera12Online ? Color.White : Color.Gray;
            var camera34Online = IsCameraOnline(3) && IsCameraOnline(4);
            CaptureCamera34ToolStripMenuItem.Enabled = camera34Online;
            CaptureCamera34ToolStripMenuItem.ForeColor = camera34Online ? Color.White : Color.Gray;

            UpdateSynchronizedRecordingMenuItem(RecordCamera12ToolStripMenuItem, 1);
            UpdateSynchronizedRecordingMenuItem(RecordCamera34ToolStripMenuItem, 3);

            OfflineVideoInferenceToolStripMenuItem.Enabled = true;
            OfflineVideoInferenceToolStripMenuItem.ForeColor = Color.White;
            OfflineVideoInferenceToolStripMenuItem.Text = _offlineVideoTestRunning
                ? (_offlineDualVideoMode
                    ? "离线视频检测（双视频运行中）"
                    : string.Format("离线视频检测（CAM{0}运行中）", _offlineAidtCameraIndex))
                : "离线视频检测";
            OfflineImageInferenceToolStripMenuItem.Enabled = !_offlineVideoTestRunning;
            OfflineImageInferenceToolStripMenuItem.ForeColor = _offlineVideoTestRunning ? Color.Gray : Color.White;
            OfflineDualVideoToolStripMenuItem.Enabled = !_offlineVideoTestRunning;
            OfflineDualVideoToolStripMenuItem.ForeColor = _offlineVideoTestRunning ? Color.Gray : Color.White;
            OfflineDualVideo34ToolStripMenuItem.Enabled = !_offlineVideoTestRunning;
            OfflineDualVideo34ToolStripMenuItem.ForeColor = _offlineVideoTestRunning ? Color.Gray : Color.White;
            StopOfflineVideoInferenceToolStripMenuItem.Enabled = _offlineVideoTestRunning;
            StopOfflineVideoInferenceToolStripMenuItem.ForeColor = _offlineVideoTestRunning ? Color.White : Color.Gray;
        }

        /// <summary>
        /// 刷新一组双相机同步录像菜单；两路状态不一致时允许用户点击并统一停止重置。
        /// </summary>
        private void UpdateSynchronizedRecordingMenuItem(ToolStripMenuItem menuItem, int firstCameraIndex)
        {
            var secondCameraIndex = firstCameraIndex + 1;
            var firstRecording = _multiCameraPreviews[firstCameraIndex].IsRecording;
            var secondRecording = _multiCameraPreviews[secondCameraIndex].IsRecording;
            var bothOnline = IsCameraOnline(firstCameraIndex) && IsCameraOnline(secondCameraIndex);
            var anyRecording = firstRecording || secondRecording;
            var statesMatch = firstRecording == secondRecording;

            menuItem.Enabled = bothOnline || anyRecording;
            menuItem.ForeColor = menuItem.Enabled ? Color.White : Color.Gray;
            menuItem.Checked = firstRecording && secondRecording;
            var operationText = !statesMatch
                ? "录像状态不一致 - 停止并重置"
                : anyRecording ? "同步停止录像" : "同步开始录像";
            menuItem.Text = string.Format("相机{0}+相机{1} - {2}",
                firstCameraIndex, secondCameraIndex, operationText);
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
        /// 在线模式将解码帧写入对应循环缓存并唤醒推理消费者；离线模式只维护预览连接时间。
        /// </summary>
        private void MultiCameraPreview_FrameSampled(object sender, DecodedVideoFrameEventArgs frame)
        {
            var preview = sender as HikvisionPreviewService;
            int cameraIndex;
            if (preview == null || frame == null || !_multiCameraIndexes.TryGetValue(preview, out cameraIndex))
            {
                return;
            }

            UpdateCameraSourceSize(cameraIndex, frame.Width, frame.Height);
            lock (_inferenceQueueSync)
            {
                _lastCameraFrameTimestamps[cameraIndex] = frame.Timestamp;
            }
            if (_runMode == SoftwareRunMode.Offline)
            {
                return;
            }

            _cameraFrameBuffers[cameraIndex].Add(frame);
            QueueMultiCameraFrameForDetection(cameraIndex, frame);
        }

        /// <summary>
        /// 原子替换指定相机的最新帧，保证连续视频不会在AIDT队列中积压。
        /// </summary>
        private void QueueMultiCameraFrameForDetection(int cameraIndex, DecodedVideoFrameEventArgs frame)
        {
            var cycleActive = IsCameraWorkpieceCycleActive(cameraIndex);
            int automaticPresenceIntervalMilliseconds;
            var automaticMonitoring = TryGetAutomaticPresenceInterval(
                cameraIndex,
                out automaticPresenceIntervalMilliseconds);
            if (!_frameDetectionEnabled
                || !_aidtDetectionClients.ContainsKey(cameraIndex)
                || (!cycleActive && !automaticMonitoring))
            {
                return;
            }

            lock (_inferenceQueueSync)
            {
                var now = Stopwatch.GetTimestamp();
                long previousTicks;
                var sampleIntervalMilliseconds = cycleActive
                    ? _onlineDetectionSampleIntervalMilliseconds
                    : automaticPresenceIntervalMilliseconds;
                var intervalTicks = Stopwatch.Frequency
                                    * (long)sampleIntervalMilliseconds
                                    / 1000L;
                if (_lastDetectionEnqueueTicks.TryGetValue(cameraIndex, out previousTicks)
                    && now - previousTicks < intervalTicks)
                {
                    return;
                }

                _lastDetectionEnqueueTicks[cameraIndex] = now;
                _multiLatestFrames[cameraIndex] = frame;
                _multiLatestFrameGenerations[cameraIndex] = _detectionGeneration;
                if (_multiInferenceWorkersRunning.Contains(cameraIndex))
                {
                    return;
                }

                var workerGeneration = _detectionGeneration;
                _multiInferenceWorkersRunning.Add(cameraIndex);
                _multiInferenceWorkerGenerations[cameraIndex] = workerGeneration;
                _multiInferenceTasks[cameraIndex] = Task.Run(
                    () => ProcessLatestMultiCameraFrames(cameraIndex, workerGeneration));
            }
        }

        /// <summary>
        /// 独立处理指定相机的容量1最新帧槽，使最多四个AIDT Runtime可以真正并行。
        /// </summary>
        private void ProcessLatestMultiCameraFrames(int cameraIndex, int workerGeneration)
        {
            while (true)
            {
                int generation;
                DecodedVideoFrameEventArgs frame;
                lock (_inferenceQueueSync)
                {
                    if (!_frameDetectionEnabled
                        || workerGeneration != _detectionGeneration
                        || !TryTakeMultiCameraFrame(cameraIndex, out frame, out generation))
                    {
                        ReleaseMultiCameraInferenceWorker(cameraIndex, workerGeneration);
                        return;
                    }
                }

                try
                {
                    var stopwatch = Stopwatch.StartNew();
                    var detectionClient = GetAidtDetectionClient(cameraIndex);
                    var detections = FilterDetectionsByCameraWorkAreaX(
                        cameraIndex,
                        detectionClient.Detect(frame, requestId =>
                            _aidtFrameCorrelationStore.Track("cam" + cameraIndex, requestId, frame)));
                    var camera = FindConfiguredCamera(cameraIndex);
                    var localization = CreateFixedRoiLocalizationResult(frame.Timestamp);
                    var visibility = EvaluateCurrentCameraVisibility(camera, frame, localization);
                    stopwatch.Stop();
                    ObserveAutomaticWorkpieceCorners(cameraIndex, detections, frame.Timestamp);
                    _multiCameraPreviews[cameraIndex].UpdateDetectionOverlay(detections, frame.Width, frame.Height);
                    ReportMultiCameraDetectionStatus(cameraIndex, detections.Count, stopwatch.Elapsed.TotalMilliseconds, localization);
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
                    ApplySynchronousGunTipDetection(cameraIndex, detectionClient.LastRequestId, frame, detections);
                    if (camera != null)
                    {
                        RecordWorkpieceVisibility(camera.WorkpieceSlotId, visibility);
                    }
                }
                catch (Exception exception)
                {
                    ReportDetectionError(string.Format("相机{0}：{1}", cameraIndex, exception.Message));
                }
            }
        }

        /// <summary>
        /// 在线且对应PLC关闭时，返回无PLC自动到位检测的抽帧间隔。
        /// </summary>
        private bool TryGetAutomaticPresenceInterval(int cameraIndex, out int intervalMilliseconds)
        {
            intervalMilliseconds = 5000;
            if (_runMode != SoftwareRunMode.Online || _runtimeContext == null)
            {
                return false;
            }

            var parameters = _runtimeContext.CurrentProjectParameters;
            var production = parameters == null ? null : parameters.ProductionConfig;
            var camera = parameters == null
                ? null
                : ProjectConfigurationNormalizer.FindCamera(parameters, "CAM" + cameraIndex);
            if (production == null || !production.AutomaticWorkpieceCaptureEnabled || camera == null || !camera.Enabled)
            {
                return false;
            }

            var slotId = camera.WorkpieceSlotId ?? string.Empty;
            var plcEnabled = string.Equals(slotId, "A", StringComparison.OrdinalIgnoreCase)
                ? parameters.PlcVariables != null && parameters.PlcVariables.Enabled
                : parameters.Plc2Variables != null && parameters.Plc2Variables.Enabled;
            var cameraCount = parameters.Cameras.Count(item => item != null
                && item.Enabled
                && string.Equals(item.WorkpieceSlotId, slotId, StringComparison.OrdinalIgnoreCase));
            intervalMilliseconds = Math.Max(1, production.AutomaticPresenceCheckIntervalSeconds) * 1000;
            return !plcEnabled && cameraCount == 2;
        }

        /// <summary>
        /// 融合双相机当前角点：两路均为4点时自动开始，两路已知角点均为0并持续设定时间时自动结束。
        /// </summary>
        private void ObserveAutomaticWorkpieceCorners(
            int cameraIndex,
            IReadOnlyList<YoloDetectionBox> detections,
            DateTime timestamp)
        {
            int intervalMilliseconds;
            if (!TryGetAutomaticPresenceInterval(cameraIndex, out intervalMilliseconds))
            {
                return;
            }

            var camera = FindConfiguredCamera(cameraIndex);
            if (camera == null)
            {
                return;
            }
            var slotId = NormalizeWorkpieceSlotId(camera.WorkpieceSlotId);
            var cameraIndexes = _runtimeContext.CurrentProjectParameters.Cameras
                .Where(item => item != null
                    && item.Enabled
                    && string.Equals(item.WorkpieceSlotId, slotId, StringComparison.OrdinalIgnoreCase))
                .Select(item => GetCameraIndex(item.CameraId))
                .Distinct()
                .OrderBy(index => index)
                .ToList();
            if (cameraIndexes.Count != 2)
            {
                return;
            }

            var timestampUtc = NormalizeUtcTimestamp(timestamp);
            var detectedCorners = SelectUniqueAutomaticCornerPoints(detections);
            var cycleActive = IsWorkpieceCycleActive(slotId);
            var requestStart = false;
            var requestEnd = false;
            lock (_automaticCaptureSync)
            {
                AutomaticCaptureRuntimeState state;
                if (!_automaticCaptureStates.TryGetValue(slotId, out state))
                {
                    state = new AutomaticCaptureRuntimeState();
                    _automaticCaptureStates[slotId] = state;
                }

                if (cycleActive && !state.IsAutomaticCycle)
                {
                    return;
                }

                IReadOnlyList<PointF> observedCorners = detectedCorners;
                IReadOnlyList<PointF> expectedCorners;
                if (state.IsAutomaticCycle && state.ExpectedCorners.TryGetValue(cameraIndex, out expectedCorners))
                {
                    observedCorners = detectedCorners
                        .Where(point => expectedCorners.Any(expected => DistanceBetween(point, expected)
                            <= AutomaticCornerTrackingTolerancePixels))
                        .ToList();
                }
                state.Observations[cameraIndex] = new AutomaticCornerObservation
                {
                    TimestampUtc = timestampUtc,
                    Corners = observedCorners
                };

                var freshness = TimeSpan.FromMilliseconds(Math.Max(2000, intervalMilliseconds * 2));
                var bothObservationsFresh = cameraIndexes.All(index =>
                    state.Observations.ContainsKey(index)
                    && timestampUtc - state.Observations[index].TimestampUtc <= freshness);
                if (!cycleActive)
                {
                    if (!state.StartPending
                        && bothObservationsFresh
                        && cameraIndexes.All(index => state.Observations[index].Corners.Count == 4))
                    {
                        state.StartPending = true;
                        state.ExpectedCorners.Clear();
                        foreach (var index in cameraIndexes)
                        {
                            state.ExpectedCorners[index] = state.Observations[index].Corners.ToList();
                        }
                        requestStart = true;
                    }
                }
                else if (state.IsAutomaticCycle && bothObservationsFresh)
                {
                    if (cameraIndexes.All(index => state.Observations[index].Corners.Count == 0))
                    {
                        state.AllCornersMissingSinceUtc = state.AllCornersMissingSinceUtc ?? timestampUtc;
                        var confirmationSeconds = Math.Max(
                            1,
                            _runtimeContext.CurrentProjectParameters.ProductionConfig.AutomaticDepartureConfirmationSeconds);
                        requestEnd = !state.EndPending && HasAutomaticDepartureTimedOut(
                            state.AllCornersMissingSinceUtc,
                            timestampUtc,
                            confirmationSeconds);
                        state.EndPending = state.EndPending || requestEnd;
                    }
                    else
                    {
                        state.AllCornersMissingSinceUtc = null;
                    }
                }
            }

            if (requestStart)
            {
                BeginAutomaticWorkpieceCycle(slotId, timestampUtc);
            }
            if (requestEnd)
            {
                EndAutomaticWorkpieceCycle(slotId, timestampUtc, "双相机已持续检测不到工件的已知四角点");
            }
        }

        /// <summary>
        /// 从AIDT回执中取得互不重叠的角点关键点，超过4点视为不可靠而不触发到位。
        /// </summary>
        internal static IReadOnlyList<PointF> SelectUniqueAutomaticCornerPoints(
            IEnumerable<YoloDetectionBox> detections)
        {
            var corners = new List<PointF>();
            foreach (var detection in (detections ?? Enumerable.Empty<YoloDetectionBox>())
                         .Where(item => item != null
                             && item.Keypoint.HasValue
                             && string.Equals(item.Label, "jd", StringComparison.OrdinalIgnoreCase))
                         .OrderByDescending(item => item.KeypointConfidence)
                         .ThenByDescending(item => item.Confidence))
            {
                var point = detection.Keypoint.Value;
                if (corners.All(existing => DistanceBetween(existing, point) >= 40D))
                {
                    corners.Add(point);
                }
            }
            return corners.Count <= 4 ? corners : Array.Empty<PointF>();
        }

        /// <summary>
        /// 计算两个图像点之间的欧氏距离。
        /// </summary>
        private static double DistanceBetween(PointF first, PointF second)
        {
            var deltaX = first.X - second.X;
            var deltaY = first.Y - second.Y;
            return Math.Sqrt(deltaX * deltaX + deltaY * deltaY);
        }

        /// <summary>
        /// 在界面线程启动自动工件周期，并冻结到位时两台相机的角点位置。
        /// </summary>
        private void BeginAutomaticWorkpieceCycle(string workpieceSlotId, DateTime timestampUtc)
        {
            if (IsDisposed || !IsHandleCreated)
            {
                return;
            }
            if (InvokeRequired)
            {
                BeginInvoke(new Action(() => BeginAutomaticWorkpieceCycle(workpieceSlotId, timestampUtc)));
                return;
            }

            lock (_automaticCaptureSync)
            {
                AutomaticCaptureRuntimeState pendingState;
                if (!_automaticCaptureStates.TryGetValue(workpieceSlotId, out pendingState)
                    || !pendingState.StartPending)
                {
                    return;
                }
            }

            var started = RegisterWorkpieceStartSignal(workpieceSlotId, timestampUtc);
            lock (_automaticCaptureSync)
            {
                AutomaticCaptureRuntimeState state;
                if (!_automaticCaptureStates.TryGetValue(workpieceSlotId, out state))
                {
                    return;
                }
                state.StartPending = false;
                state.IsAutomaticCycle = started;
                state.StartedAtUtc = started ? timestampUtc : DateTime.MinValue;
                state.AllCornersMissingSinceUtc = null;
                if (!started)
                {
                    state.ExpectedCorners.Clear();
                }
            }
            if (started)
            {
                AppendLog(string.Format("工件{0}双相机均检测到4个角点，已自动开始录像和SOP检测。", workpieceSlotId));
            }
        }

        /// <summary>
        /// 在界面线程结束自动周期，只封装录像并保持相机取流以等待下一工件。
        /// </summary>
        private void EndAutomaticWorkpieceCycle(string workpieceSlotId, DateTime timestampUtc, string reason)
        {
            if (IsDisposed || !IsHandleCreated)
            {
                return;
            }
            if (InvokeRequired)
            {
                BeginInvoke(new Action(() => EndAutomaticWorkpieceCycle(workpieceSlotId, timestampUtc, reason)));
                return;
            }

            lock (_automaticCaptureSync)
            {
                AutomaticCaptureRuntimeState pendingState;
                if (!_automaticCaptureStates.TryGetValue(workpieceSlotId, out pendingState)
                    || !pendingState.IsAutomaticCycle
                    || !pendingState.EndPending)
                {
                    return;
                }
            }

            CompleteWorkpieceCycle(workpieceSlotId, timestampUtc, true);
            lock (_automaticCaptureSync)
            {
                AutomaticCaptureRuntimeState state;
                if (_automaticCaptureStates.TryGetValue(workpieceSlotId, out state))
                {
                    state.Observations.Clear();
                    state.ExpectedCorners.Clear();
                    state.IsAutomaticCycle = false;
                    state.EndPending = false;
                    state.StartPending = false;
                    state.StartedAtUtc = DateTime.MinValue;
                    state.AllCornersMissingSinceUtc = null;
                }
            }
            AppendLog(string.Format("工件{0}自动周期已结束：{1}；相机继续取流等待下一工件。", workpieceSlotId, reason));
        }

        /// <summary>
        /// 判断双相机角点全失状态是否已持续到设定的离开确认时间。
        /// </summary>
        internal static bool HasAutomaticDepartureTimedOut(
            DateTime? missingSinceUtc,
            DateTime nowUtc,
            int confirmationSeconds)
        {
            return missingSinceUtc.HasValue
                && nowUtc - missingSinceUtc.Value >= TimeSpan.FromSeconds(Math.Max(1, confirmationSeconds));
        }

        /// <summary>
        /// 判断自动录像是否达到用户配置的强制结束时长。
        /// </summary>
        internal static bool HasAutomaticRecordingTimedOut(
            DateTime startedAtUtc,
            DateTime nowUtc,
            int maximumMinutes)
        {
            return startedAtUtc != DateTime.MinValue
                && nowUtc - startedAtUtc >= TimeSpan.FromMinutes(Math.Max(1, maximumMinutes));
        }

        /// <summary>
        /// 取出指定相机的最新帧并立即清空槽位，推理期间到达的新帧会覆盖旧帧。
        /// </summary>
        private bool TryTakeMultiCameraFrame(
            int cameraIndex,
            out DecodedVideoFrameEventArgs frame,
            out int generation)
        {
            if (!_multiLatestFrames.TryGetValue(cameraIndex, out frame) || frame == null)
            {
                generation = 0;
                return false;
            }

            generation = _multiLatestFrameGenerations.ContainsKey(cameraIndex)
                ? _multiLatestFrameGenerations[cameraIndex]
                : _detectionGeneration;
            _multiLatestFrames.Remove(cameraIndex);
            _multiLatestFrameGenerations.Remove(cameraIndex);
            return true;
        }

        /// <summary>仅释放同一检测代次的相机推理任务，避免旧任务覆盖重启后的新任务状态。</summary>
        private void ReleaseMultiCameraInferenceWorker(int cameraIndex, int workerGeneration)
        {
            int activeGeneration;
            if (_multiInferenceWorkerGenerations.TryGetValue(cameraIndex, out activeGeneration)
                && activeGeneration == workerGeneration)
            {
                _multiInferenceWorkersRunning.Remove(cameraIndex);
                _multiInferenceWorkerGenerations.Remove(cameraIndex);
                _multiInferenceTasks.Remove(cameraIndex);
            }
        }

        /// <summary>
        /// 将四路AIDT耗时和目标数量安全更新到UI线程。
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
                    AppendLog(string.Format("相机{0} AIDT返回目标：{1}个。", cameraIndex, personCount));
                }
            }));
        }

        /// <summary>
        /// 根据当前工件步骤的固定ROI判断该相机画面是否被遮挡或缺少有效纹理。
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
                var fixedRoi = DynamicRoiTransformer.Translate(observation.Roi, 0F, 0F);
                var result = _frameVisibilityEvaluator.Evaluate(frame, fixedRoi);
                if (result.IsValid)
                {
                    return result;
                }
                firstInvalid = firstInvalid ?? result;
            }
            return firstInvalid ?? new FrameVisibilityResult { IsValid = false, Reason = "当前相机未获得有效画面。" };
        }

        /// <summary>
        /// 创建零偏移的有效定位结果，使现阶段检测始终使用参考图中的固定ROI坐标。
        /// </summary>
        private static WorkpieceLocalizationResult CreateFixedRoiLocalizationResult(DateTime timestamp)
        {
            return new WorkpieceLocalizationResult
            {
                IsValid = true,
                OffsetX = 0F,
                OffsetY = 0F,
                Confidence = 1D,
                Timestamp = timestamp,
                Reason = "使用算法坐标和固定ROI，不执行工件角点定位。"
            };
        }

        /// <summary>
        /// 兼容旧调用：清除工件相关的历史可见性结果，固定ROI模式不再重新搜索角点。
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
            AppendLogThreadSafe(string.Format("工件{0}固定ROI状态已重置。", workpieceSlotId));
        }

        /// <summary>
        /// 汇总所有启用相机的连接、工件归属和AIDT目标数量。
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
                var cycleText = IsWorkpieceCycleActive(camera.WorkpieceSlotId) ? "周期中" : "等待开始";
                parts.Add(string.Format("C{0}/工件{1} {2} {3} D:{4}", index, camera.WorkpieceSlotId,
                    connected ? "在线" : "离线", cycleText, personCount < 0 ? "-" : personCount.ToString()));
            }

            Ts_Camera.Text = string.Format("{0} | AIDT {1:0.0}ms 总FPS:{2:0.0} 峰值:{3:0.0}",
                string.Join(" | ", parts), _latestInferenceMilliseconds, _currentDetectionFps, _peakDetectionFps);
            var enabledIndexes = parameters.Cameras.Where(item => item != null && item.Enabled).Select(item => GetCameraIndex(item.CameraId)).ToList();
            Ts_Camera.BackColor = enabledIndexes.Count > 0 && enabledIndexes.All(index => _multiCameraConnected[index])
                ? Color.LightGreen
                : enabledIndexes.Any(index => _multiCameraConnected[index]) ? Color.Khaki : Color.Red;
            Ts_Camera.ForeColor = ResolveReadableStatusTextColor(Ts_Camera.BackColor);
        }

        /// <summary>
        /// 停止四路预览和共享推理消费者，并可在手动停止时保留各相机最后一帧。
        /// </summary>
        private void StopMultiCameraRuntime(bool waitForInference, bool preserveLastFrame = false)
        {
            _cameraWatchdogTimer.Stop();
            StopAllCameraRecordings(true);
            Task[] inferenceTasks;
            lock (_inferenceQueueSync)
            {
                _frameDetectionEnabled = false;
                _detectionGeneration++;
                _multiLatestFrames.Clear();
                _multiLatestFrameGenerations.Clear();
                _lastDetectionEnqueueTicks.Clear();
                inferenceTasks = _multiInferenceTasks.Values.ToArray();
                _multiInferenceTasks.Clear();
                _multiInferenceWorkersRunning.Clear();
                _multiInferenceWorkerGenerations.Clear();
            }

            foreach (var pair in _multiCameraPreviews)
            {
                pair.Value.ClearDetectionOverlay();
                pair.Value.StopStreaming(preserveLastFrame);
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
                _onlineTipSequenceStates.Clear();
            }
            lock (_automaticCaptureSync)
            {
                _automaticCaptureStates.Clear();
            }

            if (waitForInference && inferenceTasks.Length > 0)
            {
                try
                {
                    Task.WaitAll(inferenceTasks, 3000);
                }
                catch (AggregateException)
                {
                    // 后台推理异常已写入日志，关闭阶段不重复抛出。
                }
            }
            UpdateMediaButtonState();
            var parameters = _runtimeContext == null ? new ProjectParameters() : _runtimeContext.CurrentProjectParameters.Clone();
            ProjectConfigurationNormalizer.Normalize(parameters);
            UpdateCameraConnectionStatus(parameters);
        }

        /// <summary>
        /// 定时检查已连接相机是否持续产出解码帧；预览模式标记单机断线，检测模式停止所属工件。
        /// </summary>
        private void CameraWatchdogTimer_Tick(object sender, EventArgs e)
        {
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
                if (_frameDetectionEnabled)
                {
                    StopWorkpieceForCamera(cameraIndex, "超过3秒未收到解码帧");
                    continue;
                }

                _multiCameraPreviews[cameraIndex].StopPreview(true);
                _multiCameraConnected[cameraIndex] = false;
                AppendLog(string.Format("CAM{0}预览断线：超过3秒未收到解码帧。", cameraIndex));
            }
            if (!_frameDetectionEnabled && timedOut.Count > 0)
            {
                var parameters = _runtimeContext == null ? new ProjectParameters() : _runtimeContext.CurrentProjectParameters.Clone();
                ProjectConfigurationNormalizer.Normalize(parameters);
                UpdateCameraConnectionStatus(parameters);
            }
            CheckAutomaticRecordingTimeouts(now);
        }

        /// <summary>
        /// 每秒检查自动录像上限，达到配置分钟数后强制结束本周期并保存文件。
        /// </summary>
        private void CheckAutomaticRecordingTimeouts(DateTime nowUtc)
        {
            var production = _runtimeContext == null
                ? null
                : _runtimeContext.CurrentProjectParameters.ProductionConfig;
            if (production == null)
            {
                return;
            }

            var maximumMinutes = Math.Max(1, production.MaximumAutomaticRecordingMinutes);
            var timedOutSlots = new List<string>();
            lock (_automaticCaptureSync)
            {
                foreach (var pair in _automaticCaptureStates)
                {
                    var state = pair.Value;
                    if (state.IsAutomaticCycle
                        && !state.EndPending
                        && HasAutomaticRecordingTimedOut(state.StartedAtUtc, nowUtc, maximumMinutes))
                    {
                        state.EndPending = true;
                        timedOutSlots.Add(pair.Key);
                    }
                }
            }

            foreach (var slotId in timedOutSlots)
            {
                EndAutomaticWorkpieceCycle(
                    slotId,
                    nowUtc,
                    string.Format("已达到最长自动录制时间{0}分钟，系统强制结束", maximumMinutes));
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
            StopWorkpieceCameraRecordings(parameters, failedCamera.WorkpieceSlotId);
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
                _onlineTipSequenceStates.Remove(workpieceSlotId ?? string.Empty);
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
            lock (_automaticCaptureSync)
            {
                _automaticCaptureStates.Clear();
            }

            PopulateSopSequenceList(parameters.SopActions);
            HighlightCurrentWorkpieceSteps();
        }

        /// <summary>
        /// 按PLC所属工件槽位只启动对应的两台相机；PLC1启动CAM1/2，PLC2启动CAM3/4。
        /// </summary>
        private bool EnsureWorkpieceCameraRuntimeStarted(ProjectParameters parameters, string workpieceSlotId)
        {
            var assignedIndexes = parameters.Cameras
                .Where(camera => camera != null
                                 && camera.Enabled
                                 && string.Equals(camera.WorkpieceSlotId, workpieceSlotId, StringComparison.OrdinalIgnoreCase))
                .Select(camera => GetCameraIndex(camera.CameraId))
                .OrderBy(index => index)
                .ToList();
            if (assignedIndexes.Count != 2)
            {
                AppendLogThreadSafe(string.Format(
                    "PLC所属相机组配置不完整：内部通道{0}需要2台相机，当前为{1}台。",
                    workpieceSlotId,
                    assignedIndexes.Count));
                return false;
            }

            try
            {
                EnsureAidtDetectionClientsInitialized();
                if (!RuntimeContextService.CurrentDetectionState.IsRunning)
                {
                    RefreshWorkpieceStateMachines(parameters);
                    lock (_inferenceQueueSync)
                    {
                        _onlineDetectionSampleIntervalMilliseconds = parameters.ProductionConfig.DetectionSampleIntervalMilliseconds;
                        _frameDetectionEnabled = true;
                        _multiLatestFrames.Clear();
                        _multiLatestFrameGenerations.Clear();
                        _lastDetectionEnqueueTicks.Clear();
                    }
                }

                var errors = EnsureConfiguredCameraPreviews(
                    parameters,
                    string.Format("PLC{0}开始", workpieceSlotId == "A" ? "1" : "2"),
                    assignedIndexes);
                if (errors.Count > 0 || assignedIndexes.Any(index => !IsCameraOnline(index)))
                {
                    foreach (var index in assignedIndexes)
                    {
                        _multiCameraPreviews[index].StopStreaming(true);
                        _multiCameraConnected[index] = false;
                    }
                    UpdateCameraConnectionStatus(parameters);
                    return false;
                }

                RuntimeContextService.UpdateCurrentCameraState(state =>
                {
                    state.IsConnected = true;
                    state.CameraName = string.Format(
                        "CAM{0}+CAM{1}正在取流",
                        assignedIndexes[0],
                        assignedIndexes[1]);
                });
                if (!RuntimeContextService.CurrentDetectionState.IsRunning)
                {
                    RuntimeContextService.StartDetection(ResolveCurrentActionName());
                }
                _cameraWatchdogTimer.Start();
                UpdateMultiCameraStatusText();
                UpdateMediaButtonState();
                return true;
            }
            catch (Exception exception)
            {
                AppendLogThreadSafe(string.Format("内部通道{0}相机组启动失败：{1}", workpieceSlotId, exception.Message));
                return false;
            }
        }

        /// <summary>
        /// 工件结束后只停止所属PLC的两台相机码流，保留设备登录及另一PLC相机组的运行状态。
        /// </summary>
        private void StopWorkpieceCameraStreaming(ProjectParameters parameters, string workpieceSlotId)
        {
            var assignedIndexes = parameters.Cameras
                .Where(camera => camera != null
                                 && string.Equals(camera.WorkpieceSlotId, workpieceSlotId, StringComparison.OrdinalIgnoreCase))
                .Select(camera => GetCameraIndex(camera.CameraId))
                .Distinct()
                .ToList();
            StopWorkpieceCameraRecordings(parameters, workpieceSlotId);
            lock (_inferenceQueueSync)
            {
                foreach (var index in assignedIndexes)
                {
                    _multiLatestFrames.Remove(index);
                    _multiLatestFrameGenerations.Remove(index);
                    _lastDetectionEnqueueTicks.Remove(index);
                    _cameraFrameBuffers[index].Clear();
                }
            }
            foreach (var index in assignedIndexes)
            {
                _multiCameraPreviews[index].ClearDetectionOverlay();
                _multiCameraPreviews[index].StopStreaming(true);
                _multiCameraConnected[index] = false;
                _multiCameraPersonCounts[index] = -1;
            }

            if (!_multiCameraConnected.Values.Any(connected => connected))
            {
                lock (_inferenceQueueSync)
                {
                    _frameDetectionEnabled = false;
                }
                _cameraWatchdogTimer.Stop();
                RuntimeContextService.StopDetection();
            }
            UpdateRuntimeCameraConnectionState();
            UpdateCameraConnectionStatus(parameters);
            UpdateMediaButtonState();
        }

        /// <summary>开始保存指定工件相机组从整件开始信号到结束信号之间的原始压缩码流。</summary>
        private void StartWorkpieceCameraRecordings(ProjectParameters parameters, string workpieceSlotId, DateTime startedAtUtc)
        {
            var assignedIndexes = parameters.Cameras
                .Where(camera => camera != null
                                 && camera.Enabled
                                 && string.Equals(camera.WorkpieceSlotId, workpieceSlotId, StringComparison.OrdinalIgnoreCase))
                .Select(camera => GetCameraIndex(camera.CameraId))
                .Distinct()
                .OrderBy(index => index)
                .ToList();
            var directory = CreateMediaDirectory(parameters.ProductionConfig.SaveVideoPath, "Recordings");
            foreach (var index in assignedIndexes)
            {
                var preview = _multiCameraPreviews[index];
                if (!IsCameraOnline(index))
                {
                    AppendLogThreadSafe(string.Format("CAM{0}周期录像未启动：相机未在线。", index));
                    continue;
                }
                if (preview.IsRecording)
                {
                    AppendLogThreadSafe(string.Format("CAM{0}已在录像，本周期沿用当前录像文件。", index));
                    continue;
                }

                var fileName = BuildWorkpieceRecordingFileName(startedAtUtc, workpieceSlotId, index);
                var filePath = Path.Combine(directory, fileName);
                try
                {
                    preview.StartRecording(filePath);
                    AppendLogThreadSafe(string.Format("CAM{0}周期录像已开始：{1}", index, filePath));
                }
                catch (Exception exception)
                {
                    AppendLogThreadSafe(string.Format("CAM{0}周期录像启动失败：{1}", index, exception.Message));
                }
            }
            UpdateMediaButtonState();
        }

        /// <summary>生成不依赖PLC来源的工件周期录像文件名，便于手动调试和自动生产统一归档。</summary>
        internal static string BuildWorkpieceRecordingFileName(DateTime startedAtUtc, string workpieceSlotId, int cameraIndex)
        {
            var slotId = string.IsNullOrWhiteSpace(workpieceSlotId)
                ? "UNKNOWN"
                : workpieceSlotId.Trim().ToUpperInvariant();
            return string.Format(
                "{0}_WORKPIECE_{1}_CAM{2}.mp4",
                startedAtUtc.ToLocalTime().ToString("yyyyMMdd_HHmmss_fff"),
                slotId,
                cameraIndex);
        }

        /// <summary>停止并封装指定工件相机组的周期录像，同时记录最终文件路径。</summary>
        private void StopWorkpieceCameraRecordings(ProjectParameters parameters, string workpieceSlotId)
        {
            var assignedIndexes = parameters.Cameras
                .Where(camera => camera != null
                                 && string.Equals(camera.WorkpieceSlotId, workpieceSlotId, StringComparison.OrdinalIgnoreCase))
                .Select(camera => GetCameraIndex(camera.CameraId))
                .Distinct()
                .OrderBy(index => index)
                .ToList();
            foreach (var index in assignedIndexes)
            {
                var preview = _multiCameraPreviews[index];
                if (!preview.IsRecording)
                {
                    continue;
                }

                try
                {
                    var filePath = preview.StopRecording();
                    AppendLogThreadSafe(string.Format("CAM{0}周期录像已保存：{1}", index, filePath));
                }
                catch (Exception exception)
                {
                    AppendLogThreadSafe(string.Format("CAM{0}周期录像停止失败：{1}", index, exception.Message));
                }
            }
            UpdateMediaButtonState();
        }

        /// <summary>
        /// 接收整件开始信号，独立重置目标工件的SOP、帧缓存和工件定位并开启周期内推理。
        /// </summary>
        public bool RegisterWorkpieceStartSignal(string workpieceSlotId, DateTime timestamp)
        {
            if (InvokeRequired)
            {
                return (bool)Invoke(new Func<bool>(() => RegisterWorkpieceStartSignal(workpieceSlotId, timestamp)));
            }

            var slotId = NormalizeWorkpieceSlotId(workpieceSlotId);
            var parameters = _runtimeContext == null ? new ProjectParameters() : _runtimeContext.CurrentProjectParameters.Clone();
            ProjectConfigurationNormalizer.Normalize(parameters);
            if (!HasCompleteOnlineCameraPair(parameters, slotId)
                && !EnsureWorkpieceCameraRuntimeStarted(parameters, slotId))
            {
                AppendLog(string.Format("内部通道{0}开始信号被拒绝：所属相机组取流或检测启动失败。", slotId));
                return false;
            }
            if (!HasCompleteOnlineCameraPair(parameters, slotId))
            {
                AppendLogThreadSafe(string.Format("工件{0}开始信号被拒绝：所属双相机未全部在线。", slotId));
                return false;
            }
            try
            {
                ValidateReferenceCoordinateConfiguration(
                    parameters,
                    parameters.Cameras
                        .Where(camera => camera != null
                            && camera.Enabled
                            && string.Equals(camera.WorkpieceSlotId, slotId, StringComparison.OrdinalIgnoreCase))
                        .Select(camera => camera.CameraId));
            }
            catch (InvalidOperationException exception)
            {
                AppendLogThreadSafe(string.Format("工件{0}开始信号被拒绝：{1}", slotId, exception.Message));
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
                    HasActionEvaluation = false,
                    HasSequenceError = false
                };
                _onlineTipSequenceStates[slotId] = new OfflineTipSequenceState
                {
                    OrderedActions = parameters.SopActions
                        .Where(action => action != null && action.Enabled)
                        .Select(action => action.Clone())
                        .ToList(),
                    SequenceMachine = machine
                };
                foreach (var eventId in _pendingFusionResults
                             .Where(pair => string.Equals(pair.Value.WorkpieceSlotId, slotId, StringComparison.OrdinalIgnoreCase))
                             .Select(pair => pair.Key)
                             .ToList())
                {
                    _pendingFusionResults.Remove(eventId);
                }
            }

            StartWorkpieceCameraRecordings(parameters, slotId, startTimestamp);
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
            if (InvokeRequired)
            {
                return (WorkpieceCycleResult)Invoke(
                    new Func<WorkpieceCycleResult>(() => RegisterWorkpieceEndSignal(workpieceSlotId, timestamp)));
            }

            var result = CompleteWorkpieceCycle(workpieceSlotId, timestamp, false);
            lock (_automaticCaptureSync)
            {
                _automaticCaptureStates.Remove(NormalizeWorkpieceSlotId(workpieceSlotId));
            }
            return result;
        }

        /// <summary>
        /// 结算工件周期，并允许自动采集模式在结束录像后继续保持相机取流。
        /// </summary>
        private WorkpieceCycleResult CompleteWorkpieceCycle(
            string workpieceSlotId,
            DateTime timestamp,
            bool keepCameraStreaming)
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
                    var rejectedParameters = _runtimeContext == null ? new ProjectParameters() : _runtimeContext.CurrentProjectParameters.Clone();
                    ProjectConfigurationNormalizer.Normalize(rejectedParameters);
                    if (!keepCameraStreaming)
                    {
                        StopWorkpieceCameraStreaming(rejectedParameters, slotId);
                    }
                    AppendLogThreadSafe(string.Format("工件{0}结束信号已忽略：{1}", slotId, rejected.Reason));
                    return rejected;
                }

                var machine = GetWorkpieceStateMachine(slotId);
                cycle.IsActive = false;
                sequenceCompleted = machine.IsCompleted && !cycle.HasSequenceError;
                pendingHoleId = string.Join(",", machine.GetPendingHoleIds());
                if (cycle.HasSequenceError && string.IsNullOrWhiteSpace(pendingHoleId))
                {
                    pendingHoleId = "周期内存在顺序异常";
                }
                _onlineTipSequenceStates.Remove(slotId);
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
            if (keepCameraStreaming)
            {
                StopWorkpieceCameraRecordings(parameters, slotId);
            }
            else
            {
                StopWorkpieceCameraStreaming(parameters, slotId);
            }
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
        /// 仅在在线且PLC1未启用的手动调试场景显示工件A信号按钮，并同步按钮可用性。
        /// </summary>
        private void UpdateWorkpieceATestButtonState()
        {
            var detectionRunning = RuntimeContextService.CurrentDetectionState.IsRunning;
            var cycleActive = IsWorkpieceCycleActive("A");
            var showManualButtons = ShouldShowManualWorkpieceButtons(
                _runMode,
                _plc1Runtime.Variables != null && _plc1Runtime.Variables.Enabled);
            UpdateManualWorkpieceButtonLayout(showManualButtons);
            Btn_TestWorkpieceAStart.Enabled = showManualButtons && !cycleActive;
            Btn_TestWorkpieceAEnd.Enabled = showManualButtons
                                            && _frameDetectionEnabled
                                            && detectionRunning
                                            && cycleActive;
        }

        /// <summary>判断工件A手动信号按钮是否应显示；离线模式或PLC自动控制时均隐藏。</summary>
        internal static bool ShouldShowManualWorkpieceButtons(SoftwareRunMode mode, bool plcEnabled)
        {
            return mode == SoftwareRunMode.Online && !plcEnabled;
        }

        /// <summary>显示或折叠工件A手动按钮对应列，并把释放空间补给项目名称区域。</summary>
        private void UpdateManualWorkpieceButtonLayout(bool visible)
        {
            if (tableLayoutPanel12.ColumnStyles.Count < 4)
            {
                return;
            }
            tableLayoutPanel12.SuspendLayout();
            try
            {
                Btn_TestWorkpieceAStart.Visible = visible;
                Btn_TestWorkpieceAEnd.Visible = visible;
                tableLayoutPanel12.ColumnStyles[1].SizeType = SizeType.Percent;
                tableLayoutPanel12.ColumnStyles[1].Width = visible ? 17F : 37F;
                for (var column = 2; column <= 3; column++)
                {
                    tableLayoutPanel12.ColumnStyles[column].SizeType = visible ? SizeType.Percent : SizeType.Absolute;
                    tableLayoutPanel12.ColumnStyles[column].Width = visible ? 10F : 0F;
                }
            }
            finally
            {
                tableLayoutPanel12.ResumeLayout(true);
            }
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
                    _lastDetectionEnqueueTicks.Remove(index);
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
                    completedItem.BackColor = Color.FromArgb(20, 64, 48);
                    completedItem.ForeColor = Color.LightGreen;
                    foreach (ListViewItem.ListViewSubItem subItem in completedItem.SubItems)
                    {
                        subItem.BackColor = Color.FromArgb(20, 64, 48);
                        subItem.ForeColor = Color.LightGreen;
                    }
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
                item.SubItems[3].Text = "-";
                item.SubItems[columnIndex].Text = string.Empty;
                item.BackColor = listView1.BackColor;
                item.ForeColor = listView1.ForeColor;
                foreach (ListViewItem.ListViewSubItem subItem in item.SubItems)
                {
                    subItem.BackColor = listView1.BackColor;
                    subItem.ForeColor = listView1.ForeColor;
                }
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
        /// 在UI线程把一次被接受的整件结算写入统计仓储，并刷新当前项目统计。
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

            _workResultStatisticsRepository.Add(new WorkResultRecord
            {
                ProjectName = _currentProjectName ?? string.Empty,
                WorkpieceSlotId = result.WorkpieceSlotId ?? string.Empty,
                StartTimeUtc = result.StartTimestamp,
                EndTimeUtc = result.EndTimestamp,
                Category = ConvertWorkResultCategory(result.Status),
                Reason = result.Reason ?? string.Empty
            });
            RefreshCurrentProjectStatistics();
        }

        /// <summary>
        /// 将整件周期状态转换为界面和统计仓储使用的业务分类。
        /// </summary>
        private static WorkResultCategory ConvertWorkResultCategory(WorkpieceCycleStatus status)
        {
            if (status == WorkpieceCycleStatus.Ok)
            {
                return WorkResultCategory.Correct;
            }
            if (status == WorkpieceCycleStatus.Ng)
            {
                return WorkResultCategory.Incorrect;
            }
            return WorkResultCategory.DetectionException;
        }

        /// <summary>
        /// 查询当前项目本次运行的全部作业，并同步到运行时统计和主界面。
        /// </summary>
        private void RefreshCurrentProjectStatistics()
        {
            var snapshot = QueryWorkResultStatistics(null, null);
            RuntimeContextService.UpdateCurrentStatisticsState(state =>
            {
                state.OkCount = snapshot.CorrectCount;
                state.NgCount = snapshot.IncorrectCount;
                state.ErrorCount = snapshot.DetectionExceptionCount;
            });
        }

        /// <summary>
        /// 按UTC时间区间查询当前项目作业统计，供后续历史统计界面或数据库实现复用。
        /// </summary>
        internal WorkResultStatisticsSnapshot QueryWorkResultStatistics(DateTime? startTimeUtc, DateTime? endTimeUtc)
        {
            return _workResultStatisticsRepository.Query(new WorkResultStatisticsQuery
            {
                ProjectName = _currentProjectName ?? string.Empty,
                StartTimeUtc = startTimeUtc,
                EndTimeUtc = endTimeUtc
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
        /// 首次检测时为四路相机分别连接对应AIDT Runtime，任一路失败则释放本次全部连接。
        /// </summary>
        private void EnsureAidtDetectionClientsInitialized()
        {
            var registeredModelIds = new Dictionary<int, string>();
            for (var cameraIndex = 1; cameraIndex <= 4; cameraIndex++)
            {
                var endpoint = string.Format("127.0.0.1:{0}", 50051 + cameraIndex * 1000);
                registeredModelIds[cameraIndex] = AidtDetectionClient.ReadRegisteredModelId(endpoint);
            }
            if (_aidtDetectionClients.Count == 4
                && registeredModelIds.All(pair =>
                    _aidtDetectionClients.ContainsKey(pair.Key)
                    && string.Equals(
                        _aidtDetectionClients[pair.Key].ModelId,
                        pair.Value,
                        StringComparison.Ordinal)))
            {
                return;
            }

            foreach (var existingClient in _aidtDetectionClients.Values)
            {
                existingClient.Dispose();
            }
            _aidtDetectionClients.Clear();

            var registeredModels = new List<string>();
            try
            {
                for (var cameraIndex = 1; cameraIndex <= 4; cameraIndex++)
                {
                    var endpoint = string.Format("127.0.0.1:{0}", 50051 + cameraIndex * 1000);
                    var modelId = registeredModelIds[cameraIndex];
                    _aidtDetectionClients[cameraIndex] = new AidtDetectionClient(
                        endpoint,
                        modelId,
                        "cam" + cameraIndex);
                    registeredModels.Add(string.Format("CAM{0}={1}", cameraIndex, modelId));
                }
            }
            catch
            {
                foreach (var client in _aidtDetectionClients.Values)
                {
                    client.Dispose();
                }
                _aidtDetectionClients.Clear();
                throw;
            }

            AppendLog(string.Format(
                "AIDT SOP四路Runtime连接成功：51051、52051、53051、54051；已注册模型：{0}；结果按request_id对齐。",
                string.Join("，", registeredModels)));
        }

        /// <summary>
        /// 返回指定相机的AIDT客户端，服务尚未初始化时给出可操作的错误信息。
        /// </summary>
        private AidtDetectionClient GetAidtDetectionClient(int cameraIndex)
        {
            AidtDetectionClient client;
            if (!_aidtDetectionClients.TryGetValue(cameraIndex, out client) || client == null)
            {
                throw new InvalidOperationException(string.Format("相机{0}的AIDT Runtime尚未连接。", cameraIndex));
            }
            return client;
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
            _aidtFrameCorrelationStore.Clear();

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
            Ts_Camera.ForeColor = ResolveReadableStatusTextColor(Ts_Camera.BackColor);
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
            ApplyRuntimeIntegrationSettings(_runtimeContext.CurrentProjectParameters);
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
        /// 应用项目运行模式与PLC配置；仅在配置实际变化时重启在线PLC轮询。
        /// </summary>
        private void ApplyRuntimeIntegrationSettings(ProjectParameters parameters)
        {
            var safeParameters = parameters ?? new ProjectParameters();
            var nextMode = safeParameters.RuntimeMode == null
                ? SoftwareRunMode.Online
                : safeParameters.RuntimeMode.Mode;
            var nextPlc1Variables = safeParameters.PlcVariables == null
                ? new PlcVariables()
                : safeParameters.PlcVariables.Clone();
            var nextPlc2Variables = safeParameters.Plc2Variables == null
                ? new PlcVariables()
                : safeParameters.Plc2Variables.Clone();
            _onlineDetectionSampleIntervalMilliseconds = safeParameters.ProductionConfig.DetectionSampleIntervalMilliseconds;
            var nextKey = BuildRuntimeIntegrationKey(nextMode, nextPlc1Variables, nextPlc2Variables);
            var changed = !string.Equals(_runtimeIntegrationKey, nextKey, StringComparison.Ordinal);
            _runMode = nextMode;
            _plc1Runtime.Variables = nextPlc1Variables;
            _plc2Runtime.Variables = nextPlc2Variables;
            _runtimeIntegrationKey = nextKey;
            UpdateRunModeButtonState();
            UpdatePlcConnectionStatus(_plc1Runtime);
            UpdatePlcConnectionStatus(_plc2Runtime);

            if (!_mainFormShown || !changed)
            {
                return;
            }

            if (_runMode == SoftwareRunMode.Online)
            {
                InitializePlcCommunication();
            }
            else
            {
                StopPlcCommunication();
            }
        }

        /// <summary>
        /// 生成模式和PLC参数指纹，用于避免普通界面状态刷新触发重复重连。
        /// </summary>
        private static string BuildRuntimeIntegrationKey(
            SoftwareRunMode mode,
            PlcVariables plc1Variables,
            PlcVariables plc2Variables)
        {
            var plc1 = plc1Variables ?? new PlcVariables();
            var plc2 = plc2Variables ?? new PlcVariables();
            return string.Join("|",
                mode,
                "PLC1",
                plc1.Enabled,
                plc1.IpAddress ?? string.Empty,
                plc1.Port,
                plc1.Rack,
                plc1.Slot,
                plc1.ConnectTimeoutMilliseconds,
                plc1.PollIntervalMilliseconds,
                plc1.ActiveValue,
                plc1.CarModelAddress ?? string.Empty,
                plc1.RivetTotalAddress ?? string.Empty,
                plc1.StartWorkAddress ?? string.Empty,
                plc1.EndWorkAddress ?? string.Empty,
                plc1.GunRivetIndexAddress ?? string.Empty,
                plc1.GunStateAddress ?? string.Empty,
                plc1.Gun2RivetIndexAddress ?? string.Empty,
                plc1.Gun2StateAddress ?? string.Empty,
                plc1.CycleResultCodeAddress ?? string.Empty,
                plc1.ResultValidAddress ?? string.Empty,
                plc1.VisionReadyAddress ?? string.Empty,
                "PLC2",
                plc2.Enabled,
                plc2.IpAddress ?? string.Empty,
                plc2.Port,
                plc2.Rack,
                plc2.Slot,
                plc2.ConnectTimeoutMilliseconds,
                plc2.PollIntervalMilliseconds,
                plc2.ActiveValue,
                plc2.CarModelAddress ?? string.Empty,
                plc2.RivetTotalAddress ?? string.Empty,
                plc2.StartWorkAddress ?? string.Empty,
                plc2.EndWorkAddress ?? string.Empty,
                plc2.GunRivetIndexAddress ?? string.Empty,
                plc2.GunStateAddress ?? string.Empty,
                plc2.Gun2RivetIndexAddress ?? string.Empty,
                plc2.Gun2StateAddress ?? string.Empty,
                plc2.CycleResultCodeAddress ?? string.Empty,
                plc2.ResultValidAddress ?? string.Empty,
                plc2.VisionReadyAddress ?? string.Empty);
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
                var orderedActions = (actions ?? Enumerable.Empty<SopActionItem>())
                    .Where(item => item != null)
                    .OrderBy(ResolveAidtPhysicalSequence)
                    .ThenBy(item => item.StepNo)
                    .ToList();
                var lane1Count = orderedActions.Count(item => item.Enabled && item.LaneId != 2);
                var lane2Count = orderedActions.Count(item => item.Enabled && item.LaneId == 2);
                tabPage1.Text = string.Format("孔位状态（通路1 {0} + 通路2 {1} = {2}）",
                    lane1Count,
                    lane2Count,
                    lane1Count + lane2Count);
                foreach (var action in orderedActions)
                {
                    var roi = action.Roi ?? new HoleRoiDefinition();
                    var item = new ListViewItem(ResolveAidtPhysicalSequence(action).ToString())
                    {
                        Tag = action.Clone(),
                        UseItemStyleForSubItems = false
                    };
                    item.SubItems.Add(action.ActionName ?? string.Empty);
                    item.SubItems.Add(string.IsNullOrWhiteSpace(roi.HoleId) ? "-" : roi.HoleId);
                    item.SubItems.Add("-");
                    item.SubItems.Add(GetInitialSopStatus(action));
                    item.SubItems.Add(GetInitialSopStatus(action));
                    item.SubItems.Add("通路" + (action.LaneId == 2 ? "2" : "1"));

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
            lbl_ActionName.Text = detectionState.IsRunning ? detectionState.CurrentActionName : BuildActionSummary(context.CurrentProjectParameters);

            if (cameraState.IsConnected && _multiCameraConnected.Values.Any(value => value))
            {
                UpdateMultiCameraStatusText();
            }
            else
            {
                Ts_Camera.Text = "相机未连接";
                Ts_Camera.BackColor = Color.Red;
                Ts_Camera.ForeColor = ResolveReadableStatusTextColor(Ts_Camera.BackColor);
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

            var lane1Count = actions.Count(item => item != null && item.Enabled && item.LaneId != 2);
            var lane2Count = actions.Count(item => item != null && item.Enabled && item.LaneId == 2);
            return string.Format("通路1：{0}孔 + 通路2：{1}孔 = 总孔数：{2}",
                lane1Count,
                lane2Count,
                lane1Count + lane2Count);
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
            series.Label = "#VALX\n#PERCENT{P1}";
            series.LegendText = "#AXISLABEL";
            series.Font = new Font("微软雅黑", 8F, FontStyle.Regular);
            series.LabelForeColor = Color.FromArgb(225, 235, 242);
            series["PieLabelStyle"] = "Outside";
            series["PieLineColor"] = "Gray";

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

            if (okCount > 0)
            {
                var okPointIndex = series.Points.AddXY("正确作业", okCount);
                series.Points[okPointIndex].Color = Color.SeaGreen;
                series.Points[okPointIndex].ToolTip = string.Format("正确作业: {0}/{1}", okCount, totalCount);
            }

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
