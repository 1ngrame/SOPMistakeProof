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

            using (var login = new FrmLogin())
            {
                if (login.ShowDialog() == DialogResult.OK)
                {
                    Application.Run(new FrmMain());
                }
            }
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

        /// <summary>
        /// 在不登录相机的情况下验证四路配置迁移、证据融合和主窗体初始化。
        /// </summary>
        private static void RunSmokeTest()
        {
            var parameters = new ProjectParameters();
            ProjectConfigurationNormalizer.Normalize(parameters);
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
            if (parameters.RuntimeMode.Mode != SoftwareRunMode.Online
                || plc1Variables.Enabled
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
                || plc1Variables.GunRivetIndexAddress != "DB500.26"
                || plc2Variables.GunRivetIndexAddress != "DB500.26"
                || plc1Variables.Gun2RivetIndexAddress != "DB500.30"
                || plc2Variables.Gun2RivetIndexAddress != "DB500.30"
                || plc1Variables.Gun2StateAddress != "DB500.32"
                || plc2Variables.Gun2StateAddress != "DB500.32"
                || plc1Variables.CycleResultCodeAddress != "DB500.50"
                || plc2Variables.CycleResultCodeAddress != "DB500.50"
                || plc1Variables.ResultValidAddress != "DB500.51.0"
                || plc2Variables.ResultValidAddress != "DB500.51.0"
                || plc1Variables.VisionReadyAddress != "DB500.51.1"
                || plc2Variables.VisionReadyAddress != "DB500.51.1"
                || parameters.ProductionConfig.DetectionSampleIntervalMilliseconds != 200
                || !parameters.ProductionConfig.AutomaticWorkpieceCaptureEnabled
                || parameters.ProductionConfig.AutomaticPresenceCheckIntervalSeconds != 5
                || parameters.ProductionConfig.AutomaticDepartureConfirmationSeconds != 5
                || parameters.ProductionConfig.MaximumAutomaticRecordingMinutes != 4
                || string.IsNullOrWhiteSpace(parameters.ProductionConfig.SaveImagePath)
                || string.IsNullOrWhiteSpace(parameters.ProductionConfig.SaveVideoPath)
                || parameters.ProductionConfig.WorkpieceBoundaryTolerancePixels != 50
                || Math.Abs(parameters.ProductionConfig.GunDetectionMinimumConfidence - 0.50D) > 0.0001D
                || Math.Abs(parameters.ProductionConfig.GunKeypointMinimumConfidence - 0.50D) > 0.0001D)
            {
                throw new InvalidOperationException("在线模式、双S7-1500、抽帧间隔与枪嘴过滤安全默认值验证失败。");
            }
            var legacySinglePlcParameters = new ProjectParameters { Plc2Variables = null };
            ProjectConfigurationNormalizer.Normalize(legacySinglePlcParameters);
            if (legacySinglePlcParameters.Plc2Variables == null || legacySinglePlcParameters.Plc2Variables.Enabled)
            {
                throw new InvalidOperationException("旧版单PLC项目没有安全迁移出默认关闭的PLC2配置。");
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
            parameters.ProductionConfig.AutomaticDepartureConfirmationSeconds = 0;
            parameters.ProductionConfig.MaximumAutomaticRecordingMinutes = 0;
            ProjectConfigurationNormalizer.Normalize(parameters);
            if (parameters.ProductionConfig.AutomaticPresenceCheckIntervalSeconds != 5
                || parameters.ProductionConfig.AutomaticDepartureConfirmationSeconds != 5
                || parameters.ProductionConfig.MaximumAutomaticRecordingMinutes != 4)
            {
                throw new InvalidOperationException("无PLC自动采集参数没有恢复为5秒、5秒和4分钟的安全默认值。");
            }
            parameters.ProductionConfig.WorkpieceBoundaryTolerancePixels = -10;
            parameters.ProductionConfig.GunDetectionMinimumConfidence = -1D;
            parameters.ProductionConfig.GunKeypointMinimumConfidence = 2D;
            ProjectConfigurationNormalizer.Normalize(parameters);
            if (parameters.ProductionConfig.WorkpieceBoundaryTolerancePixels != 0
                || Math.Abs(parameters.ProductionConfig.GunDetectionMinimumConfidence) > 0.0001D
                || Math.Abs(parameters.ProductionConfig.GunKeypointMinimumConfidence - 1D) > 0.0001D)
            {
                throw new InvalidOperationException("工件边界容差或铆枪双置信度没有限制在安全范围内。");
            }
            parameters.ProductionConfig.WorkpieceBoundaryTolerancePixels = 50;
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
            parameters.RuntimeMode.Mode = SoftwareRunMode.Offline;
            parameters.PlcVariables.IpAddress = "192.168.1.10";
            parameters.Plc2Variables.IpAddress = "192.168.1.11";
            parameters.PlcVariables.StartWorkAddress = "DB10.2.0";
            parameters.Plc2Variables.StartWorkAddress = "DB10.2.0";
            parameters.PlcVariables.CycleResultCodeAddress = "DB10.14";
            parameters.Plc2Variables.CycleResultCodeAddress = "DB10.14";
            var integrationClone = parameters.Clone();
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
            if (integrationClone.RuntimeMode.Mode != SoftwareRunMode.Offline
                || integrationClone.PlcVariables.IpAddress != "192.168.1.10"
                || integrationClone.Plc2Variables.IpAddress != "192.168.1.11"
                || integrationClone.PlcVariables.StartWorkAddress != "DB10.2.0"
                || integrationClone.Plc2Variables.StartWorkAddress != "DB10.2.0"
                || integrationClone.PlcVariables.CycleResultCodeAddress != "DB10.14"
                || integrationClone.Plc2Variables.CycleResultCodeAddress != "DB10.14")
            {
                throw new InvalidOperationException("运行模式与双S7-1500可配置地址克隆验证失败。");
            }
            var plcRoundTripPath = Path.Combine(Path.GetTempPath(), "sop-plc-address-" + Guid.NewGuid().ToString("N") + ".json");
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
                    || reloadedParameters.PlcVariables.CycleResultCodeAddress != "DB10.14"
                    || reloadedParameters.Plc2Variables.CycleResultCodeAddress != "DB10.14")
                {
                    throw new InvalidOperationException("双S7-1500可配置地址JSON保存和加载验证失败。");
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
                if (configTree == null
                    || !configTree.Nodes.Cast<TreeNode>().Any(node => node.Text.StartsWith("PLC1", StringComparison.Ordinal))
                    || !configTree.Nodes.Cast<TreeNode>().Any(node => node.Text.StartsWith("PLC2", StringComparison.Ordinal)))
                {
                    throw new InvalidOperationException("参数设置未同时显示PLC1和PLC2配置节点。");
                }
            }
            parameters.RuntimeMode.Mode = SoftwareRunMode.Online;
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
            if (wrongLaneOrder.ResultType != SopSequenceResultType.WrongSequence
                || !wrongLaneOrder.ActionAccepted
                || !wrongLaneOrder.SkippedHoleIds.Contains("H01")
                || recoveryMachine.GetPendingHoleIds().All(id => id != "H01")
                || recoveryMachine.GetCurrentStep(1)?.Roi?.HoleId != "H01")
            {
                throw new InvalidOperationException("同通路漏孔后继续识别验证失败。");
            }
            var recoveredEarlierHole = recoveryMachine.ProcessAction(
                new RivetingActionEvent { HoleId = "H01", StepNo = 1, IsValid = true });
            if (!recoveredEarlierHole.IsOk
                || recoveryMachine.GetCurrentStep(1) != null
                || recoveryMachine.GetPendingHoleIds().Any(id => id == "H01" || id == "H02"))
            {
                throw new InvalidOperationException("同通路前序孔位补检与已命中孔位衔接验证失败。");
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
                || !FrmMain.IsPointWithinExpandedQuadrilateral(workpiecePolygon, new PointF(50F, 50F), 10D)
                || !FrmMain.IsPointWithinExpandedQuadrilateral(workpiecePolygon, new PointF(110F, 50F), 10D)
                || FrmMain.IsPointWithinExpandedQuadrilateral(workpiecePolygon, new PointF(111F, 50F), 10D))
            {
                throw new InvalidOperationException("双铆枪目标框、关键点置信度或工件四边形边界过滤验证失败。");
            }

            var cycleEvaluator = new WorkpieceCycleEvaluationService();
            var okCycle = cycleEvaluator.Evaluate("A", DateTime.UtcNow, DateTime.UtcNow, true, true, true, string.Empty);
            var ngCycle = cycleEvaluator.Evaluate("A", DateTime.UtcNow, DateTime.UtcNow, false, true, true, "H02");
            var invalidCycle = cycleEvaluator.Evaluate("A", DateTime.UtcNow, DateTime.UtcNow, false, true, false, "H01");
            if (okCycle.Status != WorkpieceCycleStatus.Ok
                || ngCycle.Status != WorkpieceCycleStatus.Ng
                || invalidCycle.Status != WorkpieceCycleStatus.Invalid)
            {
                throw new InvalidOperationException("整件周期OK、NG、Invalid结算验证失败。");
            }
            if (!FrmMain.ShouldShowManualWorkpieceButtons(SoftwareRunMode.Online, false)
                || FrmMain.ShouldShowManualWorkpieceButtons(SoftwareRunMode.Offline, false)
                || FrmMain.ShouldShowManualWorkpieceButtons(SoftwareRunMode.Online, true))
            {
                throw new InvalidOperationException("工件A手动信号按钮的模式或PLC显隐规则验证失败。");
            }
            if (FrmMain.ResolveReadableStatusTextColor(Color.LightGreen) != Color.FromArgb(14, 37, 51)
                || FrmMain.ResolveReadableStatusTextColor(Color.Khaki) != Color.FromArgb(14, 37, 51)
                || FrmMain.ResolveReadableStatusTextColor(Color.Red) != Color.White
                || FrmMain.ResolveReadableStatusTextColor(Color.DimGray) != Color.White)
            {
                throw new InvalidOperationException("底部状态栏没有根据背景亮度切换为高对比度文字颜色。");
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
                var totalCountLabel = form.GetType().GetField("lbl_TotalCount", flags)?.GetValue(form) as Label;
                var correctCountLabel = form.GetType().GetField("lbl_OKCount", flags)?.GetValue(form) as Label;
                var incorrectCountLabel = form.GetType().GetField("lbl_NGCount", flags)?.GetValue(form) as Label;
                var exceptionCountLabel = form.GetType().GetField("lbl_ErrorCount", flags)?.GetValue(form) as Label;
                var workRateChart = form.GetType().GetField("chart1", flags)?.GetValue(form)
                    as System.Windows.Forms.DataVisualization.Charting.Chart;
                if (recordStatisticsMethod == null
                    || totalCountLabel?.Text != "3"
                    || correctCountLabel?.Text != "1"
                    || incorrectCountLabel?.Text != "1"
                    || exceptionCountLabel?.Text != "1"
                    || workRateChart == null
                    || workRateChart.Series[0].Points.Count != 3)
                {
                    throw new InvalidOperationException(string.Format(
                        "主界面作业统计数字或三分类饼图刷新验证失败：handle={0}, total={1}, ok={2}, ng={3}, error={4}, pie={5}。",
                        form.IsHandleCreated,
                        totalCountLabel?.Text ?? "null",
                        correctCountLabel?.Text ?? "null",
                        incorrectCountLabel?.Text ?? "null",
                        exceptionCountLabel?.Text ?? "null",
                        workRateChart == null ? -1 : workRateChart.Series[0].Points.Count));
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
                foreach (var controlName in new[] { "Btn_TestWorkpieceAStart", "Btn_TestWorkpieceAEnd", "Btn_OfflineVideoTest", "Btn_Start", "Btn_Stop" })
                {
                    if (!(form.GetType().GetField(controlName, flags)?.GetValue(form) is Button))
                    {
                        throw new InvalidOperationException("主界面缺少顶部运行按钮：" + controlName);
                    }
                }
                foreach (var controlName in new[] { "Btn_CaptureSnapshot", "Btn_RecordVideo" })
                {
                    if (!(form.GetType().GetField(controlName, flags)?.GetValue(form) is ToolStripMenuItem))
                    {
                        throw new InvalidOperationException("主界面缺少相机操作菜单：" + controlName);
                    }
                }
                var menuStrip = form.GetType().GetField("menuStrip1", flags)?.GetValue(form) as MenuStrip;
                var captureMenu = form.GetType().GetField("Btn_CaptureSnapshot", flags)?.GetValue(form) as ToolStripMenuItem;
                var captureCamera12Menu = form.GetType().GetField("CaptureCamera12ToolStripMenuItem", flags)?.GetValue(form) as ToolStripMenuItem;
                var captureCamera34Menu = form.GetType().GetField("CaptureCamera34ToolStripMenuItem", flags)?.GetValue(form) as ToolStripMenuItem;
                var recordMenu = form.GetType().GetField("Btn_RecordVideo", flags)?.GetValue(form) as ToolStripMenuItem;
                var recordCamera12Menu = form.GetType().GetField("RecordCamera12ToolStripMenuItem", flags)?.GetValue(form) as ToolStripMenuItem;
                var recordCamera34Menu = form.GetType().GetField("RecordCamera34ToolStripMenuItem", flags)?.GetValue(form) as ToolStripMenuItem;
                var offlineImageMenu = form.GetType().GetField("OfflineImageInferenceToolStripMenuItem", flags)?.GetValue(form) as ToolStripMenuItem;
                var offlineImageHandler = form.GetType().GetMethod("OfflineImageInferenceToolStripMenuItem_Click", flags);
                var offlineInferenceMenu = form.GetType().GetField("OfflineVideoInferenceToolStripMenuItem", flags)?.GetValue(form) as ToolStripMenuItem;
                var offlineDualVideoMenu = form.GetType().GetField("OfflineDualVideoToolStripMenuItem", flags)?.GetValue(form) as ToolStripMenuItem;
                var offlineDualVideo34Menu = form.GetType().GetField("OfflineDualVideo34ToolStripMenuItem", flags)?.GetValue(form) as ToolStripMenuItem;
                var stopOfflineMenu = form.GetType().GetField("StopOfflineVideoInferenceToolStripMenuItem", flags)?.GetValue(form) as ToolStripMenuItem;
                if (menuStrip == null
                    || !menuStrip.Items.OfType<ToolStripMenuItem>().Any(item => item.Text == "相机操作")
                    || captureMenu == null
                    || captureCamera12Menu == null
                    || captureCamera34Menu == null
                    || recordMenu == null
                    || recordCamera12Menu == null
                    || recordCamera34Menu == null
                    || offlineImageMenu == null
                    || offlineImageHandler == null
                    || offlineInferenceMenu == null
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
                if (carModelLabel == null
                    || plc1Status == null
                    || plc2Status == null
                    || form.GetType().GetField("Chk_UseInsp", flags) != null
                    || !plc1Status.Text.Contains("CAM1+CAM2", StringComparison.Ordinal)
                    || !plc2Status.Text.Contains("CAM3+CAM4", StringComparison.Ordinal))
                {
                    throw new InvalidOperationException("PLC状态、车型显示或无效识别复选框清理验证失败。");
                }
                var encodedModel = new byte[] { 20, 6, (byte)'1', (byte)'2', (byte)'3', (byte)'4', (byte)'5', (byte)'6' };
                if (FrmMain.DecodeSiemensString(encodedModel, 20) != "123456")
                {
                    throw new InvalidOperationException("西门子String[20]车型解码验证失败。");
                }

                var topPanel = form.GetType().GetField("tableLayoutPanel12", flags)?.GetValue(form) as TableLayoutPanel;
                var startSignalButton = form.GetType().GetField("Btn_TestWorkpieceAStart", flags)?.GetValue(form) as Button;
                var endSignalButton = form.GetType().GetField("Btn_TestWorkpieceAEnd", flags)?.GetValue(form) as Button;
                var modeButton = form.GetType().GetField("Btn_OfflineVideoTest", flags)?.GetValue(form) as Button;
                var startButton = form.GetType().GetField("Btn_Start", flags)?.GetValue(form) as Button;
                var stopButton = form.GetType().GetField("Btn_Stop", flags)?.GetValue(form) as Button;
                if (topPanel == null
                    || topPanel.ColumnCount != 9
                    || topPanel.GetColumn(startSignalButton) != 2
                    || topPanel.GetColumn(endSignalButton) != 3
                    || topPanel.GetColumn(modeButton) != 6
                    || topPanel.GetColumn(startButton) != 7
                    || topPanel.GetColumn(stopButton) != 8
                    || startButton.Text != "开始预览"
                    || stopButton.Text != "结束预览")
                {
                    throw new InvalidOperationException("顶部运行按钮没有保持原九列位置或预览文字。");
                }

                var configureGrid = form.GetType().GetMethod("ConfigureCameraGrid", flags);
                var prepareOfflinePlaybackLayout = form.GetType().GetMethod("PrepareOfflinePlaybackLayout", flags);
                var initializeCameraPreviews = form.GetType().GetMethod("InitializeCameraPreviewsOnStartup", flags);
                var cameraGridField = form.GetType().GetField("tableLayoutPanel3", flags);
                var camera1Field = form.GetType().GetField("pictureBox1", flags);
                var camera2Field = form.GetType().GetField("pictureBox2", flags);
                var camera3Field = form.GetType().GetField("pictureBox3", flags);
                var camera4Field = form.GetType().GetField("pictureBox4", flags);
                if (configureGrid == null
                    || prepareOfflinePlaybackLayout == null
                    || initializeCameraPreviews == null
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
                var sopList = form.GetType().GetField("listView1", flags)?.GetValue(form) as ListView;
                var sopTab = form.GetType().GetField("tabPage1", flags)?.GetValue(form) as TabPage;
                const string uiStateJson = "{\"device_id\":\"device_a\",\"ready\":true,\"expected_sequence\":2,\"confirmed_count\":1,\"total_holes\":54,\"progress_text\":\"1/54\",\"hole_states\":[{\"sequence\":1,\"device_confirmed\":true,\"status\":\"confirmed\"},{\"sequence\":2,\"device_confirmed\":false,\"status\":\"expected\"}]}";
                if (populateSopList == null || applyAidtState == null || sopList == null || sopTab == null)
                {
                    throw new InvalidOperationException("主界面缺少AIDT中性结果接收成员。");
                }
                populateSopList.Invoke(form, new object[] { mappingActions });
                applyAidtState.Invoke(form, new object[] { AidtSopBusinessState.Parse("boot-ui", 1, false, uiStateJson) });
                if (sopList.Items.Count != 54
                    || sopList.Items[0].SubItems[4].Text == "已完成"
                    || sopList.Items[1].SubItems[4].Text == "当前步骤"
                    || sopList.Columns.Count != 7
                    || sopList.Columns[6].Text != "通路"
                    || sopList.Columns[6].DisplayIndex != 1
                    || sopList.Items[0].SubItems[6].Text != "通路1"
                    || !sopTab.Text.Contains("通路1 54 + 通路2 0 = 54"))
                {
                    throw new InvalidOperationException("SOP表格通路列、总孔数或AIDT中性状态验证失败。");
                }
                populateSopList.Invoke(form, new object[] { dualLaneSteps });
                if (sopList.Items.Count != 4
                    || sopList.Items.Cast<ListViewItem>().Count(item => item.SubItems[6].Text == "通路1") != 2
                    || sopList.Items.Cast<ListViewItem>().Count(item => item.SubItems[6].Text == "通路2") != 2
                    || !sopTab.Text.Contains("通路1 2 + 通路2 2 = 4"))
                {
                    throw new InvalidOperationException("双通路行显示或启用孔位合计验证失败。");
                }

                var resetWorkpieceUi = form.GetType().GetMethod("ResetWorkpieceSopUiThreadSafe", flags);
                var applyWorkpieceResult = form.GetType().GetMethod("ApplyWorkpieceSopResultToUi", flags);
                var sequenceVersionField = form.GetType().GetField("_sopSequenceVersion", flags);
                var firstAction = sopList.Items[0].Tag as SopActionItem;
                sopList.Items[0].SubItems[3].Text = "0.777 s";
                sopList.Items[0].SubItems[4].Text = "已完成";
                sopList.Items[0].BackColor = Color.FromArgb(20, 64, 48);
                resetWorkpieceUi?.Invoke(form, new object[] { "A" });
                if (resetWorkpieceUi == null
                    || applyWorkpieceResult == null
                    || sequenceVersionField == null
                    || firstAction == null
                    || sopList.Items[0].SubItems[3].Text != "-"
                    || sopList.Items[0].SubItems[4].Text == "已完成"
                    || sopList.Items[0].BackColor != sopList.BackColor)
                {
                    throw new InvalidOperationException("新工件开始时没有清除上一周期耗时、状态或行颜色。");
                }
                var actionStartedAt = DateTime.UtcNow;
                applyWorkpieceResult.Invoke(form, new object[]
                {
                    "A",
                    new SopSequenceJudgeResult
                    {
                        ResultType = SopSequenceResultType.StepOk,
                        ExpectedStepNo = firstAction.StepNo,
                        ActualHoleId = firstAction.HoleId,
                        ActionEvent = new RivetingActionEvent
                        {
                            StartTime = actionStartedAt,
                            EndTime = actionStartedAt.AddMilliseconds(650)
                        }
                    },
                    (int)sequenceVersionField.GetValue(form)
                });
                if (sopList.Items[0].SubItems[3].Text != "0.650 s"
                    || sopList.Items[0].SubItems[4].Text != "已完成"
                    || sopList.Items[0].BackColor != Color.FromArgb(20, 64, 48))
                {
                    throw new InvalidOperationException("已完成孔位没有显示本周期耗时或绿色背景。");
                }
            }
            using (var configForm = new Forms.FrmConfig(parameters.Clone(), "SMOKE"))
            {
                var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                var configTree = configForm.GetType().GetField("treeView1", flags)?.GetValue(configForm) as TreeView;
                if (configTree == null
                    || !configTree.Nodes.Cast<TreeNode>().Any(node => node.Text == "运行模式")
                    || !configTree.Nodes.Cast<TreeNode>().Any(node => node.Text.Contains("S7-1500")))
                {
                    throw new InvalidOperationException("参数设置缺少运行模式或S7-1500配置入口。");
                }
            }
            using (var previewService = new Core.Camera.Services.HikvisionPreviewService())
            {
                if (previewService.IsConnected || previewService.IsPreviewing
                    || previewService.GetType().GetMethod("Connect") == null
                    || previewService.GetType().GetMethod("StopStreaming") == null)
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
                var radiusControl = actionForm.GetType().GetField("numRoiRadius", flags)?.GetValue(actionForm) as NumericUpDown;
                var pointRoiMethod = actionForm.GetType().GetMethod("CreateRoiFromCenter", flags);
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
                var gunDetectionConfidenceProperty = System.ComponentModel.TypeDescriptor
                    .GetProperties(typeof(ProductionConfig))[nameof(ProductionConfig.GunDetectionMinimumConfidence)];
                var gunConfidenceProperty = System.ComponentModel.TypeDescriptor
                    .GetProperties(typeof(ProductionConfig))[nameof(ProductionConfig.GunKeypointMinimumConfidence)];
                var snapshotPathProperty = System.ComponentModel.TypeDescriptor
                    .GetProperties(typeof(ProductionConfig))[nameof(ProductionConfig.SaveImagePath)];
                var recordingPathProperty = System.ComponentModel.TypeDescriptor
                    .GetProperties(typeof(ProductionConfig))[nameof(ProductionConfig.SaveVideoPath)];
                var automaticIntervalProperty = System.ComponentModel.TypeDescriptor
                    .GetProperties(typeof(ProductionConfig))[nameof(ProductionConfig.AutomaticPresenceCheckIntervalSeconds)];
                var automaticDepartureProperty = System.ComponentModel.TypeDescriptor
                    .GetProperties(typeof(ProductionConfig))[nameof(ProductionConfig.AutomaticDepartureConfirmationSeconds)];
                var automaticMaximumProperty = System.ComponentModel.TypeDescriptor
                    .GetProperties(typeof(ProductionConfig))[nameof(ProductionConfig.MaximumAutomaticRecordingMinutes)];
                if (radiusControl == null || radiusControl.Value != 30 || pointRoiMethod == null || roiRadiusProperty == null
                    || boundaryToleranceProperty == null || gunDetectionConfidenceProperty == null || gunConfidenceProperty == null
                    || snapshotPathProperty == null || recordingPathProperty == null
                    || automaticIntervalProperty == null || automaticDepartureProperty == null || automaticMaximumProperty == null
                    || actions == null || actionGrid == null || newButton == null || holeName == null
                    || newButtonClick == null || refreshActionList == null || editingHoleId == null)
                {
                    throw new InvalidOperationException("孔位编辑器缺少点标记或项目级ROI扩散像素设置。");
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
                Roi = new Common.Models.HoleRoiDefinition { X = 100, Y = 120, Width = 20, Height = 20 }
            });
            ProjectConfigurationNormalizer.Normalize(globalRoiParameters);
            if (globalRoiParameters.SopActions[0].Roi.Width != 90
                || globalRoiParameters.SopActions[0].Roi.Height != 90)
            {
                throw new InvalidOperationException("项目级ROI扩散像素没有统一应用到已有孔位。");
            }
            if (!FrmMain.HasAutomaticDepartureTimedOut(DateTime.UtcNow.AddSeconds(-5), DateTime.UtcNow, 5)
                || !FrmMain.HasAutomaticRecordingTimedOut(DateTime.UtcNow.AddMinutes(-4), DateTime.UtcNow, 4)
                || FrmMain.HasAutomaticRecordingTimedOut(DateTime.UtcNow.AddMinutes(-3), DateTime.UtcNow, 4))
            {
                throw new InvalidOperationException("无PLC自动离开确认或4分钟强制结束逻辑验证失败。");
            }
            Console.WriteLine("SMOKE_TEST_OK;MAIN_MENU=PASS;OFFLINE_IMAGE_MENU=PASS;OFFLINE_IMAGE_TO_DUAL_VIDEO=PASS;OFFLINE_VIDEO_MENU=PASS;OFFLINE_SAMPLE_200MS=PASS;OFFLINE_NATIVE_SPEED=PASS;TIP_HOLD_CADENCE=PASS;SEQUENCE_RECOVERY=PASS;DUAL_VIDEO_MAPPING=PASS;AIDT_STATE_IGNORED=PASS;PURE_GEOMETRY_HOLE_MAP=PASS;GUN_TIP_CROSSHAIR=PASS;MULTI_GUN_TIPS=PASS;CAMERA_X_WORK_AREA=PASS;WORKPIECE_GUN_FILTER=PASS;SOP_CYCLE_UI_RESET=PASS;SOP_COMPLETED_GREEN=PASS;STATUS_TEXT_CONTRAST=PASS;SOP_LANE_COLUMN=PASS;SOP_LANE_TOTAL=PASS;RUN_MODE=PASS;S7_1500_CONFIG=PASS;DUAL_PLC_CONFIG=PASS;PLC_CAMERA_BINDING=PASS;PLC_STATUS_UI=PASS;PLC_CAR_MODEL=PASS;MANUAL_CYCLE_BUTTON_VISIBILITY=PASS;CYCLE_RECORDING_NAME=PASS;AUTO_CAPTURE_LIMIT=PASS;CAMERA_LOGIN_ONLY=PASS;CAMERA_SLOTS=4;TOPOLOGY_2_4=PASS;TWO_CAMERA_LAYOUT=PASS;ASPECT_RATIO_PREVIEW=PASS;NATIVE_VIDEO_NO_FLICKER=PASS;FOUR_CAMERA_LAYOUT=PASS;FUSION=PASS;AIDT_FULL_RESULT=PASS;REFERENCE_HOMOGRAPHY=PASS;LOCALIZATION_HIDDEN=PASS;GLOBAL_POINT_ROI=PASS;VIRTUAL_MODEL=PASS;DUAL_WORKPIECE=PASS;DUAL_LANE=PASS;PART_CYCLE=PASS;WORK_STATISTICS=PASS;TIME_RANGE_QUERY=PASS;GRID_FALLBACK=PASS");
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
