using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using SOPMistakeProofing.Common.Models;
using SOPMistakeProofing.Common.Services;
using SOPMistakeProofing.Core.Camera.Models;
using SOPMistakeProofing.Core.Detection.Models;
using SOPMistakeProofing.Core.Detection.Services;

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
            }
            Console.WriteLine("SMOKE_TEST_OK;CAMERA_SLOTS=4;TOPOLOGY_2_4=PASS;FUSION=PASS;LOCALIZATION=PASS;DUAL_SOP=PASS");
        }
    }
}
