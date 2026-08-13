using SOPMistakeProofing.Common.Models;
using SOPMistakeProofing.Common.Services;
using SOPMistakeProofing.Core.Camera.Models;
using SOPMistakeProofing.Core.Detection.Models;
using SOPMistakeProofing.Core.Detection.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using SOPMistakeProofing.DAL;

namespace SOPMistakeProofing
{
    internal static class Program
    {
        /// <summary>
        /// 应用程序的主入口点。
        /// </summary>
        [STAThread]
        static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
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

        /// <summary>
        /// 在不登录相机的情况下验证四路配置迁移、证据融合和主窗体初始化。
        /// </summary>
        private static void RunSmokeTest()
        {
            var parameters = new ProjectParameters();
            ProjectConfigurationNormalizer.Normalize(parameters);
            var plcVariables = parameters.PlcVariables;
            if (parameters.RuntimeMode.Mode != SoftwareRunMode.Online
                || plcVariables.Enabled
                || plcVariables.Port != 102
                || plcVariables.Rack != 0
                || plcVariables.Slot != 1
                || plcVariables.PollIntervalMilliseconds < 50
                || parameters.ProductionConfig.DetectionSampleIntervalMilliseconds != 200)
            {
                throw new InvalidOperationException("在线模式、S7-1500与抽帧间隔的安全默认值验证失败。");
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
            parameters.RuntimeMode.Mode = SoftwareRunMode.Offline;
            parameters.PlcVariables.IpAddress = "192.168.1.10";
            var integrationClone = parameters.Clone();
            if (integrationClone.RuntimeMode.Mode != SoftwareRunMode.Offline
                || integrationClone.PlcVariables.IpAddress != "192.168.1.10")
            {
                throw new InvalidOperationException("运行模式与S7-1500项目配置克隆验证失败。");
            }
            parameters.RuntimeMode.Mode = SoftwareRunMode.Online;
            if (parameters.Cameras.Count != 4 || parameters.Cameras.Count(item => item.Enabled) != 2)
            {
                throw new InvalidOperationException("多相机默认配置迁移失败。");
            }
            ProjectConfigurationNormalizer.FindCamera(parameters, "CAM2").Device.DeviceAddress = "192.168.1.65";
            ProjectConfigurationNormalizer.FindCamera(parameters, "CAM3").Enabled = true;
            ProjectConfigurationNormalizer.FindCamera(parameters, "CAM4").Enabled = true;
            ProjectConfigurationNormalizer.Normalize(parameters);
            if (ProjectConfigurationNormalizer.ValidateProductionTopology(parameters).Count != 0
                || parameters.WorkpieceSlots.Count(item => item.Enabled) != 2)
            {
                throw new InvalidOperationException("四相机双工件拓扑验证失败。");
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
            var dualLaneMachine = new SopSequenceStateMachine(dualLaneSteps);
            var wrongLaneOrder = dualLaneMachine.ProcessAction(
                new RivetingActionEvent { HoleId = "H02", StepNo = 3, IsValid = true });
            var lane2First = dualLaneMachine.ProcessAction(
                new RivetingActionEvent { HoleId = "H31", StepNo = 2, IsValid = true });
            var lane1First = dualLaneMachine.ProcessAction(
                new RivetingActionEvent { HoleId = "H01", StepNo = 1, IsValid = true });
            var lane1Second = dualLaneMachine.ProcessAction(
                new RivetingActionEvent { HoleId = "H02", StepNo = 3, IsValid = true });
            var lane2Second = dualLaneMachine.ProcessAction(
                new RivetingActionEvent { HoleId = "H32", StepNo = 4, IsValid = true });
            if (wrongLaneOrder.ResultType != SopSequenceResultType.WrongSequence
                || lane2First.LaneId != 2
                || lane1First.LaneId != 1
                || lane1Second.ResultType != SopSequenceResultType.StepOk
                || lane2Second.ResultType != SopSequenceResultType.Completed
                || !dualLaneMachine.IsCompleted)
            {
                throw new InvalidOperationException("单工件双通路独立顺序验证失败。");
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

            using (var form = new FrmMain())
            {
                form.CreateControl();
                var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                foreach (var controlName in new[] { "pictureBox1", "pictureBox2", "pictureBox3", "pictureBox4" })
                {
                    if (form.GetType().GetField(controlName, flags) == null)
                    {
                        throw new InvalidOperationException("主界面缺少设计器相机控件：" + controlName);
                    }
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
                var recordMenu = form.GetType().GetField("Btn_RecordVideo", flags)?.GetValue(form) as ToolStripMenuItem;
                var offlineInferenceMenu = form.GetType().GetField("OfflineVideoInferenceToolStripMenuItem", flags)?.GetValue(form) as ToolStripMenuItem;
                if (menuStrip == null
                    || !menuStrip.Items.OfType<ToolStripMenuItem>().Any(item => item.Text == "相机操作")
                    || captureMenu == null
                    || recordMenu == null
                    || offlineInferenceMenu == null
                    || captureMenu.DropDownItems.Count != 4
                    || recordMenu.DropDownItems.Count != 4
                    || captureMenu.ForeColor != System.Drawing.Color.White
                    || recordMenu.ForeColor != System.Drawing.Color.White
                    || captureMenu.DropDownItems.Cast<ToolStripMenuItem>().Any(item => item.Enabled)
                    || recordMenu.DropDownItems.Cast<ToolStripMenuItem>().Any(item => item.Enabled))
                {
                    throw new InvalidOperationException("主界面相机操作菜单缺少四路抓拍、录像或离线推理入口。");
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
                    || topPanel.GetColumn(stopButton) != 8)
                {
                    throw new InvalidOperationException("顶部运行按钮没有保持原九列位置。");
                }

                var configureGrid = form.GetType().GetMethod("ConfigureCameraGrid", flags);
                var initializeCameraPreviews = form.GetType().GetMethod("InitializeCameraPreviewsOnStartup", flags);
                var cameraGridField = form.GetType().GetField("tableLayoutPanel3", flags);
                var camera1Field = form.GetType().GetField("pictureBox1", flags);
                var camera2Field = form.GetType().GetField("pictureBox2", flags);
                var camera3Field = form.GetType().GetField("pictureBox3", flags);
                var camera4Field = form.GetType().GetField("pictureBox4", flags);
                if (configureGrid == null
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
                if (cameraGrid.GetColumnSpan(camera1) != 1
                    || cameraGrid.GetColumnSpan(camera2) != 1
                    || cameraGrid.GetColumnSpan(camera3) != 1
                    || cameraGrid.GetColumnSpan(camera4) != 1
                    || cameraGrid.GetColumn(camera1) != 0
                    || cameraGrid.GetRow(camera1) != 0
                    || cameraGrid.GetColumn(camera2) != 1
                    || cameraGrid.GetRow(camera2) != 0
                    || cameraGrid.GetColumn(camera3) != 0
                    || cameraGrid.GetRow(camera3) != 1
                    || cameraGrid.GetColumn(camera4) != 1
                    || cameraGrid.GetRow(camera4) != 1)
                {
                    throw new InvalidOperationException("两相机模式未保持固定四宫格布局。");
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
            if (localizationProperty == null || localizationProperty.IsBrowsable)
            {
                throw new InvalidOperationException("相机参数仍显示工件定位模块。");
            }
            using (var actionForm = new Forms.FrmActionEdit("SMOKE"))
            {
                var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                var radiusControl = actionForm.GetType().GetField("numRoiRadius", flags)?.GetValue(actionForm) as NumericUpDown;
                var pointRoiMethod = actionForm.GetType().GetMethod("CreateRoiFromCenter", flags);
                var roiRadiusProperty = System.ComponentModel.TypeDescriptor
                    .GetProperties(typeof(ProductionConfig))[nameof(ProductionConfig.HoleRoiRadiusPixels)];
                if (radiusControl == null || radiusControl.Value != 30 || pointRoiMethod == null || roiRadiusProperty == null)
                {
                    throw new InvalidOperationException("孔位编辑器缺少点标记或项目级ROI扩散像素设置。");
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
            Console.WriteLine("SMOKE_TEST_OK;MAIN_MENU=PASS;OFFLINE_VIDEO_MENU=PASS;RUN_MODE=PASS;S7_1500_CONFIG=PASS;CAMERA_LOGIN_ONLY=PASS;CAMERA_SLOTS=4;TOPOLOGY_2_4=PASS;FUSION=PASS;LOCALIZATION_HIDDEN=PASS;GLOBAL_POINT_ROI=PASS;VIRTUAL_MODEL=PASS;DUAL_WORKPIECE=PASS;DUAL_LANE=PASS;PART_CYCLE=PASS;GRID_FALLBACK=PASS");
        }

        /// <summary>
        /// 通过正式AIDT客户端DLL向本机接收端发送内存灰度图，并验证返回框可被当前程序解析。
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

            using (var detector = new AidtDetectionClient("127.0.0.1:50071", "builtin-connectivity-test"))
            {
                var detections = detector.Detect(
                    new DecodedVideoFrameEventArgs(yv12, width, height, DateTime.UtcNow));
                if (detections.Count == 0 || detections.Any(item => item.Bounds.Width <= 1F || item.Bounds.Height <= 1F))
                {
                    throw new InvalidOperationException("AIDT未返回可绘制的有效检测框。");
                }
                Console.WriteLine(string.Format(
                    "AIDT_SMOKE_TEST_OK;ABI={0};DETECTIONS={1};LABEL={2}",
                    detector.AbiVersion,
                    detections.Count,
                    detections[0].Label));
            }
        }
    }
}
