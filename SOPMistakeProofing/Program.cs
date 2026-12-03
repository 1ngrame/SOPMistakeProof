using SOPMistakeProofing.Common.Models;
using SOPMistakeProofing.Common.Services;
using SOPMistakeProofing.Core.Camera.Models;
using SOPMistakeProofing.Core.Detection.Models;
using SOPMistakeProofing.Core.Detection.Services;
using SOPMistakeProofing.Forms;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using SOPMistakeProofing.DAL;

namespace SOPMistakeProofing
{
    internal static class Program
    {
        private static Mutex _singleInstanceMutex; // 在程序整个生命周期内持有命名互斥体，防止启动第二个实例。

        /// <summary>
        /// 应用程序的主入口点。
        /// </summary>
        [STAThread]
        static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            _singleInstanceMutex = new Mutex(true, @"Local\SOPMistakeProofing.SingleInstance", out var createdNew);
            if (!createdNew)
            {
                _singleInstanceMutex.Dispose();
                _singleInstanceMutex = null;
                MessageBox.Show("软件已经在运行，不能重复打开。", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            if (args != null && args.Any(item => string.Equals(item, "--smoke-test", StringComparison.OrdinalIgnoreCase)))
            {
                RunSmokeTest();
                return;
            }
            if (args != null && args.Any(item => string.Equals(item, "--plc-smoke-test", StringComparison.OrdinalIgnoreCase)))
            {
                try
                {
                    // 模拟服务额外需要串口程序集，仅在专项测试中按显式路径加载。
                    var portsAssemblyPath = Environment.GetEnvironmentVariable("SOP_PLC_TEST_PORTS_PATH");
                    if (!string.IsNullOrWhiteSpace(portsAssemblyPath))
                    {
                        System.Runtime.Loader.AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.GetFullPath(portsAssemblyPath));
                    }
                    RunPlcSmokeTest();
                }
                catch (Exception exception)
                {
                    Console.Error.WriteLine("PLC_SMOKE_FAILED;" + exception);
                    Environment.ExitCode = 1;
                }
                return;
            }
            if (args != null && args.Any(item => string.Equals(item, "--aidt-smoke-test", StringComparison.OrdinalIgnoreCase)))
            {
                RunAidtSmokeTest();
                return;
            }
            if (args != null && args.Any(item => string.Equals(item, "--aidt-full-result-smoke-test", StringComparison.OrdinalIgnoreCase)))
            {
                try
                {
                    RunAidtFullResultSmokeTestAsync().GetAwaiter().GetResult();
                }
                catch (Exception exception)
                {
                    Console.Error.WriteLine("AIDT_FULL_RESULT_SMOKE_FAILED;" + exception.Message);
                    Environment.Exit(1);
                }
                return;
            }
            if (args != null && args.Any(item => string.Equals(item, "--dual-video-offline-test", StringComparison.OrdinalIgnoreCase)))
            {
                var optionIndex = Array.FindIndex(args, item =>
                    string.Equals(item, "--dual-video-offline-test", StringComparison.OrdinalIgnoreCase));
                var videoPaths = optionIndex >= 0 && args.Length >= optionIndex + 3
                    ? new[] { args[optionIndex + 1], args[optionIndex + 2] }
                    : Array.Empty<string>();
                Application.Run(new FrmMain(true, videoPaths));
                return;
            }
            if (args != null && args.Any(item => string.Equals(item, "--swap-cam1-cam2-sop-views", StringComparison.OrdinalIgnoreCase)))
            {
                SwapCurrentProjectCameraSopViews();
                return;
            }

            if (!HslCommunication.Authorization.SetAuthorizationCode("ed1415f8-e06a-43ad-95f7-c04f7ae93b41"))
            {
                MessageBox.Show("通讯hsl库初始化失败");
                LogHelper.Error("通讯hsl库初始化失败", null);
            }

            // 当前工位暂不启用人工登录，启动后直接进入主界面；FrmLogin仍保留，便于后续恢复。
            Application.Run(new FrmMain());
        }

        /// <summary>对调当前项目CAM1和CAM2的SOP视角配置，并把结果持久化到项目配置文件。</summary>
        private static void SwapCurrentProjectCameraSopViews()
        {
            var projectName = ProjectManagerService.GetCurrentProjectName();
            var parameters = ProjectManagerService.LoadProjectParameters(projectName);
            ProjectManagerService.SwapCameraSopViews(parameters, "CAM1", "CAM2");
            ProjectManagerService.SaveProjectParameters(projectName, parameters);
            Console.WriteLine("CAMERA_SOP_VIEWS_SWAPPED;" + ProjectManagerService.GetProjectParameterFilePath(projectName));
        }

        /// <summary>验证旧PLC默认地址逐项迁移、用户自定义地址保留以及重复规范化的幂等性。</summary>
        private static void VerifyPlcAddressMigration()
        {
            var legacyAddresses = new Dictionary<string, string>
            {
                [nameof(PlcVariables.StartWorkAddress)] = "DB500.22.0",
                [nameof(PlcVariables.EndWorkAddress)] = "DB500.22.1",
                [nameof(PlcVariables.RivetTotalAddress)] = "DB500.24",
                [nameof(PlcVariables.GunRivetIndexAddress)] = "DB500.26",
                [nameof(PlcVariables.GunStateAddress)] = "DB500.28",
                [nameof(PlcVariables.Gun2RivetIndexAddress)] = "DB500.30",
                [nameof(PlcVariables.Gun2StateAddress)] = "DB500.32",
                [nameof(PlcVariables.CycleResultCodeAddress)] = "DB500.50",
                [nameof(PlcVariables.ResultValidAddress)] = "DB500.51.0",
                [nameof(PlcVariables.VisionReadyAddress)] = "DB500.51.1"
            };
            var migrated = new ProjectParameters();
            var defaults = new PlcVariables();
            foreach (var address in legacyAddresses)
            {
                var property = typeof(PlcVariables).GetProperty(address.Key);
                property.SetValue(migrated.PlcVariables, address.Value);
                property.SetValue(migrated.Plc2Variables, "DB700.400");
            }
            ProjectConfigurationNormalizer.Normalize(migrated);
            foreach (var address in legacyAddresses)
            {
                var property = typeof(PlcVariables).GetProperty(address.Key);
                if (!object.Equals(property.GetValue(defaults), property.GetValue(migrated.PlcVariables))
                    || !object.Equals(property.GetValue(migrated.Plc2Variables), "DB700.400"))
                {
                    throw new InvalidOperationException("PLC旧地址未正确迁移或自定义地址被覆盖：" + address.Key);
                }
            }
            // 验证状态位及拉力曲线结果旧默认值迁移，同时保留另一套PLC的自定义地址。
            var previousGunAddresses = new Dictionary<string, string>
            {
                [nameof(PlcVariables.GunStateAddress)] = "DB500.266.0",
                [nameof(PlcVariables.Gun2StateAddress)] = "DB500.266.1",
                [nameof(PlcVariables.Gun3StateAddress)] = "DB500.266.2",
                [nameof(PlcVariables.GunRivetResultAddress)] = "DB500.264",
                [nameof(PlcVariables.Gun2RivetResultAddress)] = "DB500.266",
                [nameof(PlcVariables.Gun3RivetResultAddress)] = "DB500.268"
            };
            foreach (var address in previousGunAddresses)
            {
                var property = typeof(PlcVariables).GetProperty(address.Key);
                property.SetValue(migrated.PlcVariables, address.Value);
                property.SetValue(migrated.Plc2Variables, "DB700.400");
            }
            ProjectConfigurationNormalizer.Normalize(migrated);
            foreach (var address in previousGunAddresses)
            {
                var property = typeof(PlcVariables).GetProperty(address.Key);
                if (!object.Equals(property.GetValue(defaults), property.GetValue(migrated.PlcVariables))
                    || !object.Equals(property.GetValue(migrated.Plc2Variables), "DB700.400"))
                {
                    throw new InvalidOperationException("PLC枪地址迁移错误：" + address.Key);
                }
            }
            // 验证上一版现场输出地址升级，并覆盖两套PLC。
            foreach (var variables in new[] { migrated.PlcVariables, migrated.Plc2Variables })
            {
                variables.CycleResultCodeAddress = "DB500.268";
                variables.ResultValidAddress = "DB500.269.0";
                variables.VisionReadyAddress = "DB500.269.1";
                variables.MigrateLegacyAddresses();
                if (variables.CycleResultCodeAddress != "DB500.274"
                    || variables.ResultValidAddress != "DB500.275.0"
                    || variables.VisionReadyAddress != "DB500.275.1")
                {
                    throw new InvalidOperationException("PLC上一版输出地址迁移失败。");
                }
            }
            var firstPass = Newtonsoft.Json.JsonConvert.SerializeObject(migrated);
            ProjectConfigurationNormalizer.Normalize(migrated);
            if (firstPass != Newtonsoft.Json.JsonConvert.SerializeObject(migrated))
            {
                throw new InvalidOperationException("PLC地址迁移重复执行时改变了配置。");
            }
        }

        /// <summary>验证三通路配置持久化、交叉推进、通路内跳序、末通路漏孔及界面统计。</summary>
        private static void VerifyThreeLaneSequence()
        {
            var parameters = new ProjectParameters();
            parameters.SopActions = Enumerable.Range(1, 6).Select(index => new SopActionItem
            {
                StepNo = index, LaneId = (index - 1) % 3 + 1, LaneOrder = (index - 1) / 3 + 1,
                Enabled = true, ActionName = "H" + index.ToString("00"),
                GunNumberA = (index - 1) % 3 + 1, GunNumberB = (index - 1) % 3 + 1,
                Roi = new SOPMistakeProofing.Common.Models.HoleRoiDefinition
                { HoleId = "H" + index.ToString("00"), X = index * 50, Y = 20, Width = 20, Height = 20 }
            }).ToList();
            ProjectConfigurationNormalizer.Normalize(parameters);
            var restored = Newtonsoft.Json.JsonConvert.DeserializeObject<ProjectParameters>(
                Newtonsoft.Json.JsonConvert.SerializeObject(parameters.Clone()));
            ProjectConfigurationNormalizer.Normalize(restored);
            if (!restored.SopActions.Select(action => action.LaneId).SequenceEqual(new[] { 1, 2, 3, 1, 2, 3 })
                || !restored.SopActions.Select(action => action.LaneOrder).SequenceEqual(new[] { 1, 1, 1, 2, 2, 2 }))
                throw new InvalidOperationException("三通路配置保存加载后被归并或顺序错乱。");
            var machine = new SopSequenceStateMachine(restored.SopActions);
            var thirdFirst = restored.SopActions[2].HoleId;
            var thirdLast = restored.SopActions[5].HoleId;
            if (machine.CurrentSteps.Count != 3 || !machine.GetSkippedHoleIds(thirdLast).SequenceEqual(new[] { thirdFirst }))
                throw new InvalidOperationException("通路3跳序校验没有独立于通路1/2。");
            var premature = machine.ProcessAction(new RivetingActionEvent { HoleId = thirdLast, IsValid = true });
            if (premature.ActionAccepted || !premature.IsTentative)
                throw new InvalidOperationException("通路3内跳序未被拒绝。");
            machine.Reset();
            foreach (var index in new[] { 2, 1, 0, 4, 3 })
            {
                var hole = restored.SopActions[index].HoleId;
                if (machine.GetSkippedHoleIds(hole).Count != 0
                    || !machine.ProcessAction(new RivetingActionEvent { HoleId = hole, IsValid = true }).ActionAccepted)
                    throw new InvalidOperationException("三通路交叉执行被误判为顺序错误。");
            }
            var evaluation = new WorkpieceCycleEvaluationService();
            if (machine.IsCompleted || !machine.GetMissingHoleIds().SequenceEqual(new[] { thirdLast })
                || evaluation.Evaluate("A", DateTime.UnixEpoch, DateTime.UnixEpoch.AddSeconds(1), machine.IsCompleted,
                    true, true, thirdLast).Status != WorkpieceCycleStatus.Ng)
                throw new InvalidOperationException("通路3未完成时整件被提前判为OK。");
            machine.ProcessAction(new RivetingActionEvent { HoleId = thirdLast, IsValid = true });
            if (!machine.IsCompleted || evaluation.Evaluate("A", DateTime.UnixEpoch, DateTime.UnixEpoch.AddSeconds(1),
                    machine.IsCompleted, true, true, string.Empty).Status != WorkpieceCycleStatus.Ok)
                throw new InvalidOperationException("三通路完成后整件未判OK。");
            machine.Reset();
            if (machine.CurrentSteps.Count != 3 || machine.GetMissingHoleIds().Count != 6)
                throw new InvalidOperationException("新周期未复位三条通路。");
            using (var form = new FrmMain())
            {
                _ = form.Handle;
                var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                typeof(FrmMain).GetMethod("PopulateSopSequenceList", flags).Invoke(form, new object[] { restored.SopActions });
                var rows = (DataGridView)typeof(FrmMain).GetField("dgvWorkpieceA", flags).GetValue(form);
                var tab = (TabPage)typeof(FrmMain).GetField("tabPage1", flags).GetValue(form);
                var summary = (string)typeof(FrmMain).GetMethod("BuildActionSummary", flags).Invoke(form, new object[] { restored });
                if (rows.Rows.Cast<DataGridViewRow>().Count(row => row.Cells[2].Value?.ToString() == "通路3") != 2
                    || tab.Text != "工件A" || !summary.Contains("通路3：2孔 = 总孔数：6"))
                    throw new InvalidOperationException("主界面三通路显示或总数不正确。");
            }
        }

        /// <summary>验证前台只显示摘要，而A/B明细在提交时即保留于文件及独立工件捕获缓冲。</summary>
        private static void VerifyCycleLogIsolation()
        {
            using var form = new FrmMain();
            _ = form.Handle;
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            var append = typeof(FrmMain).GetMethod("AppendWorkpieceLog", flags);
            var system = (TextBox)typeof(FrmMain).GetField("txt_SystemLog", flags).GetValue(form);
            var token = Guid.NewGuid().ToString("N");
            append.Invoke(form, new object[] { "A", "枪1 动作1 明细" + token });
            append.Invoke(form, new object[] { "B", "PLC2读取成功：整件开始=True " + token });
            append.Invoke(form, new object[] { "A", "工件A周期开始：" + token });
            append.Invoke(form, new object[] { "B", "工件B周期结束：NG " + token });
            append.Invoke(form, new object[] { null, "系统初始化完成 " + token });
            Task.Run(() => append.Invoke(form, new object[] { "A", "后台明细 " + token })).GetAwaiter().GetResult();
            var a = new SmokeLogEvidence(form, "A");
            var b = new SmokeLogEvidence(form, "B");
            if (!a.Text.Contains("后台明细 " + token) || !b.Text.Contains("PLC2读取成功") || a.Text.Contains("PLC2读取成功"))
                throw new InvalidOperationException("UI执行前的工件日志捕获或A/B归属错误。");
            var path = Path.Combine(AppContext.BaseDirectory, "Log", "Info", DateTime.Now.ToString("yyyyMMdd") + ".ini");
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (var reader = new StreamReader(stream, System.Text.Encoding.UTF8))
            {
                var history = reader.ReadToEnd();
                if (!history.Contains("后台明细 " + token) || !history.Contains("枪1 动作1 明细" + token)
                    || !history.Contains("PLC2读取成功：整件开始=True " + token))
                    throw new InvalidOperationException("前台过滤或排队导致完整文件日志缺失。");
            }
            Application.DoEvents();
            if (!system.Text.Contains("[工件A] 工件A周期开始：" + token)
                || !system.Text.Contains("[工件B] 工件B周期结束：NG " + token)
                || !system.Text.Contains("系统初始化完成 " + token)
                || system.Text.Contains("枪1 动作1 明细" + token) || system.Text.Contains("PLC2读取成功")
                || system.Text.Contains("后台明细 " + token) || !system.ReadOnly)
                throw new InvalidOperationException("整体日志摘要筛选、工件前缀或只读状态错误。");
        }

        /// <summary>烟雾验证直接读取提交时的独立证据缓冲，不依赖已移除的工件文本控件。</summary>
        private sealed class SmokeLogEvidence
        {
            private readonly FrmMain _form;
            private readonly string _slot;
            /// <summary>保存被测窗体和明确工位，读取时获取该工位当前捕获快照。</summary>
            internal SmokeLogEvidence(FrmMain form, string slot) { _form = form; _slot = slot; }
            internal string Text
            {
                get
                {
                    var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                    var entries = ((long Sequence, DateTime Time, string Message)[])typeof(FrmMain)
                        .GetMethod("CaptureCycleLogPrelude", flags).Invoke(_form, new object[] { _slot, 0L });
                    return string.Join(Environment.NewLine, entries.Select(entry => entry.Message));
                }
            }
            internal int TextLength => Text.Length;
        }

        /// <summary>获取具体周期的日志快照，保证重启测试验证的是会话隔离而非显示清屏。</summary>
        private static string SnapshotCycleSmokeLog(object cycle)
        {
            return ((WorkpieceCycleLog)cycle.GetType().GetProperty("CycleLog").GetValue(cycle)).Snapshot();
        }

        /// <summary>用内存相机在线标记验证PLC重启活跃周期、手动重复开始保护、另一工件隔离及旧帧过滤。</summary>
        private static void VerifyPlcActiveCycleRestart()
        {
            using (var form = new FrmMain())
            {
                _ = form.Handle;
                var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                var context = new AppRuntimeContext();
                ProjectConfigurationNormalizer.Normalize(context.CurrentProjectParameters);
                var parameters = context.CurrentProjectParameters;
                foreach (var camera in parameters.Cameras)
                {
                    camera.Enabled = true;
                }
                ProjectConfigurationNormalizer.Normalize(parameters);
                foreach (var slot in parameters.WorkpieceSlots)
                {
                    slot.PositioningMode = WorkpiecePositioningMode.固定坐标定位;
                }
                var temporaryVideoDirectory = Path.Combine(Path.GetTempPath(), "sop-plc-cycle-" + Guid.NewGuid().ToString("N"));
                parameters.ProductionConfig.SaveVideoPath = temporaryVideoDirectory;
                typeof(FrmMain).GetField("_runtimeContext", flags).SetValue(form, context);
                var connected = (Dictionary<int, bool>)typeof(FrmMain).GetField("_multiCameraConnected", flags).GetValue(form);
                for (var index = 1; index <= 4; index++)
                {
                    connected[index] = true;
                }
                var machines = (Dictionary<string, SopSequenceStateMachine>)typeof(FrmMain).GetField("_workpieceStateMachines", flags).GetValue(form);
                var action = new SopActionItem { StepNo = 1, Enabled = true, ActionName = "PLC重启验证", Roi = new SOPMistakeProofing.Common.Models.HoleRoiDefinition { HoleId = "H01", X = 10, Y = 10, Width = 20, Height = 20 } };
                machines["A"] = new SopSequenceStateMachine(new[] { action }, true);
                machines["B"] = new SopSequenceStateMachine(new[] { action }, true);
                var cycles = (System.Collections.IDictionary)typeof(FrmMain).GetField("_workpieceCycles", flags).GetValue(form);
                var plcStart = typeof(FrmMain).GetMethod("RegisterPlcWorkpieceStartSignal", flags);
                var previousFrame = typeof(FrmMain).GetMethod("IsPreviousWorkpieceCycleFrame", flags);
                var firstTimestamp = DateTime.UtcNow.AddSeconds(-10);
                try
                {
                    if (plcStart == null || previousFrame == null
                        || !(bool)plcStart.Invoke(form, new object[] { "A", firstTimestamp })
                        || !(bool)plcStart.Invoke(form, new object[] { "B", firstTimestamp }))
                    {
                        throw new InvalidOperationException("隔离模拟PLC周期开始失败。");
                    }
                    var appendCycleLog = typeof(FrmMain).GetMethod("AppendWorkpieceLog", flags);
                    appendCycleLog.Invoke(form, new object[] { "A", "旧周期A日志验证" });
                    appendCycleLog.Invoke(form, new object[] { "B", "当前周期B日志验证" });
                    var originalA = cycles["A"];
                    var originalB = cycles["B"];
                    var cycleType = originalA.GetType();
                    cycleType.GetProperty("HasSequenceError").SetValue(originalA, true);
                    cycleType.GetProperty("HasActionEvaluation").SetValue(originalA, true);
                    cycleType.GetProperty("HasValidVisibility").SetValue(originalA, true);
                    if (form.RegisterWorkpieceStartSignal("A", firstTimestamp.AddSeconds(1)) || !ReferenceEquals(cycles["A"], originalA)
                        || !SnapshotCycleSmokeLog(originalA).Contains("旧周期A日志验证"))
                    {
                        throw new InvalidOperationException("手动重复开始未保留原活动周期。");
                    }
                    var restartTimestamp = firstTimestamp.AddSeconds(5);
                    if (!(bool)plcStart.Invoke(form, new object[] { "A", restartTimestamp })
                        || ReferenceEquals(cycles["A"], originalA) || !ReferenceEquals(cycles["B"], originalB)
                        || !(bool)cycleType.GetProperty("IsActive").GetValue(cycles["A"])
                        || (DateTime)cycleType.GetProperty("StartTimestamp").GetValue(cycles["A"]) != restartTimestamp
                        || (bool)cycleType.GetProperty("HasSequenceError").GetValue(cycles["A"])
                        || (bool)cycleType.GetProperty("HasActionEvaluation").GetValue(cycles["A"])
                        || (bool)cycleType.GetProperty("HasValidVisibility").GetValue(cycles["A"]))
                    {
                        throw new InvalidOperationException("PLC重新开始未清空旧周期或误改工件B。");
                    }
                    if (SnapshotCycleSmokeLog(cycles["A"]).Contains("旧周期A日志验证") || !SnapshotCycleSmokeLog(originalB).Contains("当前周期B日志验证")
                        || !SnapshotCycleSmokeLog(cycles["A"]).Contains("周期开始"))
                    {
                        throw new InvalidOperationException("实际PLC重启没有独立清理A周期日志。");
                    }
                    if (!(bool)previousFrame.Invoke(form, new object[] { 1, restartTimestamp.AddTicks(-1) })
                        || (bool)previousFrame.Invoke(form, new object[] { 1, restartTimestamp })
                        || (bool)previousFrame.Invoke(form, new object[] { 3, restartTimestamp.AddSeconds(-1) }))
                    {
                        throw new InvalidOperationException("PLC重启后的旧帧隔离或另一工件帧判断不正确。");
                    }
                    var pendingResult = cycleType.GetProperty("PendingPlcResult");
                    if (pendingResult == null)
                    {
                        throw new InvalidOperationException("工件缺少待PLC结束反馈结果字段。");
                    }
                    cycleType.GetProperty("IsActive").SetValue(cycles["A"], false);
                    pendingResult.SetValue(cycles["A"], new WorkpieceCycleResult { Accepted = true, WorkpieceSlotId = "A", Status = WorkpieceCycleStatus.Invalid });
                    if (!(bool)plcStart.Invoke(form, new object[] { "A", restartTimestamp.AddSeconds(1) })
                        || pendingResult.GetValue(cycles["A"]) != null || !ReferenceEquals(cycles["B"], originalB))
                    {
                        throw new InvalidOperationException("新PLC开始未丢弃旧待反馈结果或影响另一工件。");
                    }
                }
                finally
                {
                    connected.Clear();
                    if (Directory.Exists(temporaryVideoDirectory) && Path.GetFullPath(temporaryVideoDirectory).StartsWith(Path.GetFullPath(Path.GetTempPath()), StringComparison.OrdinalIgnoreCase))
                    {
                        Directory.Delete(temporaryVideoDirectory, true);
                    }
                }
            }
        }
        /// <summary>用真实异常结算和本地PLC验证结果延迟到结束信号发布，待反馈只消费一次且不重复统计。</summary>
        private static void VerifyPlcEndFeedbackTiming(FrmMain form, HslCommunication.Profinet.Siemens.SiemensS7Server server)
        {
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            var formType = typeof(FrmMain);
            var cycles = (System.Collections.IDictionary)formType.GetField("_workpieceCycles", flags).GetValue(form);
            var cycleType = formType.GetNestedType("WorkpieceCycleRuntimeState", System.Reflection.BindingFlags.NonPublic);
            var cycle = Activator.CreateInstance(cycleType, true);
            cycleType.GetProperty("IsActive").SetValue(cycle, true);
            cycleType.GetProperty("StartTimestamp").SetValue(cycle, DateTime.UtcNow.AddSeconds(-2));
            cycles["A"] = cycle;
            var pending = cycleType.GetProperty("PendingPlcResult");
            var abort = formType.GetMethod("AbortWorkpieceCycle", flags);
            var plcEnd = formType.GetMethod("RegisterPlcWorkpieceEndSignal", flags);
            var statistics = (IWorkResultStatisticsRepository)formType.GetField("_workResultStatisticsRepository", flags).GetValue(form);
            var log = new SmokeLogEvidence(form, "A");
            if (pending == null || abort == null || plcEnd == null)
            {
                throw new InvalidOperationException("PLC结束反馈测试入口缺失。");
            }
            RequirePlcSmokeSuccess(server.Write("DB500.274", new byte[] { 77 }), "初始化延迟结果哨兵");
            RequirePlcSmokeSuccess(server.Write("DB500.275", new byte[] { 0xA0 }), "初始化延迟握手哨兵");
            var beforeCount = statistics.Query(new WorkResultStatisticsQuery()).TotalCount;
            abort.Invoke(form, new object[] { "A", "PLC延迟反馈烟雾测试" });
            var abortedResult = pending.GetValue(cycle) as WorkpieceCycleResult;
            if (abortedResult == null || abortedResult.Status != WorkpieceCycleStatus.Invalid
                || server.ReadByte("DB500.274").Content != 77 || server.ReadByte("DB500.275").Content != 0xA0
                || statistics.Query(new WorkResultStatisticsQuery()).TotalCount != beforeCount + 1)
            {
                throw new InvalidOperationException("相机异常应只暂存Invalid结果并统计一次，不能提前写PLC。");
            }
            plcEnd.Invoke(form, new object[] { "A", DateTime.UtcNow });
            if (pending.GetValue(cycle) != null || server.ReadByte("DB500.274").Content != 2
                || server.ReadByte("DB500.275").Content != 0xA3
                || statistics.Query(new WorkResultStatisticsQuery()).TotalCount != beforeCount + 1)
            {
                throw new InvalidOperationException("PLC结束后未消费异常待反馈结果或重复统计。");
            }
            var logLength = log.TextLength;
            plcEnd.Invoke(form, new object[] { "A", DateTime.UtcNow.AddSeconds(1) });
            if (log.Text.Substring(logLength).Contains("写入成功") || pending.GetValue(cycle) != null
                || statistics.Query(new WorkResultStatisticsQuery()).TotalCount != beforeCount + 1)
            {
                throw new InvalidOperationException("重复PLC结束重新写入结果或重复统计。");
            }
        }
        /// <summary>在临时高端口启动本地S7模拟服务；测试客户端始终使用127.0.0.1。</summary>
        private static HslCommunication.Profinet.Siemens.SiemensS7Server StartPlcSmokeServer()
        {
            var reservation = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
            reservation.Start();
            var port = ((System.Net.IPEndPoint)reservation.LocalEndpoint).Port;
            reservation.Stop();
            var server = new HslCommunication.Profinet.Siemens.SiemensS7Server();
            try
            {
                server.ServerStart(port);
                return server;
            }
            catch
            {
                server.ServerClose();
                throw;
            }
        }

