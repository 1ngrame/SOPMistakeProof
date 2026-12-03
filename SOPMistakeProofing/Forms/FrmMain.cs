using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using SOPMistakeProofing.DAL;
using SOPMistakeProofing.Common.Controls;
using SOPMistakeProofing.Common.Models;
using SOPMistakeProofing.Common.Services;
using SOPMistakeProofing.Core.Camera.Models;
using SOPMistakeProofing.Core.Camera.Services;
using SOPMistakeProofing.Core.Detection.Services;
using SOPMistakeProofing.Core.Replay;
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
using PlcGunSignalStatistics = SOPMistakeProofing.Core.Detection.Models.PlcGunSignalStatistics;
using AidtSopBusinessState = SOPMistakeProofing.Core.Detection.Models.AidtSopBusinessState;
using AidtSopHoleBusinessState = SOPMistakeProofing.Core.Detection.Models.AidtSopHoleBusinessState;
using AidtMappedHoleState = SOPMistakeProofing.Core.Detection.Models.AidtMappedHoleState;
using YoloDetectionBox = SOPMistakeProofing.Core.Detection.Models.YoloDetectionBox;
using SopHoleOverlayItem = SOPMistakeProofing.Core.Detection.Models.SopHoleOverlayItem;
using SopHoleOverlayState = SOPMistakeProofing.Core.Detection.Models.SopHoleOverlayState;
using HslCommunication.Profinet.Siemens;

