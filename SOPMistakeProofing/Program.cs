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
            var plcVariables = new PlcVariables();
            if (plcVariables.Enabled
                || plcVariables.Port != 502
                || plcVariables.Station != 1
                || plcVariables.PollIntervalMilliseconds < 50)
            {
                throw new InvalidOperationException("PLC预留配置的安全默认值验证失败。");
            }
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
                foreach (var controlName in new[] { "Btn_TestWorkpieceAStart", "Btn_TestWorkpieceAEnd" })
                {
                    if (!(form.GetType().GetField(controlName, flags)?.GetValue(form) is Button))
                    {
                        throw new InvalidOperationException("主界面缺少工件A周期测试按钮：" + controlName);
                    }
                }
                foreach (var controlName in new[] { "Btn_CaptureSnapshot", "Btn_RecordVideo" })
                {
                    if (!(form.GetType().GetField(controlName, flags)?.GetValue(form) is Button))
                    {
                        throw new InvalidOperationException("主界面缺少相机媒体按钮：" + controlName);
                    }
                }

                var configureGrid = form.GetType().GetMethod("ConfigureCameraGrid", flags);
                var cameraGridField = form.GetType().GetField("tableLayoutPanel3", flags);
                var camera1Field = form.GetType().GetField("pictureBox1", flags);
                var camera2Field = form.GetType().GetField("pictureBox2", flags);
                var camera3Field = form.GetType().GetField("pictureBox3", flags);
                var camera4Field = form.GetType().GetField("pictureBox4", flags);
                if (configureGrid == null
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
            Console.WriteLine("SMOKE_TEST_OK;CAMERA_SLOTS=4;TOPOLOGY_2_4=PASS;FUSION=PASS;LOCALIZATION=PASS;DUAL_WORKPIECE=PASS;DUAL_LANE=PASS;PART_CYCLE=PASS;GRID_FALLBACK=PASS");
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