        /// <summary>验证模拟PLC操作成功；错误直接终止专项测试并保留地址上下文。</summary>
        private static void RequirePlcSmokeSuccess(HslCommunication.OperateResult result, string operation)
        {
            if (!result.IsSuccess)
            {
                throw new InvalidOperationException(operation + "：" + result.Message);
            }
        }

        /// <summary>通过两个本地S7模拟器验证三枪读值、成功日志、结果路由及周期握手，不启动窗体或相机。</summary>
        private static void RunPlcSmokeTest()
        {
            VerifyPlcAddressMigration();
            VerifyPlcActiveCycleRestart();
            var servers = new List<HslCommunication.Profinet.Siemens.SiemensS7Server>();
            var clients = new List<HslCommunication.Profinet.Siemens.SiemensS7Net>();
            try
            {
                using (var form = new FrmMain())
                {
                    _ = form.Handle;
                    var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                    var formType = typeof(FrmMain);
                    var writeResult = formType.GetMethod("WritePlcCycleResult", flags);
                    var writeStart = formType.GetMethod("WritePlcCycleStart", flags);
                    var readModel = formType.GetMethod("ReadPlcCarModel", flags);
                    var pollGuns = formType.GetMethod("PollPlcGunVariables", flags);
                    var readValue = formType.GetMethod("TryReadPlcValue", flags)?.MakeGenericMethod(typeof(ushort));
                    var pollSignal = formType.GetMethod("PollPlcSignal", flags);
                    var log = new SmokeLogEvidence(form, "A");
                    if (writeResult == null || writeStart == null || readModel == null || pollGuns == null
                        || readValue == null || pollSignal == null || log == null)
                    {
                        throw new InvalidOperationException("PLC专项验证入口或日志控件缺失。");
                    }
                    // 此版本模拟器的DB4以上共享缓冲区，因此用两个独立实例验证PLC1/PLC2隔离。
                    for (var plcIndex = 0; plcIndex < 2; plcIndex++)
                    {
                        log = new SmokeLogEvidence(form, plcIndex == 0 ? "A" : "B");
                        var server = StartPlcSmokeServer();
                        servers.Add(server);
                        var client = new HslCommunication.Profinet.Siemens.SiemensS7Net(
                            HslCommunication.Profinet.Siemens.SiemensPLCS.S1500, "127.0.0.1")
                        {
                            Port = server.Port,
                            Rack = 0,
                            Slot = 1,
                            ConnectTimeOut = 3000
                        };
                        clients.Add(client);
                        RequirePlcSmokeSuccess(client.ConnectServer(), "模拟PLC连接");
                        var runtime = formType.GetField(plcIndex == 0 ? "_plc1Runtime" : "_plc2Runtime", flags).GetValue(form);
                        var runtimeType = runtime.GetType();
                        var variables = new PlcVariables { Enabled = true, IpAddress = "127.0.0.1", Port = server.Port };
                        runtimeType.GetProperty("Variables").SetValue(runtime, variables);
                        runtimeType.GetProperty("Client").SetValue(runtime, client);
                        runtimeType.GetField("Connected").SetValue(runtime, true);
                        var cache = (Dictionary<string, string>)runtimeType.GetProperty("LastReadValues").GetValue(runtime);
                        var model = "12345678901234567890123456789012345";
                        var buffer = new byte[37];
                        buffer[0] = buffer[1] = 35;
                        System.Text.Encoding.ASCII.GetBytes(model).CopyTo(buffer, 2);
                        RequirePlcSmokeSuccess(server.Write(variables.CarModelAddress, buffer), "初始化车型");
                        if ((string)readModel.Invoke(form, new[] { runtime }) != model)
                        {
                            throw new InvalidOperationException("PLC String[35]回环读取不一致。");
                        }
                        var repeatedModelLogLength = log.TextLength;
                        if ((string)readModel.Invoke(form, new[] { runtime }) != model || log.TextLength <= repeatedModelLogLength)
                        {
                            throw new InvalidOperationException("重复读取车型未捕获独立日志。");
                        }
                        RequirePlcSmokeSuccess(server.Write(variables.RivetTotalAddress, ushort.MaxValue), "初始化铆钉总数");
                        Func<string, HslCommunication.OperateResult<ushort>> totalReader = address => client.ReadUInt16(address);
                        var totalArgs = new object[] { runtime, variables.RivetTotalAddress, "铆钉总数", "UInt", totalReader, (ushort)0, true };
                        if (!(bool)readValue.Invoke(form, totalArgs) || (ushort)totalArgs[5] != ushort.MaxValue || cache["铆钉总数"] != "65535")
                        {
                            throw new InvalidOperationException("PLC UInt总数超过32767时读取或缓存不正确。");
                        }
                        var indices = new[] { variables.GunRivetIndexAddress, variables.Gun2RivetIndexAddress, variables.Gun3RivetIndexAddress };
                        var states = new[] { variables.GunStateAddress, variables.Gun2StateAddress, variables.Gun3StateAddress };
                        var curveResults = new[] { variables.GunRivetResultAddress, variables.Gun2RivetResultAddress, variables.Gun3RivetResultAddress };
                        for (var change = 0; change < 2; change++)
                        {
                            for (var gun = 0; gun < 3; gun++)
                            {
                                RequirePlcSmokeSuccess(server.Write(indices[gun], (ushort)(35000 + gun + change * 10)), "初始化枪序号");
                                RequirePlcSmokeSuccess(server.Write(states[gun], change == 1), "初始化枪完成位");
                                RequirePlcSmokeSuccess(server.Write(curveResults[gun], (ushort)(1 + (gun + change) % 2)), "切换枪拉力曲线结果");
                            }
                            var before = log.TextLength;
                            var diagnosticLogPath = Path.Combine(AppContext.BaseDirectory, "Log", "Info", DateTime.Now.ToString("yyyyMMdd") + ".ini");
                            var diagnosticLogLength = File.Exists(diagnosticLogPath) ? new FileInfo(diagnosticLogPath).Length : 0;
                            pollGuns.Invoke(form, new[] { runtime });
                            for (var gun = 0; gun < 3; gun++)
                            {
                                if (cache["枪" + (gun + 1) + "铆钉序号"] != (35000 + gun + change * 10).ToString()
                                    || cache["枪" + (gun + 1) + "拉铆完成"] != (change == 1).ToString()
                                    || cache["枪" + (gun + 1) + "拉力曲线结果"] != (1 + (gun + change) % 2).ToString())
                                {
                                    throw new InvalidOperationException("三枪序号、完成位或拉力曲线结果首次读取/变化未刷新缓存。");
                                }
                            }
                            if (log.TextLength <= before)
                            {
                                throw new InvalidOperationException("三枪首次读取或变化没有捕获独立日志。");
                            }
                            string gunLog;
                            if (change == 0)
                            {
                                gunLog = log.Text.Substring(before);
                            }
                            else
                            {
                                using (var stream = new FileStream(diagnosticLogPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                                {
                                    stream.Position = diagnosticLogLength;
                                    using (var reader = new StreamReader(stream, System.Text.Encoding.UTF8))
                                    {
                                        gunLog = reader.ReadToEnd();
                                    }
                                }
                            }
                            if (!gunLog.Contains("枪3铆钉序号 DB500.264 [UInt]=")
                                || !gunLog.Contains("枪3拉铆完成 DB500.272.2 [Bool]="))
                            {
                                throw new InvalidOperationException("三枪成功日志缺少地址或数据类型。");
                            }
                            for (var gun = 0; gun < 3; gun++)
                            {
                                if (!gunLog.Contains($"枪{gun + 1}拉力曲线结果 {curveResults[gun]} [UInt]={1 + (gun + change) % 2}"))
                                {
                                    throw new InvalidOperationException("拉力曲线结果日志缺少枪号、地址、UInt类型或正确读值。");
                                }
                            }
                            var unchangedLength = log.TextLength;
                            pollGuns.Invoke(form, new[] { runtime });
                            if (log.TextLength != unchangedLength)
                            {
                                throw new InvalidOperationException("三枪值未变化时重复输出成功日志。");
                            }
                        }
                        // 单枪地址失败不能中断其他枪读取；重复错误合并，恢复后重新读取成功。
                        var readErrors = (Dictionary<string, string>)runtimeType.GetProperty("ReadErrors").GetValue(runtime);
                        variables.GunRivetResultAddress = "INVALID_ADDRESS";
                        RequirePlcSmokeSuccess(server.Write(curveResults[1], (ushort)2), "错误期间更新枪2结果");
                        pollGuns.Invoke(form, new[] { runtime });
                        if (!readErrors.ContainsKey("枪1拉力曲线结果") || cache["枪2拉力曲线结果"] != "2")
                        {
                            throw new InvalidOperationException("单枪曲线结果读取失败未记录或阻断其他枪读取。");
                        }
                        var failedLogLength = log.TextLength;
                        pollGuns.Invoke(form, new[] { runtime });
                        if (log.TextLength != failedLogLength)
                        {
                            throw new InvalidOperationException("曲线结果重复读取错误未合并。");
                        }
                        variables.GunRivetResultAddress = curveResults[0];
                        pollGuns.Invoke(form, new[] { runtime });
                        if (readErrors.ContainsKey("枪1拉力曲线结果") || cache["枪1拉力曲线结果"] != "2"
                            || log.TextLength <= failedLogLength)
                        {
                            throw new InvalidOperationException("曲线结果读取恢复或恢复日志规则不正确。");
                        }
                        var displayedSignals = runtimeType.GetProperty("DisplayedReadSignals")?.GetValue(runtime) as HashSet<string>;
                        var displayCount = displayedSignals?.Count ?? 0;
                        typeof(FrmMain).GetMethod("StopPlcConnection", flags).Invoke(form, new[] { runtime });
                        if (displayCount == 0 || displayedSignals.Count != displayCount)
                        {
                            throw new InvalidOperationException("PLC停止连接后首次显示标记被清空。");
                        }
                        RequirePlcSmokeSuccess(client.ConnectServer(), "模拟PLC重连");
                        runtimeType.GetProperty("Client").SetValue(runtime, client);
                        runtimeType.GetField("Connected").SetValue(runtime, true);
                        var afterReconnectLogLength = log.TextLength;
                        pollGuns.Invoke(form, new[] { runtime });
                        if (log.TextLength <= afterReconnectLogLength || cache["枪3铆钉序号"] != "35012")
                        {
                            throw new InvalidOperationException("PLC重连后没有重新捕获读值或恢复读值缓存。");
                        }
                        foreach (var address in new[] { variables.StartWorkAddress, variables.EndWorkAddress })
                        {
                            RequirePlcSmokeSuccess(server.Write(address, false), "初始化整件信号");
                            var signalName = address == variables.StartWorkAddress ? "整件开始" : "整件结束";
                            var signalArgs = new object[] { runtime, address, signalName, null };
                            if ((bool)pollSignal.Invoke(form, signalArgs))
                            {
                                throw new InvalidOperationException("整件信号初始值误触发。");
                            }
                            var changedSignalLogLength = log.TextLength;
                            RequirePlcSmokeSuccess(server.Write(address, true), "切换整件信号");
                            if (!(bool)pollSignal.Invoke(form, signalArgs) || (bool)pollSignal.Invoke(form, signalArgs)
                                || log.TextLength <= changedSignalLogLength)
                            {
                                throw new InvalidOperationException("整件信号边沿读取不正确。");
                            }
                        }
                        RequirePlcSmokeSuccess(server.Write(variables.CycleResultCodeAddress, new byte[] { 77 }), "初始化结果哨兵");
                        RequirePlcSmokeSuccess(server.Write(variables.ResultValidAddress, false), "初始化结果有效");
                        RequirePlcSmokeSuccess(server.Write(variables.VisionReadyAddress, false), "初始化视觉就绪");
                        RequirePlcSmokeSuccess(server.Write("DB500.275", new byte[] { 0xA0 }), "初始化握手相邻位保护哨兵");
                    }
                    for (var plcIndex = 0; plcIndex < 2; plcIndex++)
                    {
                        log = new SmokeLogEvidence(form, plcIndex == 0 ? "A" : "B");
                        var slotId = plcIndex == 0 ? "A" : "B";
                        var server = servers[plcIndex];
                        var otherServer = servers[1 - plcIndex];
                        var otherCode = otherServer.ReadByte("DB500.274").Content;
                        var otherHandshake = otherServer.Read("DB500.275", 1).Content[0];
                        writeResult.Invoke(form, new object[] { new WorkpieceCycleResult { Accepted = false, WorkpieceSlotId = slotId, Status = WorkpieceCycleStatus.Ok } });
                        if (server.ReadByte("DB500.274").Content != 77 || server.Read("DB500.275", 1).Content[0] != 0xA0)
                        {
                            throw new InvalidOperationException("未接受的整件结果仍写入PLC。");
                        }
                        foreach (var status in new[] { WorkpieceCycleStatus.Ok, WorkpieceCycleStatus.Ng, WorkpieceCycleStatus.Invalid })
                        {
                            var logStart = log.TextLength;
                            writeResult.Invoke(form, new object[] { new WorkpieceCycleResult { Accepted = true, WorkpieceSlotId = slotId, Status = status } });
                            if (server.ReadByte("DB500.274").Content != (status == WorkpieceCycleStatus.Ok ? 1 : 2)
                                || !server.ReadBool("DB500.275.0").Content || !server.ReadBool("DB500.275.1").Content
                                || log.TextLength <= logStart)
                            {
                                throw new InvalidOperationException("整件结果码、有效位、就绪位或成功日志不正确：" + status);
                            }
                            var writtenLog = log.Text.Substring(logStart);
                            var codeLogIndex = writtenLog.IndexOf("写入成功：整件结果 DB500.274 [USInt]", StringComparison.Ordinal);
                            var validLogIndex = writtenLog.IndexOf("写入成功：结果有效 DB500.275.0 [Bool]=True", StringComparison.Ordinal);
                            var readyLogIndex = writtenLog.IndexOf("写入成功：视觉准备就绪 DB500.275.1 [Bool]=True", StringComparison.Ordinal);
                            if (codeLogIndex < 0 || validLogIndex <= codeLogIndex || readyLogIndex <= validLogIndex
                                || server.Read("DB500.275", 1).Content[0] != 0xA3)
                            {
                                throw new InvalidOperationException("结果发布顺序、写入日志或Bool邻位保护不正确。");
                            }
                            writeStart.Invoke(form, new object[] { slotId });
                            if (server.Read("DB500.275", 1).Content[0] != 0xA0)
                            {
                                throw new InvalidOperationException("下件开始时未复位结果有效及视觉就绪。");
                            }
                        }
                        var runtime = formType.GetField(plcIndex == 0 ? "_plc1Runtime" : "_plc2Runtime", flags).GetValue(form);
                        var variables = (PlcVariables)runtime.GetType().GetProperty("Variables").GetValue(runtime);
                        variables.CycleResultCodeAddress = "INVALID_ADDRESS";
                        writeResult.Invoke(form, new object[] { new WorkpieceCycleResult { Accepted = true, WorkpieceSlotId = slotId, Status = WorkpieceCycleStatus.Ok } });
                        if (server.Read("DB500.275", 1).Content[0] != 0xA0 || server.ReadByte("DB500.274").Content != 2)
                        {
                            throw new InvalidOperationException("结果码写入失败后仍发布结果有效或视觉就绪。");
                        }
                        variables.CycleResultCodeAddress = "DB500.274";
                        if (otherServer.ReadByte("DB500.274").Content != otherCode
                            || otherServer.Read("DB500.275", 1).Content[0] != otherHandshake)
                        {
                            throw new InvalidOperationException("整件A/B结果或握手写入了另一套PLC。");
                        }
                    }
                    // 统计刷新会发布公共上下文；使用模拟PLC配置，避免它覆盖测试中的本地连接参数。
                    var sharedContextField = typeof(RuntimeContextService).GetField("_currentContext", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
                    var savedSharedContext = (AppRuntimeContext)sharedContextField.GetValue(null);
                    var localContext = savedSharedContext.Clone();
                    for (var index = 0; index < 2; index++)
                    {
                        var runtime = formType.GetField(index == 0 ? "_plc1Runtime" : "_plc2Runtime", flags).GetValue(form);
                        var variables = ((PlcVariables)runtime.GetType().GetProperty("Variables").GetValue(runtime)).Clone();
                        if (index == 0) localContext.CurrentProjectParameters.PlcVariables = variables;
                        else localContext.CurrentProjectParameters.Plc2Variables = variables;
                    }
                    try
                    {
                        sharedContextField.SetValue(null, localContext);
                        VerifyPlcEndFeedbackTiming(form, servers[0]);
                    }
                    finally
                    {
                        sharedContextField.SetValue(null, savedSharedContext);
                    }
                }
                Console.WriteLine("PLC_SMOKE_OK;ADDRESS_MIGRATION=PASS;STRING35=PASS;UINT16=PASS;THREE_GUN_CHANGES=PASS;CURVE_RESULTS=PASS;CURVE_READ_RECOVERY=PASS;SUCCESS_LOG=PASS;RESULT_1_2=PASS;HANDSHAKE_RESET=PASS;DUAL_PLC_ROUTING=PASS;UNACCEPTED_IGNORED=PASS");
            }
            finally
            {
                foreach (var client in clients)
                {
                    client.ConnectClose();
                }
                foreach (var server in servers)
                {
                    server.ServerClose();
                }
            }
        }

        /// <summary>验证包清单优先、r标记回退及未知目录显示，并确认主界面控件可随包目录刷新。</summary>
        private static void VerifyAidtPackageVersionDisplay(FrmMain form)
        {
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            var label = typeof(FrmMain).GetField("Ts_AidtVersion", flags)?.GetValue(form) as ToolStripStatusLabel;
            var refresh = typeof(FrmMain).GetMethod("UpdateAidtPackageVersion", flags);
            if (label == null || label.Owner == null || refresh == null)
            {
                throw new InvalidOperationException("AIDT版本状态栏控件缺失。");
            }
            var directory = Path.Combine(Path.GetTempPath(), "sop_aidt_version_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                File.WriteAllText(Path.Combine(directory, "r102"), string.Empty);
                if (FrmMain.ReadAidtPackageVersion(directory) != "r102")
                {
                    throw new InvalidOperationException("AIDT版本标记读取失败。");
                }
                File.WriteAllText(Path.Combine(directory, "PACKAGE_MANIFEST.json"), "{\"version_id\":\"ver-engine-win64-r103-mb1-mb2-portable-test\"}");
                refresh.Invoke(form, new object[] { directory });
                if (label.Text != "AIDT包版本：r103" || !label.ToolTipText.Contains(directory))
                {
                    throw new InvalidOperationException("AIDT清单版本优先级或界面刷新失败。");
                }
                File.WriteAllText(Path.Combine(directory, "PACKAGE_MANIFEST.json"), "{bad-json");
                if (FrmMain.ReadAidtPackageVersion(directory) != "r102")
                {
                    throw new InvalidOperationException("AIDT无效清单回退失败。");
                }
                File.WriteAllText(Path.Combine(directory, "r104"), string.Empty);
                if (FrmMain.ReadAidtPackageVersion(directory) != "多个版本标记")
                {
                    throw new InvalidOperationException("AIDT多个标记被误判为确定版本。");
                }
                refresh.Invoke(form, new object[] { Path.Combine(directory, "missing") });
                if (label.Text != "AIDT包版本：目录不存在" || FrmMain.ReadAidtPackageVersion(null) != "未配置")
                {
                    throw new InvalidOperationException("AIDT缺少配置时仍显示旧版本。");
                }
            }
            finally
            {
                Directory.Delete(directory, true);
                refresh.Invoke(form, new object[] { RuntimeContextService.CurrentProjectParameters.ProductionConfig.AidtRuntimePackageDirectory });
            }
        }

        /// <summary>用独立临时项目实际保存PLC参数，验证在线和离线状态都能保留且配置正常更新。</summary>
        private static void VerifyCameraStateAfterParameterSave()
        {
            var contextField = typeof(RuntimeContextService).GetField("_currentContext",
                System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
            var savedContext = contextField.GetValue(null);
            var projectName = "__camera_state_test_" + Guid.NewGuid().ToString("N");
            var directory = Path.GetFullPath(ProjectManagerService.GetProjectDirectory(projectName));
            var expectedDirectory = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Projects", projectName));
            if (!string.Equals(directory, expectedDirectory, StringComparison.OrdinalIgnoreCase) || Directory.Exists(directory))
            {
                throw new InvalidOperationException("相机状态测试目录不满足隔离条件。");
            }
            try
            {
                foreach (var connected in new[] { true, false })
                {
                    var context = new AppRuntimeContext { CurrentProjectName = projectName };
                    context.CurrentCameraState.IsConnected = connected;
                    context.CurrentDetectionState.IsRunning = true;
                    contextField.SetValue(null, context);
                    RuntimeContextService.UpdateProjectParameters(projectName, parameters =>
                    {
                        parameters.PlcVariables.IpAddress = "127.0.0.1";
                        parameters.PlcVariables.Enabled = true;
                    });
                    var updated = RuntimeContextService.CurrentContext;
                    if (updated.CurrentCameraState.IsConnected != connected
                        || !updated.CurrentDetectionState.IsRunning
                        || !updated.CurrentProjectParameters.PlcVariables.Enabled
                        || updated.CurrentProjectParameters.PlcVariables.IpAddress != "127.0.0.1")
                    {
                        throw new InvalidOperationException("保存PLC参数错误地改变了相机或检测运行状态。");
                    }
                }
            }
            finally
            {
                contextField.SetValue(null, savedContext);
                if (Directory.Exists(directory))
                {
                    Directory.Delete(directory, true);
                }
            }
        }

        /// <summary>模拟快照与实际通道不一致，验证状态栏始终显示实际连接状态，并还原窗体状态。</summary>
        private static void VerifyCameraStatusUsesLiveChannels(FrmMain form)
        {
            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            var contextField = typeof(FrmMain).GetField("_runtimeContext", flags);
            var savedContext = contextField.GetValue(form);
            var connected = (Dictionary<int, bool>)typeof(FrmMain).GetField("_multiCameraConnected", flags).GetValue(form);
            var savedConnections = new Dictionary<int, bool>(connected);
            var apply = typeof(FrmMain).GetMethod("ApplyRuntimeStateToUi", flags);
            var status = (ToolStripStatusLabel)typeof(FrmMain).GetField("Ts_Camera", flags).GetValue(form);
            var context = new AppRuntimeContext();
            ProjectConfigurationNormalizer.Normalize(context.CurrentProjectParameters);
            try
            {
                contextField.SetValue(form, context);
                foreach (var index in connected.Keys.ToArray())
                {
                    connected[index] = false;
                }
                connected[1] = true;
                context.CurrentCameraState.IsConnected = false;
                apply.Invoke(form, new object[] { context });
                if (!status.Text.Contains("C1/工件A 在线") || status.BackColor == Color.Red)
                {
                    throw new InvalidOperationException("相机实际在线时被参数快照误报为未连接。");
                }
                connected[1] = false;
                context.CurrentCameraState.IsConnected = true;
                apply.Invoke(form, new object[] { context });
                if (status.Text != "相机未连接" || status.BackColor != Color.Red)
                {
                    throw new InvalidOperationException("相机实际离线时被旧快照误报为在线。");
                }
            }
            finally
            {
                contextField.SetValue(form, savedContext);
                connected.Clear();
                foreach (var pair in savedConnections)
                {
                    connected[pair.Key] = pair.Value;
                }
                apply.Invoke(form, new[] { savedContext });
            }
        }

        /// <summary>验证三点/四点的正负45度边界、超限拒绝、缺点及乱序匹配，并保留透视缩放兼容性。</summary>
        private static void VerifyDynamicPositioningRotationLimit()
        {
            var reference = new[] { new PointF(0, 0), new PointF(170, 15), new PointF(145, 120), new PointF(-20, 90) };
            foreach (var angle in new[] { -180D, -90D, -45.01D, -45D, -44.99D, 0D, 44.99D, 45D, 45.01D, 90D, 180D })
            {
                var radians = angle * Math.PI / 180D;
                var live = reference.Select(point => new PointF(
                    (float)(Math.Cos(radians) * point.X - Math.Sin(radians) * point.Y + 240D),
                    (float)(Math.Sin(radians) * point.X + Math.Cos(radians) * point.Y + 130D))).ToArray();
                var expectedSuccess = Math.Abs(angle) <= 45D;
                // 四点保留对应顺序；三点覆盖四种缺点及六种检测返回顺序。
                for (var missing = -1; missing < 4; missing++)
                {
                    var visible = live.Where((point, index) => index != missing).ToArray();
                    var permutations = missing < 0
                        ? new[] { new[] { 0, 1, 2, 3 } }
                        : new[] { new[] { 0, 1, 2 }, new[] { 0, 2, 1 }, new[] { 1, 0, 2 },
                            new[] { 1, 2, 0 }, new[] { 2, 0, 1 }, new[] { 2, 1, 0 } };
                    foreach (var order in permutations)
                    {
                        var success = ReferenceToLiveCoordinateMapper.TryCreateDynamic(
                            reference, order.Select(index => visible[index]).ToArray(), missing < 0 ? 4 : 3,
                            out var mapper, out var reason);
                        if (success != expectedSuccess || (!success && (mapper != null || !reason.Contains("45"))))
                        {
                            throw new InvalidOperationException($"定位角度限制验证失败：{angle}度，缺点{missing}，{reason}");
                        }
                        if (!success)
                        {
                            continue;
                        }
                        for (var index = 0; index < reference.Length; index++)
                        {
                            if (!mapper.TryTransform(reference[index], out var mapped)
                                || Math.Abs(mapped.X - live[index].X) > 0.001F
                                || Math.Abs(mapped.Y - live[index].Y) > 0.001F)
                            {
                                throw new InvalidOperationException("角度限制内的孔位映射方向或坐标错误。");
                            }
                        }
                    }
                }
            }
            var rectangle = new[] { new PointF(0, 0), new PointF(200, 0), new PointF(200, 100), new PointF(0, 100) };
            if (!ReferenceToLiveCoordinateMapper.TryCreateDynamic(rectangle, rectangle.Take(3).Reverse().ToArray(), 3,
                    out var sameDirection, out _)
                || !sameDirection.TryTransform(new PointF(30, 20), out var samePoint)
                || Math.Abs(samePoint.X - 30F) > 0.001F || Math.Abs(samePoint.Y - 20F) > 0.001F)
            {
                throw new InvalidOperationException("同向矩形三点应排除180度候选，并保持孔位方向。");
            }
            var scaled = reference.Select(point => new PointF(point.X * 1.3F + 20F, point.Y * 0.8F + 30F)).ToArray();
            if (!ReferenceToLiveCoordinateMapper.TryCreateDynamic(reference, scaled, 4, out _, out _)
                || ReferenceToLiveCoordinateMapper.TryCreateDynamic(reference, reference.Take(2).ToArray(), 3, out _, out _))
            {
                throw new InvalidOperationException("四点透视缩放兼容性或最少点数验证失败。");
            }
        }

        /// <summary>
        /// 在不登录相机的情况下验证四路配置迁移、证据融合和主窗体初始化。
        /// </summary>
        private static void RunSmokeTest()
        {
            VerifyDynamicPositioningRotationLimit();
            VerifyCycleLogIsolation();
            VerifyThreeLaneSequence();
            VerifyCameraStateAfterParameterSave();
            var parameters = new ProjectParameters();
            ProjectConfigurationNormalizer.Normalize(parameters);
            VerifyPlcAddressMigration();
            VerifyMissingHoleRecordPersistence();
            VerifyFixedCoordinateTemplatePresenceRemoved();
            if (Core.Camera.Services.OfflineVideoPlaybackService.SampleIntervalMilliseconds != 200)
            {
                throw new InvalidOperationException("离线视频200ms抽帧节拍验证失败。");
            }
            var offlineStartMethod = typeof(Core.Camera.Services.OfflineVideoPlaybackService).GetMethod(
                "Start",
                new[] { typeof(string), typeof(IntPtr) });
            if (offlineStartMethod == null)
            {
                throw new InvalidOperationException("离线视频原速播放接口验证失败。");
            }
            var plc1Variables = parameters.PlcVariables;
            var plc2Variables = parameters.Plc2Variables;
            if (plc1Variables.Enabled
                || plc2Variables.Enabled
                || plc1Variables.Port != 102
                || plc2Variables.Port != 102
                || plc1Variables.Rack != 0
                || plc2Variables.Rack != 0
                || plc1Variables.Slot != 1
                || plc2Variables.Slot != 1
                || plc1Variables.PollIntervalMilliseconds < 50
                || plc2Variables.PollIntervalMilliseconds < 50
                || plc1Variables.CarModelAddress != "DB500.0"
                || plc2Variables.CarModelAddress != "DB500.0"
                || plc1Variables.StartWorkAddress != "DB500.256.0"
                || plc2Variables.StartWorkAddress != "DB500.256.0"
                || plc1Variables.EndWorkAddress != "DB500.256.1"
                || plc2Variables.EndWorkAddress != "DB500.256.1"
                || plc1Variables.RivetTotalAddress != "DB500.258"
                || plc2Variables.RivetTotalAddress != "DB500.258"
                || plc1Variables.GunStateAddress != "DB500.272.0"
                || plc2Variables.GunStateAddress != "DB500.272.0"
                || plc1Variables.Gun3RivetIndexAddress != "DB500.264"
                || plc2Variables.Gun3RivetIndexAddress != "DB500.264"
                || plc1Variables.Gun3StateAddress != "DB500.272.2"
                || plc2Variables.Gun3StateAddress != "DB500.272.2"
                || plc1Variables.GunRivetIndexAddress != "DB500.260"
                || plc2Variables.GunRivetIndexAddress != "DB500.260"
                || plc1Variables.Gun2RivetIndexAddress != "DB500.262"
                || plc2Variables.Gun2RivetIndexAddress != "DB500.262"
                || plc1Variables.Gun2StateAddress != "DB500.272.1"
                || plc2Variables.Gun2StateAddress != "DB500.272.1"
                || plc1Variables.GunRivetResultAddress != "DB500.266"
                || plc2Variables.GunRivetResultAddress != "DB500.266"
                || plc1Variables.Gun2RivetResultAddress != "DB500.268"
                || plc2Variables.Gun2RivetResultAddress != "DB500.268"
                || plc1Variables.Gun3RivetResultAddress != "DB500.270"
                || plc2Variables.Gun3RivetResultAddress != "DB500.270"
                || plc1Variables.CycleResultCodeAddress != "DB500.274"
                || plc2Variables.CycleResultCodeAddress != "DB500.274"
                || plc1Variables.ResultValidAddress != "DB500.275.0"
                || plc2Variables.ResultValidAddress != "DB500.275.0"
                || plc1Variables.VisionReadyAddress != "DB500.275.1"
                || plc2Variables.VisionReadyAddress != "DB500.275.1"
                || parameters.ProductionConfig.DetectionSampleIntervalMilliseconds != 200
                 || !parameters.ProductionConfig.AutomaticWorkpieceCaptureEnabled
                 || parameters.ProductionConfig.AutomaticPresenceCheckIntervalSeconds != 5
                 || parameters.ProductionConfig.FixedCoordinateStartMinimumCornerCount != 3
                 || parameters.ProductionConfig.AutomaticDepartureConfirmationSeconds != 5
                || parameters.ProductionConfig.MaximumAutomaticRecordingMinutes != 4
                 || parameters.ProductionConfig.GlobalHoleMinimumStayMilliseconds != 800
                 || parameters.ProductionConfig.DualCameraHoleMinimumStayMilliseconds != 400
                 || string.IsNullOrWhiteSpace(parameters.ProductionConfig.AidtRuntimePackageDirectory)
                 || string.IsNullOrWhiteSpace(parameters.ProductionConfig.SaveImagePath)
                || string.IsNullOrWhiteSpace(parameters.ProductionConfig.SaveVideoPath)
                || parameters.ProductionConfig.WorkpieceBoundaryTolerancePixels != 50
                || Math.Abs(parameters.ProductionConfig.CornerMinimumConfidence - 0.50D) > 0.0001D
                || Math.Abs(parameters.ProductionConfig.GunDetectionMinimumConfidence - 0.50D) > 0.0001D
                || Math.Abs(parameters.ProductionConfig.GunKeypointMinimumConfidence - 0.50D) > 0.0001D
                || !parameters.ProductionConfig.RequireSopSequenceCheck)
            {
                throw new InvalidOperationException("在线模式、双S7-1500、抽帧间隔与枪嘴过滤安全默认值验证失败。");
            }
            var legacySinglePlcParameters = new ProjectParameters { Plc2Variables = null };
            ProjectConfigurationNormalizer.Normalize(legacySinglePlcParameters);
            if (legacySinglePlcParameters.Plc2Variables == null || legacySinglePlcParameters.Plc2Variables.Enabled)
            {
                throw new InvalidOperationException("旧版单PLC项目没有安全迁移出默认关闭的PLC2配置。");
            }
            var legacyProductionConfig = Newtonsoft.Json.JsonConvert.DeserializeObject<ProductionConfig>("{}");
            if (legacyProductionConfig == null
                 || !legacyProductionConfig.RequireSopSequenceCheck
                 || legacyProductionConfig.GlobalHoleMinimumStayMilliseconds != 800
                 || legacyProductionConfig.DualCameraHoleMinimumStayMilliseconds != 400
                 || legacyProductionConfig.FixedCoordinateStartMinimumCornerCount != 3
                 || string.IsNullOrWhiteSpace(legacyProductionConfig.AidtRuntimePackageDirectory))
            {
                throw new InvalidOperationException("旧配方缺少AIDT目录、顺序开关或停留时间时没有保持安全默认值。");
            }
            parameters.ProductionConfig.DetectionSampleIntervalMilliseconds = 0;
            ProjectConfigurationNormalizer.Normalize(parameters);
            if (parameters.ProductionConfig.DetectionSampleIntervalMilliseconds != 200)
            {
                throw new InvalidOperationException("旧项目缺失抽帧间隔时没有迁移到200ms。");
            }
            parameters.ProductionConfig.DetectionSampleIntervalMilliseconds = 5000;
            ProjectConfigurationNormalizer.Normalize(parameters);
            if (parameters.ProductionConfig.DetectionSampleIntervalMilliseconds != 2000)
            {
                throw new InvalidOperationException("在线抽帧间隔没有限制在50到2000ms范围内。");
            }
            parameters.ProductionConfig.DetectionSampleIntervalMilliseconds = 200;
            parameters.ProductionConfig.AutomaticPresenceCheckIntervalSeconds = 0;
            parameters.ProductionConfig.FixedCoordinateStartMinimumCornerCount = 0;
            parameters.ProductionConfig.AutomaticDepartureConfirmationSeconds = 0;
            parameters.ProductionConfig.MaximumAutomaticRecordingMinutes = 0;
            ProjectConfigurationNormalizer.Normalize(parameters);
            if (parameters.ProductionConfig.AutomaticPresenceCheckIntervalSeconds != 5
                || parameters.ProductionConfig.FixedCoordinateStartMinimumCornerCount != 3
                || parameters.ProductionConfig.AutomaticDepartureConfirmationSeconds != 5
                || parameters.ProductionConfig.MaximumAutomaticRecordingMinutes != 4)
            {
                throw new InvalidOperationException("无PLC自动采集参数没有恢复为5秒、3角点、5秒和4分钟的安全默认值。");
            }
            parameters.ProductionConfig.FixedCoordinateStartMinimumCornerCount = 10;
            ProjectConfigurationNormalizer.Normalize(parameters);
            if (parameters.ProductionConfig.FixedCoordinateStartMinimumCornerCount != 4)
            {
                throw new InvalidOperationException("固定坐标开始最少角点没有限制在1到4范围内。");
            }
            parameters.ProductionConfig.FixedCoordinateStartMinimumCornerCount = 3;
            parameters.ProductionConfig.WorkpieceBoundaryTolerancePixels = -10;
            parameters.ProductionConfig.CornerMinimumConfidence = 2D;
            parameters.ProductionConfig.GunDetectionMinimumConfidence = -1D;
            parameters.ProductionConfig.GunKeypointMinimumConfidence = 2D;
            ProjectConfigurationNormalizer.Normalize(parameters);
            if (parameters.ProductionConfig.WorkpieceBoundaryTolerancePixels != 0
                || Math.Abs(parameters.ProductionConfig.CornerMinimumConfidence - 1D) > 0.0001D
                || Math.Abs(parameters.ProductionConfig.GunDetectionMinimumConfidence) > 0.0001D
                || Math.Abs(parameters.ProductionConfig.GunKeypointMinimumConfidence - 1D) > 0.0001D)
            {
                throw new InvalidOperationException("工件边界容差或铆枪双置信度没有限制在安全范围内。");
            }
            parameters.ProductionConfig.WorkpieceBoundaryTolerancePixels = 50;
            parameters.ProductionConfig.CornerMinimumConfidence = 0.50D;
            parameters.ProductionConfig.GunDetectionMinimumConfidence = 0.50D;
            parameters.ProductionConfig.GunKeypointMinimumConfidence = 0.50D;
            parameters.ProductionConfig.SaveImagePath = "  ";
            parameters.ProductionConfig.SaveVideoPath = string.Empty;
            ProjectConfigurationNormalizer.Normalize(parameters);
            if (string.IsNullOrWhiteSpace(parameters.ProductionConfig.SaveImagePath)
                || string.IsNullOrWhiteSpace(parameters.ProductionConfig.SaveVideoPath))
            {
                throw new InvalidOperationException("抓图或录像空白保存路径没有恢复为安全默认目录。");
            }
            parameters.ProductionConfig.RequireSopSequenceCheck = false;
            parameters.ProductionConfig.AidtRuntimePackageDirectory = @"D:\AIDT\CUSTOM";
            var configurableParametersClone = parameters.Clone();
            if (configurableParametersClone.ProductionConfig.RequireSopSequenceCheck
                || configurableParametersClone.ProductionConfig.AidtRuntimePackageDirectory != @"D:\AIDT\CUSTOM")
            {
                throw new InvalidOperationException("AIDT运行包目录或配方顺序校验开关未正确复制。");
            }
            parameters.ProductionConfig.RequireSopSequenceCheck = true;
            parameters.PlcVariables.IpAddress = "192.168.1.10";
            parameters.Plc2Variables.IpAddress = "192.168.1.11";
            parameters.PlcVariables.StartWorkAddress = "DB10.2.0";
            parameters.Plc2Variables.StartWorkAddress = "DB10.2.0";
            parameters.PlcVariables.CycleResultCodeAddress = "DB10.14";
            parameters.Plc2Variables.CycleResultCodeAddress = "DB10.14";
            parameters.PlcVariables.Gun3RivetIndexAddress = "DB10.264";
            parameters.PlcVariables.Gun3StateAddress = "DB10.266.2";
            parameters.Plc2Variables.Gun3RivetIndexAddress = "DB20.264";
            parameters.Plc2Variables.Gun3StateAddress = "DB20.266.2";
            parameters.PlcVariables.GunRivetResultAddress = "DB10.264";
            parameters.PlcVariables.Gun2RivetResultAddress = "DB10.266";
            parameters.PlcVariables.Gun3RivetResultAddress = "DB10.268";
            parameters.Plc2Variables.GunRivetResultAddress = "DB20.264";
            parameters.Plc2Variables.Gun2RivetResultAddress = "DB20.266";
            parameters.Plc2Variables.Gun3RivetResultAddress = "DB20.268";
            var integrationClone = parameters.Clone();
            var integrationWorkpieceA = integrationClone.WorkpieceSlots.First(item => item.SlotId == "A");
            integrationWorkpieceA.PositioningMode = WorkpiecePositioningMode.固定坐标定位;
            var configurablePlcAddressNames = new[]
            {
                nameof(PlcVariables.CarModelAddress),
                nameof(PlcVariables.RivetTotalAddress),
                nameof(PlcVariables.StartWorkAddress),
                nameof(PlcVariables.EndWorkAddress),
                nameof(PlcVariables.GunRivetIndexAddress),
                nameof(PlcVariables.GunStateAddress),
                nameof(PlcVariables.Gun2RivetIndexAddress),
                nameof(PlcVariables.Gun2StateAddress),
                nameof(PlcVariables.Gun3RivetIndexAddress),
                nameof(PlcVariables.Gun3StateAddress),
                nameof(PlcVariables.GunRivetResultAddress),
                nameof(PlcVariables.Gun2RivetResultAddress),
                nameof(PlcVariables.Gun3RivetResultAddress),
                nameof(PlcVariables.CycleResultCodeAddress),
                nameof(PlcVariables.ResultValidAddress),
                nameof(PlcVariables.VisionReadyAddress)
            };
            var plcAddressProperties = System.ComponentModel.TypeDescriptor.GetProperties(plc1Variables);
            if (configurablePlcAddressNames.Any(name => plcAddressProperties[name] == null || !plcAddressProperties[name].IsBrowsable)
                || configurablePlcAddressNames.Any(name => !object.Equals(
                    plcAddressProperties[name].GetValue(plc1Variables),
                    plcAddressProperties[name].GetValue(integrationClone.PlcVariables)))
                || configurablePlcAddressNames.Any(name => !object.Equals(
                    plcAddressProperties[name].GetValue(plc2Variables),
                    plcAddressProperties[name].GetValue(integrationClone.Plc2Variables))))
            {
                throw new InvalidOperationException("双S7-1500通用地址未全部显示在参数设置中或克隆结果不一致。");
            }
            if (integrationClone.PlcVariables.IpAddress != "192.168.1.10"
                || integrationClone.Plc2Variables.IpAddress != "192.168.1.11"
                || integrationClone.PlcVariables.StartWorkAddress != "DB10.2.0"
                || integrationClone.Plc2Variables.StartWorkAddress != "DB10.2.0"
                || integrationClone.PlcVariables.CycleResultCodeAddress != "DB10.14"
                || integrationClone.Plc2Variables.CycleResultCodeAddress != "DB10.14")
            {
                throw new InvalidOperationException("双S7-1500可配置地址克隆验证失败。");
            }
            var plcRoundTripPath = Path.Combine(Path.GetTempPath(), "sop-plc-address-" + Guid.NewGuid().ToString("N") + ".json");
            var buildPlcIntegrationKey = typeof(FrmMain).GetMethod("BuildRuntimeIntegrationKey",
                System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
            if (buildPlcIntegrationKey == null)
            {
                throw new InvalidOperationException("PLC配置指纹方法不存在。");
            }
            var originalPlcIntegrationKey = buildPlcIntegrationKey.Invoke(null,
                new object[] { integrationClone.PlcVariables, integrationClone.Plc2Variables }) as string;
            foreach (var plcIndex in new[] { 1, 2 })
            {
                foreach (var addressName in new[] { nameof(PlcVariables.Gun3RivetIndexAddress), nameof(PlcVariables.Gun3StateAddress),
                    nameof(PlcVariables.GunRivetResultAddress), nameof(PlcVariables.Gun2RivetResultAddress), nameof(PlcVariables.Gun3RivetResultAddress) })
                {
                    var changedPlc1 = integrationClone.PlcVariables.Clone();
                    var changedPlc2 = integrationClone.Plc2Variables.Clone();
                    var changedPlc = plcIndex == 1 ? changedPlc1 : changedPlc2;
                    plcAddressProperties[addressName].SetValue(changedPlc,
                        addressName == nameof(PlcVariables.Gun3StateAddress) ? "DB30.266.2" : "DB30.264");
                    var changedKey = buildPlcIntegrationKey.Invoke(null, new object[] { changedPlc1, changedPlc2 }) as string;
                    if (string.IsNullOrEmpty(changedKey) || changedKey == originalPlcIntegrationKey)
                    {
                        throw new InvalidOperationException(string.Format("PLC{0}的{1}变更未更新通讯配置指纹。", plcIndex, addressName));
                    }
                }
            }
            try
            {
                XmlHelper.SaveObjToJson(integrationClone, plcRoundTripPath);
                var reloadedParameters = XmlHelper.LoadObjFromJson<ProjectParameters>(plcRoundTripPath);
                if (reloadedParameters == null
                    || reloadedParameters.PlcVariables == null
                    || reloadedParameters.Plc2Variables == null
                    || reloadedParameters.PlcVariables.IpAddress != "192.168.1.10"
                    || reloadedParameters.Plc2Variables.IpAddress != "192.168.1.11"
                     || reloadedParameters.PlcVariables.StartWorkAddress != "DB10.2.0"
                     || reloadedParameters.Plc2Variables.StartWorkAddress != "DB10.2.0"
                     || reloadedParameters.PlcVariables.Gun3RivetIndexAddress != "DB10.264"
                     || reloadedParameters.PlcVariables.Gun3StateAddress != "DB10.266.2"
                     || reloadedParameters.Plc2Variables.Gun3RivetIndexAddress != "DB20.264"
                     || reloadedParameters.Plc2Variables.Gun3StateAddress != "DB20.266.2"
                     || reloadedParameters.PlcVariables.GunRivetResultAddress != "DB10.264"
                     || reloadedParameters.PlcVariables.Gun2RivetResultAddress != "DB10.266"
                     || reloadedParameters.PlcVariables.Gun3RivetResultAddress != "DB10.268"
                     || reloadedParameters.Plc2Variables.GunRivetResultAddress != "DB20.264"
                     || reloadedParameters.Plc2Variables.Gun2RivetResultAddress != "DB20.266"
                     || reloadedParameters.Plc2Variables.Gun3RivetResultAddress != "DB20.268"
                     || reloadedParameters.PlcVariables.CycleResultCodeAddress != "DB10.14"
                      || reloadedParameters.Plc2Variables.CycleResultCodeAddress != "DB10.14"
                      || reloadedParameters.ProductionConfig.AidtRuntimePackageDirectory != @"D:\AIDT\CUSTOM"
                      || reloadedParameters.WorkpieceSlots.First(item => item.SlotId == "A").PositioningMode
                         != WorkpiecePositioningMode.固定坐标定位)
                {
                    throw new InvalidOperationException("AIDT运行包目录或双S7-1500可配置地址JSON保存和加载验证失败。");
                }
            }
            finally
            {
                if (File.Exists(plcRoundTripPath))
                {
                    File.Delete(plcRoundTripPath);
                }
            }
            using (var configForm = new FrmConfig(integrationClone, "SMOKE"))
            {
                var configTree = configForm.Controls.Find("treeView1", true).FirstOrDefault() as TreeView;
                var productionNode = configTree?.Nodes.Cast<TreeNode>()
                    .FirstOrDefault(node => string.Equals(node.Text, "生产参数", StringComparison.Ordinal));
                var workpieceRootNode = configTree?.Nodes.Cast<TreeNode>()
                    .FirstOrDefault(node => string.Equals(node.Text, "工件与拉铆枪", StringComparison.Ordinal));
                var workpieceANode = workpieceRootNode?.Nodes.Cast<TreeNode>()
                    .FirstOrDefault(node => node.Tag is WorkpieceSlotDefinition workpiece && workpiece.SlotId == "A");
                var aidtDirectoryProperty = productionNode == null
                    ? null
                    : System.ComponentModel.TypeDescriptor.GetProperties(productionNode.Tag)[nameof(ProductionConfig.AidtRuntimePackageDirectory)];
                var positioningModeProperty = workpieceANode == null
                    ? null
                    : System.ComponentModel.TypeDescriptor.GetProperties(workpieceANode.Tag)[nameof(WorkpieceSlotDefinition.PositioningMode)];
                if (configTree == null
                    || !configTree.Nodes.Cast<TreeNode>().Any(node => node.Text.StartsWith("PLC1", StringComparison.Ordinal))
                    || !configTree.Nodes.Cast<TreeNode>().Any(node => node.Text.StartsWith("PLC2", StringComparison.Ordinal))
                    || aidtDirectoryProperty == null
                    || !aidtDirectoryProperty.IsBrowsable
                    || aidtDirectoryProperty.DisplayName != "AIDT运行包目录"
                    || aidtDirectoryProperty.Category != "AIDT服务"
                    || positioningModeProperty == null
                    || !positioningModeProperty.IsBrowsable
                    || positioningModeProperty.DisplayName != "定位模式"
                    || positioningModeProperty.Category != "定位策略")
                {
                    throw new InvalidOperationException("参数设置未显示双PLC节点、AIDT运行包目录或工件定位模式。");
                }
            }
            var fixedCoordinateParameters = new ProjectParameters();
            ProjectConfigurationNormalizer.Normalize(fixedCoordinateParameters);
            fixedCoordinateParameters.WorkpieceSlots.First(item => item.SlotId == "A").PositioningMode =
                WorkpiecePositioningMode.固定坐标定位;
            fixedCoordinateParameters.SopActions.Add(new SopActionItem
            {
                StepNo = 1,
                Enabled = true,
                ActionName = "固定孔位",
                Roi = new Common.Models.HoleRoiDefinition
                {
                    HoleId = "H-FIX",
                    HoleName = "固定孔位",
                    X = 100,
                    Y = 200,
                    Width = 40,
                    Height = 60
                }
            });
            ProjectConfigurationNormalizer.Normalize(fixedCoordinateParameters);
            var fixedCoordinatePolygons = FrmMain.CreateFixedCoordinateHolePolygons(fixedCoordinateParameters, "CAM1");
            var normalizedFixedRoi = fixedCoordinateParameters.SopActions[0]
                .GetCameraObservation("CAM1", false).Roi;
            IReadOnlyList<PointF> fixedHolePolygon;
            if (!FrmMain.IsFixedCoordinatePositioning(fixedCoordinateParameters, "A")
                || !fixedCoordinatePolygons.TryGetValue("H-FIX", out fixedHolePolygon)
                || fixedHolePolygon.Count != 4
                || fixedHolePolygon[0] != new PointF(normalizedFixedRoi.X, normalizedFixedRoi.Y)
                || fixedHolePolygon[2] != new PointF(
                    normalizedFixedRoi.X + normalizedFixedRoi.Width,
                    normalizedFixedRoi.Y + normalizedFixedRoi.Height)
                || fixedCoordinateParameters.Clone().WorkpieceSlots.First(item => item.SlotId == "A").PositioningMode
                   != WorkpiecePositioningMode.固定坐标定位)
            {
                throw new InvalidOperationException("固定坐标定位模式或项目ROI多边形验证失败。");
            }
            fixedCoordinateParameters.WorkpieceSlots.First(item => item.SlotId == "A").PositioningMode =
                (WorkpiecePositioningMode)999;
            ProjectConfigurationNormalizer.Normalize(fixedCoordinateParameters);
            if (fixedCoordinateParameters.WorkpieceSlots.First(item => item.SlotId == "A").PositioningMode
                != WorkpiecePositioningMode.四角点动态定位)
            {
                throw new InvalidOperationException("无效定位模式没有安全恢复为四角点动态定位。");
            }
            if (parameters.Cameras.Count != 4 || parameters.Cameras.Count(item => item.Enabled) != 2)
            {
                throw new InvalidOperationException("多相机默认配置迁移失败。");
            }
            ProjectConfigurationNormalizer.FindCamera(parameters, "CAM2").Device.DeviceAddress = "192.168.1.65";
            ProjectConfigurationNormalizer.FindCamera(parameters, "CAM3").Enabled = true;
            ProjectConfigurationNormalizer.FindCamera(parameters, "CAM4").Enabled = true;
            ProjectConfigurationNormalizer.FindCamera(parameters, "CAM1").WorkpieceSlotId = "B";
            ProjectConfigurationNormalizer.FindCamera(parameters, "CAM4").WorkpieceSlotId = "A";
            ProjectConfigurationNormalizer.Normalize(parameters);
            if (ProjectConfigurationNormalizer.ValidateProductionTopology(parameters).Count != 0
                || parameters.WorkpieceSlots.Count(item => item.Enabled) != 2
                || ProjectConfigurationNormalizer.FindCamera(parameters, "CAM1").WorkpieceSlotId != "A"
                || ProjectConfigurationNormalizer.FindCamera(parameters, "CAM2").WorkpieceSlotId != "A"
                || ProjectConfigurationNormalizer.FindCamera(parameters, "CAM3").WorkpieceSlotId != "B"
                || ProjectConfigurationNormalizer.FindCamera(parameters, "CAM4").WorkpieceSlotId != "B")
            {
                throw new InvalidOperationException("PLC1-CAM1/2、PLC2-CAM3/4固定拓扑验证失败。");
            }

            var fusion = new MultiCameraEvidenceFusionService().Fuse(
                "SMOKE-EVENT",
                "A",
                "H01",
                new[]
                {
                    new CameraStepEvidence { CameraId = "CAM1", Status = CameraEvidenceStatus.Invalid },
                    new CameraStepEvidence { CameraId = "CAM2", Status = CameraEvidenceStatus.Pass, HoleId = "H01", Confidence = 0.9D }
                });
            if (fusion.Status != CameraEvidenceStatus.Pass || fusion.ConfirmedCameraId != "CAM2")
            {
                throw new InvalidOperationException("双相机任意一路确认融合失败。");
            }

            const string fullResultJson = "{\"device_id\":\"device_a\",\"ready\":true,\"expected_sequence\":2,\"confirmed_count\":1,\"total_holes\":54,\"progress_text\":\"1/54\",\"camera_results\":{\"cam1\":{\"request_id\":\"cam1-test-1\",\"available\":true,\"fresh\":true,\"online\":true,\"mapping_valid\":true,\"jd_points\":[[0,0],[100,0],[100,100],[0,100]],\"mapped_holes\":[{\"hole_id\":\"KON_001\",\"sequence\":1,\"center_xy\":[50,50],\"polygon_xy\":[[40,40],[60,40],[60,60],[40,60]]}],\"tool_detections\":[{\"tip_xy\":[50,50],\"score\":0.95}]}},\"hole_states\":[{\"sequence\":1,\"device_confirmed\":true,\"status\":\"confirmed\",\"confirmed_by\":[\"cam1\"]}]}";
            var fullResult = AidtSopBusinessState.Parse("boot-test", 12, true, fullResultJson);
            if (!fullResult.Ready
                || fullResult.Cursor != 12
                || fullResult.CameraRequestIds["cam1"] != "cam1-test-1"
                || !fullResult.CameraMappings["cam1"].MappingValid
                || fullResult.CameraMappings["cam1"].JdPoints.Count != 4
                || fullResult.CameraMappings["cam1"].MappedHoles.Count != 1
                || fullResult.CameraMappings["cam1"].ToolDetections.Count != 1
                || fullResult.HoleStates.Count != 1
                || !fullResult.HoleStates[0].DeviceConfirmed)
            {
                throw new InvalidOperationException("AIDT完整SOP业务字段解析验证失败。");
            }

            var mappingActions = Enumerable.Range(1, 54).Select(sequence => new SopActionItem
            {
                StepNo = sequence,
                LaneId = 1,
                LaneOrder = sequence,
                Enabled = true,
                ActionName = "孔位" + sequence,
                Roi = new SOPMistakeProofing.Common.Models.HoleRoiDefinition { HoleId = "H" + sequence.ToString("00") }
            }).ToList();
            var aidtHoleMap = AidtProjectHoleMap.Create(mappingActions, 54);
            var allConfirmedJson = string.Format(
                "{{\"device_id\":\"device_a\",\"ready\":true,\"confirmed_count\":54,\"total_holes\":54,\"progress_text\":\"54/54\",\"hole_states\":[{0}]}}",
                string.Join(",", Enumerable.Range(1, 54).Select(sequence => string.Format(
                    "{{\"sequence\":{0},\"device_confirmed\":true,\"status\":\"confirmed\"}}",
                    sequence))));
            if (aidtHoleMap.Count != 54
                || !aidtHoleMap.IsComplete(AidtSopBusinessState.Parse("boot-test", 13, false, allConfirmedJson)))
            {
                throw new InvalidOperationException("AIDT物理孔位到项目54孔闭环映射验证失败。");
            }

            var pixels = new byte[120 * 100 * 3 / 2];
            Array.Fill(pixels, (byte)40);
            for (var x = 25; x <= 85; x++)
            {
                pixels[27 * 120 + x] = 220;
                pixels[77 * 120 + x] = 220;
            }
            for (var y = 27; y <= 77; y++)
            {
                pixels[y * 120 + 25] = 220;
                pixels[y * 120 + 85] = 220;
            }
            var localization = new WorkpieceTranslationLocator().Locate(
                new DecodedVideoFrameEventArgs(pixels, 120, 100, DateTime.UtcNow),
                new WorkpieceLocalizationDefinition
                {
                    Enabled = true,
                    SearchRadiusPixels = 12,
                    MinimumValidCorners = 2,
                    MinimumCornerScore = 500D,
                    MaximumCornerResidualPixels = 3D,
                    ReferenceCorners = new List<ImagePointDefinition>
                    {
                        new ImagePointDefinition { X = 20, Y = 20 },
                        new ImagePointDefinition { X = 80, Y = 70 }
                    }
                });
            if (!localization.IsValid
                || Math.Abs(localization.OffsetX - 5F) > 2F
                || Math.Abs(localization.OffsetY - 7F) > 2F)
            {
                throw new InvalidOperationException("工件角点平移定位验证失败：" + localization.Reason);
            }

            ReferenceToLiveCoordinateMapper coordinateMapper;
            string coordinateReason;
            if (!ReferenceToLiveCoordinateMapper.TryCreate(
                    new[]
                    {
                        new PointF(0F, 0F), new PointF(100F, 0F),
                        new PointF(100F, 100F), new PointF(0F, 100F)
                    },
                    new[]
                    {
                        new PointF(20F, 30F), new PointF(220F, 30F),
                        new PointF(220F, 130F), new PointF(20F, 130F)
                    },
                    out coordinateMapper,
                    out coordinateReason))
            {
                throw new InvalidOperationException("四点坐标转换创建失败：" + coordinateReason);
            }
            IReadOnlyList<PointF> mappedPolygon;
            if (!coordinateMapper.TryTransformRoi(
                    new SOPMistakeProofing.Common.Models.HoleRoiDefinition { X = 40, Y = 40, Width = 20, Height = 20 },
                    out mappedPolygon)
                || !ReferenceToLiveCoordinateMapper.Contains(mappedPolygon, new PointF(120F, 80F))
                || ReferenceToLiveCoordinateMapper.Contains(mappedPolygon, new PointF(30F, 40F)))
            {
                throw new InvalidOperationException("参考ROI到实际图的单应转换或枪嘴点内判断失败。");
            }

            IReadOnlyDictionary<string, AidtMappedHoleState> geometricAssignments;
            double averageGeometricResidual;
            double maximumGeometricResidual;
            string geometricReason;
            if (!GeometricHoleAssignment.TryAssign(
                    new[]
                    {
                        new KeyValuePair<string, PointF>("H01", new PointF(10F, 10F)),
                        new KeyValuePair<string, PointF>("H02", new PointF(90F, 10F)),
                        new KeyValuePair<string, PointF>("H03", new PointF(90F, 90F)),
                        new KeyValuePair<string, PointF>("H04", new PointF(10F, 90F))
                    },
                    new[]
                    {
                        new AidtMappedHoleState { Sequence = 40, Center = new PointF(220F, 130F) },
                        new AidtMappedHoleState { Sequence = 10, Center = new PointF(20F, 30F) },
                        new AidtMappedHoleState { Sequence = 30, Center = new PointF(20F, 130F) },
                        new AidtMappedHoleState { Sequence = 20, Center = new PointF(220F, 30F) }
                    },
                    out geometricAssignments,
                    out averageGeometricResidual,
                    out maximumGeometricResidual,
                    out geometricReason)
                || geometricAssignments["H01"].Sequence != 10
                || geometricAssignments["H02"].Sequence != 20
                || geometricAssignments["H03"].Sequence != 40
                || geometricAssignments["H04"].Sequence != 30)
            {
                throw new InvalidOperationException("不依赖AIDT顺序的孔位几何匹配失败：" + geometricReason);
            }

            var steps = new[]
            {
                new SopActionItem
                {
                    StepNo = 1,
                    ActionName = "H01",
                    Enabled = true,
                    Roi = new SOPMistakeProofing.Common.Models.HoleRoiDefinition
                    {
                        HoleId = "H01", X = 10, Y = 10, Width = 20, Height = 20
                    }
                },
                new SopActionItem
                {
                    StepNo = 2,
                    ActionName = "H02",
                    Enabled = true,
                    Roi = new SOPMistakeProofing.Common.Models.HoleRoiDefinition
                    {
                        HoleId = "H02", X = 40, Y = 10, Width = 20, Height = 20
                    }
                }
            };
            var machineA = new SopSequenceStateMachine(steps);
            var machineB = new SopSequenceStateMachine(steps);
            machineA.ProcessAction(new RivetingActionEvent { HoleId = "H01", StepNo = 1, IsValid = true });
            if (machineA.CurrentStepNo != 2 || machineB.CurrentStepNo != 1)
            {
                throw new InvalidOperationException("双工件独立SOP状态机验证失败。");
            }

            steps[0].Roi.MinStayMs = 400;
            var virtualModel = new VirtualRivetingModel(steps.Take(1));
            RivetingActionEvent virtualCompletedEvent = null;
            var virtualTimestamp = DateTime.UnixEpoch;
            for (var frameIndex = 0; frameIndex < 12 && virtualCompletedEvent == null; frameIndex++)
            {
                var virtualResult = virtualModel.ProcessFrame(virtualTimestamp.AddMilliseconds(frameIndex * 200));
                virtualCompletedEvent = virtualResult.JudgeResult.CompletedEvent;
            }
            if (virtualCompletedEvent == null || !virtualCompletedEvent.IsValid || virtualCompletedEvent.HoleId != "H01")
            {
                throw new InvalidOperationException("离线虚拟模型未按外圈、核心、停留、离开流程生成有效动作。");
            }

            var dualLaneSteps = new[]
            {
                new SopActionItem
                {
                    StepNo = 1, LaneId = 1, LaneOrder = 1, ActionName = "H01", Enabled = true,
                    Roi = new SOPMistakeProofing.Common.Models.HoleRoiDefinition { HoleId = "H01", X = 10, Y = 10, Width = 20, Height = 20 }
                },
                new SopActionItem
                {
                    StepNo = 2, LaneId = 2, LaneOrder = 1, ActionName = "H31", Enabled = true,
                    Roi = new SOPMistakeProofing.Common.Models.HoleRoiDefinition { HoleId = "H31", X = 10, Y = 40, Width = 20, Height = 20 }
                },
                new SopActionItem
                {
                    StepNo = 3, LaneId = 1, LaneOrder = 2, ActionName = "H02", Enabled = true,
                    Roi = new SOPMistakeProofing.Common.Models.HoleRoiDefinition { HoleId = "H02", X = 40, Y = 10, Width = 20, Height = 20 }
                },
                new SopActionItem
                {
                    StepNo = 4, LaneId = 2, LaneOrder = 2, ActionName = "H32", Enabled = true,
                    Roi = new SOPMistakeProofing.Common.Models.HoleRoiDefinition { HoleId = "H32", X = 40, Y = 40, Width = 20, Height = 20 }
                }
            };
            var recoveryMachine = new SopSequenceStateMachine(dualLaneSteps);
            var wrongLaneOrder = recoveryMachine.ProcessAction(
                new RivetingActionEvent { HoleId = "H02", StepNo = 3, IsValid = true });
            if (!wrongLaneOrder.IsTentative
                || wrongLaneOrder.ActionAccepted
                || wrongLaneOrder.SkippedHoleIds.Count != 0
                || !recoveryMachine.GetTentativeHoleIds().Contains("H02")
                || !recoveryMachine.GetPendingHoleIds().Contains("H01")
                || !recoveryMachine.GetPendingHoleIds().Contains("H02")
                || recoveryMachine.GetCurrentStep(1)?.Roi?.HoleId != "H01")
            {
                throw new InvalidOperationException("提前停留没有保持待定或错误推进当前步骤。");
            }
            var recoveredEarlierHole = recoveryMachine.ProcessAction(
                new RivetingActionEvent { HoleId = "H01", StepNo = 1, IsValid = true });
            var confirmedLaterHole = recoveryMachine.ProcessAction(
                new RivetingActionEvent { HoleId = "H02", StepNo = 3, IsValid = true });
            if (!recoveredEarlierHole.IsOk
                || recoveredEarlierHole.IsSupplementalStay
                || confirmedLaterHole.ResultType != SopSequenceResultType.StepOk
                || recoveryMachine.GetTentativeHoleIds().Contains("H02")
                || recoveryMachine.GetCurrentStep(1) != null)
            {
                throw new InvalidOperationException("提前孔位在轮到后再次停留时没有转为正常完成。");
            }

            var nonCascadingSteps = new[]
            {
                new SopActionItem
                {
                    StepNo = 1, LaneId = 1, LaneOrder = 1, ActionName = "H01", Enabled = true,
                    Roi = new Common.Models.HoleRoiDefinition { HoleId = "H01", X = 10, Y = 10, Width = 20, Height = 20 }
                },
                new SopActionItem
                {
                    StepNo = 2, LaneId = 1, LaneOrder = 2, ActionName = "H02", Enabled = true,
                    Roi = new Common.Models.HoleRoiDefinition { HoleId = "H02", X = 40, Y = 10, Width = 20, Height = 20 }
                },
                new SopActionItem
                {
                    StepNo = 3, LaneId = 1, LaneOrder = 3, ActionName = "H03", Enabled = true,
                    Roi = new Common.Models.HoleRoiDefinition { HoleId = "H03", X = 70, Y = 10, Width = 20, Height = 20 }
                }
            };
            var nonCascadingMachine = new SopSequenceStateMachine(nonCascadingSteps);
            var sequenceEarly = nonCascadingMachine.ProcessAction(
                new RivetingActionEvent { HoleId = "H03", StepNo = 3, IsValid = true });
            var followingStay = nonCascadingMachine.ProcessAction(
                new RivetingActionEvent { HoleId = "H02", StepNo = 2, IsValid = true });
            var firstOrderedStay = nonCascadingMachine.ProcessAction(
                new RivetingActionEvent { HoleId = "H01", StepNo = 1, IsValid = true });
            if (!sequenceEarly.IsTentative
                || !followingStay.IsTentative
                || !firstOrderedStay.IsOk
                || nonCascadingMachine.IsCompleted
                || !nonCascadingMachine.GetTentativeHoleIds().OrderBy(id => id).SequenceEqual(new[] { "H02", "H03" })
                || nonCascadingMachine.GetMissingHoleIds().Count != 0
                || nonCascadingMachine.GetCurrentStep(1)?.HoleId != "H02")
            {
                throw new InvalidOperationException("逆序停留没有保留为最终待确认顺序证据。");
            }
            var confirmedSecondStay = nonCascadingMachine.ProcessAction(
                new RivetingActionEvent { HoleId = "H02", StepNo = 2, IsValid = true });
            var confirmedThirdStay = nonCascadingMachine.ProcessAction(
                new RivetingActionEvent { HoleId = "H03", StepNo = 3, IsValid = true });
            var repeatedAfterCompletion = nonCascadingMachine.ProcessAction(
                new RivetingActionEvent { HoleId = "H03", StepNo = 3, IsValid = true });
            if (!confirmedSecondStay.IsOk
                || confirmedThirdStay.ResultType != SopSequenceResultType.Completed
                || !repeatedAfterCompletion.IsOk
                || repeatedAfterCompletion.ActionAccepted
                || nonCascadingMachine.GetTentativeHoleIds().Count != 0
                || !nonCascadingMachine.IsCompleted)
            {
                throw new InvalidOperationException("按顺序再次停留没有清除候选或重复停留改变了最终结果。");
            }

            var completenessMachine = new SopSequenceStateMachine(dualLaneSteps, false);
            var completenessLaterHole = completenessMachine.ProcessAction(
                new RivetingActionEvent { HoleId = "H02", StepNo = 3, IsValid = true });
            completenessMachine.ProcessAction(new RivetingActionEvent { HoleId = "H32", StepNo = 4, IsValid = true });
            var completenessRepeatedHole = completenessMachine.ProcessAction(
                new RivetingActionEvent { HoleId = "H02", StepNo = 3, IsValid = true });
            completenessMachine.ProcessAction(new RivetingActionEvent { HoleId = "H31", StepNo = 2, IsValid = true });
            var completenessFinished = completenessMachine.ProcessAction(
                new RivetingActionEvent { HoleId = "H01", StepNo = 1, IsValid = true });
            if (!completenessLaterHole.IsOk
                || !completenessRepeatedHole.IsOk
                || completenessLaterHole.SkippedHoleIds.Count != 0
                || completenessFinished.ResultType != SopSequenceResultType.Completed
                || completenessMachine.GetPendingHoleIds().Count != 0)
            {
                throw new InvalidOperationException("配方完整性模式未能忽略顺序并独立累计全部孔位。");
            }

            var dualLaneMachine = new SopSequenceStateMachine(dualLaneSteps);
            var lane2First = dualLaneMachine.ProcessAction(
                new RivetingActionEvent { HoleId = "H31", StepNo = 2, IsValid = true });
            var lane1First = dualLaneMachine.ProcessAction(
                new RivetingActionEvent { HoleId = "H01", StepNo = 1, IsValid = true });
            var lane1Second = dualLaneMachine.ProcessAction(
                new RivetingActionEvent { HoleId = "H02", StepNo = 3, IsValid = true });
            var lane2Second = dualLaneMachine.ProcessAction(
                new RivetingActionEvent { HoleId = "H32", StepNo = 4, IsValid = true });
            if (lane2First.LaneId != 2
                || lane1First.LaneId != 1
                || lane1Second.ResultType != SopSequenceResultType.StepOk
                || lane2Second.ResultType != SopSequenceResultType.Completed
                || !dualLaneMachine.IsCompleted)
            {
                throw new InvalidOperationException("单工件双通路独立顺序验证失败。");
            }
            if (FrmMain.HasSatisfiedTipHold(1, DateTime.UnixEpoch, DateTime.UnixEpoch, 500, 200)
                || FrmMain.HasSatisfiedTipHold(2, DateTime.UnixEpoch, DateTime.UnixEpoch.AddMilliseconds(200), 500, 200)
                || !FrmMain.HasSatisfiedTipHold(3, DateTime.UnixEpoch, DateTime.UnixEpoch.AddMilliseconds(400), 500, 200))
            {
                throw new InvalidOperationException("离线抽帧停留覆盖时间验证失败。");
            }
            VerifyGunTipTrackingAndDwellGate();
            VerifySimplifiedDetectionLogs();
            var singleWorkerMachine = new SopSequenceStateMachine(dualLaneSteps);
            singleWorkerMachine.ProcessAction(new RivetingActionEvent { HoleId = "H01", IsValid = true });
            singleWorkerMachine.ProcessAction(new RivetingActionEvent { HoleId = "H02", IsValid = true });
            singleWorkerMachine.ProcessAction(new RivetingActionEvent { HoleId = "H31", IsValid = true });
            var singleWorkerCompleted = singleWorkerMachine.ProcessAction(
                new RivetingActionEvent { HoleId = "H32", IsValid = true });
            if (singleWorkerCompleted.ResultType != SopSequenceResultType.Completed)
            {
                throw new InvalidOperationException("单工人依次完成两条通路验证失败。");
            }
            var twoGunDetections = new[]
            {
                new YoloDetectionBox(0, "maoqiang", 0.91F, new RectangleF(0, 0, 20, 20), new PointF(11, 12), 0.95F),
                new YoloDetectionBox(0, "maoqiang", 0.88F, new RectangleF(30, 0, 20, 20), new PointF(41, 12), 0.90F),
                new YoloDetectionBox(1, "jd", 0.99F, new RectangleF(60, 0, 20, 20), new PointF(70, 10), 0.99F)
            };
            var twoGunTips = FrmMain.SelectSynchronousGunTips(twoGunDetections);
            var highDetectionConfidenceGunTips = FrmMain.SelectSynchronousGunTips(twoGunDetections, 0.90D, 0D);
            var highKeypointConfidenceGunTips = FrmMain.SelectSynchronousGunTips(twoGunDetections, 0D, 0.92D);
            var workAreaFilteredDetections = FrmMain.FilterDetectionsByWorkAreaX(twoGunDetections, 20, 50);
            var reversedWorkAreaFilteredDetections = FrmMain.FilterDetectionsByWorkAreaX(twoGunDetections, 50, 20);
            var acceptedCorner = new YoloDetectionBox(
                1, "jd", 0.90F, new RectangleF(60, 0, 20, 20), new PointF(70, 10), 0.95F);
            var lowBoxConfidenceCorner = new YoloDetectionBox(
                1, "jd", 0.49F, new RectangleF(60, 0, 20, 20), new PointF(70, 10), 0.95F);
            var lowKeypointConfidenceCorner = new YoloDetectionBox(
                1, "jd", 0.95F, new RectangleF(60, 0, 20, 20), new PointF(70, 10), 0.49F);
            var workpiecePolygon = new[]
            {
                new PointF(0F, 0F),
                new PointF(100F, 0F),
                new PointF(100F, 100F),
                new PointF(0F, 100F)
            };
            if (twoGunTips.Count != 2
                || twoGunTips.All(point => point.X < 30F)
                || twoGunTips.All(point => point.X > 30F)
                || highDetectionConfidenceGunTips.Count != 1
                || highKeypointConfidenceGunTips.Count != 1
                || workAreaFilteredDetections.Count != 1
                || reversedWorkAreaFilteredDetections.Count != 1
                || Math.Abs(workAreaFilteredDetections[0].Keypoint.Value.X - 41F) > 0.001F
                || !FrmMain.IsAcceptedCornerDetection(acceptedCorner, 0.50D)
                || FrmMain.IsAcceptedCornerDetection(lowBoxConfidenceCorner, 0.50D)
                || FrmMain.IsAcceptedCornerDetection(lowKeypointConfidenceCorner, 0.50D)
                || !FrmMain.IsPointWithinExpandedQuadrilateral(workpiecePolygon, new PointF(50F, 50F), 10D)
                || !FrmMain.IsPointWithinExpandedQuadrilateral(workpiecePolygon, new PointF(110F, 50F), 10D)
                || FrmMain.IsPointWithinExpandedQuadrilateral(workpiecePolygon, new PointF(111F, 50F), 10D))
            {
                throw new InvalidOperationException("双铆枪目标框、关键点置信度或工件四边形边界过滤验证失败。");
            }

            var cycleEvaluator = new WorkpieceCycleEvaluationService();
            var cycleTime = DateTime.UtcNow;
            var okCycle = cycleEvaluator.Evaluate("A", cycleTime, cycleTime, true, true, true, string.Empty);
            var ngCycle = cycleEvaluator.Evaluate("A", cycleTime, cycleTime, false, true, true, "H02");
            var noActionNgCycle = cycleEvaluator.Evaluate("A", cycleTime, cycleTime, false, true, false, "H01");
            var noVisibilityNgCycle = cycleEvaluator.Evaluate("A", cycleTime, cycleTime, false, false, false, "H01");
            var invalidCycle = cycleEvaluator.Evaluate("A", cycleTime.AddSeconds(1), cycleTime, false, false, false, "H01");
            var completenessNgCycle = cycleEvaluator.Evaluate(
                "A", cycleTime, cycleTime, false, true, true, "H43,H47", false);
            var sequenceOnlyNgCycle = cycleEvaluator.Evaluate(
                "A", cycleTime, cycleTime, true, true, true, string.Empty, true, true, "H02");
            var tentativeSequenceNgCycle = cycleEvaluator.Evaluate(
                "A", cycleTime, cycleTime, false, true, true, string.Empty, true, true, "H02,H03");
            if (okCycle.Status != WorkpieceCycleStatus.Ok
                || ngCycle.Status != WorkpieceCycleStatus.Ng
                || noActionNgCycle.Status != WorkpieceCycleStatus.Ng
                || noVisibilityNgCycle.Status != WorkpieceCycleStatus.Ng
                || invalidCycle.Status != WorkpieceCycleStatus.Invalid
                || completenessNgCycle.Status != WorkpieceCycleStatus.Ng
                || !completenessNgCycle.Reason.Contains("H43,H47")
                || sequenceOnlyNgCycle.Status != WorkpieceCycleStatus.Ng
                || sequenceOnlyNgCycle.PendingHoleId.Length != 0
                || sequenceOnlyNgCycle.SequenceErrorHoleIds != "H02"
                || tentativeSequenceNgCycle.Status != WorkpieceCycleStatus.Ng
                || !tentativeSequenceNgCycle.Reason.Contains("只有提前停留"))
            {
                throw new InvalidOperationException("正常周期OK/NG和非法周期Invalid结算验证失败。");
            }
            if (FrmMain.ResolveReadableStatusTextColor(Color.LightGreen) != Color.FromArgb(14, 37, 51)
                || FrmMain.ResolveReadableStatusTextColor(Color.Khaki) != Color.FromArgb(14, 37, 51)
                || FrmMain.ResolveReadableStatusTextColor(Color.Red) != Color.White
                || FrmMain.ResolveReadableStatusTextColor(Color.DimGray) != Color.White
                || FrmMain.ShouldMarkAidtResultDisconnected(2, false)
                || FrmMain.ShouldMarkAidtResultDisconnected(3, true)
                || !FrmMain.ShouldMarkAidtResultDisconnected(3, false))
            {
                throw new InvalidOperationException("底部状态栏颜色或AIDT结果通道断线阈值验证失败。");
            }
            if (FrmMain.ResolveSopHoleOverlayState("待检测") != SopHoleOverlayState.Pending
                || FrmMain.ResolveSopHoleOverlayState("待补检") != SopHoleOverlayState.Pending
                || FrmMain.ResolveSopHoleOverlayState("通路1当前") != SopHoleOverlayState.Current
                || FrmMain.ResolveSopHoleOverlayState("已完成(CAM2)") != SopHoleOverlayState.Completed
                || FrmMain.ResolveSopHoleOverlayState("已完成-顺序提前(CAM2)") != SopHoleOverlayState.Abnormal
                || FrmMain.ResolveSopHoleOverlayState("未停留") != SopHoleOverlayState.Abnormal
                || Core.Camera.Services.SopHoleOverlayRenderer.ResolveStateColor(SopHoleOverlayState.Completed) != Color.LimeGreen)
            {
                throw new InvalidOperationException("视频孔位叠加状态或显示颜色映射验证失败。");
            }
            var recordingFileName = FrmMain.BuildWorkpieceRecordingFileName(
                new DateTime(2026, 8, 18, 1, 2, 3, DateTimeKind.Utc),
                "A",
                1);
            var configuredSnapshotDirectory = FrmMain.BuildDatedMediaDirectoryPath(
                @"D:\FactoryData\Snapshots",
                "Snapshots",
                new DateTime(2026, 8, 23));
            var configuredRecordingDirectory = FrmMain.BuildDatedMediaDirectoryPath(
                @"E:\FactoryData\Recordings",
                "Recordings",
                new DateTime(2026, 8, 23));
            if (!recordingFileName.Contains("WORKPIECE_A_CAM1.mp4", StringComparison.Ordinal))
            {
                throw new InvalidOperationException("工件周期录像文件名验证失败。");
            }
            if (!string.Equals(configuredSnapshotDirectory, @"D:\FactoryData\Snapshots\20260823", StringComparison.OrdinalIgnoreCase)
                || !string.Equals(configuredRecordingDirectory, @"E:\FactoryData\Recordings\20260823", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("抓图或录像自定义保存路径没有正确生成日期目录。");
            }
            if (FrmMain.ResolveWorkpieceRecordingResultDirectoryName(WorkpieceCycleStatus.Ok) != "OK"
                || FrmMain.ResolveWorkpieceRecordingResultDirectoryName(WorkpieceCycleStatus.Ng) != "NG"
                || FrmMain.ResolveWorkpieceRecordingResultDirectoryName(WorkpieceCycleStatus.Invalid) != "INVALID")
            {
                throw new InvalidOperationException("工件周期录像结果目录映射验证失败。");
            }
            var recordingArchiveTestRoot = Path.Combine(
                Path.GetTempPath(),
                "sop-recording-archive-" + Guid.NewGuid().ToString("N"));
            try
            {
                var pendingDirectory = Path.Combine(recordingArchiveTestRoot, "20260823", "PENDING");
                Directory.CreateDirectory(pendingDirectory);
                var pendingFile = Path.Combine(pendingDirectory, recordingFileName);
                File.WriteAllBytes(pendingFile, new byte[] { 1, 2, 3 });
                var archivedFile = FrmMain.ArchiveWorkpieceRecording(pendingFile, WorkpieceCycleStatus.Ng);
                if (!File.Exists(archivedFile)
                    || File.Exists(pendingFile)
                    || !string.Equals(Path.GetFileName(Path.GetDirectoryName(archivedFile)), "NG", StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException("工件周期录像没有从PENDING正确归档到NG目录。");
                }
            }
            finally
            {
                if (Directory.Exists(recordingArchiveTestRoot))
                {
                    Directory.Delete(recordingArchiveTestRoot, true);
                }
            }

            var statisticsRepository = new InMemoryWorkResultStatisticsRepository();
            var statisticsBaseTime = new DateTime(2026, 8, 17, 0, 0, 0, DateTimeKind.Utc);
            statisticsRepository.Add(new WorkResultRecord
            {
                ProjectName = "SMOKE",
                EndTimeUtc = statisticsBaseTime,
                Category = WorkResultCategory.Correct
            });
            statisticsRepository.Add(new WorkResultRecord
            {
                ProjectName = "SMOKE",
                EndTimeUtc = statisticsBaseTime.AddMinutes(1),
                Category = WorkResultCategory.Incorrect
            });
            statisticsRepository.Add(new WorkResultRecord
            {
                ProjectName = "SMOKE",
                EndTimeUtc = statisticsBaseTime.AddMinutes(2),
                Category = WorkResultCategory.DetectionException
            });
            var completeStatistics = statisticsRepository.Query(new WorkResultStatisticsQuery { ProjectName = "SMOKE" });
            var rangedStatistics = statisticsRepository.Query(new WorkResultStatisticsQuery
            {
                ProjectName = "SMOKE",
                StartTimeUtc = statisticsBaseTime.AddSeconds(30),
                EndTimeUtc = statisticsBaseTime.AddMinutes(2)
            });
            if (completeStatistics.TotalCount != 3
                || completeStatistics.CorrectCount != 1
                || completeStatistics.IncorrectCount != 1
                || completeStatistics.DetectionExceptionCount != 1
                || rangedStatistics.TotalCount != 1
                || rangedStatistics.IncorrectCount != 1)
            {
                throw new InvalidOperationException("作业统计内存仓储或时间区间查询验证失败。");
            }

            using (var form = new FrmMain())
            {
                _ = form.Handle;
                var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                var recordStatisticsMethod = form.GetType().GetMethod("RecordWorkpieceCycleStatistics", flags);
                foreach (var status in new[] { WorkpieceCycleStatus.Ok, WorkpieceCycleStatus.Ng, WorkpieceCycleStatus.Invalid })
                {
                    recordStatisticsMethod?.Invoke(form, new object[]
                    {
                        new WorkpieceCycleResult
                        {
                            Accepted = true,
                            WorkpieceSlotId = "A",
                            StartTimestamp = statisticsBaseTime,
                            EndTimestamp = statisticsBaseTime.AddMinutes((int)status),
                            Status = status,
                            Reason = "SMOKE"
                        }
                    });
                }
                var correctCountLabel = form.GetType().GetField("lbl_OKCount", flags)?.GetValue(form) as Label;
                var incorrectCountLabel = form.GetType().GetField("lbl_NGCount", flags)?.GetValue(form) as Label;
                var exceptionCountLabel = form.GetType().GetField("lbl_ErrorCount", flags)?.GetValue(form) as Label;
                var countLayout = form.GetType().GetField("tableLayoutPanel6", flags)?.GetValue(form) as TableLayoutPanel;
                if (recordStatisticsMethod == null
                    || correctCountLabel?.Text != "1"
                    || incorrectCountLabel?.Text != "1"
                    || exceptionCountLabel?.Text != "1"
                    || countLayout == null
                    || countLayout.ColumnCount != 3
                    || countLayout.Controls.Count != 3
                    || form.GetType().GetField("lbl_TotalCount", flags) != null
                    || form.GetType().GetField("chart1", flags) != null)
                {
                    throw new InvalidOperationException(string.Format(
                        "主界面三项作业计数布局验证失败：handle={0}, ok={1}, ng={2}, error={3}, columns={4}, controls={5}。",
                        form.IsHandleCreated,
                        correctCountLabel?.Text ?? "null",
                        incorrectCountLabel?.Text ?? "null",
                        exceptionCountLabel?.Text ?? "null",
                        countLayout?.ColumnCount ?? -1,
                        countLayout?.Controls.Count ?? -1));
                }
                foreach (var controlName in new[] { "pictureBox1", "pictureBox2", "pictureBox3", "pictureBox4" })
                {
                    var videoSurface = form.GetType().GetField(controlName, flags)?.GetValue(form)
                        as Common.Controls.NativeVideoPictureBox;
                    if (videoSurface == null)
                    {
                        throw new InvalidOperationException("主界面缺少原生防闪烁相机控件：" + controlName);
                    }
                    videoSurface.BeginNativeRendering();
                    if (!videoSurface.NativeRenderingActive)
                    {
                        throw new InvalidOperationException("原生视频绘制保护无法启用：" + controlName);
                    }
                    videoSurface.EndNativeRendering();
                }
                foreach (var removedControlName in new[] { "Btn_OfflineVideoTest", "Btn_TestWorkpieceAStart", "Btn_TestWorkpieceAEnd", "Btn_Start", "Btn_Stop" })
                {
                    if (form.GetType().GetField(removedControlName, flags) != null)
                    {
                        throw new InvalidOperationException("主界面仍保留已移除的顶部按钮：" + removedControlName);
                    }
                }
                foreach (var controlName in new[] { "StartDetectionToolStripMenuItem", "StopDetectionToolStripMenuItem", "ManualWorkpieceCycleToolStripMenuItem", "Btn_CaptureSnapshot", "Btn_RecordVideo" })
                {
                    if (!(form.GetType().GetField(controlName, flags)?.GetValue(form) is ToolStripMenuItem))
                    {
                        throw new InvalidOperationException("主界面缺少相机操作菜单：" + controlName);
                    }
                }
                var menuStrip = form.GetType().GetField("menuStrip1", flags)?.GetValue(form) as MenuStrip;
                var cameraOperationMenu = form.GetType().GetField("相机操作ToolStripMenuItem", flags)?.GetValue(form) as ToolStripMenuItem;
                var statisticsMenu = form.GetType().GetField("数据统计ToolStripMenuItem", flags)?.GetValue(form) as ToolStripMenuItem;
                var startDetectionMenu = form.GetType().GetField("StartDetectionToolStripMenuItem", flags)?.GetValue(form) as ToolStripMenuItem;
                var stopDetectionMenu = form.GetType().GetField("StopDetectionToolStripMenuItem", flags)?.GetValue(form) as ToolStripMenuItem;
                var manualWorkpieceCycleMenu = form.GetType().GetField("ManualWorkpieceCycleToolStripMenuItem", flags)?.GetValue(form) as ToolStripMenuItem;
                var manualStartWorkpieceAMenu = form.GetType().GetField("ManualStartWorkpieceAToolStripMenuItem", flags)?.GetValue(form) as ToolStripMenuItem;
                var manualEndWorkpieceAMenu = form.GetType().GetField("ManualEndWorkpieceAToolStripMenuItem", flags)?.GetValue(form) as ToolStripMenuItem;
                var captureMenu = form.GetType().GetField("Btn_CaptureSnapshot", flags)?.GetValue(form) as ToolStripMenuItem;
                var captureCamera12Menu = form.GetType().GetField("CaptureCamera12ToolStripMenuItem", flags)?.GetValue(form) as ToolStripMenuItem;
                var captureCamera34Menu = form.GetType().GetField("CaptureCamera34ToolStripMenuItem", flags)?.GetValue(form) as ToolStripMenuItem;
                var recordMenu = form.GetType().GetField("Btn_RecordVideo", flags)?.GetValue(form) as ToolStripMenuItem;
                var recordCamera12Menu = form.GetType().GetField("RecordCamera12ToolStripMenuItem", flags)?.GetValue(form) as ToolStripMenuItem;
                var recordCamera34Menu = form.GetType().GetField("RecordCamera34ToolStripMenuItem", flags)?.GetValue(form) as ToolStripMenuItem;
                var offlineImageMenu = form.GetType().GetField("OfflineImageInferenceToolStripMenuItem", flags)?.GetValue(form) as ToolStripMenuItem;
                var offlineImageHandler = form.GetType().GetMethod("OfflineImageInferenceToolStripMenuItem_Click", flags);
                var offlineInferenceMenu = form.GetType().GetField("OfflineVideoInferenceToolStripMenuItem", flags)?.GetValue(form) as ToolStripMenuItem;
                var showHoleStatusOverlayMenu = form.GetType().GetField("ShowHoleStatusOverlayToolStripMenuItem", flags)?.GetValue(form) as ToolStripMenuItem;
                var offlineDualVideoMenu = form.GetType().GetField("OfflineDualVideoToolStripMenuItem", flags)?.GetValue(form) as ToolStripMenuItem;
                var offlineDualVideo34Menu = form.GetType().GetField("OfflineDualVideo34ToolStripMenuItem", flags)?.GetValue(form) as ToolStripMenuItem;
                var stopOfflineMenu = form.GetType().GetField("StopOfflineVideoInferenceToolStripMenuItem", flags)?.GetValue(form) as ToolStripMenuItem;
                if (menuStrip == null
                    || !menuStrip.Items.OfType<ToolStripMenuItem>().Any(item => item.Text == "相机操作")
                    || cameraOperationMenu == null
                    || statisticsMenu == null
                    || !menuStrip.Items.Contains(statisticsMenu)
                    || statisticsMenu.Available
                    || startDetectionMenu == null
                    || stopDetectionMenu == null
                    || manualWorkpieceCycleMenu == null
                    || manualStartWorkpieceAMenu == null
                    || manualEndWorkpieceAMenu == null
                    || !cameraOperationMenu.DropDownItems.Contains(startDetectionMenu)
                    || !cameraOperationMenu.DropDownItems.Contains(stopDetectionMenu)
                    || !cameraOperationMenu.DropDownItems.Contains(manualWorkpieceCycleMenu)
                    || startDetectionMenu.Text != "开始检测"
                    || stopDetectionMenu.Text != "停止检测"
                    || manualWorkpieceCycleMenu.Text != "固定工位手动周期"
                    || !Equals(manualStartWorkpieceAMenu.Tag, "A")
                    || !Equals(manualEndWorkpieceAMenu.Tag, "A")
                    || !startDetectionMenu.Enabled
                    || stopDetectionMenu.Enabled
                    || captureMenu == null
                    || captureCamera12Menu == null
                    || captureCamera34Menu == null
                    || recordMenu == null
                    || recordCamera12Menu == null
                    || recordCamera34Menu == null
                    || offlineImageMenu == null
                    || offlineImageHandler == null
                    || offlineInferenceMenu == null
                    || showHoleStatusOverlayMenu == null
                    || !showHoleStatusOverlayMenu.Checked
                    || !showHoleStatusOverlayMenu.CheckOnClick
                    || offlineDualVideoMenu == null
                    || offlineDualVideo34Menu == null
                    || stopOfflineMenu == null
                    || captureMenu.DropDownItems.Count != 2
                    || !Equals(captureCamera12Menu.Tag, 1)
                    || !Equals(captureCamera34Menu.Tag, 3)
                    || !captureCamera12Menu.Text.Contains("相机1+相机2")
                    || !captureCamera34Menu.Text.Contains("相机3+相机4")
                    || recordMenu.DropDownItems.Count != 2
                    || !Equals(recordCamera12Menu.Tag, 1)
                    || !Equals(recordCamera34Menu.Tag, 3)
                    || !recordCamera12Menu.Text.Contains("相机1+相机2")
                    || !recordCamera34Menu.Text.Contains("相机3+相机4")
                    || offlineImageMenu.DropDownItems.Count != 0
                    || offlineInferenceMenu.DropDownItems.Count != 3
                    || !offlineDualVideoMenu.Enabled
                    || !offlineDualVideo34Menu.Enabled
                    || stopOfflineMenu.Enabled
                    || captureMenu.ForeColor != System.Drawing.Color.White
                    || recordMenu.ForeColor != System.Drawing.Color.White
                    || captureMenu.DropDownItems.Cast<ToolStripMenuItem>().Any(item => item.Enabled)
                    || recordMenu.DropDownItems.Cast<ToolStripMenuItem>().Any(item => item.Enabled))
                {
                    throw new InvalidOperationException("主界面相机操作菜单缺少双组同步抓拍、同步录像、离线读图或双视频检测入口。");
                }
                var updateDetectionMenuState = form.GetType().GetMethod("UpdateDetectionMenuState", flags);
                if (updateDetectionMenuState == null)
                {
                    throw new InvalidOperationException("主界面缺少检测菜单状态同步逻辑。");
                }
                updateDetectionMenuState.Invoke(form, new object[] { true });
                if (startDetectionMenu.Enabled || !stopDetectionMenu.Enabled
                    || startDetectionMenu.ForeColor != Color.Gray || stopDetectionMenu.ForeColor != Color.White)
                {
                    throw new InvalidOperationException("检测运行时开始与停止菜单状态不正确。");
                }
                updateDetectionMenuState.Invoke(form, new object[] { false });
                if (!startDetectionMenu.Enabled || stopDetectionMenu.Enabled
                    || startDetectionMenu.ForeColor != Color.White || stopDetectionMenu.ForeColor != Color.Gray)
                {
                    throw new InvalidOperationException("检测停止时开始与停止菜单状态不正确。");
                }

                var plc1Runtime = form.GetType().GetField("_plc1Runtime", flags)?.GetValue(form);
                var plc2Runtime = form.GetType().GetField("_plc2Runtime", flags)?.GetValue(form);
                var cameraIndexesProperty = plc1Runtime?.GetType().GetProperty("CameraIndexes");
                var plc1CameraIndexes = cameraIndexesProperty?.GetValue(plc1Runtime) as IReadOnlyList<int>;
                var plc2CameraIndexes = cameraIndexesProperty?.GetValue(plc2Runtime) as IReadOnlyList<int>;
                if (plc1CameraIndexes == null
                    || plc2CameraIndexes == null
                    || !plc1CameraIndexes.SequenceEqual(new[] { 1, 2 })
                    || !plc2CameraIndexes.SequenceEqual(new[] { 3, 4 }))
                {
                    throw new InvalidOperationException("PLC与相机组运行时映射验证失败。");
                }
                var carModelLabel = form.GetType().GetField("lbl_CarModel", flags)?.GetValue(form) as Label;
                var plc1Status = form.GetType().GetField("Ts_Plc1", flags)?.GetValue(form) as ToolStripStatusLabel;
                var plc2Status = form.GetType().GetField("Ts_Plc2", flags)?.GetValue(form) as ToolStripStatusLabel;
                var softwareVersionStatus = form.GetType().GetField("Ts_SoftwareVersion", flags)?.GetValue(form) as ToolStripStatusLabel;
                if (carModelLabel == null
                    || plc1Status == null
                    || plc2Status == null
                    || softwareVersionStatus == null
                    || softwareVersionStatus.Text != "软件版本：V" + Application.ProductVersion
                    || !softwareVersionStatus.Spring
                    || form.GetType().GetField("Chk_UseInsp", flags) != null
                    || !plc1Status.Text.Contains("CAM1+CAM2", StringComparison.Ordinal)
                    || !plc2Status.Text.Contains("CAM3+CAM4", StringComparison.Ordinal))
                {
                    throw new InvalidOperationException("PLC状态、车型显示或无效识别复选框清理验证失败。");
                }
                VerifyCameraStatusUsesLiveChannels(form);
                VerifyAidtPackageVersionDisplay(form);
                const string expectedModel = "12345678901234567890123456789012345";
                var encodedModel = new byte[37];
                encodedModel[0] = 35;
                encodedModel[1] = 35;
                System.Text.Encoding.ASCII.GetBytes(expectedModel).CopyTo(encodedModel, 2);
                if (FrmMain.DecodeSiemensString(encodedModel, 35) != expectedModel)
                {
                    throw new InvalidOperationException("西门子String[35]车型满长度解码验证失败。");
                }

                var topPanel = form.GetType().GetField("tableLayoutPanel12", flags)?.GetValue(form) as TableLayoutPanel;
                if (topPanel == null
                    || topPanel.ColumnCount != 2
                    || topPanel.Controls.Count != 2)
                {
                    throw new InvalidOperationException("顶部区域没有清除A开始、A结束及检测按钮的冗余位置。");
                }

                var appendLog = form.GetType().GetMethod("AppendLog", flags);
                var detectionLog = form.GetType().GetField("txt_SystemLog", flags)?.GetValue(form) as TextBox;
                appendLog?.Invoke(form, new object[] { "时间戳冒烟测试" });
                // 摘要日志批量提交到UI队列；先执行已排队的回调，再检查实际控件中的完整时间戳格式。
                Application.DoEvents();
                if (appendLog == null
                    || detectionLog == null
                    || !System.Text.RegularExpressions.Regex.IsMatch(
                        detectionLog.Text,
                        @"(?m)^\[\d{2}-\d{2}_\d{2}:\d{2}:\d{2}:\d{3}\] 时间戳冒烟测试\r?$"))
                {
                    throw new InvalidOperationException("检测日志日期时间格式验证失败。");
                }

                var configureGrid = form.GetType().GetMethod("ConfigureCameraGrid", flags);
                var prepareOfflinePlaybackLayout = form.GetType().GetMethod("PrepareOfflinePlaybackLayout", flags);
                var initializeCameraPreviews = form.GetType().GetMethod("InitializeCameraPreviewsOnStartup", flags);
                var initializeCameraPreviewsAndDetection = form.GetType().GetMethod("InitializeCameraPreviewsAndDetectionOnStartup", flags);
                var tryStartDetectionAfterInitialization = form.GetType().GetMethod("TryStartDetectionAfterInitialization", flags);
                var cameraGridField = form.GetType().GetField("tableLayoutPanel3", flags);
                var camera1Field = form.GetType().GetField("pictureBox1", flags);
                var camera2Field = form.GetType().GetField("pictureBox2", flags);
                var camera3Field = form.GetType().GetField("pictureBox3", flags);
                var camera4Field = form.GetType().GetField("pictureBox4", flags);
                if (configureGrid == null
                    || prepareOfflinePlaybackLayout == null
                    || initializeCameraPreviews == null
                    || initializeCameraPreviewsAndDetection == null
                    || tryStartDetectionAfterInitialization == null
                    || cameraGridField == null
                    || camera1Field == null
                    || camera2Field == null
                    || camera3Field == null
                    || camera4Field == null)
                {
                    throw new InvalidOperationException("主界面缺少动态相机布局成员。");
                }
                configureGrid.Invoke(form, new object[] { new[] { 1, 2 } });
                var cameraGrid = (TableLayoutPanel)cameraGridField.GetValue(form);
                var camera1 = (PictureBox)camera1Field.GetValue(form);
                var camera2 = (PictureBox)camera2Field.GetValue(form);
                var camera3 = (PictureBox)camera3Field.GetValue(form);
                var camera4 = (PictureBox)camera4Field.GetValue(form);
                var getControlState = typeof(Control).GetMethod(
                    "GetState",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                if (getControlState == null)
                {
                    throw new InvalidOperationException("无法读取WinForms控件自身可见状态进行布局测试。");
                }
                Func<Control, bool> isConfiguredVisible = control => (bool)getControlState.Invoke(control, new object[] { 2 });
                if (!isConfiguredVisible(camera1)
                    || !isConfiguredVisible(camera2)
                    || isConfiguredVisible(camera3)
                    || isConfiguredVisible(camera4)
                    || camera1.Dock != DockStyle.None
                    || camera2.Dock != DockStyle.None
                    || camera1.Anchor != AnchorStyles.None
                    || camera2.Anchor != AnchorStyles.None
                    || cameraGrid.GetColumnSpan(camera1) != 2
                    || cameraGrid.GetColumnSpan(camera2) != 2
                    || cameraGrid.GetColumn(camera1) != 0
                    || cameraGrid.GetRow(camera1) != 0
                    || cameraGrid.GetColumn(camera2) != 0
                    || cameraGrid.GetRow(camera2) != 1)
                {
                    throw new InvalidOperationException("单组两相机模式没有隐藏空窗口并放大为上下双画面。");
                }
                var aspectFit = FrmMain.CalculateAspectFitSize(1300, 460, 1920, 1080);
                if (aspectFit.Width != 817
                    || aspectFit.Height != 460
                    || Math.Abs(aspectFit.Width / (double)aspectFit.Height - 16D / 9D) > 0.01D)
                {
                    throw new InvalidOperationException("双画面等比例适配尺寸计算失败。");
                }

                configureGrid.Invoke(form, new object[] { new[] { 1 } });
                camera1.Image = new Bitmap(8, 8);
                prepareOfflinePlaybackLayout.Invoke(form, new object[] { new[] { 1, 2 } });
                if (camera1.Image != null
                    || !isConfiguredVisible(camera1)
                    || !isConfiguredVisible(camera2)
                    || isConfiguredVisible(camera3)
                    || isConfiguredVisible(camera4)
                    || cameraGrid.GetColumnSpan(camera1) != 2
                    || cameraGrid.GetColumnSpan(camera2) != 2)
                {
                    throw new InvalidOperationException("离线读图切换到CAM1+CAM2双视频时没有清图并恢复双窗口。");
                }

                configureGrid.Invoke(form, new object[] { new[] { 3, 4 } });
                if (isConfiguredVisible(camera1)
                    || isConfiguredVisible(camera2)
                    || !isConfiguredVisible(camera3)
                    || !isConfiguredVisible(camera4)
                    || cameraGrid.GetColumnSpan(camera3) != 2
                    || cameraGrid.GetColumnSpan(camera4) != 2
                    || cameraGrid.GetRow(camera3) != 0
                    || cameraGrid.GetRow(camera4) != 1)
                {
                    throw new InvalidOperationException("仅启用PLC2相机组时没有正确显示CAM3和CAM4双画面。");
                }

                configureGrid.Invoke(form, new object[] { new[] { 1, 2, 3, 4 } });
                if (!isConfiguredVisible(camera1)
                    || !isConfiguredVisible(camera2)
                    || !isConfiguredVisible(camera3)
                    || !isConfiguredVisible(camera4)
                    || cameraGrid.GetColumnSpan(camera1) != 1
                    || cameraGrid.GetColumnSpan(camera2) != 1
                    || cameraGrid.GetColumnSpan(camera3) != 1
                    || cameraGrid.GetColumnSpan(camera4) != 1
                    || cameraGrid.GetColumn(camera3) != 0
                    || cameraGrid.GetRow(camera3) != 1
                    || cameraGrid.GetColumn(camera4) != 1
                    || cameraGrid.GetRow(camera4) != 1)
                {
                    throw new InvalidOperationException("双组四相机模式没有恢复固定四宫格布局。");
                }

                var populateSopList = form.GetType().GetMethod("PopulateSopSequenceList", flags);
                var applyAidtState = form.GetType().GetMethod("ApplyAidtSopBusinessState", flags);
                var sopList = form.GetType().GetField("dgvWorkpieceA", flags)?.GetValue(form) as DataGridView;
                var sopTab = form.GetType().GetField("tabPage1", flags)?.GetValue(form) as TabPage;
                const string uiStateJson = "{\"device_id\":\"device_a\",\"ready\":true,\"expected_sequence\":2,\"confirmed_count\":1,\"total_holes\":54,\"progress_text\":\"1/54\",\"hole_states\":[{\"sequence\":1,\"device_confirmed\":true,\"status\":\"confirmed\"},{\"sequence\":2,\"device_confirmed\":false,\"status\":\"expected\"}]}";
                if (populateSopList == null || applyAidtState == null || sopList == null || sopTab == null)
                {
                    throw new InvalidOperationException("主界面缺少AIDT中性结果接收成员。");
                }
                populateSopList.Invoke(form, new object[] { mappingActions });
                applyAidtState.Invoke(form, new object[] { AidtSopBusinessState.Parse("boot-ui", 1, false, uiStateJson) });
                if (sopList.Rows.Count != 54
                    || sopList.Rows[0].Cells[4].Value?.ToString() == "已完成"
                    || sopList.Rows[1].Cells[4].Value?.ToString() == "当前步骤"
                    || sopList.Columns.Count != 11
                    || sopList.Columns[2].HeaderText != "通路"
                    || sopList.Columns[2].DisplayIndex != 2
                    || sopList.Columns.Cast<DataGridViewColumn>().Any(column => column.HeaderText == "行为名称")
                    || sopList.Rows[0].Cells.Count != 11
                    || sopList.Rows[0].Cells[2].Value?.ToString() != "通路1"
                    || sopTab.Text != "工件A")
                {
                    throw new InvalidOperationException("SOP表格通路列、总孔数或AIDT中性状态验证失败。");
                }
                populateSopList.Invoke(form, new object[] { dualLaneSteps });
                if (sopList.Rows.Count != 4
                    || sopList.Rows.Cast<DataGridViewRow>().Count(item => item.Cells[2].Value?.ToString() == "通路1") != 2
                    || sopList.Rows.Cast<DataGridViewRow>().Count(item => item.Cells[2].Value?.ToString() == "通路2") != 2
                    || sopTab.Text != "工件A")
                {
                    throw new InvalidOperationException("双通路行显示或启用孔位合计验证失败。");
                }

                var resetWorkpieceUi = form.GetType().GetMethod("ResetWorkpieceSopUiThreadSafe", flags);
                var showWorkpieceWaitingUi = form.GetType().GetMethod("ShowWorkpieceWaitingUiThreadSafe", flags);
                var applyWorkpieceResult = form.GetType().GetMethod("ApplyWorkpieceSopResultToUi", flags);
                var applyWorkpieceCycleResult = form.GetType().GetMethod("ApplyWorkpieceCycleResultToUiThreadSafe", flags);
                var applyRuntimeState = form.GetType().GetMethod("ApplyRuntimeStateToUi", flags);
                var sequenceVersionField = form.GetType().GetField("_sopSequenceVersion", flags);
                var actionSummaryLabel = form.GetType().GetField("lbl_ActionName", flags)?.GetValue(form) as Label;
                var aidtResultStatusLabel = form.GetType().GetField("Ts_AidtResults", flags)?.GetValue(form) as ToolStripStatusLabel;
                var firstAction = sopList.Rows[0].Tag as SopActionItem;
                sopList.Rows[0].Cells[3].Value = "0.777 s";
                sopList.Rows[0].Cells[4].Value = "已完成";
                sopList.Rows[0].Cells[0].Style.BackColor = Color.FromArgb(20, 64, 48);
                resetWorkpieceUi?.Invoke(form, new object[] { "A" });
                if (resetWorkpieceUi == null
                    || applyWorkpieceResult == null
                    || applyWorkpieceCycleResult == null
                    || showWorkpieceWaitingUi == null
                    || applyRuntimeState == null
                    || sequenceVersionField == null
                    || actionSummaryLabel == null
                    || aidtResultStatusLabel == null
                    || firstAction == null
                    || sopList.Rows[0].Cells[3].Value?.ToString() != "-"
                    || sopList.Rows[0].Cells[4].Value?.ToString() == "已完成"
                    || sopList.Rows[0].Cells[0].InheritedStyle.BackColor != sopList.DefaultCellStyle.BackColor)
                {
                    throw new InvalidOperationException("新工件开始时没有清除上一周期耗时、状态或行颜色。");
                }

                var summaryParameters = new ProjectParameters
                {
                    SopActions = dualLaneSteps.Select(item => item.Clone()).ToList()
                };
                summaryParameters.ProductionConfig.RequireSopSequenceCheck = false;
                applyRuntimeState.Invoke(form, new object[]
                {
                    new AppRuntimeContext
                    {
                        CurrentProjectParameters = summaryParameters,
                        CurrentDetectionState = new DetectionRuntimeState
                        {
                            IsRunning = true,
                            CurrentActionName = "孔位1"
                        }
                    }
                });
                if (!actionSummaryLabel.Text.Contains("通路1：2孔 + 通路2：2孔 + 通路3：0孔 = 总孔数：4")
                    || !actionSummaryLabel.Text.Contains("判定：只检完整性")
                    || actionSummaryLabel.Text == "孔位1"
                    || !aidtResultStatusLabel.Text.StartsWith("AIDT结果：", StringComparison.Ordinal))
                {
                    throw new InvalidOperationException("检测运行中没有保持SOP通路汇总或缺少AIDT结果状态栏。");
                }
                var actionStartedAt = DateTime.UtcNow;
                applyWorkpieceResult.Invoke(form, new object[]
                {
                    "A",
                    new SopSequenceJudgeResult
                    {
                        ResultType = SopSequenceResultType.StepOk,
                        ActionAccepted = true,
                        ExpectedStepNo = firstAction.StepNo,
                        ActualStepNo = firstAction.StepNo,
                        ActualHoleId = firstAction.HoleId,
                        ActionEvent = new RivetingActionEvent
                        {
                            StartTime = actionStartedAt,
                            EndTime = actionStartedAt.AddMilliseconds(650)
                        }
                    },
                    (int)sequenceVersionField.GetValue(form)
                });
                if (sopList.Rows[0].Cells[3].Value?.ToString() != "0.650 s"
                    || sopList.Rows[0].Cells[4].Value?.ToString() != "已完成"
                    || sopList.Rows[0].Cells[4].Style.ForeColor != Color.LimeGreen
                    || sopList.Rows[0].Cells[4].InheritedStyle.BackColor != sopList.DefaultCellStyle.BackColor
                    || sopList.Rows[0].Cells[0].InheritedStyle.BackColor != sopList.DefaultCellStyle.BackColor)
                {
                    throw new InvalidOperationException("正常完成孔位没有显示本周期耗时或绿色状态标记。");
                }

                applyWorkpieceResult.Invoke(form, new object[]
                {
                    "A",
                    new SopSequenceJudgeResult
                    {
                        ResultType = SopSequenceResultType.WrongSequence,
                        ActionAccepted = true,
                        ExpectedStepNo = firstAction.StepNo,
                        ActualStepNo = firstAction.StepNo,
                        ActualHoleId = firstAction.HoleId,
                        ActionEvent = new RivetingActionEvent
                        {
                            StartTime = actionStartedAt,
                            EndTime = actionStartedAt.AddMilliseconds(650)
                        }
                    },
                    (int)sequenceVersionField.GetValue(form)
                });
                if (sopList.Rows[0].Cells[4].Value?.ToString() != "已完成-顺序提前"
                    || sopList.Rows[0].Cells[4].Style.ForeColor != Color.Gold
                    || sopList.Rows[0].Cells[4].InheritedStyle.BackColor != sopList.DefaultCellStyle.BackColor)
                {
                    throw new InvalidOperationException("顺序提前孔位没有显示黄色状态标记。");
                }

                var missingAction = sopList.Rows[1].Tag as SopActionItem;
                missingAction?.CameraObservations.Add(new CameraObservationDefinition
                {
                    CameraId = "CAM1",
                    Enabled = true,
                    Roi = new Common.Models.HoleRoiDefinition
                    {
                        HoleId = missingAction.HoleId,
                        X = 10,
                        Y = 10,
                        Width = 20,
                        Height = 20
                    }
                });
                applyWorkpieceCycleResult.Invoke(form, new object[]
                {
                    new WorkpieceCycleResult
                    {
                        Accepted = true,
                        WorkpieceSlotId = "A",
                        Status = WorkpieceCycleStatus.Ng,
                        PendingHoleId = missingAction?.HoleId
                    }
                });
                if (missingAction == null
                    || sopList.Rows[1].Cells[4].Value?.ToString() != "未完成"
                    || sopList.Rows[1].Cells[4].Style.ForeColor != Color.Red
                    || sopList.Rows[1].Cells[4].InheritedStyle.BackColor != sopList.DefaultCellStyle.BackColor)
                {
                    throw new InvalidOperationException("漏拉孔位没有显示红色状态标记。");
                }

                applyWorkpieceResult.Invoke(form, new object[]
                {
                    "A",
                    new SopSequenceJudgeResult
                    {
                        ResultType = SopSequenceResultType.TentativeSequence,
                        ExpectedStepNo = firstAction.StepNo,
                        ActualStepNo = missingAction.StepNo,
                        ActualHoleId = missingAction.HoleId,
                        ActionEvent = new RivetingActionEvent
                        {
                            StartTime = actionStartedAt,
                            EndTime = actionStartedAt.AddMilliseconds(500)
                        }
                    },
                    (int)sequenceVersionField.GetValue(form)
                });
                if (sopList.Rows[1].Cells[4].Value?.ToString() != "顺序待定"
                    || sopList.Rows[1].Cells[4].Style.ForeColor != Color.Gold
                    || sopList.Rows[1].Cells[4].InheritedStyle.BackColor != sopList.DefaultCellStyle.BackColor)
                {
                    throw new InvalidOperationException("提前停留孔位没有保持黄色顺序待定状态。");
                }
                applyWorkpieceCycleResult.Invoke(form, new object[]
                {
                    new WorkpieceCycleResult
                    {
                        WorkpieceSlotId = "A",
                        Accepted = true,
                        Status = WorkpieceCycleStatus.Ng,
                        SequenceErrorHoleIds = missingAction.HoleId
                    }
                });
                if (sopList.Rows[1].Cells[4].Value?.ToString() != "顺序错误"
                    || sopList.Rows[1].Cells[4].Style.ForeColor != Color.Gold)
                {
                    throw new InvalidOperationException("周期结束后顺序待定孔位没有转为顺序错误。");
                }
                var finishedStatuses = sopList.Rows.Cast<DataGridViewRow>().Select(item => item.Cells[4].Value?.ToString()).ToArray();
                showWorkpieceWaitingUi.Invoke(form, new object[] { "A" });
                if (!sopList.Rows.Cast<DataGridViewRow>().Select(item => item.Cells[4].Value?.ToString()).SequenceEqual(finishedStatuses))
                {
                    throw new InvalidOperationException("工件结束后未保留本周期表格状态。");
                }
            }
            using (var configForm = new Forms.FrmConfig(parameters.Clone(), "SMOKE"))
            {
                var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                var configTree = configForm.GetType().GetField("treeView1", flags)?.GetValue(configForm) as TreeView;
                if (configTree == null
                    || configTree.Nodes.Cast<TreeNode>().Any(node => node.Text == "运行模式")
                    || !configTree.Nodes.Cast<TreeNode>().Any(node => node.Text.Contains("S7-1500")))
                {
                    throw new InvalidOperationException("参数设置仍保留运行模式，或缺少S7-1500配置入口。");
                }
            }
            using (var previewService = new Core.Camera.Services.HikvisionPreviewService())
            {
                if (previewService.IsConnected || previewService.IsPreviewing
                    || previewService.GetType().GetMethod("Connect") == null
                    || previewService.GetType().GetMethod("StopStreaming") == null
                    || previewService.GetType().GetMethod("UpdateSopHoleOverlay") == null)
                {
                    throw new InvalidOperationException("相机服务没有正确拆分设备登录和实时取流状态。");
                }
            }
            var localizationProperty = System.ComponentModel.TypeDescriptor
                .GetProperties(typeof(CameraSlotDefinition))[nameof(CameraSlotDefinition.Localization)];
            var workAreaMinimumXProperty = System.ComponentModel.TypeDescriptor
                .GetProperties(typeof(CameraSlotDefinition))[nameof(CameraSlotDefinition.WorkAreaMinimumX)];
            var workAreaMaximumXProperty = System.ComponentModel.TypeDescriptor
                .GetProperties(typeof(CameraSlotDefinition))[nameof(CameraSlotDefinition.WorkAreaMaximumX)];
            if (localizationProperty == null || localizationProperty.IsBrowsable
                || workAreaMinimumXProperty == null || !workAreaMinimumXProperty.IsBrowsable
                || workAreaMaximumXProperty == null || !workAreaMaximumXProperty.IsBrowsable)
            {
                throw new InvalidOperationException("相机参数的定位隐藏或X工作区域配置显示不正确。");
            }
            using (var actionForm = new Forms.FrmActionEdit("SMOKE"))
            {
                var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                var localRadiusControl = actionForm.GetType().GetField("numRoiRadius", flags)?.GetValue(actionForm) as NumericUpDown;
                var localRadiusLabel = actionForm.GetType().GetField("lblRoiRadius", flags)?.GetValue(actionForm) as Label;
                var removedCoordinateFields = new[] { "numRoiX", "numRoiY", "numRoiWidth", "numRoiHeight" }
                    .Select(fieldName => actionForm.GetType().GetField(fieldName, flags))
                    .ToArray();
                var pointRoiMethod = actionForm.GetType().GetMethod("CreateRoiFromCenter", flags);
                var localRadiusChangedMethod = actionForm.GetType().GetMethod("NumRoiRadius_ValueChanged", flags);
                var setReferenceImageMethod = actionForm.GetType().GetMethod("SetReferenceImage", flags);
                var editingRoiField = actionForm.GetType().GetField("_editingRoi", flags);
                var actions = actionForm.GetType().GetField("_actions", flags)?.GetValue(actionForm)
                    as System.ComponentModel.BindingList<SopActionItem>;
                var actionGrid = actionForm.GetType().GetField("dgvActions", flags)?.GetValue(actionForm) as DataGridView;
                var newButton = actionForm.GetType().GetField("btnNew", flags)?.GetValue(actionForm) as Button;
                var newButtonClick = actionForm.GetType().GetMethod("BtnNew_Click", flags);
                var holeName = actionForm.GetType().GetField("txtHoleName", flags)?.GetValue(actionForm) as TextBox;
                var refreshActionList = actionForm.GetType().GetMethod("RefreshActionList", flags);
                var editingHoleId = actionForm.GetType().GetField("_editingHoleId", flags);
                var roiRadiusProperty = System.ComponentModel.TypeDescriptor
                    .GetProperties(typeof(ProductionConfig))[nameof(ProductionConfig.HoleRoiRadiusPixels)];
                var boundaryToleranceProperty = System.ComponentModel.TypeDescriptor
                    .GetProperties(typeof(ProductionConfig))[nameof(ProductionConfig.WorkpieceBoundaryTolerancePixels)];
                var cornerConfidenceProperty = System.ComponentModel.TypeDescriptor
                    .GetProperties(typeof(ProductionConfig))[nameof(ProductionConfig.CornerMinimumConfidence)];
                var gunDetectionConfidenceProperty = System.ComponentModel.TypeDescriptor
                    .GetProperties(typeof(ProductionConfig))[nameof(ProductionConfig.GunDetectionMinimumConfidence)];
                var gunConfidenceProperty = System.ComponentModel.TypeDescriptor
                    .GetProperties(typeof(ProductionConfig))[nameof(ProductionConfig.GunKeypointMinimumConfidence)];
                var snapshotPathProperty = System.ComponentModel.TypeDescriptor
                    .GetProperties(typeof(ProductionConfig))[nameof(ProductionConfig.SaveImagePath)];
                var recordingPathProperty = System.ComponentModel.TypeDescriptor
                    .GetProperties(typeof(ProductionConfig))[nameof(ProductionConfig.SaveVideoPath)];
                var aidtRuntimeDirectoryProperty = System.ComponentModel.TypeDescriptor
                    .GetProperties(typeof(ProductionConfig))[nameof(ProductionConfig.AidtRuntimePackageDirectory)];
                var automaticIntervalProperty = System.ComponentModel.TypeDescriptor
                    .GetProperties(typeof(ProductionConfig))[nameof(ProductionConfig.AutomaticPresenceCheckIntervalSeconds)];
                var fixedStartCornerCountProperty = System.ComponentModel.TypeDescriptor
                    .GetProperties(typeof(ProductionConfig))[nameof(ProductionConfig.FixedCoordinateStartMinimumCornerCount)];
                var automaticDepartureProperty = System.ComponentModel.TypeDescriptor
                    .GetProperties(typeof(ProductionConfig))[nameof(ProductionConfig.AutomaticDepartureConfirmationSeconds)];
                var automaticMaximumProperty = System.ComponentModel.TypeDescriptor
                    .GetProperties(typeof(ProductionConfig))[nameof(ProductionConfig.MaximumAutomaticRecordingMinutes)];
                var sequenceCheckProperty = System.ComponentModel.TypeDescriptor
                    .GetProperties(typeof(ProductionConfig))[nameof(ProductionConfig.RequireSopSequenceCheck)];
                var globalStayProperty = System.ComponentModel.TypeDescriptor
                    .GetProperties(typeof(ProductionConfig))[nameof(ProductionConfig.GlobalHoleMinimumStayMilliseconds)];
                var dualCameraStayProperty = System.ComponentModel.TypeDescriptor
                    .GetProperties(typeof(ProductionConfig))[nameof(ProductionConfig.DualCameraHoleMinimumStayMilliseconds)];
                var folderPathProperties = new[]
                {
                    aidtRuntimeDirectoryProperty,
                    snapshotPathProperty,
                    recordingPathProperty
                };
                if (localRadiusControl == null || localRadiusControl.Parent == null || localRadiusControl.Value != 30
                    || localRadiusLabel == null || localRadiusLabel.Parent == null
                    || localRadiusLabel.Text != "当前孔位扩散像素"
                    || removedCoordinateFields.Any(field => field != null)
                    || pointRoiMethod == null || localRadiusChangedMethod == null || setReferenceImageMethod == null
                    || editingRoiField == null || roiRadiusProperty == null
                    || boundaryToleranceProperty == null || cornerConfidenceProperty == null
                    || gunDetectionConfidenceProperty == null || gunConfidenceProperty == null
                    || snapshotPathProperty == null || recordingPathProperty == null || aidtRuntimeDirectoryProperty == null
                    || automaticIntervalProperty == null || fixedStartCornerCountProperty == null
                    || fixedStartCornerCountProperty.DisplayName != "固定坐标开始最少角点"
                    || automaticDepartureProperty == null || automaticMaximumProperty == null
                    || sequenceCheckProperty == null || globalStayProperty == null || dualCameraStayProperty == null
                    || folderPathProperties.Any(property => property == null
                        || !(property.GetEditor(typeof(System.Drawing.Design.UITypeEditor)) is Common.Controls.FolderPathEditor))
                    || actions == null || actionGrid == null || newButton == null || holeName == null
                    || newButtonClick == null || refreshActionList == null || editingHoleId == null)
                {
                    throw new InvalidOperationException("孔位编辑器未正确显示当前孔位扩散像素，或仍暴露ROI坐标控件。");
                }

                setReferenceImageMethod.Invoke(actionForm, new object[] { new Bitmap(500, 500) });
                editingRoiField.SetValue(actionForm, new Common.Models.HoleRoiDefinition
                {
                    X = 100,
                    Y = 120,
                    Width = 40,
                    Height = 40
                });
                localRadiusControl.Value = 12;
                var locallyResizedRoi = editingRoiField.GetValue(actionForm) as Common.Models.HoleRoiDefinition;
                setReferenceImageMethod.Invoke(actionForm, new object[] { null });
                if (locallyResizedRoi == null
                    || locallyResizedRoi.X != 108 || locallyResizedRoi.Y != 128
                    || locallyResizedRoi.Width != 24 || locallyResizedRoi.Height != 24)
                {
                    throw new InvalidOperationException("当前孔位扩散像素没有保持中心并只重建当前编辑ROI。");
                }

                actions.Clear();
                for (var holeIndex = 1; holeIndex <= 7; holeIndex++)
                {
                    actions.Add(new SopActionItem
                    {
                        StepNo = holeIndex,
                        LaneId = 1,
                        LaneOrder = holeIndex,
                        ActionName = "孔位" + holeIndex,
                        Roi = new Common.Models.HoleRoiDefinition { HoleId = string.Format("H{0:00}", holeIndex) }
                    });
                }
                refreshActionList.Invoke(actionForm, new object[] { null });
                actionGrid.Rows[0].Selected = true;
                actionGrid.CurrentCell = actionGrid.Rows[0].Cells[0];
                newButtonClick.Invoke(actionForm, new object[] { newButton, EventArgs.Empty });
                if (actionGrid.SelectedRows.Count != 0
                    || !string.Equals(editingHoleId.GetValue(actionForm) as string, "H08", StringComparison.Ordinal)
                    || holeName.Text != "孔位8"
                    || actions.Count != 7)
                {
                    throw new InvalidOperationException("选中已有孔位后无法可靠切换到下一个新孔位。");
                }
            }
            var globalRoiParameters = new ProjectParameters();
            globalRoiParameters.ProductionConfig.HoleRoiRadiusPixels = 45;
            globalRoiParameters.SopActions.Add(new SopActionItem
            {
                Roi = new Common.Models.HoleRoiDefinition { X = 100, Y = 120, Width = 20, Height = 30 },
                CameraObservations = new List<CameraObservationDefinition>
                {
                    new CameraObservationDefinition
                    {
                        CameraId = "CAM2",
                        Roi = new Common.Models.HoleRoiDefinition { X = 200, Y = 220, Width = 25, Height = 35 }
                    }
                }
            });
            ProjectConfigurationNormalizer.Normalize(globalRoiParameters);
            if (globalRoiParameters.SopActions[0].Roi.Width != 20
                || globalRoiParameters.SopActions[0].Roi.Height != 30
                || globalRoiParameters.SopActions[0].GetCameraObservation("CAM2", false).Roi.Width != 25
                || globalRoiParameters.SopActions[0].GetCameraObservation("CAM2", false).Roi.Height != 35)
            {
                throw new InvalidOperationException("项目标准化不应覆盖SOP编辑器保存的单孔ROI尺寸。");
            }
            ProjectConfigurationNormalizer.ApplyGlobalHoleRoiRadiusPixels(globalRoiParameters, 45);
            if (globalRoiParameters.SopActions[0].Roi.Width != 90
                || globalRoiParameters.SopActions[0].Roi.Height != 90
                || globalRoiParameters.SopActions[0].GetCameraObservation("CAM2", false).Roi.Width != 90
                || globalRoiParameters.SopActions[0].GetCameraObservation("CAM2", false).Roi.Height != 90)
            {
                throw new InvalidOperationException("参数设置显式修改全局ROI后没有批量应用到已有孔位。");
            }
            var globalStayParameters = new ProjectParameters();
            globalStayParameters.SopActions.Add(new SopActionItem
            {
                Roi = new Common.Models.HoleRoiDefinition { MinStayMs = 500 },
                CameraObservations = new List<CameraObservationDefinition>
                {
                    new CameraObservationDefinition
                    {
                        CameraId = "CAM1",
                        Roi = new Common.Models.HoleRoiDefinition { MinStayMs = 500 }
                    },
                    new CameraObservationDefinition
                    {
                        CameraId = "CAM2",
                        Roi = new Common.Models.HoleRoiDefinition { MinStayMs = 800 }
                    }
                }
            });
            ProjectConfigurationNormalizer.ApplyGlobalHoleMinimumStayMilliseconds(globalStayParameters, 1200);
            var globalStayAction = globalStayParameters.SopActions[0];
            if (globalStayParameters.ProductionConfig.GlobalHoleMinimumStayMilliseconds != 1200
                || globalStayAction.Roi.MinStayMs != 1200
                || globalStayAction.CameraObservations.Any(item => item.Roi.MinStayMs != 1200)
                || globalStayAction.TimeoutSeconds != 6)
            {
                throw new InvalidOperationException("项目级孔位停留时间没有同步覆盖主ROI、相机ROI或动作超时。");
            }
            var nearHoleActions = new List<SopActionItem>
            {
                new SopActionItem
                {
                    StepNo = 1,
                    LaneId = 1,
                    LaneOrder = 1,
                    Enabled = true,
                    Roi = new Common.Models.HoleRoiDefinition { HoleId = "H01", X = 80, Y = 80, Width = 40, Height = 40 },
                    CameraObservations = new List<CameraObservationDefinition>
                    {
                        new CameraObservationDefinition
                        {
                            CameraId = "CAM1",
                            Roi = new Common.Models.HoleRoiDefinition { HoleId = "H01", X = 80, Y = 80, Width = 40, Height = 40 }
                        }
                    }
                },
                new SopActionItem
                {
                    StepNo = 2,
                    LaneId = 1,
                    LaneOrder = 2,
                    Enabled = true,
                    Roi = new Common.Models.HoleRoiDefinition { HoleId = "H02", X = 104, Y = 80, Width = 40, Height = 40 },
                    CameraObservations = new List<CameraObservationDefinition>
                    {
                        new CameraObservationDefinition
                        {
                            CameraId = "CAM1",
                            Roi = new Common.Models.HoleRoiDefinition { HoleId = "H02", X = 104, Y = 80, Width = 40, Height = 40 }
                        }
                    }
                },
                new SopActionItem
                {
                    StepNo = 3,
                    LaneId = 2,
                    LaneOrder = 1,
                    Enabled = true,
                    Roi = new Common.Models.HoleRoiDefinition { HoleId = "H03", X = 108, Y = 80, Width = 40, Height = 40 },
                    CameraObservations = new List<CameraObservationDefinition>
                    {
                        new CameraObservationDefinition
                        {
                            CameraId = "CAM1",
                            Roi = new Common.Models.HoleRoiDefinition { HoleId = "H03", X = 108, Y = 80, Width = 40, Height = 40 }
                        }
                    }
                }
            };
            var nearHoleCompleted = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var firstNearHoleAssignment = NearHoleGroupResolver.ResolveObservedHoleId(
                nearHoleActions, true, 30, "H02", nearHoleCompleted);
            nearHoleCompleted.Add("H01");
            var secondNearHoleAssignment = NearHoleGroupResolver.ResolveObservedHoleId(
                nearHoleActions, true, 30, "H01", nearHoleCompleted);
            nearHoleCompleted.Add("H02");
            var completedNearHoleAssignment = NearHoleGroupResolver.ResolveObservedHoleId(
                nearHoleActions, true, 30, "H01", nearHoleCompleted);
            var disabledNearHoleAssignment = NearHoleGroupResolver.ResolveObservedHoleId(
                nearHoleActions, false, 30, "H02", new HashSet<string>(StringComparer.OrdinalIgnoreCase));
            var crossLaneAssignment = NearHoleGroupResolver.ResolveObservedHoleId(
                nearHoleActions, true, 30, "H03", new HashSet<string>(StringComparer.OrdinalIgnoreCase));
            var nearHoleParameters = new ProjectParameters();
            nearHoleParameters.ProductionConfig.NearHoleGroupMaximumCenterDistancePixels = 1000;
            ProjectConfigurationNormalizer.Normalize(nearHoleParameters);
            if (firstNearHoleAssignment != "H01"
                || secondNearHoleAssignment != "H02"
                || completedNearHoleAssignment != "H01"
                || disabledNearHoleAssignment != "H02"
                || crossLaneAssignment != "H03"
                || nearHoleParameters.ProductionConfig.NearHoleGroupMaximumCenterDistancePixels != 500)
            {
                throw new InvalidOperationException("近孔组合未按独立停留次数分配，或错误跨通路组合孔位。");
            }
            if (!FrmMain.HasAutomaticDepartureTimedOut(DateTime.UtcNow.AddSeconds(-5), DateTime.UtcNow, 5)
                || !FrmMain.HasAutomaticRecordingTimedOut(DateTime.UtcNow.AddMinutes(-4), DateTime.UtcNow, 4)
                || FrmMain.HasAutomaticRecordingTimedOut(DateTime.UtcNow.AddMinutes(-3), DateTime.UtcNow, 4))
            {
                throw new InvalidOperationException("无PLC自动离开确认或4分钟强制结束逻辑验证失败。");
            }
            if (!FrmMain.MeetsAutomaticStartCornerRequirement(true, new[] { 3, 0 }, 3)
                || FrmMain.MeetsAutomaticStartCornerRequirement(true, new[] { 2, 2 }, 3)
                || FrmMain.MeetsAutomaticStartCornerRequirement(true, new[] { 5, 0 }, 3)
                || !FrmMain.MeetsAutomaticStartCornerRequirement(false, new[] { 4, 4 }, 3)
                || !FrmMain.MeetsAutomaticStartCornerRequirement(false, new[] { 4, 3 }, 3)
                || FrmMain.MeetsAutomaticStartCornerRequirement(false, new[] { 3, 2 }, 3)
                || !FrmMain.AreAllAutomaticCornerObservationsMissing(new[] { 0, 0 })
                || FrmMain.AreAllAutomaticCornerObservationsMissing(new[] { 0, 1 })
                || FrmMain.AreAllAutomaticCornerObservationsMissing(new[] { 0 }))
            {
                throw new InvalidOperationException("固定坐标单相机角点开始或双相机零角点结束条件验证失败。");
            }
            var fixedReferenceCorners = new[]
            {
                new PointF(100F, 100F),
                new PointF(300F, 100F),
                new PointF(300F, 300F),
                new PointF(100F, 300F)
            };
            var fixedReferenceMatches = FrmMain.SelectFixedCoordinateReferenceCornerMatches(
                new[]
                {
                    new PointF(110F, 100F),
                    new PointF(290F, 110F),
                    new PointF(305F, 290F),
                    new PointF(250F, 400F)
                },
                fixedReferenceCorners,
                100F);
            var duplicateReferenceMatches = FrmMain.SelectFixedCoordinateReferenceCornerMatches(
                new[] { new PointF(100F, 100F), new PointF(150F, 100F) },
                fixedReferenceCorners,
                100F);
            var boundaryReferenceMatches = FrmMain.SelectFixedCoordinateReferenceCornerMatches(
                new[] { new PointF(200F, 300F) },
                fixedReferenceCorners,
                100F);
            if (fixedReferenceMatches.Count != 3
                || duplicateReferenceMatches.Count != 1
                || boundaryReferenceMatches.Count != 1)
            {
                throw new InvalidOperationException("固定坐标角点没有按SOP参考点100px范围执行一对一过滤。");
            }
            if (!FrmMain.CanAutomaticallyStartDetection(true, false, 2, 2, 0)
                || FrmMain.CanAutomaticallyStartDetection(false, false, 2, 2, 0)
                || FrmMain.CanAutomaticallyStartDetection(true, true, 2, 2, 0)
                || FrmMain.CanAutomaticallyStartDetection(true, false, 2, 1, 0)
                || FrmMain.CanAutomaticallyStartDetection(true, false, 2, 2, 1))
            {
                throw new InvalidOperationException("初始化自动开始检测条件验证失败。");
            }
            Console.WriteLine("SMOKE_TEST_OK;MISSING_HOLE_RECORD=PASS;FIXED_TEMPLATE_PRESENCE_REMOVED=PASS;FIXED_CORNER_PRESENCE=PASS;MAIN_MENU=PASS;STATISTICS_MENU_HIDDEN=PASS;SOFTWARE_VERSION=PASS;AIDT_PACKAGE_VERSION=PASS;CAMERA_STATE_AFTER_PLC_SAVE=PASS;DETECTION_MENU_STATE=PASS;TIMESTAMPED_LOG=PASS;SIMPLIFIED_DETECTION_LOG=PASS;OFFLINE_IMAGE_MENU=PASS;OFFLINE_IMAGE_TO_DUAL_VIDEO=PASS;OFFLINE_VIDEO_MENU=PASS;OFFLINE_SAMPLE_200MS=PASS;OFFLINE_NATIVE_SPEED=PASS;TIP_HOLD_CADENCE=PASS;SEQUENCE_RECOVERY=PASS;SOP_COMPLETENESS_MODE=PASS;NEAR_HOLE_GROUP=PASS;DUAL_VIDEO_MAPPING=PASS;AIDT_STATE_IGNORED=PASS;AIDT_RUNTIME_PATH=PASS;FOLDER_PATH_EDITOR=PASS;PURE_GEOMETRY_HOLE_MAP=PASS;GUN_TIP_CROSSHAIR=PASS;SOP_VIDEO_OVERLAY=PASS;SOP_TABLE_HIGHLIGHT=PASS;MULTI_GUN_TIPS=PASS;CAMERA_X_WORK_AREA=PASS;CORNER_CONFIDENCE_FILTER=PASS;WORKPIECE_GUN_FILTER=PASS;FIXED_COORDINATE_POSITIONING=PASS;MANUAL_WORKPIECE_CYCLE=PASS;SOP_CYCLE_UI_RESET=PASS;SOP_COMPLETED_GREEN=PASS;STATUS_TEXT_CONTRAST=PASS;SOP_LANE_COLUMN=PASS;SOP_LANE_TOTAL=PASS;ONLINE_ONLY=PASS;S7_1500_CONFIG=PASS;DUAL_PLC_CONFIG=PASS;PLC_CAMERA_BINDING=PASS;PLC_STATUS_UI=PASS;PLC_CAR_MODEL=PASS;CYCLE_RECORDING_NAME=PASS;CYCLE_VIDEO_RESULT_PATH=PASS;AUTO_CAPTURE_LIMIT=PASS;CAMERA_AUTO_PREVIEW=PASS;CAMERA_AUTO_DETECTION=PASS;CAMERA_SLOTS=4;TOPOLOGY_2_4=PASS;TWO_CAMERA_LAYOUT=PASS;ASPECT_RATIO_PREVIEW=PASS;NATIVE_VIDEO_NO_FLICKER=PASS;FOUR_CAMERA_LAYOUT=PASS;FUSION=PASS;AIDT_FULL_RESULT=PASS;REFERENCE_HOMOGRAPHY=PASS;LOCALIZATION_HIDDEN=PASS;GLOBAL_POINT_ROI=PASS;VIRTUAL_MODEL=PASS;DUAL_WORKPIECE=PASS;DUAL_LANE=PASS;PART_CYCLE=PASS;WORK_STATISTICS=PASS;TIME_RANGE_QUERY=PASS;GRID_FALLBACK=PASS");
        }

        /// <summary>验证每个已完成周期会在独立目录追加包含漏检孔位的UTF-8 CSV记录。</summary>
        private static void VerifyMissingHoleRecordPersistence()
        {
            var testRoot = Path.Combine(Path.GetTempPath(), "SOPMistakeProofing_MissingHoleRecord_" + Guid.NewGuid().ToString("N"));
            try
            {
                var result = new WorkpieceCycleResult
                {
                    Accepted = true,
                    WorkpieceSlotId = "A",
                    StartTimestamp = new DateTime(2026, 9, 2, 1, 2, 3, DateTimeKind.Utc),
                    EndTimestamp = new DateTime(2026, 9, 2, 1, 3, 4, DateTimeKind.Utc),
                    Status = WorkpieceCycleStatus.Ng,
                    PendingHoleId = "H02,H17"
                };
                var outputPath = MissingHoleRecordService.AppendCycleRecord(testRoot, "漏检测试项目", result, 54);
                var content = File.ReadAllText(outputPath);
                if (!outputPath.Contains(Path.Combine("MissingHoleRecords", result.EndTimestamp.ToLocalTime().ToString("yyyyMMdd")), StringComparison.OrdinalIgnoreCase)
                    || !content.Contains("漏检数量", StringComparison.Ordinal)
                    || !content.Contains("漏检测试项目,A,", StringComparison.Ordinal)
                    || !content.Contains(",54,2,H02|H17", StringComparison.Ordinal))
                {
                    throw new InvalidOperationException("漏检孔位独立CSV记录验证失败。");
                }
            }
            finally
            {
                if (Directory.Exists(testRoot))
                {
                    Directory.Delete(testRoot, true);
                }
            }
        }

        /// <summary>
        /// 验证旧版固定坐标图像模板到位服务、主界面入口和三项专用参数均已完全移除。
        /// </summary>
        private static void VerifyFixedCoordinateTemplatePresenceRemoved()
        {
            var removedParameterNames = new[]
            {
                "AutomaticPresenceStableMilliseconds",
                "AutomaticPresenceMinimumMatchedCells",
                "AutomaticPresenceCellSimilarityThreshold"
            };
            var productionProperties = System.ComponentModel.TypeDescriptor.GetProperties(typeof(ProductionConfig));
            var mainFormFlags = System.Reflection.BindingFlags.Instance
                                | System.Reflection.BindingFlags.Static
                                | System.Reflection.BindingFlags.NonPublic;
            var removedMainFormMethods = new[]
            {
                "ObserveFixedCoordinateWorkpiecePresence",
                "FuseFixedCoordinatePresenceObservation",
                "FormatFixedPresenceCameraDiagnostic"
            };
            if (removedParameterNames.Any(name => productionProperties[name] != null)
                || removedMainFormMethods.Any(name => typeof(FrmMain).GetMethod(name, mainFormFlags) != null)
                || typeof(Program).Assembly.GetType(
                    "SOPMistakeProofing.Core.Detection.Services.FixedCoordinateWorkpiecePresenceDetector") != null)
            {
                throw new InvalidOperationException("固定坐标视觉到位判断逻辑或专用参数仍有残留。");
            }
        }

        /// <summary>验证多枪轨迹隔离、交叉歧义拒绝和进入停留离开闭环。</summary>
        private static void VerifyGunTipTrackingAndDwellGate()
        {
            var tracker = new GunTipTracker();
            var start = DateTime.UnixEpoch;
            var firstFrame = tracker.Update(
                "CAM1",
                start,
                new[] { new PointF(100F, 100F), new PointF(400F, 100F) },
                120D,
                20D,
                450);
            var secondFrame = tracker.Update(
                "CAM1",
                start.AddMilliseconds(200),
                new[] { new PointF(110F, 100F), new PointF(390F, 100F) },
                120D,
                20D,
                450);
            var crossingFrame = tracker.Update(
                "CAM1",
                start.AddMilliseconds(400),
                new[] { new PointF(250F, 100F) },
                180D,
                20D,
                450);
            if (firstFrame.Observations.Count != 2
                || firstFrame.Observations.Any(item => !item.IsNewTrack)
                || secondFrame.Observations.Count != 2
                || secondFrame.Observations.Any(item => item.IsNewTrack)
                || secondFrame.Observations.Select(item => item.TrackId).Distinct(StringComparer.OrdinalIgnoreCase).Count() != 2
                || crossingFrame.Observations.Count != 0
                || crossingFrame.LostTrackIds.Count != 2)
            {
                throw new InvalidOperationException("多铆枪轨迹隔离或交叉歧义拒绝验证失败。");
            }
            var gate = new GunTipDwellGate();
            gate.Observe("CAM1", "G1", "R0", string.Empty, start, 500, 200, true, false);
            gate.Observe("CAM1", "G1", "R1", "H01", start.AddMilliseconds(200), 500, 200, false, false);
            gate.Observe("CAM1", "G1", "R2", "H01", start.AddMilliseconds(400), 500, 200, false, false);
            gate.Observe("CAM1", "G1", "R3", "H01", start.AddMilliseconds(600), 500, 200, false, false);
            var completion = gate.Observe(
                "CAM1", "G1", "R4", string.Empty, start.AddMilliseconds(800), 500, 200, false, false);
            if (completion == null
                || completion.HoleId != "H01"
                || completion.CameraId != "CAM1"
                || completion.TrackId != "G1")
            {
                throw new InvalidOperationException("枪嘴进入、连续停留、离开闭环验证失败。");
            }

            var occlusionRecoveryGate = new GunTipDwellGate();
            occlusionRecoveryGate.Observe("CAM1", "G2", "R0", "H02", start, 500, 200, true, false);
            occlusionRecoveryGate.Observe("CAM1", "G2", "R1", "H02", start.AddMilliseconds(200), 500, 200, false, false);
            occlusionRecoveryGate.Observe("CAM1", "G2", "R2", "H02", start.AddMilliseconds(400), 500, 200, false, false);
            var occlusionRecoveryCompletion = occlusionRecoveryGate.Observe(
                "CAM1", "G2", "R3", string.Empty, start.AddMilliseconds(600), 500, 200, false, false);
            if (occlusionRecoveryCompletion == null || occlusionRecoveryCompletion.HoleId != "H02")
            {
                throw new InvalidOperationException("遮挡恢复后枪嘴首次位于孔内的闭环验证失败。");
            }

            var lostAfterDwellGate = new GunTipDwellGate();
            lostAfterDwellGate.Observe("CAM1", "G3", "R0", "H03", start, 500, 200, true, false);
            lostAfterDwellGate.Observe("CAM1", "G3", "R1", "H03", start.AddMilliseconds(200), 500, 200, false, false);
            lostAfterDwellGate.Observe("CAM1", "G3", "R2", "H03", start.AddMilliseconds(400), 500, 200, false, false);
            var lostAfterDwellCompletion = lostAfterDwellGate.Observe(
                "CAM1", "G3", "R3", string.Empty, start.AddMilliseconds(1000), 500, 200, false, true);
            if (lostAfterDwellCompletion == null || lostAfterDwellCompletion.HoleId != "H03")
            {
                throw new InvalidOperationException("停留达标后连续丢失的闭环验证失败。");
            }

            var interruptedGate = new GunTipDwellGate();
            interruptedGate.Observe("CAM1", "G1", "R0", string.Empty, start, 500, 200, true, false);
            interruptedGate.Observe("CAM1", "G1", "R1", "H01", start.AddMilliseconds(200), 500, 200, false, false);
            interruptedGate.Observe("CAM1", "G1", "R2", "H01", start.AddMilliseconds(400), 500, 200, false, false);
            interruptedGate.Observe("CAM1", "G1", "R3", "H01", start.AddMilliseconds(1000), 500, 200, false, false);
            var interruptedCompletion = interruptedGate.Observe(
                "CAM1", "G1", "R4", string.Empty, start.AddMilliseconds(1200), 500, 200, false, false);
            var cameraTwoCompletion = interruptedGate.Observe(
                "CAM2", "G1", "R5", "H01", start.AddMilliseconds(1200), 500, 200, true, false);
            if (interruptedCompletion != null || cameraTwoCompletion != null)
            {
                throw new InvalidOperationException("停留中断或跨相机证据隔离验证失败。");
            }

            var adaptiveGate = new GunTipDwellGate();
            adaptiveGate.ObserveAdaptive("CAM1", "G1", "A0", "H04", start, 500, 400, 200, true, false);
            adaptiveGate.ObserveAdaptive("CAM1", "G1", "A1", "H04", start.AddMilliseconds(200), 500, 400, 200, false, false);
            var firstCameraCandidate = adaptiveGate.ObserveAdaptive(
                "CAM1", "G1", "A2", string.Empty, start.AddMilliseconds(400), 800, 400, 200, false, false);
            adaptiveGate.ObserveAdaptive("CAM2", "G2", "B0", "H04", start, 500, 400, 200, true, false);
            adaptiveGate.ObserveAdaptive("CAM2", "G2", "B1", "H04", start.AddMilliseconds(200), 500, 400, 200, false, false);
            var dualCameraCompletion = adaptiveGate.ObserveAdaptive(
                "CAM2", "G2", "B2", string.Empty, start.AddMilliseconds(400), 800, 400, 200, false, false);
            if (firstCameraCandidate != null
                || dualCameraCompletion == null
                || dualCameraCompletion.HoleId != "H04"
                || dualCameraCompletion.CameraId != "CAM1+CAM2")
            {
                throw new InvalidOperationException("双相机同孔400ms重叠停留验证失败。");
            }

            var nonOverlappingGate = new GunTipDwellGate();
            nonOverlappingGate.ObserveAdaptive("CAM1", "G1", "C0", "H05", start, 500, 400, 200, true, false);
            nonOverlappingGate.ObserveAdaptive("CAM1", "G1", "C1", "H05", start.AddMilliseconds(200), 500, 400, 200, false, false);
            nonOverlappingGate.ObserveAdaptive("CAM1", "G1", "C2", string.Empty, start.AddMilliseconds(400), 500, 400, 200, false, false);
            nonOverlappingGate.ObserveAdaptive("CAM2", "G2", "D0", "H05", start.AddMilliseconds(1000), 500, 400, 200, true, false);
            nonOverlappingGate.ObserveAdaptive("CAM2", "G2", "D1", "H05", start.AddMilliseconds(1200), 500, 400, 200, false, false);
            var nonOverlappingCompletion = nonOverlappingGate.ObserveAdaptive(
                "CAM2", "G2", "D2", string.Empty, start.AddMilliseconds(1400), 500, 400, 200, false, false);
            if (nonOverlappingCompletion != null)
            {
                throw new InvalidOperationException("双相机不同时段经过同孔时被错误累计。");
            }

            var adaptiveSingleCameraGate = new GunTipDwellGate();
            adaptiveSingleCameraGate.ObserveAdaptive("CAM1", "G1", "E0", "H06", start, 500, 400, 200, true, false);
            adaptiveSingleCameraGate.ObserveAdaptive("CAM1", "G1", "E1", "H06", start.AddMilliseconds(200), 500, 400, 200, false, false);
            adaptiveSingleCameraGate.ObserveAdaptive("CAM1", "G1", "E2", "H06", start.AddMilliseconds(400), 500, 400, 200, false, false);
            var adaptiveSingleCameraCompletion = adaptiveSingleCameraGate.ObserveAdaptive(
                "CAM1", "G1", "E3", string.Empty, start.AddMilliseconds(600), 800, 400, 200, false, false);
            if (adaptiveSingleCameraCompletion == null || adaptiveSingleCameraCompletion.CameraId != "CAM1")
            {
                throw new InvalidOperationException("单相机孔位原停留时长验证失败。");
            }
        }

        /// <summary>验证主界面简化日志使用真实覆盖时长、最小中心距，并能区分未经过、停留不足和其他原因。</summary>
        private static void VerifySimplifiedDetectionLogs()
        {
            var start = DateTime.UnixEpoch;
            var completedGate = new GunTipDwellGate();
            completedGate.ObserveAdaptive("CAM1", "G1", "L0", "H01", start, 500, 400, 200, true, false, 12.5D);
            completedGate.ObserveAdaptive("CAM1", "G1", "L1", "H01", start.AddMilliseconds(200), 500, 400, 200, false, false, 7D);
            completedGate.ObserveAdaptive("CAM1", "G1", "L2", "H01", start.AddMilliseconds(400), 500, 400, 200, false, false, 9.5D);
            var completion = completedGate.ObserveAdaptive(
                "CAM1", "G1", "L3", string.Empty, start.AddMilliseconds(600), 500, 400, 200, false, false);
            var completedLog = completion == null
                ? string.Empty
                : FrmMain.FormatCompletedSopHoleLog(
                    "工件A",
                    completion.HoleId,
                    1,
                    completion.HoldMilliseconds,
                    completion.MinimumCenterDistancePixels);
            var unavailableDistanceLog = FrmMain.FormatCompletedSopHoleLog(
                "工件A", "H02", 1, 600, double.NaN);
            if (completion == null
                || completion.HoldMilliseconds != 600
                || Math.Abs(completion.MinimumCenterDistancePixels - 7D) > 0.001D
                || completedLog != "工件A | 通路1 | 孔位H01完成 | 停留=0.600s | 最小中心距=7.0px"
                || !unavailableDistanceLog.EndsWith("最小中心距=不可用", StringComparison.Ordinal))
            {
                throw new InvalidOperationException("完成孔位日志的停留覆盖时间或最小中心距验证失败。");
            }

            var shortStayGate = new GunTipDwellGate();
            shortStayGate.ObserveAdaptive("CAM1", "G1", "S0", "H03", start, 800, 400, 200, true, false, 10D);
            shortStayGate.ObserveAdaptive("CAM1", "G1", "S1", "H03", start.AddMilliseconds(200), 800, 400, 200, false, false, 8D);
            shortStayGate.ObserveAdaptive("CAM1", "G1", "S2", string.Empty, start.AddMilliseconds(400), 800, 400, 200, false, false);
            shortStayGate.ObserveAdaptive("CAM1", "G1", "S3", "H03", start.AddMilliseconds(1000), 800, 400, 200, true, false, 6D);
            shortStayGate.ObserveAdaptive("CAM1", "G1", "S4", "H03", start.AddMilliseconds(1200), 800, 400, 200, false, false, 5D);
            shortStayGate.ObserveAdaptive("CAM1", "G1", "S5", string.Empty, start.AddMilliseconds(1400), 800, 400, 200, false, false);
            var shortStayEvidence = shortStayGate.GetHoleEvidence("H03");
            var shortStayReason = FrmMain.BuildUnfinishedSopHoleReason(
                shortStayEvidence, true, true, true, false);
            if (shortStayEvidence == null
                || shortStayEvidence.BestStayMilliseconds != 400
                || shortStayReason != "停留时间不够（实际0.400s/要求0.800s）")
            {
                throw new InvalidOperationException("多段短停留被错误累计，或停留不足原因格式不正确。");
            }

            var reachedWithoutCompletionGate = new GunTipDwellGate();
            reachedWithoutCompletionGate.ObserveAdaptive("CAM1", "G1", "R0", "H04", start, 500, 400, 200, true, false);
            reachedWithoutCompletionGate.ObserveAdaptive("CAM1", "G1", "R1", "H04", start.AddMilliseconds(200), 500, 400, 200, false, false);
            reachedWithoutCompletionGate.ObserveAdaptive("CAM1", "G1", "R2", "H04", start.AddMilliseconds(400), 500, 400, 200, false, false);
            reachedWithoutCompletionGate.ResetCamera("CAM1");
            var reachedReason = FrmMain.BuildUnfinishedSopHoleReason(
                reachedWithoutCompletionGate.GetHoleEvidence("H04"), true, true, true, false);
            var neverVisitedReason = FrmMain.BuildUnfinishedSopHoleReason(null, true, true, true, false);
            var missingTipReason = FrmMain.BuildUnfinishedSopHoleReason(null, true, true, false, false);
            var tentativeReason = FrmMain.BuildUnfinishedSopHoleReason(null, true, true, true, true);
            if (reachedReason != "其他原因（停留已达标，但未形成有效完成闭环）"
                || neverVisitedReason != "未经过（未检测到进入孔位ROI）"
                || !missingTipReason.StartsWith("其他原因", StringComparison.Ordinal)
                || tentativeReason != "其他原因（顺序提前后未按序复检）")
            {
                throw new InvalidOperationException("未完成孔位的未经过或其他原因分类验证失败。");
            }

            var nonOverlappingGate = new GunTipDwellGate();
            nonOverlappingGate.ObserveAdaptive("CAM1", "G1", "D0", "H05", start, 800, 400, 200, true, false);
            nonOverlappingGate.ObserveAdaptive("CAM1", "G1", "D1", "H05", start.AddMilliseconds(200), 800, 400, 200, false, false);
            nonOverlappingGate.ObserveAdaptive("CAM1", "G1", "D2", string.Empty, start.AddMilliseconds(400), 800, 400, 200, false, false);
            nonOverlappingGate.ObserveAdaptive("CAM2", "G2", "D3", "H05", start.AddMilliseconds(1000), 800, 400, 200, true, false);
            nonOverlappingGate.ObserveAdaptive("CAM2", "G2", "D4", "H05", start.AddMilliseconds(1200), 800, 400, 200, false, false);
            nonOverlappingGate.ObserveAdaptive("CAM2", "G2", "D5", string.Empty, start.AddMilliseconds(1400), 800, 400, 200, false, false);
            var overlapReason = FrmMain.BuildUnfinishedSopHoleReason(
                nonOverlappingGate.GetHoleEvidence("H05"), true, true, true, false);
            if (overlapReason != "其他原因（双相机停留未形成有效重叠）")
            {
                throw new InvalidOperationException("双相机非重叠停留原因验证失败。");
            }
        }

        /// <summary>
        /// 通过AIDT SOP ABI 5客户端向相机1 Runtime发送YV12测试帧并验证request_id回传链路。
        /// </summary>
        private static void RunAidtSmokeTest()
        {
            const int width = 64;
            const int height = 48;
            var yv12 = new byte[width * height * 3 / 2];
            for (var index = 0; index < width * height; index++)
            {
                yv12[index] = (byte)(index % 256);
            }
            for (var index = width * height; index < yv12.Length; index++)
            {
                yv12[index] = 128;
            }

            const string endpoint = "127.0.0.1:51051";
            var registeredModelId = AidtDetectionClient.ReadRegisteredModelId(endpoint);
            using (var detector = new AidtDetectionClient(
                endpoint,
                registeredModelId,
                "cam1"))
            {
                var detections = detector.Detect(
                    new DecodedVideoFrameEventArgs(yv12, width, height, DateTime.UtcNow));
                if (string.IsNullOrWhiteSpace(detector.LastRequestId)
                    || detections.Any(item => item.Bounds.Width <= 1F || item.Bounds.Height <= 1F))
                {
                    throw new InvalidOperationException("AIDT request_id或检测框验证失败。");
                }
                Console.WriteLine(string.Format(
                    "AIDT_SMOKE_TEST_OK;ABI={0};MODEL={1};DETECTIONS={2};REQUEST_ID={3}",
                    detector.AbiVersion,
                    registeredModelId,
                    detections.Count,
                    detector.LastRequestId));
            }
        }

        /// <summary>
        /// 连接56001和56002验证两个设备完整快照；v4校验游标文件，v3校验兼容快照模式。
        /// </summary>
        private static async Task RunAidtFullResultSmokeTestAsync()
        {
            var checkpointDirectory = Path.Combine(AppContext.BaseDirectory, "AidtSopSmokeCheckpoints");
            var receivedDevices = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var durableFeedDevices = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var syncRoot = new object();
            var completed = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            using (var monitor = new AidtSopResultMonitor(checkpointDirectory))
            {
                monitor.StateChanged += (sender, eventArgs) =>
                {
                    if (eventArgs == null || eventArgs.State == null || !eventArgs.State.IsSnapshot)
                    {
                        return;
                    }
                    lock (syncRoot)
                    {
                        receivedDevices.Add(eventArgs.State.DeviceId);
                        if (!string.IsNullOrWhiteSpace(eventArgs.State.FeedBootId))
                        {
                            durableFeedDevices.Add(eventArgs.State.DeviceId);
                        }
                        if (receivedDevices.Contains("device_a") && receivedDevices.Contains("device_b"))
                        {
                            completed.TrySetResult(true);
                        }
                    }
                };
                monitor.MonitorFailed += (sender, eventArgs) =>
                {
                    if (eventArgs != null && eventArgs.Exception != null)
                    {
                        completed.TrySetException(eventArgs.Exception);
                    }
                };
                monitor.Start();

                var timeout = Task.Delay(TimeSpan.FromSeconds(8));
                var finished = await Task.WhenAny(completed.Task, timeout).ConfigureAwait(false);
                if (finished != completed.Task)
                {
                    throw new TimeoutException("等待AIDT设备A和设备B完整快照超时。");
                }
                await completed.Task.ConfigureAwait(false);
                await monitor.StopAsync().ConfigureAwait(false);
            }

            var usesDurableFeed = durableFeedDevices.Contains("device_a")
                                  && durableFeedDevices.Contains("device_b");
            if (usesDurableFeed)
            {
                var deviceAPath = Path.Combine(checkpointDirectory, "device_a_cursor.json");
                var deviceBPath = Path.Combine(checkpointDirectory, "device_b_cursor.json");
                if (!File.Exists(deviceAPath) || !File.Exists(deviceBPath))
                {
                    throw new InvalidOperationException("AIDT两个设备的独立游标文件没有全部生成。");
                }
            }

            Console.WriteLine(usesDurableFeed
                ? "AIDT_FULL_RESULT_SMOKE_OK;DEVICES=device_a,device_b;MODE=v4;CHECKPOINTS=2"
                : "AIDT_FULL_RESULT_SMOKE_OK;DEVICES=device_a,device_b;MODE=v3-snapshot;CHECKPOINTS=0");
        }
    }
}