namespace SOPMistakeProofing
{
    public partial class FrmMain : Form
    {
        private static readonly string[] AidtHealthEndpointUrls =
        {
            "http://127.0.0.1:51052/health",
            "http://127.0.0.1:52052/health",
            "http://127.0.0.1:53052/health",
            "http://127.0.0.1:54052/health",
            "http://127.0.0.1:56001/health",
            "http://127.0.0.1:56002/health"
        }; // 四路Runtime和两个汇合器的本机健康检查地址。
        private string _currentProjectName; // 当前加载的项目名称。
        private long _displayLogSequence; // 在线程提交日志时分配序号，隔离跨周期排队的旧日志。
        private AppRuntimeContext _runtimeContext; // 当前项目、相机、检测和统计运行上下文。
        private readonly HikvisionPreviewService _camera1Preview = new HikvisionPreviewService(); // 兼容旧双相机流程的相机1预览服务。
        private readonly HikvisionPreviewService _camera2Preview = new HikvisionPreviewService(); // 兼容旧双相机流程的相机2预览服务。
        private readonly Dictionary<int, AidtDetectionClient> _aidtDetectionClients = new Dictionary<int, AidtDetectionClient>(); // 四路相机各自独立的AIDT同步检测客户端。
        private readonly AidtFrameCorrelationStore _aidtFrameCorrelationStore = new AidtFrameCorrelationStore(); // request_id到原始YV12帧的短时关联缓存。
        private readonly Dictionary<string, AidtOriginalFrameReference> _latestAidtOriginalFrames = new Dictionary<string, AidtOriginalFrameReference>(StringComparer.OrdinalIgnoreCase); // 各相机完整SOP结果最近关联成功的原图。
        private readonly Dictionary<string, AidtSopBusinessState> _latestAidtBusinessStates = new Dictionary<string, AidtSopBusinessState>(StringComparer.OrdinalIgnoreCase); // 设备A和设备B最近一次完整业务状态。
        private readonly Dictionary<string, string> _lastAidtMonitorErrors = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); // 各设备最近一次监听错误，避免断线时重复刷日志。
        private readonly Dictionary<string, AidtResultMonitorUiState> _aidtResultMonitorUiStates = new Dictionary<string, AidtResultMonitorUiState>(StringComparer.OrdinalIgnoreCase); // 设备A/B完整结果通道的独立界面状态。
        private readonly Dictionary<string, IReadOnlyDictionary<string, IReadOnlyList<PointF>>> _latestLiveHolePolygons = new Dictionary<string, IReadOnlyDictionary<string, IReadOnlyList<PointF>>>(StringComparer.OrdinalIgnoreCase); // 各相机由参考ROI映射到当前画面的孔位多边形。
        private readonly Dictionary<string, IReadOnlyList<PointF>> _latestLiveWorkpiecePolygons = new Dictionary<string, IReadOnlyList<PointF>>(StringComparer.OrdinalIgnoreCase); // 各相机四角点形成的工件有效边界。
        private readonly HashSet<string> _lockedSynchronousMappedPolygonCameras = new HashSet<string>(StringComparer.OrdinalIgnoreCase); // 离线工件首次四点映射成功后锁定，避免基准点短时误检使孔号漂移。
        private readonly Dictionary<string, string> _lastSynchronousGunTipDiagnostics = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); // 各相机最近一次同步枪嘴诊断，避免重复刷屏。
        private readonly Dictionary<string, string> _latestGunTipHoleIds = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); // 各相机当前枪嘴命中的项目孔位。
        private readonly Dictionary<string, string> _lastCoordinateMappingMessages = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); // 抑制重复输出相同定位状态。
        private readonly GunTipTracker _gunTipTracker = new GunTipTracker(); // 各相机内独立跟踪多把铆枪，防止停留证据串枪。
        private AidtSopResultMonitor _aidtSopResultMonitor; // 双设备完整SOP结果、重同步和游标持久化监听器。
        private bool _aidtRuntimeStartupStarted; // 防止主界面生命周期内重复调用AIDT启动控制脚本。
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
        private const float FixedCoordinateCornerReferenceTolerancePixels = 100F; // 固定坐标模式只接收SOP参考角点100px范围内的一对一角点信号。

        /// <summary>区分完整结果通道的等待、正常、重同步和确认断开状态。</summary>
        private enum AidtResultMonitorUiState
        {
            Waiting,
            Connected,
            Resynchronizing,
            Disconnected
        }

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
            public System.Threading.Timer HealthTimer;
            public int HealthBusy;
            public bool LastHeartbeatValue;
            public int HealthGeneration;
            public bool CommunicationStopped = true;
            public string LastHealthMessage;
            public bool Connected;
            public string LastError { get; set; } = string.Empty;
            public string LastCarModel { get; set; } = string.Empty;
            public string PendingWorkpieceNumber { get; set; } = string.Empty; // 本次启动读取成功的原始SN，与界面失败提示分开；启动处理后消费。
            public bool? LastStartSignal;
            public long? PendingStartLogBoundary; // PLC开始轮询前的日志边界，用于保留本次开始及工件SN读取日志。
            public bool? LastEndSignal;
            public ushort? LastRivetTotal;
            public Dictionary<string, string> LastReadValues { get; } = new Dictionary<string, string>();
            public Dictionary<string, string> ReadErrors { get; } = new Dictionary<string, string>();
            public HashSet<string> DisplayedReadSignals { get; } = new HashSet<string>(); // 本次软件运行已在界面提示成功的信号，重连不清空。
        }

        private readonly PlcConnectionRuntime _plc1Runtime = new PlcConnectionRuntime("PLC1", "A", 1, 2); // PLC1只驱动CAM1和CAM2。
        private readonly PlcConnectionRuntime _plc2Runtime = new PlcConnectionRuntime("PLC2", "B", 3, 4); // PLC2只驱动CAM3和CAM4。
        private string _runtimeIntegrationKey = string.Empty; // 用于识别PLC配置是否发生变化。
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

            public GunTipDwellGate DwellGate { get; } = new GunTipDwellGate();

            public int DualCameraMinimumStayMilliseconds { get; set; } = 400;

            public bool NearHoleGroupModeEnabled { get; set; }

            public int NearHoleGroupMaximumCenterDistancePixels { get; set; } = 30;

            public Dictionary<string, TimeSpan> CameraTimelineOffsets { get; } = new Dictionary<string, TimeSpan>(StringComparer.OrdinalIgnoreCase);

            public Dictionary<int, DateTime> StepStartedAtByLane { get; } = new Dictionary<int, DateTime>();

            public string LastOutOfOrderKey { get; set; } = string.Empty;

            public HashSet<string> CompletedHoleIds { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            public HashSet<string> SequenceErrorHoleIds { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            public HashSet<string> ReportedNearHoleAssignments { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            public bool HasValidGunTipObservation { get; set; }

        }

        /// <summary>
        /// 保存一个工件从整件开始信号到结束信号之间的运行信息。
        /// </summary>
        private sealed class WorkpieceCycleRuntimeState
        {
            public WorkpieceCycleResult PendingPlcResult { get; set; } // 等待PLC结束信号反馈，新周期不继承。

            public bool IsActive { get; set; }

            public DateTime StartTimestamp { get; set; }

            public bool HasValidVisibility { get; set; }

            public bool HasActionEvaluation { get; set; }

            public bool HasSequenceError { get; set; }

            public bool ImmediateMissingHoleNgEnabled { get; set; } // 工件开始时冻结报警策略，配置修改从下一件生效。
            public bool ForceResultValidationEnabled { get; set; } = true; // 本件是否要求拉力结果，关闭时仍验证视觉和起止。
            public bool StartedByPlc { get; set; } // 手动调试和纯视觉周期不计入生产数据库。
            public DateTime? ActualPlcEndTimestamp { get; set; } // 冻结首次真实结束边沿，不含补帧/异常收尾耗时。
            public bool ProductionRecordSaved { get; set; }

            public WorkpieceCycleResult SequenceAlarmResult { get; set; } // 顺序报警锁存，只有新工件周期不继承。
            public bool SequenceAlarmPublished { get; set; }
            public bool SequenceAlarmSuperseded { get; set; } // 下一件PLC开始已接受，旧报警只保留归档，不再发送。

            public Dictionary<string, string> DiagnosticSequenceReasons { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            public HashSet<string> DiagnosticVisualObservedHoles { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            public Dictionary<string, DateTime> VisualHoleCompletionTimes { get; } = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
            public bool PlcModeEnabled { get; set; } = true; // 本件开始时冻结模式，参数变化从下一件生效。
            public PlcRivetingActionGate RivetingGate { get; set; }
            public int GunCount { get; set; }
            public Dictionary<int, PlcGunSignalStatistics> GunSignalStatistics { get; } = new Dictionary<int, PlcGunSignalStatistics>();
            public bool GunSignalStatisticsFrozen { get; set; } // 工件结束即停止统计，补帧等待不延长计数区间。
            public bool GunSignalStatisticsLogged { get; set; }
            public Dictionary<string, int> GunAssignments { get; set; }
            public IReadOnlyDictionary<string, IReadOnlyList<string>> NearHoleGroups { get; set; }
                = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase); // 周期开始快照，A/B按各自枪号和相机分组。
            public string WorkpieceNumber { get; set; } = string.Empty;
            public string DiagnosticProjectName { get; set; }
            public IReadOnlyList<SopActionItem> DiagnosticActions { get; set; }
            public SopSequenceStateMachine DiagnosticStateMachine { get; set; }
            public string ArtifactSessionId { get; } = Guid.NewGuid().ToString("N");
            public string ArtifactDirectory { get; set; }
            public bool EndCaptureAttempted { get; set; }
            public bool ArtifactsFinalized { get; set; }
            public WorkpieceCycleLog CycleLog { get; set; }
            public bool DeferCycleLogSeal { get; set; } // PLC结束反馈写入后再封口，避免最终握手日志丢失。
            public TaskCompletionSource<bool> CycleLogReady { get; } = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            public Dictionary<int, WorkpieceEndSnapshot> EndSnapshots { get; } = new Dictionary<int, WorkpieceEndSnapshot>();
            public List<string> ArtifactErrors { get; } = new List<string>();
            public List<string> SavedRecordingPaths { get; } = new List<string>(); // 本周期实际保存路径，包含归档后的重名后缀。
            public Dictionary<long, PlcRivetingActionResult> RivetingActions { get; } = new Dictionary<long, PlcRivetingActionResult>();
            public HashSet<long> SequenceCheckedActions { get; } = new HashSet<long>();
            public HashSet<long> CompletedRivetingActions { get; } = new HashSet<long>();
            public DateTime? RequestedPlcEndTimestamp { get; set; }
            public bool SuppressLiveOverlays { get; set; } // 收到整件结束即禁止回绘，等待补证据不影响清屏。
            public HashSet<string> RequiredRivetingHoles { get; set; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            public Dictionary<int, PlcRivetingActionResult> GunActions { get; } = new Dictionary<int, PlcRivetingActionResult>();
            public Dictionary<string, PlcRivetingActionResult> HoleRivetingResults { get; } = new Dictionary<string, PlcRivetingActionResult>(StringComparer.OrdinalIgnoreCase);

            public HashSet<string> SequenceErrorHoleIds { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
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

            public bool AwaitingDepartureBeforeRearm { get; set; }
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
            // 版本号统一取自Properties/AssemblyInfo.cs，发布更新时无需同步修改界面文本。
            Ts_SoftwareVersion.Text = "软件版本：V" + Application.ProductVersion;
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
        }

        /// <summary>
        /// 主界面首次显示后启动AIDT、实时预览和自动检测，并按在线模式初始化PLC通讯。
        /// </summary>
        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            _mainFormShown = true;
            StartAidtSopResultMonitoring();
            if (_startDefaultDualOfflineTestOnShown)
            {
                _ = StartAidtRuntimeOnStartupAsync();
                BeginInvoke(new Action(StartDefaultDualOfflineTestFromStartup));
                return;
            }
            BeginInvoke(new Action(InitializeCameraPreviewsAndDetectionOnStartup));
            InitializePlcCommunication();
        }

        /// <summary>
        /// 先检查AIDT六个服务端点；全部健康时复用现有服务，否则在后台固定启动四路服务。
        /// </summary>
        private async Task<bool> StartAidtRuntimeOnStartupAsync()
        {
            if (IsDisposed)
            {
                return false;
            }
            if (_aidtRuntimeStartupStarted)
            {
                return await AreAidtServicesHealthyAsync();
            }

            _aidtRuntimeStartupStarted = true;
            var parameters = _runtimeContext == null
                ? RuntimeContextService.CurrentProjectParameters
                : _runtimeContext.CurrentProjectParameters.Clone();
            ProjectConfigurationNormalizer.Normalize(parameters);
            var packageDirectory = parameters.ProductionConfig.AidtRuntimePackageDirectory;
            UpdateAidtPackageVersion(packageDirectory);

            try
            {
                if (await AreAidtServicesHealthyAsync())
                {
                    AppendLogThreadSafe("AIDT服务已在后台运行，跳过重复启动。");
                    return true;
                }

                var controlScriptPath = Path.Combine(packageDirectory, "control", "sop_control.ps1");
                if (!File.Exists(controlScriptPath))
                {
                    AppendLog("AIDT自动启动失败：参数设置中的运行包目录无效，找不到控制脚本 " + controlScriptPath);
                    return false;
                }

                AppendLog("正在从参数目录自动启动AIDT服务：" + packageDirectory);
                var startInfo = new ProcessStartInfo
                {
                    FileName = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.Windows),
                        "System32",
                        "WindowsPowerShell",
                        "v1.0",
                        "powershell.exe"),
                    WorkingDirectory = Path.GetDirectoryName(controlScriptPath),
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    StandardOutputEncoding = Encoding.UTF8,
                    StandardErrorEncoding = Encoding.UTF8
                };
                startInfo.ArgumentList.Add("-NoProfile");
                startInfo.ArgumentList.Add("-ExecutionPolicy");
                startInfo.ArgumentList.Add("Bypass");
                startInfo.ArgumentList.Add("-File");
                startInfo.ArgumentList.Add(controlScriptPath);
                startInfo.ArgumentList.Add("start");
                startInfo.ArgumentList.Add("-WaitSeconds");
                startInfo.ArgumentList.Add("200");
                startInfo.ArgumentList.Add("-Cameras");
                startInfo.ArgumentList.Add("4");

                using (var process = Process.Start(startInfo))
                {
                    if (process == null)
                    {
                        throw new InvalidOperationException("无法创建AIDT控制进程。");
                    }

                    var standardOutputTask = process.StandardOutput.ReadToEndAsync();
                    var standardErrorTask = process.StandardError.ReadToEndAsync();
                    await process.WaitForExitAsync();
                    var standardOutput = (await standardOutputTask).Trim();
                    var standardError = (await standardErrorTask).Trim();
                    if (process.ExitCode != 0)
                    {
                        throw new InvalidOperationException(string.IsNullOrWhiteSpace(standardError)
                            ? standardOutput
                            : standardError);
                    }
                    if (!await AreAidtServicesHealthyAsync())
                    {
                        throw new InvalidOperationException("启动命令已结束，但四路Runtime和两个汇合器未全部通过健康检查。");
                    }

                    AppendLogThreadSafe("AIDT服务自动启动完成：四路Runtime和两个汇合器已就绪。");
                }
                return true;
            }
            catch (Exception exception)
            {
                LogHelper.Error("AIDT服务自动启动失败", exception);
                AppendLog("AIDT自动启动失败，主界面仍可使用：" + exception.Message);
                return false;
            }
        }

        /// <summary>并行完成AIDT启动和相机预览，全部条件满足后复用菜单流程自动开始在线检测。</summary>
        private async void InitializeCameraPreviewsAndDetectionOnStartup()
        {
            var aidtStartupTask = StartAidtRuntimeOnStartupAsync();
            InitializeCameraPreviewsOnStartup();
            var aidtReady = await aidtStartupTask;
            if (IsDisposed)
            {
                return;
            }

            TryStartDetectionAfterInitialization(aidtReady);
        }

        /// <summary>校验运行模式、AIDT、拓扑和全部启用相机状态，通过后自动调用现有开始检测流程。</summary>
        private void TryStartDetectionAfterInitialization(bool aidtReady)
        {
            var parameters = _runtimeContext == null
                ? new ProjectParameters()
                : _runtimeContext.CurrentProjectParameters.Clone();
            ProjectConfigurationNormalizer.Normalize(parameters);
            var topologyErrors = ProjectConfigurationNormalizer.ValidateProductionTopology(parameters);
            var enabledCameraIndexes = parameters.Cameras
                .Where(camera => camera != null && camera.Enabled)
                .Select(camera => GetCameraIndex(camera.CameraId))
                .Distinct()
                .ToList();
            var onlineCameraCount = enabledCameraIndexes.Count(IsCameraOnline);
            var detectionRunning = _runtimeContext != null
                                   && _runtimeContext.CurrentDetectionState != null
                                   && _runtimeContext.CurrentDetectionState.IsRunning;
            if (!CanAutomaticallyStartDetection(
                    aidtReady,
                    detectionRunning,
                    enabledCameraIndexes.Count,
                    onlineCameraCount,
                    topologyErrors.Count))
            {
                var reason = detectionRunning
                        ? "检测已经运行"
                        : !aidtReady
                            ? "AIDT服务未就绪"
                            : topologyErrors.Count > 0
                                ? string.Join("；", topologyErrors)
                                : enabledCameraIndexes.Count == 0
                                    ? "项目未启用相机"
                                    : string.Format("启用{0}台，成功取流{1}台", enabledCameraIndexes.Count, onlineCameraCount);
                AppendLog("初始化自动开始检测已跳过：" + reason + "。");
                return;
            }

            AppendLog("软件初始化和相机预览已完成，正在自动开始检测。");
            Btn_StartMultiCamera_Click(this, EventArgs.Empty);
            var started = _runtimeContext != null
                          && _runtimeContext.CurrentDetectionState != null
                          && _runtimeContext.CurrentDetectionState.IsRunning;
            AppendLog(started
                ? "软件初始化完成，已自动进入检测状态。"
                : "初始化自动开始检测未成功，请根据前序日志检查AIDT、相机或项目配置。");
        }

        /// <summary>仅当AIDT就绪、未在检测且全部启用相机在线时允许初始化自动检测。</summary>
        internal static bool CanAutomaticallyStartDetection(
            bool aidtReady,
            bool detectionRunning,
            int enabledCameraCount,
            int onlineCameraCount,
            int topologyErrorCount)
        {
            return aidtReady
                   && !detectionRunning
                   && topologyErrorCount == 0
                   && enabledCameraCount > 0
                   && onlineCameraCount == enabledCameraCount;
        }

        /// <summary>
        /// 逐一访问AIDT四路Runtime和两个汇合器的健康端点，全部返回成功状态才视为服务已就绪。
        /// </summary>
        private static async Task<bool> AreAidtServicesHealthyAsync()
        {
            using var httpClient = new HttpClient
            {
                Timeout = TimeSpan.FromSeconds(2)
            };
            foreach (var endpointUrl in AidtHealthEndpointUrls)
            {
                try
                {
                    using var response = await httpClient.GetAsync(endpointUrl);
                    if (!response.IsSuccessStatusCode)
                    {
                        return false;
                    }
                }
                catch (HttpRequestException)
                {
                    return false;
                }
                catch (TaskCanceledException)
                {
                    return false;
                }
            }

            return true;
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
            // 只在程序退出时有界等待保存收尾，正常检测与下一次录像不等待文件写盘。
            if (!ReplayFileCoordinator.DrainAsync(TimeSpan.FromSeconds(7)).GetAwaiter().GetResult())
                Trace.TraceWarning("退出时AIDT回放记录尚未全部封口，末尾数据可能不完整。");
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

            var baseException = e.Exception.GetBaseException();
            var disconnected = ShouldMarkAidtResultDisconnected(
                e.ConsecutiveFailureCount,
                e.HealthAvailable);
            var errorSignature = string.Format(
                "{0}|{1}|{2}",
                e.Exception.GetType().FullName,
                baseException.Message,
                disconnected);
            var shouldLog = false;
            lock (_lastAidtMonitorErrors)
            {
                string previous;
                shouldLog = e.ConsecutiveFailureCount == 1
                            || !_lastAidtMonitorErrors.TryGetValue(e.DeviceId, out previous)
                            || !string.Equals(previous, errorSignature, StringComparison.Ordinal);
                _lastAidtMonitorErrors[e.DeviceId] = errorSignature;
            }
            if (shouldLog)
            {
                AppendLogThreadSafe(string.Format(
                    "AIDT {0}{1}：地址={2}，连续失败={3}，/health={4}，请求异常={5}，底层原因={6}",
                    e.DeviceId,
                    disconnected ? "完整结果服务未连接" : "完整结果监听异常，将自动重同步",
                    string.IsNullOrWhiteSpace(e.ResultUrl) ? "未知" : e.ResultUrl,
                    e.ConsecutiveFailureCount,
                    e.HealthAvailable ? "正常" : "失败",
                    e.Exception.Message,
                    baseException.Message));
            }
            if (!IsDisposed && IsHandleCreated)
            {
                BeginInvoke(new Action<string, AidtResultMonitorUiState>(SetAidtResultMonitorUiState),
                    e.DeviceId,
                    disconnected
                        ? AidtResultMonitorUiState.Disconnected
                        : AidtResultMonitorUiState.Resynchronizing);
            }
        }

        /// <summary>连续失败达到阈值且健康接口不可用时，才把完整结果通道判定为断开。</summary>
        internal static bool ShouldMarkAidtResultDisconnected(int consecutiveFailureCount, bool healthAvailable)
        {
            return consecutiveFailureCount >= 3 && !healthAvailable;
        }

        /// <summary>在界面线程记录单个设备的完整结果通道状态并刷新底部状态栏。</summary>
        private void SetAidtResultMonitorUiState(string deviceId, AidtResultMonitorUiState state)
        {
            if (IsDisposed || !IsHandleCreated)
            {
                return;
            }
            if (InvokeRequired)
            {
                BeginInvoke(new Action<string, AidtResultMonitorUiState>(SetAidtResultMonitorUiState), deviceId, state);
                return;
            }

            _aidtResultMonitorUiStates[deviceId ?? string.Empty] = state;
            AidtResultMonitorUiState deviceAState;
            AidtResultMonitorUiState deviceBState;
            if (!_aidtResultMonitorUiStates.TryGetValue("device_a", out deviceAState))
            {
                deviceAState = AidtResultMonitorUiState.Waiting;
            }
            if (!_aidtResultMonitorUiStates.TryGetValue("device_b", out deviceBState))
            {
                deviceBState = AidtResultMonitorUiState.Waiting;
            }

            Ts_AidtResults.Text = string.Format(
                "AIDT结果：A{0} / B{1}",
                FormatAidtResultMonitorUiState(deviceAState),
                FormatAidtResultMonitorUiState(deviceBState));
            Ts_AidtResults.BackColor = deviceAState == AidtResultMonitorUiState.Disconnected
                                           || deviceBState == AidtResultMonitorUiState.Disconnected
                ? Color.Red
                : deviceAState == AidtResultMonitorUiState.Resynchronizing
                  || deviceBState == AidtResultMonitorUiState.Resynchronizing
                    ? Color.DarkOrange
                    : deviceAState == AidtResultMonitorUiState.Connected
                      && deviceBState == AidtResultMonitorUiState.Connected
                        ? Color.SeaGreen
                        : Color.DimGray;
            Ts_AidtResults.ForeColor = ResolveReadableStatusTextColor(Ts_AidtResults.BackColor);
        }

        /// <summary>把完整结果监听状态转换为现场状态栏使用的简短中文。</summary>
        private static string FormatAidtResultMonitorUiState(AidtResultMonitorUiState state)
        {
            switch (state)
            {
                case AidtResultMonitorUiState.Connected:
                    return "正常";
                case AidtResultMonitorUiState.Resynchronizing:
                    return "重同步中";
                case AidtResultMonitorUiState.Disconnected:
                    return "未连接";
                default:
                    return "等待";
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
            var recovered = false;
            lock (_lastAidtMonitorErrors)
            {
                recovered = _lastAidtMonitorErrors.Remove(state.DeviceId);
            }
            if (recovered)
            {
                AppendLog(string.Format("AIDT {0}完整结果已恢复并完成重同步。", state.DeviceId));
            }
            SetAidtResultMonitorUiState(state.DeviceId, AidtResultMonitorUiState.Connected);
            if (_preserveOfflineClosedLoopResult
                && string.Equals(state.DeviceId, "device_a", StringComparison.OrdinalIgnoreCase))
            {
                return;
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
            if (_frameDetectionEnabled)
            {
                // 实时检测使用带置信度的原始AIDT结果建立映射，避免无置信度的汇总角点绕过参数卡控。
                return;
            }
            var parameters = _runtimeContext == null ? new ProjectParameters() : _runtimeContext.CurrentProjectParameters;
            foreach (var pair in state.CameraMappings)
            {
                var cameraResult = pair.Value;
                var cameraId = NormalizeAidtCameraId(pair.Key);
                var camera = ProjectConfigurationNormalizer.FindCamera(parameters, cameraId);
                if (camera == null || !CanShowWorkpieceOverlays(GetCameraIndex(cameraId))) continue;
                var referencePoints = camera == null || camera.Localization == null
                    ? new List<ImagePointDefinition>()
                    : camera.Localization.ReferenceCorners ?? new List<ImagePointDefinition>();

                AidtOriginalFrameReference correlatedFrame;
                if (cameraResult == null
                    || !cameraResult.Available
                    || !cameraResult.Fresh
                    || !cameraResult.Online
                    || (!cameraResult.MappingValid
                        && !(parameters.ProductionConfig.DynamicPositioningMinimumCornerCount == 3
                             && cameraResult.JdPoints.Count == 3))
                    || string.IsNullOrWhiteSpace(cameraResult.RequestId)
                    || !_aidtFrameCorrelationStore.TryGet(cameraResult.RequestId, out correlatedFrame))
                {
                    ClearInvalidCoordinateMapping(cameraId, "AIDT当前帧定位无效或request_id未关联原图。");
                    continue;
                }
                IReadOnlyList<PointF> localWorkpiecePolygon = null;
                var polygons = new Dictionary<string, IReadOnlyList<PointF>>(StringComparer.OrdinalIgnoreCase);
                var liveHoles = cameraResult.MappedHoles
                    .Where(hole => cameraResult.MappingValid && cameraResult.JdPoints.Count != 3
                                   && hole != null && hole.Polygon != null && hole.Polygon.Count >= 3)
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
                    if (!TryCreateDynamicWorkpieceMapping(
                            referencePoints.Select(point => new PointF(point.X, point.Y)).ToList(),
                            cameraResult.JdPoints,
                            parameters.ProductionConfig.DynamicPositioningMinimumCornerCount,
                            out mapper,
                            out localWorkpiecePolygon,
                            out reason))
                    {
                        ClearInvalidCoordinateMapping(cameraId, reason);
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
                RefreshSopHoleOverlay(cameraId);

                var workpiecePolygon = localWorkpiecePolygon ?? OrderWorkpieceCorners(cameraResult.JdPoints);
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
                    int cameraIndex;
                    if (int.TryParse(cameraId.Replace("CAM", string.Empty), out cameraIndex))
                    {
                        ApplySynchronousGunTipPoints(
                            cameraIndex,
                            cameraResult.RequestId,
                            correlatedFrame.Frame.Timestamp,
                            correlatedFrame.Frame.Width,
                            correlatedFrame.Frame.Height,
                            tools.Select(tool => tool.Tip).ToList(),
                            true);
                    }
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

            lock (_sopSequenceSync)
            {
                if (!CanShowWorkpieceOverlays(cameraIndex)) gunTip = null;
                HikvisionPreviewService preview;
                if (_multiCameraPreviews.TryGetValue(cameraIndex, out preview))
                    preview.UpdateGunTipOverlay(gunTip, sourceWidth, sourceHeight);
                if (cameraIndex == 1) _camera1Preview.UpdateGunTipOverlay(gunTip, sourceWidth, sourceHeight);
                else if (cameraIndex == 2) _camera2Preview.UpdateGunTipOverlay(gunTip, sourceWidth, sourceHeight);
            }
        }

        /// <summary>
        /// 切换视频孔位状态叠加层，并立即刷新所有正在显示的相机画面。
        /// </summary>
        private void ShowHoleStatusOverlayToolStripMenuItem_Click(object sender, EventArgs e)
        {
            RefreshAllSopHoleOverlays();
            AppendLog(ShowHoleStatusOverlayToolStripMenuItem.Checked
                ? "已显示视频孔位状态叠加。"
                : "已隐藏视频孔位状态叠加。右侧表格判定不受影响。");
        }

        /// <summary>
        /// 选择右侧表格孔位时，在所有已映射相机画面中用白色描边突出该孔位。
        /// </summary>
        private void DiagnosticGrid_SelectionChanged(object sender, EventArgs e)
        {
            if (_diagnosticGridUpdateDepth > 0) return;
            RefreshAllSopHoleOverlays();
        }

        /// <summary>
        /// 在UI线程刷新四路相机以及当前离线播放器的孔位状态叠加。
        /// </summary>
        private void RefreshAllSopHoleOverlays()
        {
            if (IsDisposed || !IsHandleCreated)
            {
                return;
            }
            if (InvokeRequired)
            {
                BeginInvoke(new Action(RefreshAllSopHoleOverlays));
                return;
            }
            for (var cameraIndex = 1; cameraIndex <= 4; cameraIndex++)
            {
                RefreshSopHoleOverlay("CAM" + cameraIndex);
            }
        }

        /// <summary>
        /// 将一个相机的映射孔位和对应工件状态转换为轻量视频叠加数据。
        /// </summary>
        private void RefreshSopHoleOverlay(string cameraId)
        {
            if (IsDisposed || !IsHandleCreated)
            {
                return;
            }
            if (InvokeRequired)
            {
                BeginInvoke(new Action<string>(RefreshSopHoleOverlay), cameraId);
                return;
            }

            var normalizedCameraId = NormalizeAidtCameraId(cameraId);
            int cameraIndex;
            if (!int.TryParse(normalizedCameraId.Replace("CAM", string.Empty), out cameraIndex)
                || cameraIndex < 1
                || cameraIndex > 4)
            {
                return;
            }

            var overlays = new List<SopHoleOverlayItem>();
            IReadOnlyDictionary<string, IReadOnlyList<PointF>> polygons;
            var showOverlay = ShowHoleStatusOverlayToolStripMenuItem != null
                              && ShowHoleStatusOverlayToolStripMenuItem.Checked;
            if (showOverlay
                && (_offlineVideoTestRunning || CanShowWorkpieceOverlays(cameraIndex))
                && _latestLiveHolePolygons.TryGetValue(normalizedCameraId, out polygons)
                && polygons != null)
            {
                var camera = FindConfiguredCamera(cameraIndex);
                var statusColumn = camera != null
                                   && string.Equals(camera.WorkpieceSlotId, "B", StringComparison.OrdinalIgnoreCase)
                    ? 5
                    : 4;
                var selectionTable = !_offlineVideoTestRunning && !_offlineDualVideoMode && !_preserveOfflineClosedLoopResult
                    && string.Equals(camera?.WorkpieceSlotId, "B", StringComparison.OrdinalIgnoreCase) ? dgvWorkpieceB : dgvWorkpieceA;
                var selectedHoleId = selectionTable.SelectedRows.Count == 0
                    ? string.Empty
                    : (selectionTable.SelectedRows[0].Tag as SopActionItem)?.HoleId ?? string.Empty;
                foreach (var pair in polygons)
                {
                    var row = dgvWorkpieceA.Rows.Cast<DataGridViewRow>().FirstOrDefault(item =>
                        string.Equals((item.Tag as SopActionItem)?.HoleId, pair.Key, StringComparison.OrdinalIgnoreCase));
                    var statusText = row != null && row.Cells.Count > statusColumn
                        ? GetSopCellText(row, statusColumn)
                        : string.Empty;
                    overlays.Add(new SopHoleOverlayItem
                    {
                        HoleId = pair.Key,
                        Polygon = pair.Value,
                        State = ResolveSopHoleOverlayState(statusText),
                        Highlighted = string.Equals(pair.Key, selectedHoleId, StringComparison.OrdinalIgnoreCase)
                    });
                }
            }

            Size sourceSize;
            lock (_cameraViewportSync)
            {
                _cameraSourceSizes.TryGetValue(cameraIndex, out sourceSize);
            }
            HikvisionPreviewService preview;
            if (_multiCameraPreviews.TryGetValue(cameraIndex, out preview))
            {
                preview.UpdateSopHoleOverlay(overlays, sourceSize.Width, sourceSize.Height);
            }
            if (cameraIndex == 1)
            {
                _camera1Preview.UpdateSopHoleOverlay(overlays, sourceSize.Width, sourceSize.Height);
            }
            else if (cameraIndex == 2)
            {
                _camera2Preview.UpdateSopHoleOverlay(overlays, sourceSize.Width, sourceSize.Height);
            }
            if (_offlineVideoTestRunning && cameraIndex == _offlinePrimaryCameraIndex)
            {
                _offlineVideoPlayer.UpdateSopHoleOverlay(overlays, sourceSize.Width, sourceSize.Height);
            }
            if (_offlineVideoTestRunning
                && _offlineDualVideoMode
                && cameraIndex == _offlineSecondaryCameraIndex)
            {
                _offlineVideoPlayer2.UpdateSopHoleOverlay(overlays, sourceSize.Width, sourceSize.Height);
            }
        }

        /// <summary>
        /// 将表格状态文本统一转换为视频叠加使用的待检测、当前、完成和异常状态。
        /// </summary>
        internal static SopHoleOverlayState ResolveSopHoleOverlayState(string statusText)
        {
            var text = statusText ?? string.Empty;
            if (text.Contains("顺序提前")
                || text.Contains("拉力NG")
                || text.Contains("异常")
                || text.Contains("错误")
                || text.Contains("漏")
                || text.Contains("未完成")
                || text.Contains("未停留")
                || text.Contains("未连接"))
            {
                return SopHoleOverlayState.Abnormal;
            }
            if (IsStayedSopStatus(text))
            {
                return SopHoleOverlayState.Completed;
            }
            if (text.Contains("当前") || text.Contains("拉铆中") || text.Contains("待拉力结果") || text.Contains("待视觉确认"))
            {
                return SopHoleOverlayState.Current;
            }
            return SopHoleOverlayState.Pending;
        }

        /// <summary>判断状态文本是否表示孔位已经取得有效枪嘴停留证据，并兼容旧版“已完成”文案。</summary>
        private static bool IsStayedSopStatus(string statusText)
        {
            var text = statusText ?? string.Empty;
            return text.StartsWith("已停留", StringComparison.OrdinalIgnoreCase)
                   || text.StartsWith("已完成", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>判断状态文本是否表示提前停留候选，候选在轮到该孔位前不得被普通刷新覆盖。</summary>
        private static bool IsTentativeSopStatus(string statusText)
        {
            return (statusText ?? string.Empty).StartsWith("顺序待定", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>把单相机、单枪轨迹观测送入离线SOP闭环，禁止跨相机累计停留。</summary>
        private void ProcessOfflineTipSequence(
            string cameraId,
            string requestId,
            string trackId,
            string matchedHoleId,
            double centerDistancePixels,
            PointF? gunTip,
            DateTime timestamp,
            bool isNewTrack,
            bool trackLost)
        {
            var state = _offlineTipSequenceState;
            if (!_offlineDualVideoMode || state == null || state.SequenceMachine == null || state.SequenceMachine.IsCompleted)
            {
                return;
            }
            timestamp = NormalizeOfflineTipTimestamp(state, cameraId, timestamp);
            ProcessTipHoldObservation(
                state,
                state.SequenceMachine,
                cameraId,
                requestId,
                trackId,
                matchedHoleId,
                centerDistancePixels,
                gunTip,
                timestamp,
                true,
                string.Empty,
                isNewTrack,
                trackLost);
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

        /// <summary>累计同一相机和枪轨迹的连续停留，并在枪嘴明确离开后推进所属通路。</summary>
        private void ProcessTipHoldObservation(
            OfflineTipSequenceState state,
            SopSequenceStateMachine sequenceMachine,
            string cameraId,
            string requestId,
            string trackId,
            string holeId,
            double centerDistancePixels,
            PointF? gunTip,
            DateTime timestamp,
            bool offline,
            string workpieceSlotId,
            bool isNewTrack,
            bool trackLost)
        {
            if (!trackLost)
            {
                state.HasValidGunTipObservation = true;
            }
            var assignedHoleId = NearHoleGroupResolver.ResolveObservedHoleId(
                state.OrderedActions,
                state.NearHoleGroupModeEnabled,
                state.NearHoleGroupMaximumCenterDistancePixels,
                holeId,
                state.CompletedHoleIds);
            if (!string.IsNullOrWhiteSpace(holeId)
                && !string.Equals(assignedHoleId, holeId, StringComparison.OrdinalIgnoreCase))
            {
                var assignmentKey = holeId + "->" + assignedHoleId;
                if (state.ReportedNearHoleAssignments.Add(assignmentKey))
                {
                    AppendDiagnosticLog(string.Format(
                        "近孔组合分配：原始命中{0}，按独立停留次数分配为{1}。",
                        holeId,
                        assignedHoleId));
                }
            }
            var observedAction = state.OrderedActions.FirstOrDefault(item =>
                string.Equals(item.HoleId, assignedHoleId, StringComparison.OrdinalIgnoreCase));
            var assignedCenterDistance = ResolveMappedHoleCenterDistance(
                cameraId,
                holeId,
                assignedHoleId,
                gunTip,
                centerDistancePixels);
            var evidenceIntervalMilliseconds = offline
                ? OfflineVideoPlaybackService.SampleIntervalMilliseconds
                : Math.Max(1, _onlineDetectionSampleIntervalMilliseconds);
            var completion = state.DwellGate.ObserveAdaptive(
                cameraId,
                trackId,
                requestId,
                assignedHoleId,
                timestamp,
                ResolveTipMinimumStayMilliseconds(observedAction, cameraId),
                state.DualCameraMinimumStayMilliseconds,
                evidenceIntervalMilliseconds,
                isNewTrack,
                trackLost,
                assignedCenterDistance);
            if (completion == null || state.CompletedHoleIds.Contains(completion.HoleId))
            {
                return;
            }

            var action = state.OrderedActions.FirstOrDefault(item =>
                string.Equals(item.HoleId, completion.HoleId, StringComparison.OrdinalIgnoreCase));
            if (action == null)
            {
                return;
            }
            DateTime stepStartedAt;
            if (!state.StepStartedAtByLane.TryGetValue(action.LaneId, out stepStartedAt))
            {
                state.StepStartedAtByLane[action.LaneId] = completion.StartedAt;
            }
            var evidenceSource = completion.CameraId + "/" + completion.TrackId;
            var actionEvent = new RivetingActionEvent
            {
                HoleId = completion.HoleId,
                StepNo = action.StepNo,
                StartTime = completion.StartedAt,
                GunStartTime = completion.StartedAt,
                GunStopTime = completion.LastSeenAt,
                EndTime = completion.LastSeenAt,
                HoldMilliseconds = completion.HoldMilliseconds,
                MinimumCenterDistancePixels = completion.MinimumCenterDistancePixels,
                IsValid = true,
                Message = "同一枪轨迹完成进入、连续停留及离开或连续丢失闭环。"
            };
            var result = sequenceMachine.ProcessAction(actionEvent);
            if (result.IsTentative)
            {
                if (offline)
                {
                    var tentativeItem = dgvWorkpieceA.Rows.Cast<DataGridViewRow>().FirstOrDefault(row =>
                        string.Equals((row.Tag as SopActionItem)?.HoleId, action.HoleId, StringComparison.OrdinalIgnoreCase));
                    if (tentativeItem != null)
                    {
                        while (tentativeItem.Cells.Count <= 4)
                        {
                            tentativeItem.Cells.Add(new DataGridViewTextBoxCell { Value = "-" });
                        }
                        tentativeItem.Cells[3].Value = FormatAidtActionElapsed(
                            TimeSpan.FromMilliseconds(completion.HoldMilliseconds));
                        tentativeItem.Cells[4].Value = "顺序待定(" + evidenceSource + ")";
                        ApplySopStatusTextColor(tentativeItem, 4, Color.Gold);
                    }
                    Ts_Camera.Text = string.Format(
                        "本地枪嘴SOP {0}/{1} | {2}",
                        state.CompletedHoleIds.Count,
                        state.OrderedActions.Count,
                        FormatCurrentLaneSteps(sequenceMachine));
                    RefreshAllSopHoleOverlays();
                }
                else
                {
                    ApplyOnlineTipSequenceResult(workpieceSlotId, state, result);
                }
                AppendDiagnosticLog((offline ? "本地" : "在线") + "枪嘴SOP：" + result.Message);
                return;
            }
            if (result.IsOk)
            {
                state.CompletedHoleIds.Add(completion.HoleId);
                state.StepStartedAtByLane[action.LaneId] = timestamp;
                LogCompletedSopHole(offline, workpieceSlotId, action, result, completion);
                if (offline)
                {
                    CompleteOfflineTipStep(state, action, result, evidenceSource, timestamp);
                }
                else
                {
                    ApplyOnlineTipSequenceResult(workpieceSlotId, state, result);
                }
                return;
            }

            if (result.IsNg)
            {
                if (result.ActionAccepted)
                {
                    state.SequenceErrorHoleIds.Add(completion.HoleId);
                    state.CompletedHoleIds.Add(completion.HoleId);
                    state.StepStartedAtByLane[action.LaneId] = timestamp;
                    LogCompletedSopHole(offline, workpieceSlotId, action, result, completion);
                    if (offline)
                    {
                        foreach (var skippedHoleId in result.SkippedHoleIds)
                        {
                            var skippedItem = dgvWorkpieceA.Rows.Cast<DataGridViewRow>().FirstOrDefault(row =>
                                string.Equals((row.Tag as SopActionItem)?.HoleId, skippedHoleId, StringComparison.OrdinalIgnoreCase));
                            if (skippedItem == null)
                            {
                                continue;
                            }
                            while (skippedItem.Cells.Count <= 4)
                            {
                                skippedItem.Cells.Add(new DataGridViewTextBoxCell { Value = "-" });
                            }
                            skippedItem.Cells[4].Value = "待补检";
                            skippedItem.Cells[4].Style.ForeColor = Color.Gold;
                        }
                        var item = dgvWorkpieceA.Rows.Cast<DataGridViewRow>().FirstOrDefault(row =>
                            string.Equals((row.Tag as SopActionItem)?.HoleId, action.HoleId, StringComparison.OrdinalIgnoreCase));
                        if (item != null)
                        {
                            while (item.Cells.Count <= 4)
                            {
                                item.Cells.Add(new DataGridViewTextBoxCell { Value = "-" });
                            }
                            item.Cells[4].Value = "已完成-顺序提前(" + evidenceSource + ")";
                            ApplySopStatusTextColor(item, 4, Color.Gold);
                        }
                        foreach (var next in sequenceMachine.CurrentSteps)
                        {
                            var nextItem = dgvWorkpieceA.Rows.Cast<DataGridViewRow>().FirstOrDefault(row =>
                                string.Equals((row.Tag as SopActionItem)?.HoleId, next.HoleId, StringComparison.OrdinalIgnoreCase));
                            if (nextItem != null && !IsStayedSopStatus(GetSopCellText(nextItem, 4))
                                && !string.Equals(GetSopCellText(nextItem, 4), "待补检", StringComparison.Ordinal))
                            {
                                nextItem.Cells[4].Value = "通路" + next.LaneId + "当前";
                                nextItem.Cells[4].Style.ForeColor = Color.Gold;
                            }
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
            var outOfOrderKey = string.Format("{0}:{1}:{2}", result.LaneId, result.ExpectedHoleId, completion.HoleId);
            if (!string.Equals(state.LastOutOfOrderKey, outOfOrderKey, StringComparison.Ordinal))
            {
                state.LastOutOfOrderKey = outOfOrderKey;
                AppendDiagnosticLog((offline ? "本地" : "在线") + "枪嘴SOP：" + result.Message);
            }
            if (!offline && !result.ActionAccepted)
            {
                ApplyOnlineTipSequenceResult(workpieceSlotId, state, result);
            }
            else if (offline)
            {
                RefreshAllSopHoleOverlays();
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
            return GunTipDwellGate.IsDwellSatisfied(
                observationCount,
                startedAt,
                lastSeenAt,
                requiredStayMilliseconds,
                sampleIntervalMilliseconds);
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

        /// <summary>为一个已接受孔位输出唯一简化日志，停留按门控覆盖时间、距离按连续停留内最小值。</summary>
        private void LogCompletedSopHole(
            bool offline,
            string workpieceSlotId,
            SopActionItem action,
            SopSequenceJudgeResult result,
            GunTipDwellCompletion completion)
        {
            var context = offline ? "离线" : "工件" + (workpieceSlotId ?? string.Empty);
            var status = result != null && result.IsSupplementalStay
                ? "补检"
                : result != null && result.IsNg ? "顺序提前" : string.Empty;
            AppendWorkpieceLog(offline ? null : workpieceSlotId, FormatCompletedSopHoleLog(
                context,
                action == null ? completion.HoleId : action.HoleId,
                action == null ? 0 : action.LaneId,
                completion.HoldMilliseconds,
                completion.MinimumCenterDistancePixels,
                status));
        }

        /// <summary>生成稳定的单孔完成日志文本，供在线、离线流程和烟雾测试共用。</summary>
        internal static string FormatCompletedSopHoleLog(
            string context,
            string holeId,
            int laneId,
            int holdMilliseconds,
            double minimumCenterDistancePixels,
            string status = "")
        {
            var distanceText = double.IsNaN(minimumCenterDistancePixels)
                               || double.IsInfinity(minimumCenterDistancePixels)
                               || minimumCenterDistancePixels < 0D
                ? "不可用"
                : string.Format("{0:0.0}px", minimumCenterDistancePixels);
            var statusText = string.IsNullOrWhiteSpace(status) ? string.Empty : " | 状态=" + status;
            return string.Format(
                "{0} | 通路{1} | 孔位{2}完成 | 停留={3:0.000}s | 最小中心距={4}{5}",
                string.IsNullOrWhiteSpace(context) ? "检测" : context,
                Math.Max(0, laneId),
                string.IsNullOrWhiteSpace(holeId) ? "未知" : holeId,
                Math.Max(0, holdMilliseconds) / 1000D,
                distanceText,
                statusText);
        }

        /// <summary>按证据优先级把一个未完成孔位归类为未经过、停留不足或明确的其他原因。</summary>
        internal static string BuildUnfinishedSopHoleReason(
            GunTipHoleEvidence evidence,
            bool hasConfiguredObservation,
            bool hasValidVisibility,
            bool hasValidGunTipObservation,
            bool isTentative,
            string forcedOtherReason = "")
        {
            if (!string.IsNullOrWhiteSpace(forcedOtherReason))
            {
                return "其他原因（" + forcedOtherReason.Trim().TrimEnd('。') + "）";
            }
            if (isTentative)
            {
                return "其他原因（顺序提前后未按序复检）";
            }
            if (!hasConfiguredObservation)
            {
                return "其他原因（孔位ROI未配置）";
            }
            if (evidence != null && evidence.WasObserved)
            {
                if (evidence.HadDualCameraOverlapFailure)
                {
                    return "其他原因（双相机停留未形成有效重叠）";
                }
                var requiredMilliseconds = Math.Max(100, evidence.RequiredStayMilliseconds);
                if (evidence.BestStayMilliseconds < requiredMilliseconds)
                {
                    return string.Format(
                        "停留时间不够（实际{0:0.000}s/要求{1:0.000}s）",
                        Math.Max(0, evidence.BestStayMilliseconds) / 1000D,
                        requiredMilliseconds / 1000D);
                }
                return evidence.ReachedRequiredStay
                    ? "其他原因（停留已达标，但未形成有效完成闭环）"
                    : "其他原因（停留证据未被门控接受）";
            }
            if (!hasValidVisibility)
            {
                return "其他原因（周期内没有可判定画面）";
            }
            if (!hasValidGunTipObservation)
            {
                return "其他原因（未获得可用于孔位判断的枪嘴关键点或定位映射）";
            }
            return "未经过（未检测到进入孔位ROI）";
        }

        /// <summary>生成单个未完成孔位的简化日志文本。</summary>
        internal static string FormatUnfinishedSopHoleLog(string context, string holeId, string reason)
        {
            return string.Format(
                "{0} | 孔位{1}未完成 | 原因={2}",
                string.IsNullOrWhiteSpace(context) ? "检测" : context,
                string.IsNullOrWhiteSpace(holeId) ? "未知" : holeId,
                string.IsNullOrWhiteSpace(reason) ? "其他原因（无可用证据）" : reason);
        }

        /// <summary>按照SOP步骤顺序为当前周期的所有未完成孔位生成一次性原因日志。</summary>
        private static IReadOnlyList<string> BuildUnfinishedSopHoleLogs(
            OfflineTipSequenceState state,
            IEnumerable<string> pendingHoleIds,
            IEnumerable<string> tentativeHoleIds,
            string context,
            bool hasValidVisibility,
            string workpieceSlotId = "",
            string forcedOtherReason = "")
        {
            if (state == null)
            {
                return Array.Empty<string>();
            }
            var pending = new HashSet<string>(
                pendingHoleIds ?? Enumerable.Empty<string>(),
                StringComparer.OrdinalIgnoreCase);
            var tentative = new HashSet<string>(
                tentativeHoleIds ?? Enumerable.Empty<string>(),
                StringComparer.OrdinalIgnoreCase);
            return state.OrderedActions
                .Where(action => action != null && action.Enabled && pending.Contains(action.HoleId))
                .OrderBy(action => action.StepNo)
                .ThenBy(action => action.LaneId)
                .Select(action => FormatUnfinishedSopHoleLog(
                    context,
                    action.HoleId,
                    BuildUnfinishedSopHoleReason(
                        state.DwellGate.GetHoleEvidence(action.HoleId),
                        string.IsNullOrWhiteSpace(workpieceSlotId)
                            ? HasConfiguredSopObservation(action)
                            : HasObservationForWorkpiece(action, workpieceSlotId),
                        hasValidVisibility,
                        state.HasValidGunTipObservation,
                        tentative.Contains(action.HoleId),
                        forcedOtherReason)))
                .ToList();
        }

        /// <summary>判断SOP动作是否至少存在一个已启用且有效的孔位ROI。</summary>
        private static bool HasConfiguredSopObservation(SopActionItem action)
        {
            return action != null
                   && ((action.Roi != null && action.Roi.IsConfigured)
                       || (action.CameraObservations ?? new List<CameraObservationDefinition>())
                       .Any(observation => observation != null
                                           && observation.Enabled
                                           && observation.Roi != null
                                           && observation.Roi.IsConfigured));
        }

        /// <summary>完成一个本地枪嘴步骤，更新对应通路的耗时和下一期望孔位。</summary>
        private void CompleteOfflineTipStep(OfflineTipSequenceState state, SopActionItem action, SopSequenceJudgeResult result, string cameraId, DateTime timestamp)
        {
            var elapsed = result.ActionEvent == null
                ? TimeSpan.Zero
                : TimeSpan.FromMilliseconds(Math.Max(0, result.ActionEvent.HoldMilliseconds));
            var item = dgvWorkpieceA.Rows.Cast<DataGridViewRow>().FirstOrDefault(row =>
                string.Equals((row.Tag as SopActionItem)?.HoleId, action.HoleId, StringComparison.OrdinalIgnoreCase));
            if (item != null)
            {
                while (item.Cells.Count <= 4)
                {
                    item.Cells.Add(new DataGridViewTextBoxCell { Value = "-" });
                }
                item.Cells[3].Value = FormatAidtActionElapsed(elapsed < TimeSpan.Zero ? TimeSpan.Zero : elapsed);
                item.Cells[4].Value = result.IsSupplementalStay
                    ? "已完成-补检(" + cameraId + ")"
                    : "已完成(" + cameraId + ")";
                ApplySopStatusTextColor(item, 4, Color.LimeGreen);
            }

            state.LastOutOfOrderKey = string.Empty;

            if (state.SequenceMachine.IsCompleted)
            {
                _preserveOfflineClosedLoopResult = true;
                Ts_Camera.Text = state.SequenceErrorHoleIds.Count == 0
                    ? string.Format("离线视觉调试通过（未验证PLC拉铆） | {0}/{0}", state.OrderedActions.Count)
                    : string.Format("本地枪嘴SOP闭环NG | 顺序提前{0}孔", state.SequenceErrorHoleIds.Count);
                AppendLog(state.SequenceErrorHoleIds.Count == 0
                    ? "双视频本地枪嘴SOP闭环OK：所有孔位均已取得枪嘴有效停留证据。"
                    : string.Format("双视频本地枪嘴SOP闭环NG：顺序提前孔位={0}。", string.Join("、", state.SequenceErrorHoleIds)));
                RefreshAllSopHoleOverlays();
                return;
            }

            foreach (var next in state.SequenceMachine.CurrentSteps)
            {
                var nextItem = dgvWorkpieceA.Rows.Cast<DataGridViewRow>().FirstOrDefault(row =>
                    string.Equals((row.Tag as SopActionItem)?.HoleId, next.HoleId, StringComparison.OrdinalIgnoreCase));
                if (nextItem == null)
                {
                    continue;
                }
                while (nextItem.Cells.Count <= 4) nextItem.Cells.Add(new DataGridViewTextBoxCell { Value = "-" });
                nextItem.Cells[4].Value = "通路" + next.LaneId + "当前";
                nextItem.Cells[4].Style.ForeColor = Color.Gold;
            }
            Ts_Camera.Text = string.Format("本地枪嘴SOP {0}/{1} | {2}",
                state.CompletedHoleIds.Count,
                state.OrderedActions.Count,
                FormatCurrentLaneSteps(state.SequenceMachine));
            RefreshAllSopHoleOverlays();
        }

        /// <summary>将AIDT的cam1至cam4结果键统一转换成项目使用的CAM1至CAM4编号。</summary>
        private static string NormalizeAidtCameraId(string cameraId)
        {
            return string.IsNullOrWhiteSpace(cameraId) ? string.Empty : cameraId.Trim().ToUpperInvariant();
        }

        /// <summary>定位无效时立即清除该相机上一帧映射，防止遮挡后沿用陈旧孔位。</summary>
        private void ClearInvalidCoordinateMapping(string cameraId, string reason)
        {
            ClearPlcRivetingCameraEvidence(cameraId);
            _latestLiveHolePolygons.Remove(cameraId);
            _latestLiveWorkpiecePolygons.Remove(cameraId);
            _lockedSynchronousMappedPolygonCameras.Remove(cameraId);
            _latestGunTipHoleIds.Remove(cameraId);
            _gunTipTracker.ResetCamera(cameraId);
            _offlineTipSequenceState?.DwellGate.ResetCamera(cameraId);
            foreach (var state in _onlineTipSequenceStates.Values)
            {
                state.DwellGate.ResetCamera(cameraId);
            }
            UpdateGunTipCrosshair(cameraId, null, 0, 0);
            RefreshSopHoleOverlay(cameraId);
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
            AppendCameraDiagnosticLog(cameraId, string.Format("{0} {1}", cameraId, message));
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
                AppendDiagnosticLog(string.Format(
                    "AIDT步骤输出：第{0}步已完成，确认来源={1}，本步耗时={2}。",
                    hole.Sequence,
                    cameras,
                    elapsedText));
            }
            else if (newlyConfirmed.Count > 1)
            {
                AppendDiagnosticLog(string.Format(
                    "AIDT步骤同步：快照同时出现{0}个已确认孔位（{1}），无法从快照还原各步独立耗时。",
                    newlyConfirmed.Count,
                    string.Join(",", newlyConfirmed.Select(hole => hole.Sequence))));
            }

            if (!state.ExpectedSequence.HasValue)
            {
                return;
            }
            var expectedSequence = state.ExpectedSequence.Value;
            var expectedItem = dgvWorkpieceA.Rows.Cast<DataGridViewRow>()
                .FirstOrDefault(item => ResolveAidtPhysicalSequence(item.Tag as SopActionItem) == expectedSequence);
            if (expectedItem != null)
            {
                EnsureSopGridRowVisible(expectedItem);
                var holeId = expectedItem.Cells.Count > 1 ? GetSopCellText(expectedItem, 1) : "-";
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
                AppendWorkpieceLog(runtime.WorkpieceSlotId, string.Format("{0}通讯未启动：请配置IP地址、开始地址和结束地址。", runtime.DisplayName));
                return;
            }

            runtime.Client = new SiemensS7Net(SiemensPLCS.S1500, variables.IpAddress)
            {
                Port = variables.Port <= 0 ? 102 : variables.Port,
                Rack = variables.Rack,
                Slot = variables.Slot,
                ConnectTimeOut = Math.Max(500, variables.ConnectTimeoutMilliseconds)
            };
            runtime.CommunicationStopped = false;
            StartPlcHealthMonitoring(runtime);
            var interval = Math.Max(50, variables.PollIntervalMilliseconds);
            runtime.PollingTimer = new System.Threading.Timer(PollPlcSignals, runtime, 0, interval);
            AppendWorkpieceLog(runtime.WorkpieceSlotId, string.Format("{0} S7-1500轮询已启动：{1}:{2}，Rack={3}，Slot={4}，周期{5}ms。",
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
                var startLogBoundary = System.Threading.Interlocked.Read(ref _displayLogSequence);
                lock (runtime.SyncRoot)
                {
                    if (runtime.Client == null || !EnsurePlcConnected(runtime))
                    {
                        InvalidatePlcRivetingConnection(runtime);
                        return;
                    }

                    startWork = PollPlcSignal(
                        runtime,
                        runtime.Variables.StartWorkAddress,
                        "整件开始",
                        ref runtime.LastStartSignal);
                    endWork = PollPlcSignal(
                        runtime,
                        runtime.Variables.EndWorkAddress,
                        "整件结束",
                        ref runtime.LastEndSignal);
                    if (startWork)
                    {
                        carModel = ReadPlcCarModel(runtime);
                        runtime.LastCarModel = carModel;
                        if (TryReadPlcValue(runtime, runtime.Variables.RivetTotalAddress, "铆钉总数", "UInt",
                            address => runtime.Client.ReadUInt16(address), out ushort rivetTotal, true))
                        {
                            runtime.LastRivetTotal = rivetTotal;
                        }
                        else
                        {
                            runtime.LastRivetTotal = null;
                        }
                    }
                    if (runtime.Connected && !startWork) PollPlcGunVariables(runtime);
                    else if (!runtime.Connected) InvalidatePlcRivetingConnection(runtime);
                }

                PublishPendingSequenceAlarm(runtime);
                if (!startWork) CompleteDeferredPlcWorkpieceEnd(runtime);
                var timestamp = DateTime.UtcNow;
                if (startWork)
                {
                    UpdateCarModelDisplay(runtime);
                    runtime.PendingStartLogBoundary = startLogBoundary;
                    try
                    {
                        RegisterPlcWorkpieceStartSignal(runtime.WorkpieceSlotId, timestamp);
                    }
                    finally
                    {
                        runtime.PendingStartLogBoundary = null;
                    }
                }
                if (endWork)
                {
                    RegisterPlcWorkpieceEndSignal(runtime.WorkpieceSlotId, timestamp);
                }
            }
            catch (Exception exception)
            {
                runtime.Connected = false;
                UpdatePlcConnectionStatus(runtime);
                InvalidatePlcRivetingConnection(runtime);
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
            if (runtime.CommunicationStopped) return false;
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
            AppendWorkpieceLog(runtime.WorkpieceSlotId, runtime.DisplayName + "连接成功。");
            return true;
        }

        /// <summary>读取PLC中的西门子String[35]工件SN（35字节正文加2字节长度头）；读取失败时保留周期开始事件并显示失败状态。</summary>
        private string ReadPlcCarModel(PlcConnectionRuntime runtime)
        {
            const ushort maximumLength = 35;
            runtime.PendingWorkpieceNumber = string.Empty; // 每次读取先清空，禁止失败或空值复用上件SN。
            var address = runtime.Variables == null ? string.Empty : runtime.Variables.CarModelAddress;
            if (string.IsNullOrWhiteSpace(address))
            {
                AppendWorkpieceLog(runtime.WorkpieceSlotId, runtime.DisplayName + "工件SN地址未配置。");
                return "未配置";
            }

            try
            {
                var result = runtime.Client.Read(address.Trim(), maximumLength + 2);
                if (!result.IsSuccess)
                {
                    AppendWorkpieceLog(runtime.WorkpieceSlotId, string.Format("{0}工件SN读取失败：{1}，{2}", runtime.DisplayName, address, result.Message));
                    return "读取失败";
                }
                var model = DecodeSiemensString(result.Content, maximumLength);
                runtime.PendingWorkpieceNumber = string.IsNullOrWhiteSpace(model) ? string.Empty : model;
                LogPlcReadSuccess(runtime, "工件SN", string.Format("{0}读取成功：工件SN {1} [String]={2}。", runtime.DisplayName, address, model));
                return string.IsNullOrWhiteSpace(model) ? "空" : model;
            }
            catch (Exception exception)
            {
                AppendWorkpieceLog(runtime.WorkpieceSlotId, string.Format("{0}工件SN读取或解析失败：{1}，{2}", runtime.DisplayName, address, exception.Message));
                return "读取失败";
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
            if (runtime.Variables == null || !runtime.Variables.Enabled)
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

        /// <summary>在原识别复选框位置显示最近收到开始信号的PLC工件SN。</summary>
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

            lbl_CarModel.Text = string.Format("{0}工件SN：{1}", runtime.DisplayName, runtime.LastCarModel);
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

            if (!TryReadPlcValue(runtime, address, signalName, "Bool",
                configuredAddress => runtime.Client.ReadBool(configuredAddress), out bool currentValue))
            {
                runtime.Connected = false;
                runtime.Client.ConnectClose();
                UpdatePlcConnectionStatus(runtime);
                return false;
            }

            if (!previousValue.HasValue)
            {
                previousValue = currentValue;
                return false;
            }
            if (previousValue.Value == currentValue)
            {
                return false;
            }

            previousValue = currentValue;
            return currentValue == runtime.Variables.ActiveValue;
        }

        /// <summary>仅轮询当前活动工位的启用枪，由独立门控关联视觉、真实起止和拉力结果。</summary>
        private void PollPlcGunVariables(PlcConnectionRuntime runtime)
        {
            PollActivePlcRivetingGuns(runtime);
        }

        /// <summary>开始、结束和工件SN读取成功持续显示；其余信号仅首次显示，后续成功信息只写文件日志。</summary>
        private void LogPlcReadSuccess(PlcConnectionRuntime runtime, string signalName, string message)
        {
            var firstSuccess = runtime.DisplayedReadSignals.Add(signalName);
            if (firstSuccess || signalName == "整件开始" || signalName == "整件结束" || signalName == "工件SN")
            {
                AppendWorkpieceLog(runtime.WorkpieceSlotId, message);
            }
            else
            {
                AppendWorkpieceDiagnosticLog(runtime.WorkpieceSlotId, message);
            }
        }

        /// <summary>读取并缓存辅助PLC变量，按变量合并重复错误，避免单个辅助地址失败中断整件开始/结束事件。</summary>
        private bool TryReadPlcValue<T>(PlcConnectionRuntime runtime, string address, string name, string typeName,
            Func<string, HslCommunication.OperateResult<T>> read, out T value, bool logEveryRead = false)
        {
            value = default(T);
            if (string.IsNullOrWhiteSpace(address))
            {
                return false;
            }
            try
            {
                var result = read(address.Trim());
                if (!result.IsSuccess)
                {
                    throw new InvalidOperationException(result.Message);
                }
                value = result.Content;
                var text = Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture);
                var recovered = runtime.ReadErrors.Remove(name);
                if (logEveryRead || recovered || !runtime.LastReadValues.TryGetValue(name, out var previous) || previous != text)
                {
                    LogPlcReadSuccess(runtime, name, string.Format("{0}读取成功：{1} {2} [{3}]={4}。", runtime.DisplayName, name, address, typeName, text));
                }
                runtime.LastReadValues[name] = text;
                return true;
            }
            catch (Exception exception)
            {
                var error = address + "：" + exception.Message;
                if (!runtime.ReadErrors.TryGetValue(name, out var previousError) || previousError != error)
                {
                    AppendWorkpieceLog(runtime.WorkpieceSlotId, string.Format("{0}读取失败：{1} {2}。", runtime.DisplayName, name, error));
                    runtime.ReadErrors[name] = error;
                }
                return false;
            }
        }

        /// <summary>
        /// 写入PLC单字节结果和结果有效；立即NG保持视觉未就绪，真实结束才置就绪，失败不继续发布后续标志。
        /// </summary>
        private bool WritePlcCycleResult(WorkpieceCycleResult result)
        {
            if (result == null || !result.Accepted || result.IsVisualOnly)
            {
                return false;
            }

            var runtime = GetPlcRuntime(result.WorkpieceSlotId);
            if (runtime == null)
            {
                return false;
            }

            bool earlyNg;
            lock (_sopSequenceSync)
                earlyNg = _workpieceCycles.TryGetValue(result.WorkpieceSlotId, out var activeCycle)
                    && activeCycle.IsActive && ReferenceEquals(activeCycle.SequenceAlarmResult, result);

            try
            {
                lock (runtime.SyncRoot)
                {
                    if (runtime.Variables == null || !runtime.Variables.Enabled)
                    {
                        return false;
                    }
                    var address = runtime.Variables.CycleResultCodeAddress;
                    if (string.IsNullOrWhiteSpace(address) || runtime.Client == null || !EnsurePlcConnected(runtime))
                    {
                        AppendWorkpieceLog(runtime.WorkpieceSlotId, runtime.DisplayName + "整件结果写入失败：结果地址未配置或PLC未连接。");
                        return false;
                    }

                    var code = result.Status == WorkpieceCycleStatus.Ok ? (byte)1 : (byte)2;
                    var writeResult = runtime.Client.Write(address.Trim(), new byte[] { code });
                    if (!writeResult.IsSuccess)
                    {
                        runtime.Connected = false;
                        runtime.Client.ConnectClose();
                        throw new InvalidOperationException(writeResult.Message);
                    }
                    AppendWorkpieceLog(runtime.WorkpieceSlotId, string.Format("{0}写入成功：整件结果 {1} [USInt]={2}（{3}）。", runtime.DisplayName, address, code, result.Status));
                    WritePlcFlag(runtime, runtime.Variables.ResultValidAddress, "结果有效", true);
                    WritePlcFlag(runtime, runtime.Variables.VisionReadyAddress, "视觉准备就绪", !earlyNg);
                    return true;
                }
            }
            catch (Exception exception)
            {
                runtime.Connected = false;
                UpdatePlcConnectionStatus(runtime);
                AppendWorkpieceLog(runtime.WorkpieceSlotId, runtime.DisplayName + "整件结果写入失败：" + exception.Message);
                return false;
            }
        }

        /// <summary>按工件位查找其固定PLC通道，未知工件位不写入任何PLC。</summary>
        private PlcConnectionRuntime GetPlcRuntime(string workpieceSlotId)
        {
            return string.Equals(workpieceSlotId, _plc1Runtime.WorkpieceSlotId, StringComparison.OrdinalIgnoreCase)
                ? _plc1Runtime
                : string.Equals(workpieceSlotId, _plc2Runtime.WorkpieceSlotId, StringComparison.OrdinalIgnoreCase)
                    ? _plc2Runtime
                    : null;
        }

        /// <summary>在接受下一工件开始后清零上件结果有效及视觉就绪位；与轮询共用锁并记录每次写入成功或失败。</summary>
        private void WritePlcCycleStart(string workpieceSlotId)
        {
            var runtime = GetPlcRuntime(workpieceSlotId);
            if (runtime == null)
            {
                return;
            }
            try
            {
                lock (runtime.SyncRoot)
                {
                    if (runtime.Variables == null || !runtime.Variables.Enabled)
                    {
                        return;
                    }
                    if (runtime.Client == null || !EnsurePlcConnected(runtime))
                    {
                        AppendWorkpieceLog(runtime.WorkpieceSlotId, runtime.DisplayName + "开始握手清零失败：PLC未连接。");
                        return;
                    }
                    WritePlcFlag(runtime, runtime.Variables.ResultValidAddress, "结果有效", false);
                    WritePlcFlag(runtime, runtime.Variables.VisionReadyAddress, "视觉准备就绪", false);
                }
            }
            catch (Exception exception)
            {
                runtime.Connected = false;
                UpdatePlcConnectionStatus(runtime);
                AppendWorkpieceLog(runtime.WorkpieceSlotId, runtime.DisplayName + "开始握手清零失败：" + exception.Message);
            }
        }

        /// <summary>在调用方持有PLC连接锁时写入单个Bool位，失败抛出带信号名称的错误，成功记录地址、类型及值。</summary>
        private void WritePlcFlag(PlcConnectionRuntime runtime, string address, string name, bool value)
        {
            if (string.IsNullOrWhiteSpace(address))
            {
                throw new InvalidOperationException(name + "地址未配置。");
            }
            var result = runtime.Client.Write(address.Trim(), value);
            if (!result.IsSuccess)
            {
                runtime.Client.ConnectClose();
                throw new InvalidOperationException(string.Format("{0} {1}写入失败：{2}", name, address, result.Message));
            }
            AppendWorkpieceLog(runtime.WorkpieceSlotId, string.Format("{0}写入成功：{1} {2} [Bool]={3}。", runtime.DisplayName, name, address, value));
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
            AppendWorkpieceLog(runtime.WorkpieceSlotId, runtime.DisplayName + message);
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
            StopPlcHealthMonitoring(runtime);
            InvalidatePlcRivetingConnection(runtime);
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
                runtime.LastRivetTotal = null;
                runtime.LastReadValues.Clear();
                runtime.ReadErrors.Clear();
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
                    }
                    else if (_latestCamera2Frame != null)
                    {
                        cameraIndex = 2;
                        frame = _latestCamera2Frame;
                        frameGeneration = _latestCamera2Generation;
                        _latestCamera2Frame = null;
                        _nextInferenceCameraIndex = 1;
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
                        UpdateWorkpieceDetectionOverlay(cameraIndex, frameGeneration, frame, detections);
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
        /// 窗体显示后为项目中已启用的相机自动取流和显示画面，启动编排随后判断是否自动检测。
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
            var previewErrors = EnsureConfiguredCameraPreviews(parameters, "初始化预览");
            var previewingCount = parameters.Cameras.Count(camera => camera != null
                && camera.Enabled
                && IsCameraOnline(GetCameraIndex(camera.CameraId)));
            RuntimeContextService.UpdateCurrentCameraState(state =>
            {
                state.IsConnected = previewingCount > 0;
                state.CameraName = previewingCount > 0 ? string.Format("{0}台相机正在预览", previewingCount) : "相机未连接";
            });
            if (previewingCount > 0)
            {
                _cameraWatchdogTimer.Start();
            }
            UpdateCameraConnectionStatus(parameters);
            AppendLog(string.Format("相机自动预览完成：成功{0}台，失败{1}台。", previewingCount, previewErrors.Count));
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
                var visualWorkpieces = runningWorkpieces.Where(slotId =>
                    (slotId == "A" ? parameters.PlcVariables : parameters.Plc2Variables)?.Enabled != true).ToList();
                var dynamicAutomaticWorkpieces = visualWorkpieces
                    .Where(slotId => !IsFixedCoordinatePositioning(parameters, slotId))
                    .ToList();
                if (parameters.ProductionConfig.AutomaticWorkpieceCaptureEnabled
                    && dynamicAutomaticWorkpieces.Count > 0)
                {
                    AppendLog(string.Format(
                        "无PLC自动采集：等待时每{0}秒检测一次；任一相机角点数量和定位满足配置时开始视觉周期；双相机角点全失持续{1}秒或录像达到{2}分钟时结束。",
                        parameters.ProductionConfig.AutomaticPresenceCheckIntervalSeconds,
                        parameters.ProductionConfig.AutomaticDepartureConfirmationSeconds,
                        parameters.ProductionConfig.MaximumAutomaticRecordingMinutes));
                }
                var fixedCoordinateWorkpieces = visualWorkpieces
                    .Where(slotId => IsFixedCoordinatePositioning(parameters, slotId))
                    .Select(slotId => "工件" + slotId)
                    .ToList();
                if (parameters.ProductionConfig.AutomaticWorkpieceCaptureEnabled
                    && fixedCoordinateWorkpieces.Count > 0)
                {
                    AppendLog(string.Format(
                        "固定坐标自动采集：{0}任意相机在SOP参考角点100px内检测到至少{1}个有效角点时开始；双相机有效角点全失持续{2}秒时结束；角点不参与ROI透视变换。",
                        string.Join("、", fixedCoordinateWorkpieces),
                        parameters.ProductionConfig.FixedCoordinateStartMinimumCornerCount,
                        parameters.ProductionConfig.AutomaticDepartureConfirmationSeconds));
                }
                AppendLog(string.Format(
                    "检测过滤：角点置信度≥{0:0.00}；枪嘴目标框置信度≥{1:0.00}，关键点置信度≥{2:0.00}，工件四角点边界外扩{3}px。",
                    parameters.ProductionConfig.CornerMinimumConfidence,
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
            AppendLog("多相机实时预览和检测已停止。");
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
            ValidatePositioningConfiguration(parameters, new[]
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
                RefreshHoleDiagnostics();
                AppendLog("离线模式仅调试视觉与顺序；没有PLC起止和拉力证据，不输出真实拉铆合格结论。");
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
                _gunTipTracker.Reset();
                _offlineTipSequenceState = new OfflineTipSequenceState
                {
                    OrderedActions = orderedActions,
                    SequenceMachine = new SopSequenceStateMachine(
                        orderedActions,
                        parameters.ProductionConfig.RequireSopSequenceCheck),
                    DualCameraMinimumStayMilliseconds =
                        parameters.ProductionConfig.DualCameraHoleMinimumStayMilliseconds,
                    NearHoleGroupModeEnabled = parameters.ProductionConfig.NearHoleGroupModeEnabled,
                    NearHoleGroupMaximumCenterDistancePixels =
                        parameters.ProductionConfig.NearHoleGroupMaximumCenterDistancePixels
                };
                _offlineTipSequenceState.CameraTimelineOffsets["CAM" + firstCameraIndex] = TimeSpan.Zero;
                _offlineTipSequenceState.CameraTimelineOffsets["CAM" + secondCameraIndex] = TimeSpan.Zero;
            }
            _latestAidtBusinessStates.Remove("device_a");
            ResetOfflineClosedLoopStatus();
            var offlineCamera = ProjectConfigurationNormalizer.FindCamera(parameters, "CAM" + firstCameraIndex);
            if (offlineCamera != null)
            {
                InitializeFixedCoordinateMapping(parameters, offlineCamera.WorkpieceSlotId);
            }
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
                "离线检测过滤：角点置信度≥{0:0.00}；枪嘴目标框置信度≥{1:0.00}，关键点置信度≥{2:0.00}，工件四角点边界外扩{3}px。",
                parameters.ProductionConfig.CornerMinimumConfidence,
                parameters.ProductionConfig.GunDetectionMinimumConfidence,
                parameters.ProductionConfig.GunKeypointMinimumConfidence,
                parameters.ProductionConfig.WorkpieceBoundaryTolerancePixels));
            return Task.CompletedTask;
        }

        /// <summary>把工件A状态列重置为待检测，作为一次新的双视频闭环周期。</summary>
        private void ResetOfflineClosedLoopStatus()
        {
            foreach (DataGridViewRow item in dgvWorkpieceA.Rows)
            {
                while (item.Cells.Count <= 4)
                {
                    item.Cells.Add(new DataGridViewTextBoxCell { Value = "-" });
                }
                item.Cells[3].Value = "-";
                item.Cells[4].Value = "待检测";
                item.Cells[4].Style.ForeColor = dgvWorkpieceA.ForeColor;
            }
            var first = _offlineTipSequenceState == null || _offlineTipSequenceState.OrderedActions.Count == 0
                ? null
                : _offlineTipSequenceState.OrderedActions[0];
            var firstItem = dgvWorkpieceA.Rows.Cast<DataGridViewRow>().FirstOrDefault(item =>
                string.Equals((item.Tag as SopActionItem)?.HoleId, first?.HoleId, StringComparison.OrdinalIgnoreCase));
            if (firstItem != null)
            {
                firstItem.Cells[4].Value = "当前步骤";
                firstItem.Cells[4].Style.ForeColor = Color.Gold;
                EnsureSopGridRowVisible(firstItem);
            }
            RefreshAllSopHoleOverlays();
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

        /// <summary>按工件定位模式校验动态四角点或固定相机ROI配置，防止周期启动后无法命中孔位。</summary>
        private static void ValidatePositioningConfiguration(ProjectParameters parameters, IEnumerable<string> cameraIds)
        {
            ProjectConfigurationNormalizer.Normalize(parameters);
            var requestedCameraIds = (cameraIds ?? Enumerable.Empty<string>())
                .Where(cameraId => !string.IsNullOrWhiteSpace(cameraId))
                .Select(NormalizeAidtCameraId)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            foreach (var cameraId in requestedCameraIds)
            {
                var camera = ProjectConfigurationNormalizer.FindCamera(parameters, cameraId);
                if (camera != null && IsFixedCoordinatePositioning(parameters, camera.WorkpieceSlotId))
                {
                    continue;
                }
                var corners = camera == null || camera.Localization == null
                    ? null
                    : camera.Localization.ReferenceCorners;
                if (corners == null || corners.Count != 4)
                {
                    throw new InvalidOperationException(cameraId + "尚未在SOP编辑界面设置4个基准点（左上、右上、右下、左下）。");
                }
            }

            var fixedSlotIds = requestedCameraIds
                .Select(cameraId => ProjectConfigurationNormalizer.FindCamera(parameters, cameraId))
                .Where(camera => camera != null && IsFixedCoordinatePositioning(parameters, camera.WorkpieceSlotId))
                .Select(camera => camera.WorkpieceSlotId)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            foreach (var slotId in fixedSlotIds)
            {
                var missingHoleIds = parameters.SopActions
                    .Where(action => action != null && action.Enabled && !HasObservationForWorkpiece(action, slotId))
                    .Select(action => action.HoleId)
                    .Where(holeId => !string.IsNullOrWhiteSpace(holeId))
                    .ToList();
                if (missingHoleIds.Count > 0)
                {
                    throw new InvalidOperationException(string.Format(
                        "固定坐标工件{0}存在未配置相机ROI的孔位：{1}。",
                        slotId,
                        string.Join("、", missingHoleIds)));
                }
            }
        }

        /// <summary>判断项目中的指定工件位是否启用固定坐标定位。</summary>
        internal static bool IsFixedCoordinatePositioning(ProjectParameters parameters, string workpieceSlotId)
        {
            var workpiece = (parameters == null ? null : parameters.WorkpieceSlots)
                ?.FirstOrDefault(item => item != null
                    && item.Enabled
                    && string.Equals(item.SlotId, workpieceSlotId, StringComparison.OrdinalIgnoreCase));
            return workpiece != null
                   && workpiece.PositioningMode == WorkpiecePositioningMode.固定坐标定位;
        }

        /// <summary>将指定相机已保存的矩形SOP ROI转换为固定画面坐标多边形，供枪嘴命中和孔位叠加共用。</summary>
        internal static IReadOnlyDictionary<string, IReadOnlyList<PointF>> CreateFixedCoordinateHolePolygons(
            ProjectParameters parameters,
            string cameraId)
        {
            var polygons = new Dictionary<string, IReadOnlyList<PointF>>(StringComparer.OrdinalIgnoreCase);
            var actions = parameters == null || parameters.SopActions == null
                ? Enumerable.Empty<SopActionItem>()
                : parameters.SopActions;
            foreach (var action in actions)
            {
                if (action == null || !action.Enabled)
                {
                    continue;
                }
                var observation = action.GetCameraObservation(cameraId, false);
                var roi = observation == null || !observation.Enabled ? null : observation.Roi;
                if (roi == null || !roi.IsConfigured || string.IsNullOrWhiteSpace(action.HoleId))
                {
                    continue;
                }
                polygons[action.HoleId] = new[]
                {
                    new PointF(roi.X, roi.Y),
                    new PointF(roi.X + roi.Width, roi.Y),
                    new PointF(roi.X + roi.Width, roi.Y + roi.Height),
                    new PointF(roi.X, roi.Y + roi.Height)
                };
            }
            return polygons;
        }

        /// <summary>为固定坐标工件加载项目中保存的相机ROI，并清除任何旧的动态角点边界。</summary>
        private void InitializeFixedCoordinateMapping(ProjectParameters parameters, string workpieceSlotId)
        {
            if (!IsFixedCoordinatePositioning(parameters, workpieceSlotId))
            {
                return;
            }
            foreach (var camera in parameters.Cameras.Where(item => item != null
                         && item.Enabled
                         && string.Equals(item.WorkpieceSlotId, workpieceSlotId, StringComparison.OrdinalIgnoreCase)))
            {
                var cameraId = NormalizeAidtCameraId(camera.CameraId);
                var polygons = CreateFixedCoordinateHolePolygons(parameters, cameraId);
                _latestLiveHolePolygons[cameraId] = polygons;
                _latestLiveWorkpiecePolygons.Remove(cameraId);
                _lockedSynchronousMappedPolygonCameras.Remove(cameraId);
                RefreshSopHoleOverlay(cameraId);
                AppendWorkpieceLog(workpieceSlotId, string.Format("{0}固定坐标ROI已加载：{1}个孔位。", cameraId, polygons.Count));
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
            if (!_offlineVideoTestRunning && frame != null
                && (!IsCameraWorkpieceCycleActive(cameraIndex)
                    || IsPreviousWorkpieceCycleFrame(cameraIndex, frame.Timestamp)))
            {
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
                    AppendDiagnosticLog(string.Format(
                        "CAM{0} 已过滤目标框置信度低于 {1:0.00} 的铆枪检测。",
                        cameraIndex,
                        minimumDetectionConfidence));
                }
                if (keypointCount > 0 && _offlineLowKeypointConfidenceLoggedCameras.Add(cameraIndex))
                {
                    AppendDiagnosticLog(string.Format(
                        "CAM{0} 已过滤关键点置信度低于 {1:0.00} 的铆枪检测。",
                        cameraIndex,
                        minimumKeypointConfidence));
                }
                else if (detectionConfidenceCount > 0 && _offlineMissingGunKeypointLoggedCameras.Add(cameraIndex))
                {
                    AppendDiagnosticLog(string.Format(
                        "CAM{0} AIDT检测到铆枪但回执缺少keypoints；该帧仅显示检测框，不参与SOP判断。",
                        cameraIndex));
                }
                if (frame != null)
                {
                    ApplySynchronousGunTipPoints(
                        cameraIndex,
                        requestId,
                        frame.Timestamp,
                        frame.Width,
                        frame.Height,
                        Array.Empty<PointF>(), tipRejectionReason: DescribeRejectedGunTips(detectedGuns, minimumDetectionConfidence, minimumKeypointConfidence));
                }
                return;
            }
            if (detectedGuns.Any(item => item.Confidence < minimumDetectionConfidence)
                && _offlineLowDetectionConfidenceLoggedCameras.Add(cameraIndex))
            {
                AppendDiagnosticLog(string.Format(
                    "CAM{0} 已过滤目标框置信度低于 {1:0.00} 的铆枪检测。",
                    cameraIndex,
                    minimumDetectionConfidence));
            }
            if (detectedGuns.Count(item => item.Confidence >= minimumDetectionConfidence && item.Keypoint.HasValue) > gunTips.Count
                && _offlineLowKeypointConfidenceLoggedCameras.Add(cameraIndex))
            {
                AppendDiagnosticLog(string.Format(
                    "CAM{0} 已过滤关键点置信度低于 {1:0.00} 的铆枪检测。",
                    cameraIndex,
                    minimumKeypointConfidence));
            }
            var cameraId = "CAM" + cameraIndex;
            var camera = ProjectConfigurationNormalizer.FindCamera(parameters, cameraId);
            var fixedCoordinatePositioning = camera != null
                                             && IsFixedCoordinatePositioning(parameters, camera.WorkpieceSlotId);
            IReadOnlyList<PointF> workpiecePolygon = Array.Empty<PointF>();
            if (!fixedCoordinatePositioning
                && (!_latestLiveWorkpiecePolygons.TryGetValue(cameraId, out workpiecePolygon)
                || workpiecePolygon == null
                || workpiecePolygon.Count != 4))
            {
                ApplySynchronousGunTipPoints(
                    cameraIndex,
                    requestId,
                    frame.Timestamp,
                    frame.Width,
                    frame.Height,
                    Array.Empty<PointF>(), tipRejectionReason: "定位无效：缺少有效工件四角点边界，枪嘴未参与孔位判断。");
                return;
            }
            var boundaryTolerance = parameters.ProductionConfig.WorkpieceBoundaryTolerancePixels;
            var acceptedGunTips = fixedCoordinatePositioning
                ? gunTips.ToList()
                : gunTips
                    .Where(tip => IsPointWithinExpandedQuadrilateral(workpiecePolygon, tip, boundaryTolerance))
                    .ToList();
            if (!fixedCoordinatePositioning
                && acceptedGunTips.Count < gunTips.Count
                && _offlineOutsideBoundaryGunTipLoggedCameras.Add(cameraIndex))
            {
                AppendDiagnosticLog(string.Format(
                    "CAM{0} 已过滤工件四角点边界外超过 {1}px 的枪嘴关键点。",
                    cameraIndex,
                    boundaryTolerance));
            }
            if (acceptedGunTips.Count == 0)
            {
                UpdateGunTipCrosshair(cameraId, null, frame.Width, frame.Height);
                ApplySynchronousGunTipPoints(
                    cameraIndex,
                    requestId,
                    frame.Timestamp,
                    frame.Width,
                    frame.Height,
                    Array.Empty<PointF>(), tipRejectionReason: $"枪嘴超出工件边界：{gunTips.Count}个有效枪嘴均超出配置边界容差{boundaryTolerance}px。");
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

        /// <summary>保留枪嘴筛选失败的具体门槛及数量，区分模型无输出、低分与缺少关键点。</summary>
        private static string DescribeRejectedGunTips(IReadOnlyList<YoloDetectionBox> guns, double detectionThreshold, double keypointThreshold)
        {
            if (guns.Count == 0) return "未检出铆枪：当前有效输入中没有maoqiang目标，需核对视野、遮挡及识别。";
            var reasons = new List<string>();
            var lowBoxes = guns.Count(gun => gun.Confidence < detectionThreshold);
            var missingPoints = guns.Count(gun => gun.Confidence >= detectionThreshold && !gun.Keypoint.HasValue);
            var lowPoints = guns.Count(gun => gun.Confidence >= detectionThreshold && gun.Keypoint.HasValue && gun.KeypointConfidence < keypointThreshold);
            if (lowBoxes > 0) reasons.Add($"目标框分不足：{lowBoxes}个低于{detectionThreshold:0.00}");
            if (missingPoints > 0) reasons.Add($"缺少枪嘴关键点：{missingPoints}个目标无keypoints");
            if (lowPoints > 0) reasons.Add($"枪嘴关键点分不足：{lowPoints}个低于{keypointThreshold:0.00}");
            return string.Join("；", reasons);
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

        /// <summary>跟踪同一帧的全部枪嘴，并把可信轨迹分别送入孔位闭环判断。</summary>
        private void ApplySynchronousGunTipPoints(
            int cameraIndex,
            string requestId,
            DateTime timestamp,
            int sourceWidth,
            int sourceHeight,
            IReadOnlyList<PointF> tips,
            bool allowWithoutFrameDetection = false,
            string tipRejectionReason = null)
        {
            var cameraId = "CAM" + cameraIndex;
            var sampleInterval = _offlineDualVideoMode
                ? OfflineVideoPlaybackService.SampleIntervalMilliseconds
                : Math.Max(1, _onlineDetectionSampleIntervalMilliseconds);
            var maximumTrackDistance = Math.Max(60D, Math.Max(1, sourceWidth) * 0.07D);
            var trackingFrame = _gunTipTracker.Update(
                cameraId,
                timestamp,
                tips ?? Array.Empty<PointF>(),
                maximumTrackDistance,
                Math.Max(15D, maximumTrackDistance * 0.15D),
                sampleInterval * 2 + 50);
            // 旧请求晚返回仍可补给其所属PLC动作；画面轨迹继续拒绝逆序更新。
            ObservePlcRivetingFrame(cameraId, requestId, timestamp, tips ?? Array.Empty<PointF>(), tipRejectionReason);
            if (trackingFrame.IgnoredOutOfOrder)
            {
                return;
            }
            foreach (var lostTrackId in trackingFrame.LostTrackIds)
            {
                ProcessMappedGunTipObservation(
                    cameraId,
                    requestId,
                    lostTrackId,
                    string.Empty,
                    double.NaN,
                    null,
                    timestamp,
                    false,
                    true);
            }
            if (trackingFrame.Observations.Count == 0)
            {
                _latestGunTipHoleIds[cameraId] = string.Empty;
                UpdateGunTipCrosshair(cameraId, null, sourceWidth, sourceHeight);
                return;
            }
            UpdateGunTipCrosshair(cameraId, trackingFrame.Observations[0].Point, sourceWidth, sourceHeight);
            foreach (var observation in trackingFrame.Observations)
            {
                ApplySynchronousGunTipPoint(
                    cameraIndex,
                    requestId,
                    timestamp,
                    sourceWidth,
                    sourceHeight,
                    observation.TrackId,
                    observation.Point,
                    observation.IsNewTrack,
                    allowWithoutFrameDetection,
                    false);
            }
        }

        /// <summary>按参数使用当前帧3或4个AIDT基准点定位，并将参考ROI及完整工件边界映射到实图。</summary>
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
            if (camera != null && IsFixedCoordinatePositioning(parameters, camera.WorkpieceSlotId))
            {
                return;
            }
            var referenceCorners = camera == null || camera.Localization == null
                ? new List<ImagePointDefinition>()
                : camera.Localization.ReferenceCorners ?? new List<ImagePointDefinition>();
            if (referenceCorners.Count != 4)
            {
                return;
            }

            var uniqueJdCenters = new List<PointF>();
            var minimumCornerConfidence = parameters.ProductionConfig.CornerMinimumConfidence;
            foreach (var detection in (detections ?? Array.Empty<YoloDetectionBox>())
                         .Where(item => IsAcceptedCornerDetection(item, minimumCornerConfidence))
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
            ReferenceToLiveCoordinateMapper mapper;
            IReadOnlyList<PointF> liveCorners;
            string reason;
            if (!TryCreateDynamicWorkpieceMapping(
                    referenceCorners.Select(point => new PointF(point.X, point.Y)).ToList(),
                    uniqueJdCenters,
                    parameters.ProductionConfig.DynamicPositioningMinimumCornerCount,
                    out mapper,
                    out liveCorners,
                    out reason))
            {
                if (uniqueJdCenters.Count >= parameters.ProductionConfig.DynamicPositioningMinimumCornerCount)
                {
                    ReportCoordinateMappingMessage(cameraId, reason);
                }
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
                // 后加入相机仅在本周期定位成功后登记完整边界，不能冻结开始时的空角点列表。
                if (!_offlineVideoTestRunning && camera != null)
                {
                    lock (_automaticCaptureSync)
                    {
                        if (_automaticCaptureStates.TryGetValue(camera.WorkpieceSlotId, out var automaticState)
                            && automaticState.IsAutomaticCycle)
                        {
                            automaticState.ExpectedCorners[cameraIndex] = liveCorners.ToList();
                        }
                    }
                }
                ReportCoordinateMappingMessage(cameraId, $"{cameraId}动态定位成功，已加入本周期孔位检测。");
                RefreshSopHoleOverlay(cameraId);
            }
        }

        /// <summary>四点沿用透视定位，三点自动刚性匹配；映射全部参考角点以补齐枪嘴过滤所需边界。</summary>
        internal static bool TryCreateDynamicWorkpieceMapping(
            IReadOnlyList<PointF> referencePoints,
            IReadOnlyList<PointF> detectedPoints,
            int minimumCornerCount,
            out ReferenceToLiveCoordinateMapper mapper,
            out IReadOnlyList<PointF> workpiecePolygon,
            out string reason)
        {
            workpiecePolygon = Array.Empty<PointF>();
            var livePoints = detectedPoints != null && detectedPoints.Count == 4
                ? OrderWorkpieceCorners(detectedPoints)
                : detectedPoints;
            if (!ReferenceToLiveCoordinateMapper.TryCreateDynamic(
                    referencePoints, livePoints, minimumCornerCount, out mapper, out reason))
            {
                return false;
            }
            var corners = new List<PointF>();
            foreach (var point in referencePoints)
            {
                if (!mapper.TryTransform(point, out var transformed))
                {
                    mapper = null;
                    reason = "动态定位无法映射完整工件边界。";
                    return false;
                }
                corners.Add(transformed);
            }
            workpiecePolygon = corners;
            return true;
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
            string trackId,
            PointF tip,
            bool isNewTrack,
            bool allowWithoutFrameDetection,
            bool updateCrosshair = true)
        {
            if (IsDisposed || !_offlineVideoTestRunning && !_frameDetectionEnabled && !allowWithoutFrameDetection)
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
            var candidateText = string.Empty;
            if (!_offlineVideoTestRunning)
            {
                lock (_sopSequenceSync)
                {
                    var slot = FindConfiguredCamera(cameraIndex)?.WorkpieceSlotId;
                    if (slot != null && _workpieceCycles.TryGetValue(slot, out var cycle) && cycle.GunAssignments != null)
                    {
                        var candidates = GunHoleCandidateResolver.ResolveTip(polygons, cycle.GunAssignments, tip);
                        matchedHoleId = candidates.HoleIds.Count == 1 && candidates.AmbiguousGunNumbers.Count == 0 ? candidates.HoleIds[0] : string.Empty;
                        candidateText = candidates.HoleIds.Count > 0 ? "，绑定候选=" + string.Join("/", candidates.HoleIds) : "，绑定候选=无";
                        if (candidates.AmbiguousGunNumbers.Count > 0) candidateText += "（跨枪歧义）";
                        else if (cycle.NearHoleGroups.Count > 0)
                        {
                            matchedHoleId = ResolvePlcNearHole(cycle, slot, candidates.HoleIds);
                            candidateText += "，近孔分配=" + (string.IsNullOrEmpty(matchedHoleId) ? "待确认" : matchedHoleId);
                        }
                    }
                }
            }
            _latestGunTipHoleIds[cameraId] = matchedHoleId;
            var diagnostic = string.Format("同步十字点({0:0.0},{1:0.0})，命中={2}，最近={3}，中心距={4:0.0}px。",
                tip.X,
                tip.Y,
                string.IsNullOrWhiteSpace(matchedHoleId) ? "无" : matchedHoleId,
                string.IsNullOrWhiteSpace(nearestHoleId) ? "无" : nearestHoleId,
                nearestDistance) + candidateText;
            var diagnosticKey = (string.IsNullOrWhiteSpace(matchedHoleId) ? "-" : matchedHoleId)
                                + "|"
                                + (string.IsNullOrWhiteSpace(nearestHoleId) ? "-" : nearestHoleId) + candidateText;
            string previousDiagnostic;
            if (!_lastSynchronousGunTipDiagnostics.TryGetValue(cameraId, out previousDiagnostic)
                || !string.Equals(previousDiagnostic, diagnosticKey, StringComparison.Ordinal))
            {
                _lastSynchronousGunTipDiagnostics[cameraId] = diagnosticKey;
                AppendCameraDiagnosticLog(cameraId, cameraId + " " + diagnostic, timestamp);
            }
            ReportCoordinateMappingState(cameraId, polygons.Count, matchedHoleId, tip);
            ProcessMappedGunTipObservation(
                cameraId,
                requestId,
                trackId,
                matchedHoleId,
                nearestDistance,
                tip,
                timestamp,
                isNewTrack,
                false);
        }

        /// <summary>将枪轨迹及其当前孔位路由到离线测试或在线工件周期。</summary>
        private void ProcessMappedGunTipObservation(
            string cameraId,
            string requestId,
            string trackId,
            string matchedHoleId,
            double centerDistancePixels,
            PointF? gunTip,
            DateTime timestamp,
            bool isNewTrack,
            bool trackLost)
        {
            if (_offlineDualVideoMode)
            {
                ProcessOfflineTipSequence(
                    cameraId,
                    requestId,
                    trackId,
                    matchedHoleId,
                    centerDistancePixels,
                    gunTip,
                    timestamp,
                    isNewTrack,
                    trackLost);
                return;
            }
            ProcessOnlineTipSequence(
                cameraId,
                requestId,
                trackId,
                matchedHoleId,
                centerDistancePixels,
                gunTip,
                timestamp,
                isNewTrack,
                trackLost);
        }

        /// <summary>在活动工件周期内累计同一枪轨迹的进入、停留和离开证据。</summary>
        private void ProcessOnlineTipSequence(
            string cameraId,
            string requestId,
            string trackId,
            string matchedHoleId,
            double centerDistancePixels,
            PointF? gunTip,
            DateTime timestamp,
            bool isNewTrack,
            bool trackLost)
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
                if (!_workpieceCycles.TryGetValue(workpieceSlotId, out cycle) || !cycle.IsActive || cycle.PlcModeEnabled || cycle.SuppressLiveOverlays
                    || NormalizeUtcTimestamp(timestamp) < cycle.StartTimestamp)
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
                        SequenceMachine = GetWorkpieceStateMachine(workpieceSlotId),
                        DualCameraMinimumStayMilliseconds =
                            parameters.ProductionConfig.DualCameraHoleMinimumStayMilliseconds,
                        NearHoleGroupModeEnabled = parameters.ProductionConfig.NearHoleGroupModeEnabled,
                        NearHoleGroupMaximumCenterDistancePixels =
                            parameters.ProductionConfig.NearHoleGroupMaximumCenterDistancePixels
                    };
                    _onlineTipSequenceStates[workpieceSlotId] = state;
                }
                if (!trackLost && !string.IsNullOrWhiteSpace(matchedHoleId)) cycle.DiagnosticVisualObservedHoles.Add(matchedHoleId);
                ProcessTipHoldObservation(
                    state,
                    state.SequenceMachine,
                    cameraId,
                    requestId,
                    trackId,
                    matchedHoleId,
                    centerDistancePixels,
                    gunTip,
                    NormalizeUtcTimestamp(timestamp),
                    false,
                    workpieceSlotId,
                    isNewTrack,
                    trackLost);
                RefreshHoleDiagnostics();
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
                if (result.ActionAccepted && result.ActionEvent != null && !string.IsNullOrWhiteSpace(result.ActualHoleId))
                    cycle.VisualHoleCompletionTimes[result.ActualHoleId] = NormalizeUtcTimestamp(result.ActionEvent.EndTime);
                cycle.HasSequenceError = cycle.HasSequenceError || result.IsNg || state.SequenceErrorHoleIds.Count > 0;
                if (result.IsNg && result.ActionAccepted && !string.IsNullOrWhiteSpace(result.ActualHoleId))
                {
                    cycle.SequenceErrorHoleIds.Add(result.ActualHoleId);
                    cycle.DiagnosticSequenceReasons[result.ActualHoleId] = $"顺序错误：应先执行{result.ExpectedHoleId}，实际执行{result.ActualHoleId}。";
                }
            }
            ApplyWorkpieceSopResultToUi(workpieceSlotId, result, _sopSequenceVersion);
            AppendWorkpieceDiagnosticLog(workpieceSlotId, string.Format("工件{0}枪嘴停留判定：{1}", workpieceSlotId, result.Message));
        }

        /// <summary>格式化每条通路当前等待的孔位，供离线状态栏显示。</summary>
        private static string FormatCurrentLaneSteps(SopSequenceStateMachine sequenceMachine)
        {
            if (sequenceMachine == null)
            {
                return "无有效SOP";
            }
            if (!sequenceMachine.RequireSequenceCheck)
            {
                return string.Format("待停留{0}孔", sequenceMachine.GetPendingHoleIds().Count);
            }
            var steps = sequenceMachine.CurrentSteps
                .Select(step => string.Format("通路{0}:{1}", step.LaneId, step.HoleId))
                .ToList();
            return steps.Count == 0 ? "已完成" : string.Join(" | ", steps);
        }

        /// <summary>计算枪嘴到最终分配孔位映射中心的距离，避免近孔重分配后沿用原孔距离。</summary>
        private double ResolveMappedHoleCenterDistance(
            string cameraId,
            string rawMatchedHoleId,
            string assignedHoleId,
            PointF? gunTip,
            double fallbackDistance)
        {
            IReadOnlyDictionary<string, IReadOnlyList<PointF>> polygons;
            IReadOnlyList<PointF> polygon;
            if (!gunTip.HasValue
                || string.IsNullOrWhiteSpace(assignedHoleId)
                || !_latestLiveHolePolygons.TryGetValue(cameraId ?? string.Empty, out polygons)
                || polygons == null
                || !polygons.TryGetValue(assignedHoleId, out polygon)
                || polygon == null
                || polygon.Count == 0)
            {
                return string.Equals(rawMatchedHoleId, assignedHoleId, StringComparison.OrdinalIgnoreCase)
                    ? fallbackDistance
                    : double.NaN;
            }
            var center = new PointF(
                polygon.Average(point => point.X),
                polygon.Average(point => point.Y));
            return Distance(gunTip.Value, center);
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
            AppendDiagnosticLog(string.Format("CAM{0} AIDT同步回执字段诊断：{1}", cameraIndex,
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
            AppendDiagnosticLog(string.Format("CAM{0} AIDT首个枪嘴同步回执：{1}", cameraIndex, rawResponse));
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
                    AppendDiagnosticLog(string.Format("CAM{0}离线AIDT返回目标：{1}个；request_id={2}。", cameraIndex, detectionCount, requestId));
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
                    ? string.Format("离线视觉调试通过（未验证PLC拉铆） | {0}/{0}", state.OrderedActions.Count)
                    : string.Format("本地枪嘴SOP闭环NG | 顺序提前{0}孔", state.SequenceErrorHoleIds.Count);
                AppendLog(state.SequenceErrorHoleIds.Count == 0
                    ? "离线视觉调试通过：全部项目孔位已取得枪嘴停留证据；未验证PLC起止和拉力，不能作为真实拉铆合格结果。"
                    : string.Format("双视频同步离线测试闭环NG：未停留孔位=无；顺序提前孔位={0}。", string.Join("、", state.SequenceErrorHoleIds)));
                RefreshAllSopHoleOverlays();
                return;
            }
            var pending = state.SequenceMachine == null
                ? "无有效SOP"
                : FormatCurrentLaneSteps(state.SequenceMachine);
            var tentativeHoleIds = state.SequenceMachine == null
                ? Array.Empty<string>()
                : state.SequenceMachine.GetTentativeHoleIds().ToArray();
            var pendingHoleIds = state.SequenceMachine == null
                ? Array.Empty<string>()
                : state.SequenceMachine.GetPendingHoleIds().ToArray();
            var missingHoleIds = state.SequenceMachine == null
                ? Array.Empty<string>()
                : state.SequenceMachine.GetMissingHoleIds().ToArray();
            state.SequenceErrorHoleIds.UnionWith(tentativeHoleIds);
            var missingHoleText = missingHoleIds.Length == 0 ? "无" : string.Join("、", missingHoleIds);
            var tentativeHoleText = tentativeHoleIds.Length == 0 ? "无" : string.Join("、", tentativeHoleIds);
            Ts_Camera.Text = string.Format(
                "本地枪嘴SOP闭环NG | 完成{0}/{1} | 顺序错误{2} | 未停留{3}",
                state.CompletedHoleIds.Count,
                state.OrderedActions.Count,
                tentativeHoleIds.Length,
                missingHoleIds.Length);
            foreach (var message in BuildUnfinishedSopHoleLogs(
                         state,
                         pendingHoleIds,
                         tentativeHoleIds,
                         "离线",
                         true))
            {
                AppendLog(message);
            }
            foreach (var tentativeHoleId in tentativeHoleIds)
            {
                var tentativeItem = dgvWorkpieceA.Rows.Cast<DataGridViewRow>().FirstOrDefault(row =>
                    string.Equals((row.Tag as SopActionItem)?.HoleId, tentativeHoleId, StringComparison.OrdinalIgnoreCase));
                if (tentativeItem == null)
                {
                    continue;
                }
                while (tentativeItem.Cells.Count <= 4)
                {
                    tentativeItem.Cells.Add(new DataGridViewTextBoxCell { Value = "-" });
                }
                tentativeItem.Cells[4].Value = "顺序错误";
                ApplySopStatusTextColor(tentativeItem, 4, Color.Gold);
            }
            foreach (var missingHoleId in missingHoleIds)
            {
                var pendingItem = dgvWorkpieceA.Rows.Cast<DataGridViewRow>().FirstOrDefault(row =>
                    string.Equals((row.Tag as SopActionItem)?.HoleId, missingHoleId, StringComparison.OrdinalIgnoreCase));
                if (pendingItem == null)
                {
                    continue;
                }
                while (pendingItem.Cells.Count <= 4)
                {
                    pendingItem.Cells.Add(new DataGridViewTextBoxCell { Value = "-" });
                }
                pendingItem.Cells[4].Value = "未停留";
                ApplySopStatusTextColor(pendingItem, 4, Color.Red);
            }
            AppendLog(string.Format("双视频同步离线测试NG：已按序完成{0}/{1}，未停留孔位={2}，最终顺序错误孔位={3}，当前等待{4}。",
                state.CompletedHoleIds.Count,
                state.OrderedActions.Count,
                missingHoleText,
                tentativeHoleText,
                pending));
            RefreshAllSopHoleOverlays();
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
            RefreshHoleDiagnostics();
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
            _gunTipTracker.Reset();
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
            UpdateCameraOperationMenuItems();
            if (restartOnlinePlc)
            {
                InitializePlcCommunication();
            }
        }

        /// <summary>按检测运行状态互斥启用开始与停止菜单，并用灰色标识当前不可执行项。</summary>
        private void UpdateDetectionMenuState(bool detectionRunning)
        {
            StartDetectionToolStripMenuItem.Enabled = !detectionRunning;
            StartDetectionToolStripMenuItem.ForeColor = detectionRunning ? Color.Gray : Color.White;
            StopDetectionToolStripMenuItem.Enabled = detectionRunning;
            StopDetectionToolStripMenuItem.ForeColor = detectionRunning ? Color.White : Color.Gray;
        }

        /// <summary>仅为当前项目中启用固定坐标定位的工件显示人工开始、结束菜单，并按周期状态互斥启用。</summary>
        private void UpdateManualWorkpieceCycleMenuItems()
        {
            var parameters = _runtimeContext == null
                ? new ProjectParameters()
                : _runtimeContext.CurrentProjectParameters;
            ProjectConfigurationNormalizer.Normalize(parameters);
            var workpieceAAvailable = IsFixedCoordinatePositioning(parameters, "A");
            var workpieceBAvailable = IsFixedCoordinatePositioning(parameters, "B");
            ManualWorkpieceCycleToolStripMenuItem.Visible = workpieceAAvailable || workpieceBAvailable;
            ManualWorkpieceCycleToolStripMenuItem.Enabled = workpieceAAvailable || workpieceBAvailable;
            SetManualWorkpieceMenuItemState(
                "A",
                workpieceAAvailable,
                ManualStartWorkpieceAToolStripMenuItem,
                ManualEndWorkpieceAToolStripMenuItem);
            SetManualWorkpieceMenuItemState(
                "B",
                workpieceBAvailable,
                ManualStartWorkpieceBToolStripMenuItem,
                ManualEndWorkpieceBToolStripMenuItem);
            ManualWorkpieceSeparator.Visible = workpieceAAvailable && workpieceBAvailable;
        }

        /// <summary>按照指定工件是否为固定模式及周期是否活动，更新对应人工开始、结束菜单状态。</summary>
        private void SetManualWorkpieceMenuItemState(
            string workpieceSlotId,
            bool available,
            ToolStripMenuItem startItem,
            ToolStripMenuItem endItem)
        {
            var cycleActive = available && IsWorkpieceCycleActive(workpieceSlotId);
            startItem.Visible = available;
            startItem.Enabled = available && !cycleActive;
            startItem.ForeColor = startItem.Enabled ? Color.White : Color.Gray;
            endItem.Visible = available;
            endItem.Enabled = available && cycleActive;
            endItem.ForeColor = endItem.Enabled ? Color.White : Color.Gray;
        }

        /// <summary>把固定工位人工开始操作路由到保留的整件开始接口，确保以后PLC接入复用同一入口。</summary>
        private void ManualStartWorkpieceToolStripMenuItem_Click(object sender, EventArgs e)
        {
            var menuItem = sender as ToolStripMenuItem;
            var slotId = menuItem == null ? string.Empty : Convert.ToString(menuItem.Tag);
            try
            {
                if (!string.IsNullOrWhiteSpace(slotId)
                    && RegisterWorkpieceStartSignal(slotId, DateTime.UtcNow))
                {
                    AppendWorkpieceLog(slotId, string.Format("工件{0}已通过人工开始信号进入固定坐标SOP周期。", slotId));
                }
            }
            catch (Exception exception)
            {
                AppendWorkpieceLog(slotId, string.Format("工件{0}人工开始失败：{1}", slotId, exception.Message));
            }
            UpdateManualWorkpieceCycleMenuItems();
        }

        /// <summary>把固定工位人工结束操作路由到保留的整件结束接口，统一执行周期结算和录像归档。</summary>
        private void ManualEndWorkpieceToolStripMenuItem_Click(object sender, EventArgs e)
        {
            var menuItem = sender as ToolStripMenuItem;
            var slotId = menuItem == null ? string.Empty : Convert.ToString(menuItem.Tag);
            try
            {
                if (!string.IsNullOrWhiteSpace(slotId))
                {
                    RegisterWorkpieceEndSignal(slotId, DateTime.UtcNow);
                }
            }
            catch (Exception exception)
            {
                AppendWorkpieceLog(slotId, string.Format("工件{0}人工结束失败：{1}", slotId, exception.Message));
            }
            UpdateManualWorkpieceCycleMenuItems();
        }

        /// <summary>
        /// 打开相机操作菜单前，按照四路相机的实时连接和录像状态刷新子菜单。
        /// </summary>
        private void CameraOperationToolStripMenuItem_DropDownOpening(object sender, EventArgs e)
        {
            var detectionRunning = _runtimeContext != null
                                   && _runtimeContext.CurrentDetectionState != null
                                   && _runtimeContext.CurrentDetectionState.IsRunning;
            UpdateDetectionMenuState(detectionRunning);
            UpdateManualWorkpieceCycleMenuItems();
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
            var replaySessionId = Guid.NewGuid().ToString("N");
            var recordingTargets = cameraIndexes.ToDictionary(index => index, index =>
            {
                var camera = FindConfiguredCamera(index);
                _workpieceCycles.TryGetValue(camera?.WorkpieceSlotId ?? string.Empty, out var cycle);
                var active = cycle != null && cycle.IsActive && !cycle.ArtifactsFinalized;
                return (Directory: active ? EnsureWorkpieceArtifactDirectory(parameters, camera.WorkpieceSlotId, cycle) : directory,
                    Session: active ? cycle.ArtifactSessionId : replaySessionId, IsCycle: active);
            });
            var startedIndexes = new List<int>();
            var startedSync = new object();
            try
            {
                Parallel.ForEach(cameraIndexes, cameraIndex =>
                {
                    var target = recordingTargets[cameraIndex];
                    var filePath = Path.Combine(target.Directory, string.Format("{0}_CAM{1}.mp4", batchTimestamp, cameraIndex));
                    StartCameraRecordingWithReplay(_multiCameraPreviews[cameraIndex], filePath, cameraIndex, target.Session, parameters, target.IsCycle);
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
                        RememberWorkpieceRecordingPath(cameraIndex, _multiCameraPreviews[cameraIndex].StopRecording());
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
                RememberWorkpieceRecordingPath(pair.Key, pair.Value);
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
        /// 停止所有正在录像的相机并逐路记录路径；未结算的PENDING周期录像按INVALID归档。
        /// </summary>
        private void StopAllCameraRecordings(bool writeLog)
        {
            foreach (var item in _workpieceCycles) CaptureWorkpieceEndSnapshots(item.Key, item.Value);
            foreach (var pair in _multiCameraPreviews.OrderBy(item => item.Key))
            {
                if (!pair.Value.IsRecording)
                {
                    continue;
                }

                string filePath;
                try
                {
                    filePath = pair.Value.StopRecording();
                }
                catch (Exception exception)
                {
                    AppendLog(string.Format("CAM{0} 停止录像失败：{1}", pair.Key, exception.Message));
                    continue;
                }

                var savedPath = filePath;
                var parentDirectory = Path.GetDirectoryName(filePath);
                if (string.Equals(Path.GetFileName(parentDirectory), "PENDING", StringComparison.OrdinalIgnoreCase))
                {
                    try
                    {
                        savedPath = ArchiveWorkpieceRecording(filePath, WorkpieceCycleStatus.Invalid);
                    }
                    catch (Exception exception)
                    {
                        AppendLog(string.Format(
                            "CAM{0}周期录像已封装，但异常归档失败，文件保留在{1}：{2}",
                            pair.Key,
                            filePath,
                            exception.Message));
                    }
                }
                RememberWorkpieceRecordingPath(pair.Key, savedPath);
                if (writeLog)
                {
                    AppendLog(string.Format("CAM{0} 录像已保存：{1}", pair.Key, savedPath));
                }
            }
            foreach (var item in _workpieceCycles)
                SaveInterruptedWorkpieceArtifacts(item.Key, item.Value, "相机运行或软件停止，工件录像中断。", DateTime.UtcNow);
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
                AppendWorkpieceLog(workpiece.SlotId, string.Format("工件{0}双相机不完整，已停止该工件：{1}", workpiece.SlotId, details));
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

            System.Threading.Interlocked.Exchange(ref _heartbeatFrameTicks[cameraIndex], DateTime.UtcNow.Ticks);
            UpdateCameraSourceSize(cameraIndex, frame.Width, frame.Height);
            lock (_inferenceQueueSync)
            {
                _lastCameraFrameTimestamps[cameraIndex] = frame.Timestamp;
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
                    if (generation == _detectionGeneration)
                        System.Threading.Interlocked.Exchange(ref _heartbeatInferenceFaults[cameraIndex], 0);
                    if (IsPreviousWorkpieceCycleFrame(cameraIndex, frame.Timestamp))
                    {
                        continue;
                    }
                    var camera = FindConfiguredCamera(cameraIndex);
                    var localization = CreateFixedRoiLocalizationResult(frame.Timestamp);
                    var visibility = EvaluateCurrentCameraVisibility(camera, frame, localization);
                    stopwatch.Stop();
                    ObserveAutomaticWorkpieceCorners(cameraIndex, detections, frame.Timestamp);
                    UpdateWorkpieceDetectionOverlay(cameraIndex, generation, frame, detections);
                    ReportMultiCameraDetectionStatus(cameraIndex, detections.Count, stopwatch.Elapsed.TotalMilliseconds, localization);
                    lock (_inferenceQueueSync)
                    {
                        if (!_frameDetectionEnabled
                            || generation != _detectionGeneration
                            || !IsCameraWorkpieceCycleActive(cameraIndex)
                            || IsPreviousWorkpieceCycleFrame(cameraIndex, frame.Timestamp))
                        {
                            continue;
                        }
                        _latestLocalizationResults[cameraIndex] = localization;
                        _latestVisibilityResults[cameraIndex] = visibility;
                    }
                    ApplySynchronousGunTipDetection(cameraIndex, detectionClient.LastRequestId, frame, detections);
                    if (camera != null)
                    {
                        RecordWorkpieceVisibility(camera.WorkpieceSlotId, visibility, frame.Timestamp);
                    }
                }
                catch (Exception exception)
                {
                    if (generation == _detectionGeneration)
                        System.Threading.Interlocked.Exchange(ref _heartbeatInferenceFaults[cameraIndex], 1);
                    ReportDetectionError(string.Format("相机{0}：{1}", cameraIndex, exception.Message));
                }
            }
        }

        /// <summary>
        /// 在线且对应PLC关闭时，返回动态或固定坐标模式自动角点监控的AIDT抽帧间隔。
        /// </summary>
        private bool TryGetAutomaticPresenceInterval(int cameraIndex, out int intervalMilliseconds)
        {
            intervalMilliseconds = 5000;
            if (_runtimeContext == null)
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
            lock (_sopSequenceSync)
                if (_workpieceCycles.TryGetValue(slotId, out var cycle) && cycle.IsActive) plcEnabled = cycle.PlcModeEnabled;
            return !plcEnabled
                   && cameraCount == 2;
        }

        /// <summary>
        /// 融合双相机当前角点：动态模式任一路达到数量且定位有效即可开始，固定模式任一路达到数量即可；两路均为0时结束。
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
            IReadOnlyList<PointF> detectedCorners = SelectUniqueAutomaticCornerPoints(
                detections,
                _runtimeContext.CurrentProjectParameters.ProductionConfig.CornerMinimumConfidence);
            var fixedCoordinatePositioning = IsFixedCoordinatePositioning(
                _runtimeContext.CurrentProjectParameters,
                slotId);
            if (fixedCoordinatePositioning)
            {
                IReadOnlyList<PointF> referenceCorners = camera.Localization == null || camera.Localization.ReferenceCorners == null
                    ? Array.Empty<PointF>()
                    : camera.Localization.ReferenceCorners
                        .Where(point => point != null)
                        .Select(point => new PointF(point.X, point.Y))
                        .ToList();
                detectedCorners = SelectFixedCoordinateReferenceCornerMatches(
                    detectedCorners,
                    referenceCorners,
                    FixedCoordinateCornerReferenceTolerancePixels);
            }
            var fixedMinimumCornerCount = _runtimeContext.CurrentProjectParameters
                .ProductionConfig.FixedCoordinateStartMinimumCornerCount;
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
                if (!fixedCoordinatePositioning
                    && state.IsAutomaticCycle
                    && state.ExpectedCorners.TryGetValue(cameraIndex, out expectedCorners))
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

                var freshness = TimeSpan.FromMilliseconds(cycleActive
                    ? Math.Max(2000, _onlineDetectionSampleIntervalMilliseconds * 5)
                    : Math.Max(2000, intervalMilliseconds * 2));
                var bothObservationsFresh = cameraIndexes.All(index =>
                    state.Observations.ContainsKey(index)
                    && timestampUtc - state.Observations[index].TimestampUtc <= freshness);
                var freshCornerCounts = cameraIndexes
                    .Where(index => state.Observations.ContainsKey(index)
                                    && timestampUtc - state.Observations[index].TimestampUtc <= freshness)
                    .Select(index => state.Observations[index].Corners.Count)
                    .ToList();
                if (!cycleActive)
                {
                    if (state.AwaitingDepartureBeforeRearm)
                    {
                        if (bothObservationsFresh
                            && AreAllAutomaticCornerObservationsMissing(freshCornerCounts))
                        {
                            state.AwaitingDepartureBeforeRearm = false;
                            state.ExpectedCorners.Clear();
                        }
                        return;
                    }
                    var startCorners = new Dictionary<int, IReadOnlyList<PointF>>();
                    if (!state.StartPending
                        && MeetsAutomaticStartCornerRequirement(
                            fixedCoordinatePositioning,
                            freshCornerCounts,
                            fixedMinimumCornerCount,
                            _runtimeContext.CurrentProjectParameters.ProductionConfig.DynamicPositioningMinimumCornerCount)
                        && (fixedCoordinatePositioning || cameraIndexes.Any(index =>
                        {
                            if (!state.Observations.TryGetValue(index, out var observation)
                                || timestampUtc - observation.TimestampUtc > freshness)
                            {
                                return false;
                            }
                            var sourceCamera = ProjectConfigurationNormalizer.FindCamera(
                                _runtimeContext.CurrentProjectParameters, "CAM" + index);
                            var references = sourceCamera?.Localization?.ReferenceCorners?
                                .Select(point => new PointF(point.X, point.Y)).ToList();
                            if (!TryCreateDynamicWorkpieceMapping(references,
                                    observation.Corners,
                                    _runtimeContext.CurrentProjectParameters.ProductionConfig.DynamicPositioningMinimumCornerCount,
                                    out _, out var boundary, out _))
                            {
                                return false;
                            }
                            startCorners[index] = boundary;
                            return true;
                        })))
                    {
                        state.StartPending = true;
                        state.ExpectedCorners.Clear();
                        if (!fixedCoordinatePositioning)
                        {
                            foreach (var match in startCorners)
                            {
                                state.ExpectedCorners[match.Key] = match.Value.ToList();
                            }
                        }
                        requestStart = true;
                    }
                }
                else if (state.IsAutomaticCycle && bothObservationsFresh)
                {
                    if (AreAllAutomaticCornerObservationsMissing(freshCornerCounts))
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
                EndAutomaticWorkpieceCycle(slotId, timestampUtc, "双相机已持续检测不到有效角点");
            }
        }

        /// <summary>
        /// 按定位模式判断当前角点数量是否达到自动开始门槛，固定坐标模式不合并两台相机的角点数量。
        /// </summary>
        internal static bool MeetsAutomaticStartCornerRequirement(
            bool fixedCoordinatePositioning,
            IReadOnlyList<int> cameraCornerCounts,
            int fixedMinimumCornerCount,
            int dynamicMinimumCornerCount = 4)
        {
            if (cameraCornerCounts == null)
            {
                return false;
            }

            if (fixedCoordinatePositioning)
            {
                var threshold = Math.Max(1, Math.Min(4, fixedMinimumCornerCount));
                return cameraCornerCounts.Any(count => count >= threshold && count <= 4);
            }

            var dynamicThreshold = Math.Max(3, Math.Min(4, dynamicMinimumCornerCount));
            return cameraCornerCounts.Any(count => count >= dynamicThreshold && count <= 4);
        }

        /// <summary>
        /// 仅当两台相机都有新鲜结果且角点数量均为零时，确认当前帧满足工件离开候选条件。
        /// </summary>
        internal static bool AreAllAutomaticCornerObservationsMissing(IReadOnlyList<int> cameraCornerCounts)
        {
            return cameraCornerCounts != null
                   && cameraCornerCounts.Count == 2
                   && cameraCornerCounts.All(count => count == 0);
        }

        /// <summary>
        /// 从AIDT回执中取得互不重叠的角点关键点；超过4点由开始门槛判为不可靠，但仍保留非零信号防止误判离开。
        /// </summary>
        internal static IReadOnlyList<PointF> SelectUniqueAutomaticCornerPoints(
            IEnumerable<YoloDetectionBox> detections,
            double minimumConfidence = 0D)
        {
            var corners = new List<PointF>();
            foreach (var detection in (detections ?? Enumerable.Empty<YoloDetectionBox>())
                         .Where(item => IsAcceptedCornerDetection(item, minimumConfidence))
                         .OrderByDescending(item => item.KeypointConfidence)
                         .ThenByDescending(item => item.Confidence))
            {
                var point = detection.Keypoint.Value;
                if (corners.All(existing => DistanceBetween(existing, point) >= 40D))
                {
                    corners.Add(point);
                }
            }
            return corners;
        }

        /// <summary>
        /// 将固定坐标模式的检测角点一对一匹配到SOP参考角点，只保留指定像素半径内的有效结果。
        /// </summary>
        internal static IReadOnlyList<PointF> SelectFixedCoordinateReferenceCornerMatches(
            IEnumerable<PointF> detectedCorners,
            IEnumerable<PointF> referenceCorners,
            float tolerancePixels = FixedCoordinateCornerReferenceTolerancePixels)
        {
            var availableReferences = (referenceCorners ?? Enumerable.Empty<PointF>()).ToList();
            var matches = new List<PointF>();
            var safeTolerance = Math.Max(0F, tolerancePixels);
            foreach (var detectedCorner in detectedCorners ?? Enumerable.Empty<PointF>())
            {
                var nearestReferenceIndex = -1;
                var nearestDistance = double.MaxValue;
                for (var index = 0; index < availableReferences.Count; index++)
                {
                    var distance = DistanceBetween(detectedCorner, availableReferences[index]);
                    if (distance <= safeTolerance && distance < nearestDistance)
                    {
                        nearestReferenceIndex = index;
                        nearestDistance = distance;
                    }
                }

                if (nearestReferenceIndex < 0)
                {
                    continue;
                }

                matches.Add(detectedCorner);
                availableReferences.RemoveAt(nearestReferenceIndex);
            }
            return matches;
        }

        /// <summary>仅接受jd类别且目标框和关键点置信度均达到项目阈值的角点检测。</summary>
        internal static bool IsAcceptedCornerDetection(YoloDetectionBox detection, double minimumConfidence)
        {
            var threshold = Math.Max(0D, Math.Min(1D, minimumConfidence));
            return detection != null
                   && detection.Keypoint.HasValue
                   && string.Equals(detection.Label, "jd", StringComparison.OrdinalIgnoreCase)
                   && detection.Confidence >= threshold
                   && detection.KeypointConfidence >= threshold;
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
        /// 在界面线程启动自动工件周期；动态模式使用冻结角点，固定模式继续使用已保存ROI。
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
                var parameters = _runtimeContext.CurrentProjectParameters;
                if (IsFixedCoordinatePositioning(parameters, workpieceSlotId))
                {
                    AppendWorkpieceLog(workpieceSlotId, string.Format(
                        "工件{0}任意相机已检测到至少{1}个有效角点，已按固定ROI自动开始录像和SOP检测。",
                        workpieceSlotId,
                        parameters.ProductionConfig.FixedCoordinateStartMinimumCornerCount));
                }
                else
                {
                    AppendWorkpieceLog(workpieceSlotId, string.Format(
                        "工件{0}已有相机满足至少{1}个jd且定位有效，已自动开始录像和SOP检测；其他相机定位成功后加入。",
                        workpieceSlotId,
                        parameters.ProductionConfig.DynamicPositioningMinimumCornerCount));
                }
            }
        }

        /// <summary>
        /// 在界面线程结束自动周期，只封装录像并保持相机取流以等待下一工件。
        /// </summary>
        private void EndAutomaticWorkpieceCycle(
            string workpieceSlotId,
            DateTime timestampUtc,
            string reason,
            bool requireDepartureBeforeRearm = false)
        {
            if (IsDisposed || !IsHandleCreated)
            {
                return;
            }
            if (InvokeRequired)
            {
                BeginInvoke(new Action(() => EndAutomaticWorkpieceCycle(
                    workpieceSlotId,
                    timestampUtc,
                    reason,
                    requireDepartureBeforeRearm)));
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

            var result = CompleteWorkpieceCycle(workpieceSlotId, timestampUtc, true);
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
                    state.AwaitingDepartureBeforeRearm = requireDepartureBeforeRearm;
                }
            }
            if (result.Accepted)
            {
                ShowWorkpieceWaitingUiThreadSafe(workpieceSlotId);
            }
            AppendWorkpieceLog(workpieceSlotId, string.Format("工件{0}自动周期已结束：{1}；相机继续取流等待下一工件。", workpieceSlotId, reason));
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
                    AppendDiagnosticLog(string.Format("相机{0} AIDT返回目标：{1}个。", cameraIndex, personCount));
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
                return new FrameVisibilityResult { IsValid = false, Reason = "各通路的当前步骤均未配置该相机ROI。" };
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
            AppendWorkpieceLog(workpieceSlotId, string.Format("工件{0}固定ROI状态已重置。", workpieceSlotId));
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
                var cycleActive = IsWorkpieceCycleActive(camera.WorkpieceSlotId);
                var cycleText = cycleActive ? "周期中" : "等待开始";
                if (cycleActive && !IsFixedCoordinatePositioning(parameters, camera.WorkpieceSlotId))
                {
                    cycleText += _lockedSynchronousMappedPolygonCameras.Contains("CAM" + index)
                        ? "/定位就绪" : "/待定位";
                }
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
                    cycle.RivetingGate?.Clear();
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
                AppendWorkpieceLog(FindConfiguredCamera(cameraIndex)?.WorkpieceSlotId, string.Format("CAM{0}预览断线：超过3秒未收到解码帧。", cameraIndex));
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
                    string.Format("已达到最长自动录制时间{0}分钟，系统强制结束", maximumMinutes),
                    true);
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
            StopWorkpieceCameraRecordings(parameters, failedCamera.WorkpieceSlotId, WorkpieceCycleStatus.Invalid);
            if (_workpieceCycles.TryGetValue(failedCamera.WorkpieceSlotId, out var cycle) && cycle.PendingPlcResult != null)
                SaveWorkpieceArtifacts(failedCamera.WorkpieceSlotId, cycle, cycle.PendingPlcResult);
            var assigned = parameters.Cameras.Where(camera => camera != null
                && camera.Enabled
                && string.Equals(camera.WorkpieceSlotId, failedCamera.WorkpieceSlotId, StringComparison.OrdinalIgnoreCase));
            foreach (var camera in assigned)
            {
                var assignedIndex = GetCameraIndex(camera.CameraId);
                _multiCameraPreviews[assignedIndex].StopPreview();
                _multiCameraConnected[assignedIndex] = false;
            }

            AppendWorkpieceLog(failedCamera.WorkpieceSlotId, string.Format("工件{0}因{1}停止：相机{2} {3}。", failedCamera.WorkpieceSlotId, reason, cameraIndex, failedCamera.Device.DeviceAddress));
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
            WorkpieceCycleResult result;
            IReadOnlyList<string> unfinishedLogMessages;
            lock (_sopSequenceSync)
            {
                if (!_workpieceCycles.TryGetValue(workpieceSlotId ?? string.Empty, out cycle) || !cycle.IsActive)
                {
                    return;
                }
                cycle.IsActive = false;
                ClearWorkpieceDetectionOverlays(workpieceSlotId);
                cycle.RivetingGate?.Clear();
                var machine = GetWorkpieceStateMachine(workpieceSlotId);
                OfflineTipSequenceState tipState;
                _onlineTipSequenceStates.TryGetValue(workpieceSlotId ?? string.Empty, out tipState);
                unfinishedLogMessages = BuildUnfinishedSopHoleLogs(
                    tipState,
                    machine.GetPendingHoleIds(),
                    machine.GetTentativeHoleIds(),
                    "工件" + (workpieceSlotId ?? string.Empty),
                    cycle.HasValidVisibility,
                    workpieceSlotId,
                    "相机异常终止：" + reason);
                _onlineTipSequenceStates.Remove(workpieceSlotId ?? string.Empty);
                result = new WorkpieceCycleResult
                {
                    Accepted = true,
                    WorkpieceSlotId = workpieceSlotId,
                    StartTimestamp = cycle.StartTimestamp,
                    EndTimestamp = DateTime.UtcNow,
                    Status = WorkpieceCycleStatus.Invalid,
                    IsVisualOnly = !cycle.PlcModeEnabled,
                    Reason = "工件周期因相机异常终止：" + reason
                };
                // 相机故障是异常终止，不能被此前的顺序NG覆盖；PLC仍使用不合格结果码2。
                cycle.PendingPlcResult = result;
            }
            ApplyWorkpieceCycleResultToUiThreadSafe(result);
            RecordWorkpieceCycleStatistics(result);
            foreach (var message in unfinishedLogMessages)
            {
                AppendWorkpieceLog(workpieceSlotId, message);
            }
            AppendWorkpieceLog(workpieceSlotId, string.Format("工件{0}周期异常终止：{1}", workpieceSlotId, reason));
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
                    var stateMachine = new SopSequenceStateMachine(
                        parameters.SopActions,
                        parameters.ProductionConfig.RequireSopSequenceCheck);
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
                AppendWorkpieceLog(workpieceSlotId, string.Format(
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
                AppendWorkpieceLog(workpieceSlotId, string.Format("内部通道{0}相机组启动失败：{1}", workpieceSlotId, exception.Message));
                return false;
            }
        }

        /// <summary>
        /// 工件结束后只停止所属PLC的两台相机码流，保留设备登录及另一PLC相机组的运行状态。
        /// </summary>
        private void StopWorkpieceCameraStreaming(
            ProjectParameters parameters,
            string workpieceSlotId,
            WorkpieceCycleStatus resultStatus)
        {
            var assignedIndexes = parameters.Cameras
                .Where(camera => camera != null
                                 && string.Equals(camera.WorkpieceSlotId, workpieceSlotId, StringComparison.OrdinalIgnoreCase))
                .Select(camera => GetCameraIndex(camera.CameraId))
                .Distinct()
                .ToList();
            StopWorkpieceCameraRecordings(parameters, workpieceSlotId, resultStatus);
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
            WorkpieceCycleRuntimeState cycle;
            lock (_sopSequenceSync)
                if (!_workpieceCycles.TryGetValue(workpieceSlotId, out cycle)) return;
            var assignedIndexes = parameters.Cameras
                .Where(camera => camera != null
                                 && camera.Enabled
                                 && string.Equals(camera.WorkpieceSlotId, workpieceSlotId, StringComparison.OrdinalIgnoreCase))
                .Select(camera => GetCameraIndex(camera.CameraId))
                .Distinct()
                .OrderBy(index => index)
                .ToList();
            string directory;
            try { directory = EnsureWorkpieceArtifactDirectory(parameters, workpieceSlotId, cycle); }
            catch (Exception exception)
            {
                AppendWorkpieceLog(workpieceSlotId, "本件录像目录创建失败：" + exception.Message);
                return;
            }
            var replaySessionId = cycle.ArtifactSessionId;
            foreach (var index in assignedIndexes)
            {
                var preview = _multiCameraPreviews[index];
                if (!IsCameraOnline(index))
                {
                    AppendWorkpieceLog(workpieceSlotId, string.Format("CAM{0}周期录像未启动：相机未在线。", index));
                    continue;
                }
                var fileName = BuildWorkpieceRecordingFileName(startedAtUtc, workpieceSlotId, index);
                var filePath = Path.Combine(directory, fileName);
                try
                {
                    // 结束周期外的手动录像，从本次开始创建独立工件文件。
                    if (preview.IsRecording)
                        AppendWorkpieceLog(workpieceSlotId, "周期前录像已保存：" + preview.StopRecording());
                    StartCameraRecordingWithReplay(preview, filePath, index, replaySessionId, parameters, true);
                    AppendWorkpieceLog(workpieceSlotId, string.Format("CAM{0}周期录像已开始：{1}", index, filePath));
                }
                catch (Exception exception)
                {
                    AppendWorkpieceLog(workpieceSlotId, string.Format("CAM{0}周期录像启动失败：{1}", index, exception.Message));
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

        /// <summary>把工件周期判定状态转换为稳定的录像归档目录名。</summary>
        internal static string ResolveWorkpieceRecordingResultDirectoryName(WorkpieceCycleStatus status)
        {
            if (status == WorkpieceCycleStatus.Ok)
            {
                return "OK";
            }
            if (status == WorkpieceCycleStatus.Ng)
            {
                return "NG";
            }
            return "INVALID";
        }

        /// <summary>在录像停止封装后，将PENDING文件移动到对应结果目录且不覆盖已有文件。</summary>
        internal static string ArchiveWorkpieceRecording(string sourceFilePath, WorkpieceCycleStatus status)
        {
            if (string.IsNullOrWhiteSpace(sourceFilePath))
            {
                throw new ArgumentException("周期录像路径不能为空。", nameof(sourceFilePath));
            }

            var fullSourcePath = Path.GetFullPath(sourceFilePath);
            if (!File.Exists(fullSourcePath))
            {
                throw new FileNotFoundException("待归档的周期录像不存在。", fullSourcePath);
            }

            var sourceDirectory = Path.GetDirectoryName(fullSourcePath)
                ?? throw new InvalidOperationException("无法解析周期录像所在目录。");
            // 新周期由SaveWorkpieceArtifacts等待JSONL封口后整体归档；兼容旧PENDING单文件归档。
            if (File.Exists(Path.Combine(sourceDirectory, "cycle.json"))) return fullSourcePath;
            var sourceDirectoryName = Path.GetFileName(sourceDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            var dateDirectory = string.Equals(sourceDirectoryName, "PENDING", StringComparison.OrdinalIgnoreCase)
                ? Directory.GetParent(sourceDirectory)?.FullName ?? sourceDirectory
                : sourceDirectory;
            var resultDirectory = Path.Combine(dateDirectory, ResolveWorkpieceRecordingResultDirectoryName(status));
            Directory.CreateDirectory(resultDirectory);

            var destinationPath = Path.Combine(resultDirectory, Path.GetFileName(fullSourcePath));
            if (string.Equals(fullSourcePath, destinationPath, StringComparison.OrdinalIgnoreCase))
            {
                return fullSourcePath;
            }
            if (File.Exists(destinationPath))
            {
                var baseName = Path.GetFileNameWithoutExtension(fullSourcePath);
                var extension = Path.GetExtension(fullSourcePath);
                var suffix = 1;
                do
                {
                    destinationPath = Path.Combine(resultDirectory, string.Format("{0}_{1}{2}", baseName, suffix, extension));
                    suffix++;
                }
                while (File.Exists(destinationPath));
            }

            File.Move(fullSourcePath, destinationPath);
            ReplayFileCoordinator.Archive(fullSourcePath, destinationPath);
            return destinationPath;
        }

        /// <summary>把实际存在的录像保存路径加入所属工件周期；保留多路及手动分段录像，并避免重复记录。</summary>
        private void RememberWorkpieceRecordingPath(int cameraIndex, string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath)) return;
            var camera = FindConfiguredCamera(cameraIndex);
            if (camera == null) return;
            var fullPath = Path.GetFullPath(filePath);
            lock (_sopSequenceSync)
                if (_workpieceCycles.TryGetValue(camera.WorkpieceSlotId, out var cycle)
                    && !cycle.SavedRecordingPaths.Contains(fullPath, StringComparer.OrdinalIgnoreCase))
                    cycle.SavedRecordingPaths.Add(fullPath);
        }

        /// <summary>停止并封装工件两路录像，保留本件独立目录，旧格式录像仍按结果归档。</summary>
        private void StopWorkpieceCameraRecordings(
            ProjectParameters parameters,
            string workpieceSlotId,
            WorkpieceCycleStatus resultStatus)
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

                string filePath;
                try
                {
                    filePath = preview.StopRecording();
                }
                catch (Exception exception)
                {
                    AppendWorkpieceLog(workpieceSlotId, string.Format("CAM{0}周期录像停止失败：{1}", index, exception.Message));
                    continue;
                }

                try
                {
                    var archivedPath = ArchiveWorkpieceRecording(filePath, resultStatus);
                    RememberWorkpieceRecordingPath(index, archivedPath);
                    AppendWorkpieceLog(workpieceSlotId, string.Format("CAM{0}周期录像已保存：{1}", index, archivedPath));
                }
                catch (Exception exception)
                {
                    RememberWorkpieceRecordingPath(index, filePath);
                    AppendWorkpieceLog(workpieceSlotId, string.Format(
                        "CAM{0}周期录像已封装，但结果归档失败，文件保留在{1}：{2}",
                        index,
                        filePath,
                        exception.Message));
                }
            }
            UpdateMediaButtonState();
        }

        /// <summary>
        /// 接收整件开始信号，独立重置目标工件的SOP、帧缓存和工件定位并开启周期内推理。
        /// </summary>
        public bool RegisterWorkpieceStartSignal(string workpieceSlotId, DateTime timestamp)
        {
            return StartWorkpieceCycle(workpieceSlotId, timestamp, false);
        }

        /// <summary>PLC每次有效启动边沿均开始新周期，允许替换尚未结束的当前周期。</summary>
        private bool RegisterPlcWorkpieceStartSignal(string workpieceSlotId, DateTime timestamp)
        {
            var runtime = GetPlcRuntime(NormalizeWorkpieceSlotId(workpieceSlotId));
            try { return StartWorkpieceCycle(workpieceSlotId, timestamp, true); }
            finally { if (runtime != null) runtime.PendingWorkpieceNumber = string.Empty; }
        }

        /// <summary>校验启动条件并清空目标工件状态；PLC重启时归档旧录像为Invalid，再独立启动新周期。</summary>
        private bool StartWorkpieceCycle(string workpieceSlotId, DateTime timestamp, bool restartActiveCycle)
        {
            if (InvokeRequired)
            {
                return (bool)Invoke(new Func<bool>(() => StartWorkpieceCycle(workpieceSlotId, timestamp, restartActiveCycle)));
            }

            var slotId = NormalizeWorkpieceSlotId(workpieceSlotId);
            var logBoundary = restartActiveCycle ? GetPlcRuntime(slotId)?.PendingStartLogBoundary : null;
            var cycleLogBoundary = logBoundary ?? System.Threading.Interlocked.Read(ref _displayLogSequence);
            lock (_sopSequenceSync)
            {
                if (!restartActiveCycle && _workpieceCycles.Values.Any(cycle => cycle.SequenceAlarmResult != null && !cycle.SequenceAlarmSuperseded))
                {
                    AppendWorkpieceLog(slotId, "顺序NG已锁存，只接受下一次PLC工件开始信号恢复检测。");
                    return false;
                }
                var other = _workpieceCycles.FirstOrDefault(pair => pair.Value.IsActive
                    && !string.Equals(pair.Key, slotId, StringComparison.OrdinalIgnoreCase));
                if (other.Value != null)
                {
                    AppendWorkpieceLog(slotId, $"工件{slotId}开始被拒绝：工件{other.Key}仍在使用共用铆枪。");
                    return false;
                }
            }
            var parameters = _runtimeContext == null ? new ProjectParameters() : _runtimeContext.CurrentProjectParameters.Clone();
            ProjectConfigurationNormalizer.Normalize(parameters);
            var rivetingError = ValidatePlcRivetingConfiguration(parameters, slotId);
            if (!string.IsNullOrEmpty(rivetingError))
            {
                AppendWorkpieceLog(slotId, "开始被拒绝：" + rivetingError);
                return false;
            }
            var plcModeEnabled = (slotId == "A" ? parameters.PlcVariables : parameters.Plc2Variables)?.Enabled == true;
            var gunAssignments = plcModeEnabled ? CreateWorkpieceGunAssignments(parameters, slotId) : null;
            if (!HasCompleteOnlineCameraPair(parameters, slotId)
                && !EnsureWorkpieceCameraRuntimeStarted(parameters, slotId))
            {
                AppendWorkpieceLog(slotId, string.Format("内部通道{0}开始信号被拒绝：所属相机组取流或检测启动失败。", slotId));
                return false;
            }
            if (!HasCompleteOnlineCameraPair(parameters, slotId))
            {
                AppendWorkpieceLog(slotId, string.Format("工件{0}开始信号被拒绝：所属双相机未全部在线。", slotId));
                return false;
            }
            try
            {
                ValidatePositioningConfiguration(
                    parameters,
                    parameters.Cameras
                        .Where(camera => camera != null
                            && camera.Enabled
                            && string.Equals(camera.WorkpieceSlotId, slotId, StringComparison.OrdinalIgnoreCase))
                        .Select(camera => camera.CameraId));
            }
            catch (InvalidOperationException exception)
            {
                AppendWorkpieceLog(slotId, string.Format("工件{0}开始信号被拒绝：{1}", slotId, exception.Message));
                return false;
            }

            var cycleLogPrelude = CaptureCycleLogPrelude(slotId, cycleLogBoundary);
            lock (_sopSequenceSync)
                if (_workpieceCycles.TryGetValue(slotId, out var previousLogCycle))
                    previousLogCycle.CycleLog?.TrimAfter(cycleLogBoundary);
            // 同工位被新启动中断时保留旧件报告；只有已收到真实结束边沿的旧件才写生产记录。
            if (restartActiveCycle)
            {
                string[] alarmSlots;
                lock (_sopSequenceSync)
                    alarmSlots = _workpieceCycles.Where(pair => pair.Key == slotId && pair.Value.IsActive && (pair.Value.SequenceAlarmResult != null || pair.Value.RequestedPlcEndTimestamp.HasValue))
                        .Select(pair => pair.Key).ToArray();
                foreach (var alarmSlot in alarmSlots)
                {
                    var previous = _workpieceCycles[alarmSlot];
                    var previousResult = CompleteWorkpieceCycle(alarmSlot, previous.ActualPlcEndTimestamp ?? timestamp, true);
                    SavePlcProductionRecord(previous, previousResult);
                }
            }
            var startTimestamp = NormalizeUtcTimestamp(timestamp);
            var restartingCycle = false;
            lock (_sopSequenceSync)
            {
                var machine = GetWorkpieceStateMachine(slotId);
                WorkpieceCycleRuntimeState existing;
                if (_workpieceCycles.TryGetValue(slotId, out existing) && existing.IsActive)
                {
                    if (!restartActiveCycle)
                    {
                        AppendWorkpieceLog(slotId, string.Format("工件{0}重复开始信号已忽略，当前周期仍在运行。", slotId));
                        return false;
                    }
                    restartingCycle = true;
                    CaptureWorkpieceEndSnapshots(slotId, existing);
                    StopWorkpieceCameraRecordings(parameters, slotId, WorkpieceCycleStatus.Invalid);
                    SaveInterruptedWorkpieceArtifacts(slotId, existing, "收到新的PLC开始信号，上一周期中断。", startTimestamp);
                }

                machine.Reset();
                if (machine.CurrentSteps.Count == 0)
                {
                    AppendWorkpieceLog(slotId, string.Format("工件{0}开始信号被拒绝：没有可执行的SOP步骤。", slotId));
                    return false;
                }
                if (restartActiveCycle)
                    foreach (var previousCycle in _workpieceCycles.Values)
                        if (previousCycle.SequenceAlarmResult != null) previousCycle.SequenceAlarmSuperseded = true;
                _workpieceCycles[slotId] = new WorkpieceCycleRuntimeState
                {
                    IsActive = true,
                    StartTimestamp = startTimestamp,
                    WorkpieceNumber = plcModeEnabled && restartActiveCycle
                        ? GetPlcRuntime(slotId)?.PendingWorkpieceNumber ?? string.Empty : string.Empty,
                    DiagnosticProjectName = _currentProjectName,
                    DiagnosticActions = parameters.SopActions.Where(action => action != null).Select(action => action.Clone()).ToArray(),
                    DiagnosticStateMachine = machine,
                    HasValidVisibility = false,
                    HasActionEvaluation = false,
                    HasSequenceError = false,
                    ImmediateMissingHoleNgEnabled = parameters.ProductionConfig.ImmediateMissingHoleNgEnabled,
                    ForceResultValidationEnabled = parameters.ProductionConfig.ForceResultValidationEnabled,
                    StartedByPlc = plcModeEnabled && restartActiveCycle,
                    GunCount = parameters.WorkpieceSlots.First(item => item.SlotId == slotId).GunCount,
                    PlcModeEnabled = plcModeEnabled,
                    GunAssignments = gunAssignments,
                    RequiredRivetingHoles = new HashSet<string>(gunAssignments?.Keys ?? Enumerable.Empty<string>(), StringComparer.OrdinalIgnoreCase)
                };
                BeginWorkpieceCycleLog(slotId, _workpieceCycles[slotId], cycleLogPrelude);
                if (plcModeEnabled) ConfigurePlcNearHoleGroups(_workpieceCycles[slotId], parameters, slotId);
                _onlineTipSequenceStates[slotId] = new OfflineTipSequenceState
                {
                    OrderedActions = parameters.SopActions
                        .Where(action => action != null && action.Enabled)
                        .Select(action => action.Clone())
                        .ToList(),
                    SequenceMachine = machine,
                    DualCameraMinimumStayMilliseconds =
                        parameters.ProductionConfig.DualCameraHoleMinimumStayMilliseconds,
                    NearHoleGroupModeEnabled = parameters.ProductionConfig.NearHoleGroupModeEnabled,
                    NearHoleGroupMaximumCenterDistancePixels =
                        parameters.ProductionConfig.NearHoleGroupMaximumCenterDistancePixels
                };
                foreach (var cameraId in parameters.Cameras
                             .Where(camera => camera != null
                                              && string.Equals(camera.WorkpieceSlotId, slotId, StringComparison.OrdinalIgnoreCase))
                             .Select(camera => camera.CameraId))
                {
                    _gunTipTracker.ResetCamera(cameraId);
                }
                foreach (var eventId in _pendingFusionResults
                             .Where(pair => string.Equals(pair.Value.WorkpieceSlotId, slotId, StringComparison.OrdinalIgnoreCase))
                             .Select(pair => pair.Key)
                             .ToList())
                {
                    _pendingFusionResults.Remove(eventId);
                }
            }

            if (restartingCycle)
            {
                AppendWorkpieceLog(slotId, string.Format("工件{0}收到新的PLC启动信号：上一周期已清空并重新开始，旧周期不发送整件结果。", slotId));
            }
            if (plcModeEnabled) WritePlcCycleStart(slotId);
            StartWorkpieceCameraRecordings(parameters, slotId, startTimestamp);
            ResetWorkpieceCycleCameraState(parameters, slotId, true);
            ResetWorkpieceSopUiThreadSafe(slotId);
            InitializeFixedCoordinateMapping(parameters, slotId);
            AppendWorkpieceLog(slotId, string.Format("工件{0}周期开始：{1}，SOP与工件定位已重置，周期内抽帧推理已启用。", slotId,
                plcModeEnabled ? (parameters.ProductionConfig.ForceResultValidationEnabled ? "PLC联合判定（视觉＋起止＋拉力）" : "PLC联合判定（视觉＋起止，拉力判定未启用）") : "仅视觉检测（不验证拉铆起止和拉力）"));
            return true;
        }

        /// <summary>仅PLC结束边沿消费并反馈本工件结果；异常提前终止的缓存结果不重复结算计数。</summary>
        private WorkpieceCycleResult RegisterPlcWorkpieceEndSignal(string workpieceSlotId, DateTime timestamp)
        {
            if (InvokeRequired)
            {
                return (WorkpieceCycleResult)Invoke(
                    new Func<WorkpieceCycleResult>(() => RegisterPlcWorkpieceEndSignal(workpieceSlotId, timestamp)));
            }
            var slotId = NormalizeWorkpieceSlotId(workpieceSlotId);
            lock (_sopSequenceSync)
                if (_workpieceCycles.TryGetValue(slotId, out var activeCycle) && !activeCycle.PlcModeEnabled)
                    return new WorkpieceCycleResult { Accepted = false, WorkpieceSlotId = slotId, IsVisualOnly = true,
                        Reason = "当前为视觉检测周期，不接收PLC结束判定。" };
            ClearWorkpieceDetectionOverlays(slotId);
            WorkpieceCycleResult result = null;
            lock (_sopSequenceSync)
            {
                if (_workpieceCycles.TryGetValue(slotId, out var cycle))
                {
                    if (cycle.IsActive || cycle.PendingPlcResult != null)
                        cycle.ActualPlcEndTimestamp ??= NormalizeUtcTimestamp(timestamp);
                    if (cycle.IsActive)
                    {
                        cycle.GunSignalStatisticsFrozen = true;
                        cycle.CycleLog?.SetEndSignal(NormalizeUtcTimestamp(timestamp));
                    }
                    if (cycle.IsActive && cycle.RivetingGate != null) ConsumePlcRivetingUpdates(cycle, DateTime.UtcNow);
                    if (!cycle.IsActive) result = cycle.PendingPlcResult;
                    else if (cycle.RivetingGate != null
                        && cycle.RivetingGate.GetPendingActions().Any(action => action.EndedAt != default))
                    {
                        if (!cycle.RequestedPlcEndTimestamp.HasValue)
                            AppendWorkpieceLog(slotId, "整件结束已收到，等待本次已结束动作的视觉/拉力证据结算。");
                        cycle.RequestedPlcEndTimestamp = cycle.RequestedPlcEndTimestamp ?? timestamp;
                        return new WorkpieceCycleResult { Accepted = false, WorkpieceSlotId = slotId,
                            Reason = "整件结束待证据，不提前发布OK/NG。" };
                    }
                    else
                    {
                        timestamp = cycle.RequestedPlcEndTimestamp ?? timestamp;
                        cycle.RequestedPlcEndTimestamp = null;
                    }
                }
            }
            WorkpieceCycleRuntimeState logCycle;
            lock (_sopSequenceSync)
            {
                _workpieceCycles.TryGetValue(slotId, out logCycle);
                if (logCycle != null && !logCycle.ArtifactsFinalized) logCycle.DeferCycleLogSeal = true;
            }
            try
            {
                if (result == null) result = RegisterWorkpieceEndSignal(slotId, timestamp);
                if (result.Accepted)
                {
                    var shouldPublish = true;
                    lock (_sopSequenceSync)
                    {
                        if (_workpieceCycles.TryGetValue(slotId, out var cycle))
                        {
                            cycle.PendingPlcResult = null;
                            // 立即NG只先发结果有效；真实工件结束仍需完成视觉就绪握手。
                            shouldPublish = !cycle.SequenceAlarmSuperseded;
                        }
                    }
                    if (shouldPublish && WritePlcCycleResult(result))
                        lock (_sopSequenceSync)
                            if (_workpieceCycles.TryGetValue(slotId, out var cycle) && cycle.SequenceAlarmResult != null)
                                cycle.SequenceAlarmPublished = true;
                    SavePlcProductionRecord(logCycle, result);
                    ShowWorkpieceWaitingUiThreadSafe(slotId);
                }
                return result;
            }
            finally
            {
                if (logCycle?.DeferCycleLogSeal == true)
                    SealWorkpieceCycleLog(logCycle, NormalizeUtcTimestamp(timestamp), result?.Reason ?? "工件结束收尾异常。");
            }
        }

        /// <summary>
        /// 结算整件周期并缓存结果；PLC反馈仅由专用结束信号入口触发。
        /// </summary>
        public WorkpieceCycleResult RegisterWorkpieceEndSignal(string workpieceSlotId, DateTime timestamp)
        {
            if (InvokeRequired)
            {
                return (WorkpieceCycleResult)Invoke(
                    new Func<WorkpieceCycleResult>(() => RegisterWorkpieceEndSignal(workpieceSlotId, timestamp)));
            }

            lock (_sopSequenceSync)
                if (_workpieceCycles.TryGetValue(NormalizeWorkpieceSlotId(workpieceSlotId), out var endingCycle) && endingCycle.IsActive)
                    endingCycle.CycleLog?.SetEndSignal(NormalizeUtcTimestamp(timestamp));
            var result = CompleteWorkpieceCycle(workpieceSlotId, timestamp, true);
            lock (_automaticCaptureSync)
            {
                _automaticCaptureStates.Remove(NormalizeWorkpieceSlotId(workpieceSlotId));
            }
            if (result.Accepted)
            {
                ShowWorkpieceWaitingUiThreadSafe(workpieceSlotId);
            }
            return result;
        }

        /// <summary>
        /// 结算工件周期，并按调用场景决定仅停止录像还是同时停止相机取流。
        /// </summary>
        private WorkpieceCycleResult CompleteWorkpieceCycle(
            string workpieceSlotId,
            DateTime timestamp,
            bool keepCameraStreaming)
        {

            var slotId = NormalizeWorkpieceSlotId(workpieceSlotId);
            WorkpieceCycleRuntimeState cycle;
            bool allHolesStayed;
            int totalHoleCount;
            string pendingHoleId;
            string sequenceErrorHoleIds;
            IReadOnlyList<string> unfinishedLogMessages;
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
                        StopWorkpieceCameraStreaming(rejectedParameters, slotId, WorkpieceCycleStatus.Invalid);
                    }
                    AppendWorkpieceLog(slotId, string.Format("工件{0}结束信号已忽略：{1}", slotId, rejected.Reason));
                    return rejected;
                }

                ClearWorkpieceDetectionOverlays(slotId);
                // 最后的视觉回执可能已在门控队列中，结算前必须原子消费，不能Clear丢失已完成证据。
                if (cycle.RivetingGate != null) ConsumePlcRivetingUpdates(cycle, DateTime.UtcNow);
                var machine = GetWorkpieceStateMachine(slotId);
                cycle.IsActive = false;
                cycle.RivetingGate?.Clear();
                allHolesStayed = machine.IsCompleted;
                totalHoleCount = machine.TotalHoleCount;
                var tentativeHoleIds = machine.GetTentativeHoleIds();
                var pendingHoleIds = machine.GetPendingHoleIds();
                cycle.SequenceErrorHoleIds.UnionWith(tentativeHoleIds);
                cycle.HasSequenceError = cycle.HasSequenceError || tentativeHoleIds.Count > 0;
                pendingHoleId = string.Join(",", machine.GetMissingHoleIds());
                sequenceErrorHoleIds = string.Join(",", cycle.SequenceErrorHoleIds);
                OfflineTipSequenceState tipState;
                _onlineTipSequenceStates.TryGetValue(slotId, out tipState);
                unfinishedLogMessages = cycle.RivetingGate != null
                    ? BuildUnfinishedPlcRivetingLogs(slotId, cycle)
                    : BuildUnfinishedSopHoleLogs(tipState, pendingHoleIds, tentativeHoleIds,
                        "工件" + slotId, cycle.HasValidVisibility, slotId);
                _onlineTipSequenceStates.Remove(slotId);
            }

            var endTimestamp = NormalizeUtcTimestamp(timestamp);
            var parameters = _runtimeContext == null ? new ProjectParameters() : _runtimeContext.CurrentProjectParameters.Clone();
            ProjectConfigurationNormalizer.Normalize(parameters);
            var result = _cycleEvaluationService.Evaluate(
                slotId,
                cycle.StartTimestamp,
                endTimestamp,
                allHolesStayed,
                cycle.HasValidVisibility,
                cycle.HasActionEvaluation,
                pendingHoleId,
                parameters.ProductionConfig.RequireSopSequenceCheck,
                cycle.HasSequenceError,
                sequenceErrorHoleIds);
            result.IsVisualOnly = !cycle.PlcModeEnabled;
            if (cycle.PlcModeEnabled) ApplyPlcRivetingCycleQuality(cycle, result);
            else result.Reason = "仅视觉检测：" + result.Reason + "（未验证PLC拉铆起止及拉力。）";
            ResetWorkpieceCycleCameraState(parameters, slotId, false);
            if (keepCameraStreaming)
            {
                StopWorkpieceCameraRecordings(parameters, slotId, result.Status);
            }
            else
            {
                StopWorkpieceCameraStreaming(parameters, slotId, result.Status);
            }
            ApplyWorkpieceCycleResultToUiThreadSafe(result);
            RecordWorkpieceCycleStatistics(result);
            lock (_sopSequenceSync)
            {
                cycle.PendingPlcResult = result;
            }
            foreach (var message in unfinishedLogMessages)
            {
                AppendWorkpieceLog(slotId, message);
            }
            AppendWorkpieceLog(slotId, string.Format("工件{0}周期结束：{1}，{2}", slotId, result.Status, result.Reason));
            SaveWorkpieceArtifacts(slotId, cycle, result, totalHoleCount);
            return result;
        }

        /// <summary>
        /// 将周期漏检统计写入程序目录下的独立文件夹；归档失败不影响主检测周期结算，也不写入检测日志。
        /// </summary>
        private void SaveMissingHoleCycleRecord(WorkpieceCycleResult result, int totalHoleCount, IReadOnlyList<string> recordingPaths, string projectName = null)
        {
            try
            {
                MissingHoleRecordService.AppendCycleRecord(
                    AppDomain.CurrentDomain.BaseDirectory,
                    projectName ?? _currentProjectName,
                    result,
                    totalHoleCount,
                    recordingPaths);
            }
            catch
            {
                // 漏检统计属于辅助归档，文件系统异常不能改变已完成的生产判定。
            }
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

        /// <summary>在线叠加只在本工件运行且尚未收到结束信号时显示；视觉补绑仍可继续处理。</summary>
        private bool CanShowWorkpieceOverlays(int cameraIndex)
        {
            var camera = FindConfiguredCamera(cameraIndex);
            lock (_sopSequenceSync)
                return camera != null && _workpieceCycles.TryGetValue(camera.WorkpieceSlotId, out var cycle)
                    && cycle.IsActive && !cycle.SuppressLiveOverlays;
        }

        /// <summary>在周期锁内发布本件目标框，拒绝结束后回执、上件帧及已停止的推理代次，避免清屏后回绘。</summary>
        private void UpdateWorkpieceDetectionOverlay(int cameraIndex, int generation,
            DecodedVideoFrameEventArgs frame, IReadOnlyList<YoloDetectionBox> detections)
        {
            if (frame == null) return;
            lock (_sopSequenceSync)
            {
                if (!_frameDetectionEnabled || generation != _detectionGeneration
                    || !CanShowWorkpieceOverlays(cameraIndex) || IsPreviousWorkpieceCycleFrame(cameraIndex, frame.Timestamp)) return;
                _multiCameraPreviews[cameraIndex].UpdateDetectionOverlay(detections, frame.Width, frame.Height);
                if (cameraIndex == 1) _camera1Preview.UpdateDetectionOverlay(detections, frame.Width, frame.Height);
                else if (cameraIndex == 2) _camera2Preview.UpdateDetectionOverlay(detections, frame.Width, frame.Height);
            }
        }

        /// <summary>立即清除所属相机的目标框、枪嘴十字及孔位轮廓；仅关闭显示，不清除待结算视觉证据。</summary>
        private void ClearWorkpieceDetectionOverlays(string workpieceSlotId)
        {
            var parameters = _runtimeContext?.CurrentProjectParameters;
            if (parameters == null) return;
            lock (_sopSequenceSync)
            {
                if (_workpieceCycles.TryGetValue(workpieceSlotId, out var cycle))
                {
                    CaptureWorkpieceEndSnapshots(workpieceSlotId, cycle);
                    cycle.SuppressLiveOverlays = true;
                }
                foreach (var camera in parameters.Cameras.Where(item => item != null
                    && string.Equals(item.WorkpieceSlotId, workpieceSlotId, StringComparison.OrdinalIgnoreCase)))
                {
                    var index = GetCameraIndex(camera.CameraId);
                    if (_multiCameraPreviews.TryGetValue(index, out var preview)) preview.ClearDetectionOverlay();
                    if (index == 1) _camera1Preview.ClearDetectionOverlay();
                    else if (index == 2) _camera2Preview.ClearDetectionOverlay();
                }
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

        /// <summary>按目标工件的启动时间拒绝旧周期帧，防止重启前已送出的AIDT结果污染新周期。</summary>
        private bool IsPreviousWorkpieceCycleFrame(int cameraIndex, DateTime timestamp)
        {
            var camera = FindConfiguredCamera(cameraIndex);
            if (camera == null)
            {
                return false;
            }
            lock (_sopSequenceSync)
            {
                return _workpieceCycles.TryGetValue(camera.WorkpieceSlotId ?? string.Empty, out var cycle)
                    && NormalizeUtcTimestamp(timestamp) < cycle.StartTimestamp;
            }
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
                ClearInvalidCoordinateMapping("CAM" + index, "周期切换，已清除上一周期孔位映射。");
                _multiCameraPreviews[index].ClearDetectionOverlay();
            }
        }

        /// <summary>
        /// 记录活动周期内至少一次有效画面，为整件结束时区分漏拉和证据不足提供依据。
        /// </summary>
        private void RecordWorkpieceVisibility(string workpieceSlotId, FrameVisibilityResult visibility, DateTime timestamp)
        {
            if (visibility == null || !visibility.IsValid)
            {
                return;
            }
            lock (_sopSequenceSync)
            {
                WorkpieceCycleRuntimeState cycle;
                if (_workpieceCycles.TryGetValue(workpieceSlotId ?? string.Empty, out cycle) && cycle.IsActive
                    && NormalizeUtcTimestamp(timestamp) >= cycle.StartTimestamp)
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
            AppendWorkpieceLog(workpiece.SlotId, string.Format("收到{0}开始信号，事件{1}已路由到工件{2}。", toolId, signal.EventId, workpiece.SlotId));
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
                AppendWorkpieceLog(startSignal.WorkpieceSlotId, string.Format("工件{0}事件{1}未推进SOP：{2}", startSignal.WorkpieceSlotId, startSignal.EventId,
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
            if (actionEvent == null || !actionEvent.HasPlcRivetingConfirmation)
                return new SopSequenceJudgeResult
                {
                    ResultType = Core.Detection.Models.SopSequenceResultType.InvalidAction,
                    ActualHoleId = actionEvent?.HoleId ?? string.Empty,
                    Message = "在线孔位缺少真实PLC起止及本次拉力OK，拒绝完成。"
                };
            SopSequenceJudgeResult result;
            int sequenceVersion;
            lock (_sopSequenceSync)
            {
                WorkpieceCycleRuntimeState cycle;
                if (!_workpieceCycles.TryGetValue(workpieceSlotId ?? string.Empty, out cycle) || !cycle.IsActive)
                {
                    throw new InvalidOperationException(string.Format("工件{0}当前没有活动周期，拉铆动作已拒绝。", workpieceSlotId));
                }
                if (!cycle.RivetingActions.TryGetValue(actionEvent.ActionId, out var confirmed)
                    || confirmed.Status != PlcRivetingActionStatus.Ok
                    || confirmed.ForceResultValidationEnabled != cycle.ForceResultValidationEnabled
                    || actionEvent.ForceResultValidationEnabled != cycle.ForceResultValidationEnabled
                    || (cycle.ForceResultValidationEnabled && confirmed.ForceResultCode != 1)
                    || confirmed.GunNumber != actionEvent.GunNumber
                    || !string.Equals(confirmed.HoleId, actionEvent.HoleId, StringComparison.OrdinalIgnoreCase)
                    || confirmed.StartedAt != actionEvent.GunStartTime || confirmed.EndedAt != actionEvent.GunStopTime)
                    return new SopSequenceJudgeResult
                    {
                        ResultType = Core.Detection.Models.SopSequenceResultType.InvalidAction,
                        ActualHoleId = actionEvent.HoleId ?? string.Empty,
                        Message = "未找到本周期同枪同次的PLC合格记录，拒绝完成。"
                    };
                cycle.HasActionEvaluation = true;
                var machine = GetWorkpieceStateMachine(workpieceSlotId);
                result = machine.ProcessAction(actionEvent);
                if (result.IsTentative || result.ResultType == Core.Detection.Models.SopSequenceResultType.WrongSequence)
                    LatchPlcSequenceAlarm(cycle, workpieceSlotId, result.ActualHoleId, result.ExpectedHoleId, actionEvent.GunStopTime);
                if (result.IsNg && result.ActionAccepted && !string.IsNullOrWhiteSpace(result.ActualHoleId))
                {
                    cycle.HasSequenceError = true;
                    cycle.SequenceErrorHoleIds.Add(result.ActualHoleId);
                    cycle.DiagnosticSequenceReasons[result.ActualHoleId] = $"顺序错误：应先执行{result.ExpectedHoleId}，实际执行{result.ActualHoleId}。";
                }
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
                var requireSequenceCheck = _runtimeContext?.CurrentProjectParameters?.ProductionConfig?.RequireSopSequenceCheck ?? true;
                machine = new SopSequenceStateMachine(Enumerable.Empty<SopActionItem>(), requireSequenceCheck);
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

            // 旧周期或重拉前的异步OK回调不能覆盖当前孔位的NG/进行中状态。
            if (result.ActionEvent?.HasPlcRivetingConfirmation == true)
            {
                lock (_sopSequenceSync)
                    if (!_workpieceCycles.TryGetValue(workpieceSlotId, out var cycle) || !cycle.IsActive
                        || !cycle.HoleRivetingResults.TryGetValue(result.ActualHoleId, out var latest)
                        || latest.Status != PlcRivetingActionStatus.Ok
                        || latest.StartedAt != result.ActionEvent.GunStartTime) return;
            }
            var statusColumn = string.Equals(workpieceSlotId, "B", StringComparison.OrdinalIgnoreCase) ? 5 : 4;
            if (result.IsTentative)
            {
                var tentativeItem = FindSopSequenceItem(result.ActualStepNo, result.ActualHoleId);
                if (tentativeItem != null && tentativeItem.Cells.Count > statusColumn)
                {
                    tentativeItem.Cells[3].Value = FormatActionDuration(result.ActionEvent);
                    tentativeItem.Cells[statusColumn].Value = "顺序待定";
                    ApplySopStatusTextColor(tentativeItem, statusColumn, Color.Gold);
                }
                HighlightCurrentWorkpieceSteps();
                return;
            }
            foreach (var skippedHoleId in result.SkippedHoleIds)
            {
                var skippedItem = FindSopSequenceItem(0, skippedHoleId);
                if (skippedItem != null && skippedItem.Cells.Count > statusColumn
                    && !IsStayedSopStatus(GetSopCellText(skippedItem, statusColumn)))
                {
                    skippedItem.Cells[statusColumn].Value = "待补检";
                    skippedItem.Cells[statusColumn].Style.ForeColor = Color.Gold;
                }
            }

            if (result.ActionAccepted)
            {
                var stayedItem = FindSopSequenceItem(result.ActualStepNo, result.ActualHoleId);
                if (stayedItem != null && stayedItem.Cells.Count > statusColumn)
                {
                    var isSequenceEarly = result.IsNg;
                    stayedItem.Cells[3].Value = FormatActionDuration(result.ActionEvent);
                    stayedItem.Cells[statusColumn].Value = isSequenceEarly
                        ? "已完成-顺序提前"
                        : result.IsSupplementalStay ? "已完成-补检" : "已完成";
                    ApplySopStatusTextColor(
                        stayedItem,
                        statusColumn,
                        isSequenceEarly ? Color.Gold : Color.LimeGreen);
                }
            }
            if (result.IsNg)
            {
                    AppendWorkpieceDiagnosticLog(workpieceSlotId, string.Format("工件{0}：{1}", workpieceSlotId, result.Message));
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

            lbl_Conclusion.Text = _workpieceCycles.TryGetValue(workpieceSlotId, out var displayingCycle) && !displayingCycle.PlcModeEnabled
                ? "视觉检测中…（不含拉力验证）" : "检测中…";
            lbl_Conclusion.ForeColor = Color.FromArgb(92, 199, 214);
            var columnIndex = string.Equals(workpieceSlotId, "B", StringComparison.OrdinalIgnoreCase) ? 5 : 4;
            foreach (DataGridViewRow item in dgvWorkpieceA.Rows)
            {
                if (!(item.Tag is SopActionItem action)) continue;
                while (item.Cells.Count <= columnIndex)
                {
                    item.Cells.Add(new DataGridViewTextBoxCell { Value = "-" });
                }
                item.Cells[3].Value = "-";
                item.Cells[columnIndex].Value = GetInitialSopStatus(action);
                item.Cells[0].Style.BackColor = dgvWorkpieceA.BackgroundColor;
                item.Cells[0].Style.ForeColor = dgvWorkpieceA.ForeColor;
                foreach (DataGridViewCell subItem in item.Cells)
                {
                    // 另一工件的结果及颜色保留到它自己的下一周期。
                    if (subItem == item.Cells[columnIndex == 4 ? 5 : 4]) continue;
                    subItem.Style.BackColor = dgvWorkpieceA.BackgroundColor;
                    subItem.Style.ForeColor = dgvWorkpieceA.ForeColor;
                }
            }
            _preserveOfflineClosedLoopResult = false; // 新在线工件开始后切回当前周期诊断。
            tabControl1.SelectedTab = workpieceSlotId == "B" ? tabPageWorkpieceB : tabPage1;
            RefreshHoleDiagnostics();
            HighlightCurrentWorkpieceSteps();

            UpdateMultiCameraStatusText();
        }

        /// <summary>工件结算并离场后保留诊断及完成状态，便于查看到下一件开始。</summary>
        private void ShowWorkpieceWaitingUiThreadSafe(string workpieceSlotId)
        {
            // 结束后保留各孔结果；只有下一次有效开始才重置对应工件状态。
            RefreshHoleDiagnostics();
        }

        /// <summary>按孔位联合证据区分未确认、拉力NG与错序，生成结束后保留在主界面的整件结论。</summary>
        private static string BuildWorkpieceConclusion(WorkpieceCycleResult result, WorkpieceCycleRuntimeState cycle)
        {
            if (result.IsVisualOnly)
                return "视觉 " + (result.Status == WorkpieceCycleStatus.Ok ? "OK（仅视觉，不含拉力验证）"
                    : result.Status == WorkpieceCycleStatus.Ng ? "NG：" + result.Reason : "异常：" + result.Reason);
            if (result.Status == WorkpieceCycleStatus.Ok) return "OK";
            if (result.Status == WorkpieceCycleStatus.Invalid) return "异常：" + result.Reason;
            var missing = new List<string>();
            var forceNg = new List<string>();
            var incomplete = new List<string>();
            var sequence = SplitConclusionHoleIds(result.SequenceErrorHoleIds);
            foreach (var hole in SplitConclusionHoleIds(result.PendingHoleId))
            {
                if (cycle == null || !cycle.HoleRivetingResults.TryGetValue(hole, out var action)) missing.Add(hole);
                else if (action.Status == PlcRivetingActionStatus.Ng) forceNg.Add(hole);
                else if (action.Status != PlcRivetingActionStatus.Ok || !sequence.Contains(hole, StringComparer.OrdinalIgnoreCase)) incomplete.Add(hole);
            }
            var reasons = new List<string>();
            if (missing.Count > 0) reasons.Add("漏检/未确认孔位：" + string.Join("、", missing));
            if (forceNg.Count > 0) reasons.Add("拉力NG：" + string.Join("、", forceNg));
            if (incomplete.Count > 0) reasons.Add("未完成联合判定：" + string.Join("、", incomplete));
            if (sequence.Length > 0) reasons.Add("顺序错误：" + string.Join("、", sequence));
            return "NG：" + (reasons.Count > 0 ? string.Join("；", reasons) : result.Reason ?? "未满足工件合格条件");
        }

        /// <summary>统一拆分、去重并排序结论孔号，兼容既有中英文分隔符，避免重复展示。</summary>
        private static string[] SplitConclusionHoleIds(string holeIds)
        {
            return (holeIds ?? string.Empty).Split(new[] { ',', '，', '、' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(hole => hole.Trim()).Where(hole => hole.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(hole => hole, StringComparer.OrdinalIgnoreCase).ToArray();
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

            if (!result.Accepted) return;
            lock (_sopSequenceSync)
            {
                // 旧结算UI回调不能覆盖已经开始的下一件结论。
                if (_workpieceCycles.Values.Any(item => item.IsActive && item.StartTimestamp > result.StartTimestamp)) return;
                _workpieceCycles.TryGetValue(result.WorkpieceSlotId ?? string.Empty, out var cycle);
                lbl_Conclusion.Text = BuildWorkpieceConclusion(result, cycle?.StartTimestamp == result.StartTimestamp ? cycle : null);
                lbl_Conclusion.ForeColor = result.Status == WorkpieceCycleStatus.Ok ? Color.LimeGreen
                    : result.Status == WorkpieceCycleStatus.Ng ? Color.Red : Color.Goldenrod;
            }
            var columnIndex = string.Equals(result.WorkpieceSlotId, "B", StringComparison.OrdinalIgnoreCase) ? 5 : 4;
            var unfinishedText = result.Status == WorkpieceCycleStatus.Invalid ? "检测异常" : "未完成";
            var missingHoleIds = new HashSet<string>(
                (result.PendingHoleId ?? string.Empty)
                .Split(new[] { ',', '，', '、' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(id => id.Trim()),
                StringComparer.OrdinalIgnoreCase);
            var sequenceErrorHoleIds = new HashSet<string>(
                (result.SequenceErrorHoleIds ?? string.Empty)
                .Split(new[] { ',', '，', '、' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(id => id.Trim()),
                StringComparer.OrdinalIgnoreCase);
            foreach (DataGridViewRow item in dgvWorkpieceA.Rows)
            {
                var action = item.Tag as SopActionItem;
                if (item.Cells.Count <= columnIndex || IsStayedSopStatus(GetSopCellText(item, columnIndex)))
                {
                    continue;
                }
                if (action == null || !action.Enabled || !HasObservationForWorkpiece(action, result.WorkpieceSlotId))
                {
                    continue;
                }
                if (sequenceErrorHoleIds.Contains(action.HoleId))
                {
                    item.Cells[columnIndex].Value = "顺序错误";
                    ApplySopStatusTextColor(item, columnIndex, Color.Gold);
                }
                else
                {
                    item.Cells[columnIndex].Value = result.Status == WorkpieceCycleStatus.Ok
                        ? "已完成"
                        : missingHoleIds.Count == 0 || missingHoleIds.Contains(action.HoleId)
                            ? unfinishedText
                            : GetSopCellText(item, columnIndex);
                    ApplySopStatusTextColor(
                        item,
                        columnIndex,
                        result.Status == WorkpieceCycleStatus.Ok ? Color.LimeGreen : Color.Red);
                }
            }
            RefreshHoleDiagnostics();
            UpdateMultiCameraStatusText();
            RefreshAllSopHoleOverlays();
        }

        /// <summary>
        /// 在UI线程保留会话调试明细；主界面生产计数由SQLite保存成功后刷新。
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
        /// 从SQLite刷新当前项目自然日完工数量，调试内存统计不影响生产计数。
        /// </summary>
        private void RefreshCurrentProjectStatistics()
        {
            RefreshDailyProductionStatistics(DateTime.Now);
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
                    && machineA.RequireSequenceCheck
                    ? new HashSet<int>(machineA.CurrentSteps.Select(step => step.StepNo))
                    : new HashSet<int>();
                currentB = _workpieceStateMachines.TryGetValue("B", out machineB)
                    && machineB.RequireSequenceCheck
                    ? new HashSet<int>(machineB.CurrentSteps.Select(step => step.StepNo))
                    : new HashSet<int>();
                activeA = _workpieceCycles.TryGetValue("A", out cycleA) && cycleA.IsActive;
                activeB = _workpieceCycles.TryGetValue("B", out cycleB) && cycleB.IsActive;
            }

            foreach (DataGridViewRow item in dgvWorkpieceA.Rows)
            {
                var action = item.Tag as SopActionItem;
                if (action == null)
                {
                    continue;
                }

                while (item.Cells.Count < 6)
                {
                    item.Cells.Add(new DataGridViewTextBoxCell { Value = "-" });
                }
                UpdateWorkpieceStepCell(item, 4, action, currentA, "A", activeA);
                UpdateWorkpieceStepCell(item, 5, action, currentB, "B", activeB);
            }
            RefreshAllSopHoleOverlays();
        }

        /// <summary>
        /// 更新一个工件状态单元格，不覆盖已经完成的步骤。
        /// </summary>
        private static void UpdateWorkpieceStepCell(
            DataGridViewRow item,
            int columnIndex,
            SopActionItem action,
            ISet<int> currentStepNumbers,
            string slotId,
            bool cycleActive)
        {
            if (IsStayedSopStatus(GetSopCellText(item, columnIndex))
                || IsTentativeSopStatus(GetSopCellText(item, columnIndex))
                || string.Equals(GetSopCellText(item, columnIndex), "待补检", StringComparison.Ordinal))
            {
                return;
            }

            if (!action.Enabled)
            {
                item.Cells[columnIndex].Value = "已停用";
            }
            else if (!HasObservationForWorkpiece(action, slotId))
            {
                item.Cells[columnIndex].Value = "ROI未配置";
            }
            else if (!cycleActive)
            {
                item.Cells[columnIndex].Value = "等待开始";
            }
            else
            {
                item.Cells[columnIndex].Value = currentStepNumbers.Contains(action.StepNo) ? "当前步骤" : "待检测";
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

            if (string.Equals(slotId, "A", StringComparison.OrdinalIgnoreCase)
                && action.Roi != null
                && action.Roi.IsConfigured)
            {
                return true;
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
                AppendDiagnosticLog(string.Format("相机1 AIDT返回目标：{0} 个。", personCount));
            }
            else if (cameraIndex == 2 && personCount != _lastCamera2PersonCount)
            {
                _lastCamera2PersonCount = personCount;
                AppendDiagnosticLog(string.Format("相机2 AIDT返回目标：{0} 个。", personCount));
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
            // 服务事件可能由后台发布，所有界面和表格变更统一交给UI线程。
            if (IsDisposed || Disposing) return;
            if (IsHandleCreated && InvokeRequired)
            {
                var snapshot = context?.Clone();
                BeginInvoke(new Action(() => ApplyRuntimeContext(snapshot, writeLog)));
                return;
            }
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
            var sopDefinitionChanged = RefreshSopSequenceIfNeeded(_runtimeContext.CurrentProjectParameters, projectChanged);
            if (projectChanged || sopDefinitionChanged || _workpieceStateMachines.Count == 0)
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
        /// 应用PLC配置；仅在配置实际变化时重启PLC轮询。
        /// </summary>
        private void ApplyRuntimeIntegrationSettings(ProjectParameters parameters)
        {
            var safeParameters = parameters ?? new ProjectParameters();
            var nextPlc1Variables = safeParameters.PlcVariables == null
                ? new PlcVariables()
                : safeParameters.PlcVariables.Clone();
            var nextPlc2Variables = safeParameters.Plc2Variables == null
                ? new PlcVariables()
                : safeParameters.Plc2Variables.Clone();
            _onlineDetectionSampleIntervalMilliseconds = safeParameters.ProductionConfig.DetectionSampleIntervalMilliseconds;
            var nextKey = BuildRuntimeIntegrationKey(nextPlc1Variables, nextPlc2Variables);
            var changed = !string.Equals(_runtimeIntegrationKey, nextKey, StringComparison.Ordinal);
            if (changed) StopPlcCommunication(); // 先向旧地址下线，再替换参数。
            _plc1Runtime.Variables = nextPlc1Variables;
            _plc2Runtime.Variables = nextPlc2Variables;
            _runtimeIntegrationKey = nextKey;
            UpdatePlcConnectionStatus(_plc1Runtime);
            UpdatePlcConnectionStatus(_plc2Runtime);

            if (!_mainFormShown || !changed)
            {
                return;
            }

            InitializePlcCommunication();
        }

        /// <summary>
        /// 生成PLC参数指纹，用于避免普通界面状态刷新触发重复重连。
        /// </summary>
        private static string BuildRuntimeIntegrationKey(
            PlcVariables plc1Variables,
            PlcVariables plc2Variables)
        {
            var plc1 = plc1Variables ?? new PlcVariables();
            var plc2 = plc2Variables ?? new PlcVariables();
            return string.Join("|",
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
                plc1.Gun3RivetIndexAddress ?? string.Empty,
                plc1.Gun3StateAddress ?? string.Empty,
                plc1.GunRivetResultAddress ?? string.Empty,
                plc1.Gun2RivetResultAddress ?? string.Empty,
                plc1.Gun3RivetResultAddress ?? string.Empty,
                plc1.CycleResultCodeAddress ?? string.Empty,
                plc1.ResultValidAddress ?? string.Empty,
                plc1.VisionReadyAddress ?? string.Empty,
                plc1.HeartbeatAddress ?? string.Empty,
                plc1.SoftwareOnlineAddress ?? string.Empty,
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
                plc2.Gun3RivetIndexAddress ?? string.Empty,
                plc2.Gun3StateAddress ?? string.Empty,
                plc2.GunRivetResultAddress ?? string.Empty,
                plc2.Gun2RivetResultAddress ?? string.Empty,
                plc2.Gun3RivetResultAddress ?? string.Empty,
                plc2.CycleResultCodeAddress ?? string.Empty,
                plc2.ResultValidAddress ?? string.Empty,
                plc2.VisionReadyAddress ?? string.Empty,
                plc2.HeartbeatAddress ?? string.Empty,
                plc2.SoftwareOnlineAddress ?? string.Empty);
        }

        /// <summary>
        /// 接收一次已完成的拉铆动作，交由当前项目的SOP顺序状态机判定并同步刷新行为列表。
        /// </summary>
        public SopSequenceJudgeResult ProcessCompletedRivetingAction(RivetingActionEvent actionEvent)
        {
            if (!_offlineVideoTestRunning)
            {
                lock (_sopSequenceSync)
                {
                    var active = _workpieceCycles.FirstOrDefault(pair => pair.Value.IsActive);
                    if (active.Value != null) return ProcessCompletedRivetingAction(active.Key, actionEvent);
                }
                return new SopSequenceJudgeResult
                {
                    ResultType = Core.Detection.Models.SopSequenceResultType.InvalidAction,
                    Message = "没有活动工位及PLC联合证据；此入口仅保留离线视觉调试。"
                };
            }
            SopSequenceJudgeResult result;
            int sequenceVersion;
            lock (_sopSequenceSync)
            {
                if (_sopSequenceStateMachine == null)
                {
                    var requireSequenceCheck = _runtimeContext?.CurrentProjectParameters?.ProductionConfig?.RequireSopSequenceCheck ?? true;
                    _sopSequenceStateMachine = new SopSequenceStateMachine(
                        Enumerable.Empty<SopActionItem>(),
                        requireSequenceCheck);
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
        private bool RefreshSopSequenceIfNeeded(ProjectParameters parameters, bool projectChanged)
        {
            var safeParameters = parameters ?? new ProjectParameters();
            var requireSequenceCheck = safeParameters.ProductionConfig?.RequireSopSequenceCheck ?? true;
            var definitionKey = (requireSequenceCheck ? "SEQUENCE|" : "COMPLETENESS|")
                                + BuildSopDefinitionKey(safeParameters.SopActions)
                                + "|GUNS:" + string.Join(";", safeParameters.WorkpieceSlots.Where(item => item != null)
                                    .Select(item => item.SlotId + ":" + item.GunCount));
            var definitionChanged = !string.Equals(_sopDefinitionKey, definitionKey, StringComparison.Ordinal);
            var sequenceProjectChanged = projectChanged
                                         || !string.Equals(
                                             _sopSequenceProjectName,
                                             _currentProjectName,
                                             StringComparison.OrdinalIgnoreCase);
            if (!sequenceProjectChanged && !definitionChanged)
            {
                return false;
            }

            var actions = safeParameters.SopActions ?? new List<SopActionItem>();
            lock (_sopSequenceSync)
            {
                _sopSequenceStateMachine = new SopSequenceStateMachine(actions, requireSequenceCheck);
                _sopSequenceStateMachine.Reset();
                _sopSequenceProjectName = _currentProjectName ?? string.Empty;
                _sopDefinitionKey = definitionKey;
                _sopSequenceVersion++;
            }

            PopulateSopSequenceList(actions);
            return true;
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
                               item.GunNumberA,
                               item.GunNumberB,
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
        /// 按孔号复用SOP行并恢复初始内容，仅对配置增删或排序变化调整行结构。
        /// </summary>
        private void PopulateSopSequenceList(IEnumerable<SopActionItem> actions)
        {
            // 先完成配置枚举与克隆，避免配置读取失败后表格只剩半成品。
            var orderedActions = (actions ?? Enumerable.Empty<SopActionItem>())
                .Where(item => item != null)
                .OrderBy(ResolveAidtPhysicalSequence)
                .ThenBy(item => item.StepNo)
                .Select(item => item.Clone()).ToList();
            var availableRows = dgvWorkpieceA.Rows.Cast<DataGridViewRow>()
                .Where(item => item.Tag is SopActionItem).ToList();
            var desiredRows = new List<DataGridViewRow>();
            foreach (var action in orderedActions)
            {
                var row = availableRows.FirstOrDefault(item =>
                    string.Equals(((SopActionItem)item.Tag).HoleId, action.HoleId, StringComparison.OrdinalIgnoreCase));
                if (row != null) availableRows.Remove(row);
                else row = CreateSopGridRow(dgvWorkpieceA);
                desiredRows.Add(row);
            }
            var view = BeginDiagnosticGridUpdate(dgvWorkpieceA);
            try
            {
                foreach (var obsoleteRow in availableRows) dgvWorkpieceA.Rows.Remove(obsoleteRow);
                var rowOffset = dgvWorkpieceA.Rows.Count - (desiredRows.Count(row => row.DataGridView == dgvWorkpieceA));
                for (var index = 0; index < orderedActions.Count; index++)
                {
                    var action = orderedActions[index];
                    var roi = action.Roi ?? new HoleRoiDefinition();
                    var item = desiredRows[index];
                    item.Tag = action;
                    EnsureDiagnosticCells(item);
                    item.Cells[0].Value = (_offlineVideoTestRunning || _offlineDualVideoMode || _preserveOfflineClosedLoopResult)
                        ? ResolveAidtPhysicalSequence(action).ToString() : action.HoleId;
                    item.Cells[1].Value = string.IsNullOrWhiteSpace(roi.HoleId) ? "-" : roi.HoleId;
                    item.Cells[2].Value = "通路" + (action.LaneId >= 1 && action.LaneId <= 3 ? action.LaneId : 1);
                    item.Cells[3].Value = "-";
                    item.Cells[4].Value = GetInitialSopStatus(action);
                    item.Cells[5].Value = GetInitialSopStatus(action);
                    SetSopGridTooltip(item, string.Empty);
                    foreach (DataGridViewCell cell in item.Cells)
                    {
                        cell.Style.BackColor = dgvWorkpieceA.BackgroundColor;
                        cell.Style.ForeColor = dgvWorkpieceA.ForeColor;
                    }
                    for (var cellIndex = 6; cellIndex < 12; cellIndex++) item.Cells[cellIndex].Value = "—";

                    if (!action.Enabled)
                    {
                        item.Cells[0].Style.ForeColor = Color.Gray;
                    }
                    else if (!HasAnyConfiguredObservation(action))
                    {
                        item.Cells[0].Style.ForeColor = Color.Goldenrod;
                    }

                    var targetIndex = rowOffset + index;
                    if (item.DataGridView != dgvWorkpieceA || item.Index != targetIndex)
                    {
                        if (item.DataGridView == dgvWorkpieceA) dgvWorkpieceA.Rows.Remove(item);
                        dgvWorkpieceA.Rows.Insert(targetIndex, item);
                    }
                }

                HighlightCurrentSopStep();
            }
            finally
            {
                EndDiagnosticGridUpdate(dgvWorkpieceA, view);
            }
            RefreshHoleDiagnostics();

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
        /// 将有效停留、顺序提前及待补检状态写入列表，并突出显示下一顺序孔位。
        /// </summary>
        private void ApplySopSequenceResultToUi(SopSequenceJudgeResult result, int sequenceVersion)
        {
            if (result == null || sequenceVersion != _sopSequenceVersion)
            {
                return;
            }

            if (result.IsTentative)
            {
                var tentativeItem = FindSopSequenceItem(result.ActualStepNo, result.ActualHoleId);
                if (tentativeItem != null)
                {
                    tentativeItem.Cells[3].Value = FormatActionDuration(result.ActionEvent);
                    tentativeItem.Cells[4].Value = "顺序待定";
                    ApplySopStatusTextColor(tentativeItem, 4, Color.Gold);
                }
                HighlightCurrentSopStep();
                return;
            }

            foreach (var skippedHoleId in result.SkippedHoleIds)
            {
                var skippedItem = FindSopSequenceItem(0, skippedHoleId);
                if (skippedItem != null && !IsStayedSopStatus(GetSopCellText(skippedItem, 4)))
                {
                    skippedItem.Cells[4].Value = "待补检";
                    skippedItem.Cells[4].Style.ForeColor = Color.Gold;
                }
            }

            if (result.ActionAccepted)
            {
                var stayedItem = FindSopSequenceItem(result.ActualStepNo, result.ActualHoleId);
                if (stayedItem != null)
                {
                    var isSequenceEarly = result.IsNg;
                    stayedItem.Cells[3].Value = FormatActionDuration(result.ActionEvent);
                    stayedItem.Cells[4].Value = isSequenceEarly
                        ? "已完成-顺序提前"
                        : result.IsSupplementalStay ? "已完成-补检" : "已完成";
                    ApplySopStatusTextColor(
                        stayedItem,
                        4,
                        isSequenceEarly ? Color.Gold : Color.LimeGreen);
                }
            }

            HighlightCurrentSopStep();
        }

        /// <summary>只修改指定工件状态单元格的字体颜色，保持表格原有背景不变。</summary>
        private static void ApplySopStatusTextColor(
            DataGridViewRow item,
            int statusColumn,
            Color foregroundColor)
        {
            if (item == null || statusColumn < 0 || item.Cells.Count <= statusColumn)
            {
                return;
            }

            item.Cells[statusColumn].Style.ForeColor = foregroundColor;
        }

        /// <summary>
        /// 按步骤号优先、孔位编号兜底查找与状态机结果对应的SOP列表行。
        /// </summary>
        private DataGridViewRow FindSopSequenceItem(int stepNo, string holeId)
        {
            foreach (DataGridViewRow item in dgvWorkpieceA.Rows)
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
            if (actionEvent == null)
            {
                return "-";
            }
            if (actionEvent.HoldMilliseconds > 0)
            {
                return string.Format("{0:0.000} s", actionEvent.HoldMilliseconds / 1000D);
            }
            if (actionEvent.StartTime == DateTime.MinValue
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
                    || !_sopSequenceStateMachine.RequireSequenceCheck
                    ? new HashSet<int>()
                    : new HashSet<int>(_sopSequenceStateMachine.CurrentSteps.Select(step => step.StepNo));
            }

            foreach (DataGridViewRow item in dgvWorkpieceA.Rows)
            {
                var action = item.Tag as SopActionItem;
                if (action == null
                    || item.Cells.Count < 5
                    || IsStayedSopStatus(GetSopCellText(item, 4))
                    || IsTentativeSopStatus(GetSopCellText(item, 4))
                    || string.Equals(GetSopCellText(item, 4), "待补检", StringComparison.Ordinal))
                {
                    continue;
                }

                item.Cells[0].Style.BackColor = dgvWorkpieceA.BackgroundColor;
                if (!action.Enabled)
                {
                    item.Cells[0].Style.ForeColor = Color.Gray;
                    item.Cells[4].Value = "已停用";
                }
                else if (!HasAnyConfiguredObservation(action))
                {
                    item.Cells[0].Style.ForeColor = Color.Goldenrod;
                    item.Cells[4].Value = "ROI未配置";
                }
                else if (currentStepNumbers.Contains(action.StepNo))
                {
                    item.Cells[0].Style.ForeColor = Color.LightSkyBlue;
                    item.Cells[0].Style.BackColor = Color.FromArgb(24, 50, 66);
                    item.Cells[4].Value = "当前步骤";
                }
                else
                {
                    item.Cells[0].Style.ForeColor = dgvWorkpieceA.ForeColor;
                    item.Cells[4].Value = "待检测";
                }
            }
            RefreshAllSopHoleOverlays();
        }

        private void ApplyProjectParametersToUi(ProjectParameters parameters)
        {
            var safeParameters = parameters ?? new ProjectParameters();
            lbl_ActionName.Text = BuildActionSummary(safeParameters);
            UpdateAidtPackageVersion(safeParameters.ProductionConfig?.AidtRuntimePackageDirectory);
        }

        /// <summary>显示配置包版本及路径提示，不将其当作已验证的在线服务版本。</summary>
        private void UpdateAidtPackageVersion(string packageDirectory)
        {
            Ts_AidtVersion.Text = "AIDT包版本：" + ReadAidtPackageVersion(packageDirectory);
            Ts_AidtVersion.ToolTipText = "来源：配置的AIDT运行包（非在线服务版本核验）" + Environment.NewLine + packageDirectory;
        }

        /// <summary>优先读取清单version_id/release_id并提取r版本号；缺少有效清单时读取唯一的r数字标记文件。</summary>
        internal static string ReadAidtPackageVersion(string packageDirectory)
        {
            if (string.IsNullOrWhiteSpace(packageDirectory))
            {
                return "未配置";
            }
            try
            {
                if (!Directory.Exists(packageDirectory))
                {
                    return "目录不存在";
                }
                var manifestPath = Path.Combine(packageDirectory, "PACKAGE_MANIFEST.json");
                if (File.Exists(manifestPath))
                {
                    try
                    {
                        var manifest = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(manifestPath));
                        var version = (string)manifest["version_id"];
                        if (string.IsNullOrWhiteSpace(version))
                        {
                            version = (string)manifest["release_id"];
                        }
                        if (!string.IsNullOrWhiteSpace(version))
                        {
                            var match = System.Text.RegularExpressions.Regex.Match(version, @"(?:^|[-_])(r\d+)(?=$|[-_])", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                            return match.Success ? match.Groups[1].Value.ToLowerInvariant() : version.Trim();
                        }
                    }
                    catch (Newtonsoft.Json.JsonException)
                    {
                        // 清单格式无效时，仍可使用包根目录的版本标记文件。
                    }
                }
                var markers = Directory.EnumerateFiles(packageDirectory, "r*", SearchOption.TopDirectoryOnly)
                    .Select(Path.GetFileName)
                    .Where(name => System.Text.RegularExpressions.Regex.IsMatch(name, @"^r\d+$", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .Take(2)
                    .ToArray();
                return markers.Length == 1 ? markers[0].ToLowerInvariant() : markers.Length > 1 ? "多个版本标记" : "未识别";
            }
            catch (Exception)
            {
                return "读取失败";
            }
        }

        private void ApplyRuntimeStateToUi(AppRuntimeContext context)
        {
            var detectionState = context.CurrentDetectionState ?? new DetectionRuntimeState();

            UpdateDetectionMenuState(detectionState.IsRunning);
            UpdateMediaButtonState();
            lbl_ActionName.Text = BuildActionSummary(context.CurrentProjectParameters);

            // 状态栏以实际相机通道为准，避免参数快照中的连接标志覆盖实时预览状态。
            if (_multiCameraConnected.Values.Any(value => value))
            {
                UpdateMultiCameraStatusText();
            }
            else
            {
                Ts_Camera.Text = "相机未连接";
                Ts_Camera.BackColor = Color.Red;
                Ts_Camera.ForeColor = ResolveReadableStatusTextColor(Ts_Camera.BackColor);
            }

            if (_dailyStatisticsDate != DateTime.Today || _dailyStatisticsProject != (_currentProjectName ?? string.Empty))
                RefreshCurrentProjectStatistics();
            else
                ApplyDailyProductionCounts();
        }

        private string BuildActionSummary(ProjectParameters parameters)
        {
            var actions = (parameters ?? new ProjectParameters()).SopActions ?? new List<SopActionItem>();
            if (actions.Count == 0)
            {
                return "未配置SOP";
            }

            var lane1Count = actions.Count(item => item != null && item.Enabled && item.LaneId != 2 && item.LaneId != 3);
            var lane2Count = actions.Count(item => item != null && item.Enabled && item.LaneId == 2);
            var lane3Count = actions.Count(item => item != null && item.Enabled && item.LaneId == 3);
            var requireSequenceCheck = parameters?.ProductionConfig?.RequireSopSequenceCheck ?? true;
            return string.Format("通路1：{0}孔 + 通路2：{1}孔 + 通路3：{2}孔 = 总孔数：{3} | 判定：{4}",
                lane1Count,
                lane2Count,
                lane3Count,
                lane1Count + lane2Count + lane3Count,
                requireSequenceCheck ? "校验顺序" : "只检完整性");
        }

        private string ResolveCurrentActionName()
        {
            var parameters = _runtimeContext == null ? new ProjectParameters() : _runtimeContext.CurrentProjectParameters;
            var action = parameters.SopActions.FirstOrDefault(item => item.Enabled) ?? parameters.SopActions.FirstOrDefault();
            return action == null ? "未配置SOP" : action.ActionName;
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
