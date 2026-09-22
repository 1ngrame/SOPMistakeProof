using System;
using System.Collections.Generic;
using System.Linq;
using SOPMistakeProofing.Common.Models;

namespace SOPMistakeProofing.Common.Services
{
    /// <summary>
    /// 将旧版固定双相机项目迁移为四槽位配置，并校验2路/4路生产拓扑。
    /// </summary>
    public static class ProjectConfigurationNormalizer
    {
        /// <summary>
        /// 校验指定工位的可检测孔位均已互斥分配给有效物理枪；不修改旧项目的未绑定状态。
        /// </summary>
        public static string ValidateGunAssignments(ProjectParameters parameters, string workpieceSlotId)
        {
            var slot = parameters?.WorkpieceSlots?.FirstOrDefault(item => item != null
                && string.Equals(item.SlotId, workpieceSlotId, StringComparison.OrdinalIgnoreCase));
            if (slot == null || !slot.Enabled)
            {
                return "工位" + workpieceSlotId + "不存在或未启用。";
            }
            if (slot.GunCount < 2 || slot.GunCount > 3)
            {
                return "工位" + workpieceSlotId + "的拉铆枪数量必须为2或3。";
            }

            var cameraIds = new HashSet<string>((parameters.Cameras ?? new List<CameraSlotDefinition>())
                .Where(camera => camera != null && camera.Enabled
                    && string.Equals(camera.WorkpieceSlotId, workpieceSlotId, StringComparison.OrdinalIgnoreCase))
                .Select(camera => camera.CameraId), StringComparer.OrdinalIgnoreCase);
            var actions = (parameters.SopActions ?? new List<SopActionItem>())
                .Where(action => action != null && action.Enabled
                    && (action.CameraObservations ?? new List<CameraObservationDefinition>()).Any(observation =>
                        observation != null && observation.Enabled && cameraIds.Contains(observation.CameraId)
                        && observation.Roi != null && observation.Roi.IsConfigured)).ToList();
            if (actions.Count == 0)
            {
                return "工位" + workpieceSlotId + "没有已启用且配置ROI的孔位。";
            }

            var holeIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var action in actions)
            {
                if (string.IsNullOrWhiteSpace(action.HoleId) || !holeIds.Add(action.HoleId.Trim()))
                {
                    return "工位" + workpieceSlotId + "存在空白或重复孔位编号，不能保证枪的孔位归属互斥。";
                }
                var gunNumber = action.GetGunNumber(workpieceSlotId);
                if (gunNumber < 1 || gunNumber > slot.GunCount)
                {
                    return string.Format("工位{0}孔位{1}未分配有效拉铆枪，请在SOP中选择枪1至枪{2}。",
                        workpieceSlotId, action.HoleId, slot.GunCount);
                }
            }
            return string.Empty;
        }

        /// <summary>
        /// 补齐相机、工件位和多视角ROI，同时保留旧字段供已有窗口继续读取。
        /// </summary>
        public static void Normalize(ProjectParameters parameters)
        {
            if (parameters == null)
            {
                return;
            }

            parameters.PlcVariables = parameters.PlcVariables ?? new PlcVariables();
            parameters.Plc2Variables = parameters.Plc2Variables ?? new PlcVariables();
            parameters.PlcVariables.MigrateLegacyAddresses();
            parameters.Plc2Variables.MigrateLegacyAddresses();
            parameters.ProductionConfig = parameters.ProductionConfig ?? new ProductionConfig();
            parameters.ProductionConfig.SaveImagePath = string.IsNullOrWhiteSpace(parameters.ProductionConfig.SaveImagePath)
                ? System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Images")
                : parameters.ProductionConfig.SaveImagePath.Trim();
            parameters.ProductionConfig.SaveVideoPath = string.IsNullOrWhiteSpace(parameters.ProductionConfig.SaveVideoPath)
                ? System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Media", "Recordings")
                : parameters.ProductionConfig.SaveVideoPath.Trim();
            parameters.ProductionConfig.AidtRuntimePackageDirectory = string.IsNullOrWhiteSpace(parameters.ProductionConfig.AidtRuntimePackageDirectory)
                ? ProductionConfig.DefaultAidtRuntimePackageDirectory
                : parameters.ProductionConfig.AidtRuntimePackageDirectory.Trim();
            parameters.ProductionConfig.DetectionSampleIntervalMilliseconds =
                parameters.ProductionConfig.DetectionSampleIntervalMilliseconds <= 0
                    ? 200
                    : Math.Max(50, Math.Min(2000, parameters.ProductionConfig.DetectionSampleIntervalMilliseconds));
            parameters.ProductionConfig.AutomaticPresenceCheckIntervalSeconds =
                parameters.ProductionConfig.AutomaticPresenceCheckIntervalSeconds <= 0
                    ? 5
                    : Math.Max(1, Math.Min(60, parameters.ProductionConfig.AutomaticPresenceCheckIntervalSeconds));
            parameters.ProductionConfig.FixedCoordinateStartMinimumCornerCount =
                parameters.ProductionConfig.FixedCoordinateStartMinimumCornerCount <= 0
                    ? 3
                    : Math.Max(1, Math.Min(4, parameters.ProductionConfig.FixedCoordinateStartMinimumCornerCount));
            parameters.ProductionConfig.DynamicPositioningMinimumCornerCount =
                parameters.ProductionConfig.DynamicPositioningMinimumCornerCount <= 0
                    ? 4
                    : Math.Max(3, Math.Min(4, parameters.ProductionConfig.DynamicPositioningMinimumCornerCount));
            parameters.ProductionConfig.AutomaticDepartureConfirmationSeconds =
                parameters.ProductionConfig.AutomaticDepartureConfirmationSeconds <= 0
                    ? 5
                    : Math.Max(1, Math.Min(60, parameters.ProductionConfig.AutomaticDepartureConfirmationSeconds));
            parameters.ProductionConfig.MaximumAutomaticRecordingMinutes =
                parameters.ProductionConfig.MaximumAutomaticRecordingMinutes <= 0
                    ? 4
                    : Math.Max(1, Math.Min(1440, parameters.ProductionConfig.MaximumAutomaticRecordingMinutes));
            parameters.ProductionConfig.HoleRoiRadiusPixels = parameters.ProductionConfig.HoleRoiRadiusPixels <= 0
                ? 30
                : Math.Max(1, Math.Min(2000, parameters.ProductionConfig.HoleRoiRadiusPixels));
            parameters.ProductionConfig.GlobalHoleMinimumStayMilliseconds =
                parameters.ProductionConfig.GlobalHoleMinimumStayMilliseconds <= 0
                    ? 800
                    : Math.Max(100, Math.Min(60000, parameters.ProductionConfig.GlobalHoleMinimumStayMilliseconds));
            parameters.ProductionConfig.DualCameraHoleMinimumStayMilliseconds =
                parameters.ProductionConfig.DualCameraHoleMinimumStayMilliseconds <= 0
                    ? 400
                    : Math.Max(100, Math.Min(60000, parameters.ProductionConfig.DualCameraHoleMinimumStayMilliseconds));
            parameters.ProductionConfig.NearHoleGroupMaximumCenterDistancePixels =
                parameters.ProductionConfig.NearHoleGroupMaximumCenterDistancePixels <= 0
                    ? 30
                    : Math.Max(1, Math.Min(500, parameters.ProductionConfig.NearHoleGroupMaximumCenterDistancePixels));
            parameters.ProductionConfig.WorkpieceBoundaryTolerancePixels = Math.Max(
                0,
                Math.Min(1000, parameters.ProductionConfig.WorkpieceBoundaryTolerancePixels));
            parameters.ProductionConfig.CornerMinimumConfidence = Math.Max(
                0D,
                Math.Min(1D, parameters.ProductionConfig.CornerMinimumConfidence));
            parameters.ProductionConfig.GunDetectionMinimumConfidence = Math.Max(
                0D,
                Math.Min(1D, parameters.ProductionConfig.GunDetectionMinimumConfidence));
            parameters.ProductionConfig.GunKeypointMinimumConfidence = Math.Max(
                0D,
                Math.Min(1D, parameters.ProductionConfig.GunKeypointMinimumConfidence));
            parameters.CameraConfig = parameters.CameraConfig ?? new HikCameraParameterInfo();
            parameters.Camera2DeviceConfig = parameters.Camera2DeviceConfig ?? parameters.CameraConfig.Clone();
            parameters.Camera1Config = parameters.Camera1Config ?? new CameraTuningParameters();
            parameters.Camera2Config = parameters.Camera2Config ?? new CameraTuningParameters();
            parameters.Cameras = parameters.Cameras ?? new List<CameraSlotDefinition>();
            parameters.WorkpieceSlots = parameters.WorkpieceSlots ?? new List<WorkpieceSlotDefinition>();
            parameters.SopActions = parameters.SopActions ?? new List<SopActionItem>();

            EnsureCamera(parameters, 1, "A", CameraViewRole.Primary, parameters.CameraConfig, parameters.Camera1Config, true);
            EnsureCamera(parameters, 2, "A", CameraViewRole.BlindSpot, parameters.Camera2DeviceConfig, parameters.Camera2Config, true);
            EnsureCamera(parameters, 3, "B", CameraViewRole.Primary, CreateDefaultDevice(3), new CameraTuningParameters(), false);
            EnsureCamera(parameters, 4, "B", CameraViewRole.BlindSpot, CreateDefaultDevice(4), new CameraTuningParameters(), false);
            FindCamera(parameters, "CAM1").WorkpieceSlotId = "A";
            FindCamera(parameters, "CAM2").WorkpieceSlotId = "A";
            FindCamera(parameters, "CAM3").WorkpieceSlotId = "B";
            FindCamera(parameters, "CAM4").WorkpieceSlotId = "B";
            EnsureWorkpiece(parameters, "A", "工件A", "GUN-A", new[] { "CAM1", "CAM2" }, true);
            EnsureWorkpiece(parameters, "B", "工件B", "GUN-B", new[] { "CAM3", "CAM4" }, false);

            var workpieceA = parameters.WorkpieceSlots.First(item => item != null && string.Equals(item.SlotId, "A", StringComparison.OrdinalIgnoreCase));
            var workpieceB = parameters.WorkpieceSlots.First(item => item != null && string.Equals(item.SlotId, "B", StringComparison.OrdinalIgnoreCase));
            NormalizePositioningMode(workpieceA);
            NormalizePositioningMode(workpieceB);
            workpieceA.Enabled = IsCameraEnabled(parameters, "CAM1") && IsCameraEnabled(parameters, "CAM2");
            workpieceB.Enabled = IsCameraEnabled(parameters, "CAM3") && IsCameraEnabled(parameters, "CAM4");
            workpieceA.CameraIds = new List<string> { "CAM1", "CAM2" };
            workpieceB.CameraIds = new List<string> { "CAM3", "CAM4" };

            foreach (var camera in parameters.Cameras.Where(item => item != null))
            {
                camera.WorkAreaMinimumX = Math.Max(0, Math.Min(16384, camera.WorkAreaMinimumX));
                camera.WorkAreaMaximumX = Math.Max(0, Math.Min(16384, camera.WorkAreaMaximumX));
                if (camera.WorkAreaMaximumX > 0 && camera.WorkAreaMinimumX > camera.WorkAreaMaximumX)
                {
                    var minimumX = camera.WorkAreaMaximumX;
                    camera.WorkAreaMaximumX = camera.WorkAreaMinimumX;
                    camera.WorkAreaMinimumX = minimumX;
                }
                camera.Device = camera.Device ?? new HikCameraParameterInfo();
                camera.Tuning = camera.Tuning ?? new CameraTuningParameters();
                camera.Localization = camera.Localization ?? new WorkpieceLocalizationDefinition();
                camera.Localization.ReferenceCorners = camera.Localization.ReferenceCorners ?? new List<ImagePointDefinition>();
            }

            foreach (var action in parameters.SopActions.Where(item => item != null))
            {
                action.Roi = action.Roi ?? new HoleRoiDefinition();
                action.CameraObservations = action.CameraObservations ?? new List<CameraObservationDefinition>();
                var camera1Observation = action.GetCameraObservation("CAM1", true);
                if (!camera1Observation.Roi.IsConfigured && action.Roi.IsConfigured)
                {
                    camera1Observation.Roi = action.Roi.Clone();
                }
            }

            NormalizeSopLanes(parameters.SopActions);
            NormalizeSopHoleIdentities(parameters.SopActions);

            SynchronizeLegacyFields(parameters);
        }

        /// <summary>
        /// 将项目级最短停留时间批量写入全部孔位及相机观察ROI，并同步动作超时时间。
        /// </summary>
        public static void ApplyGlobalHoleMinimumStayMilliseconds(ProjectParameters parameters, int milliseconds)
        {
            if (parameters == null)
            {
                return;
            }

            parameters.ProductionConfig = parameters.ProductionConfig ?? new ProductionConfig();
            var safeMilliseconds = Math.Max(100, Math.Min(60000, milliseconds));
            parameters.ProductionConfig.GlobalHoleMinimumStayMilliseconds = safeMilliseconds;
            foreach (var action in (parameters.SopActions ?? new List<SopActionItem>()).Where(item => item != null))
            {
                action.Roi = action.Roi ?? new HoleRoiDefinition();
                action.Roi.MinStayMs = safeMilliseconds;
                action.CameraObservations = action.CameraObservations ?? new List<CameraObservationDefinition>();
                foreach (var observation in action.CameraObservations.Where(item => item != null))
                {
                    observation.Roi = observation.Roi ?? new HoleRoiDefinition();
                    observation.Roi.MinStayMs = safeMilliseconds;
                }
                action.TimeoutSeconds = Math.Max(1, (safeMilliseconds + 999) / 1000 + 4);
            }
        }

        /// <summary>
        /// 用户在参数设置中明确修改全局扩散像素时，保持孔位中心不变并批量调整全部相机ROI。
        /// </summary>
        public static void ApplyGlobalHoleRoiRadiusPixels(ProjectParameters parameters, int radiusPixels)
        {
            if (parameters == null)
            {
                return;
            }

            parameters.ProductionConfig = parameters.ProductionConfig ?? new ProductionConfig();
            var safeRadius = Math.Max(1, Math.Min(2000, radiusPixels));
            parameters.ProductionConfig.HoleRoiRadiusPixels = safeRadius;
            foreach (var action in (parameters.SopActions ?? new List<SopActionItem>()).Where(item => item != null))
            {
                ResizeConfiguredRoi(action.Roi, safeRadius);
                foreach (var observation in (action.CameraObservations ?? new List<CameraObservationDefinition>())
                             .Where(item => item != null))
                {
                    ResizeConfiguredRoi(observation.Roi, safeRadius);
                }
            }
        }

        /// <summary>
        /// 将旧项目缺失值或无效定位模式恢复为四角点动态定位，避免升级后意外切换固定坐标。
        /// </summary>
        private static void NormalizePositioningMode(WorkpieceSlotDefinition workpiece)
        {
            if (workpiece == null
                || Enum.IsDefined(typeof(WorkpiecePositioningMode), workpiece.PositioningMode))
            {
                return;
            }

            workpiece.PositioningMode = WorkpiecePositioningMode.四角点动态定位;
        }

        /// <summary>
        /// 将旧项目步骤归入通路1，并补齐三条通路各自连续的执行顺序。
        /// </summary>
        private static void NormalizeSopLanes(IEnumerable<SopActionItem> actions)
        {
            var laneOrders = new Dictionary<int, int>();
            foreach (var action in (actions ?? Enumerable.Empty<SopActionItem>())
                         .Where(item => item != null)
                         .OrderBy(item => item.StepNo))
            {
                action.LaneId = action.LaneId >= 1 && action.LaneId <= 3 ? action.LaneId : 1;
                int currentOrder;
                laneOrders.TryGetValue(action.LaneId, out currentOrder);
                action.LaneOrder = currentOrder + 1;
                laneOrders[action.LaneId] = action.LaneOrder;
            }
        }

        /// <summary>
        /// 仅在旧配置存在空白或重复孔位编号时，按当前物理孔位顺序一次性重建唯一编号和名称。
        /// </summary>
        private static void NormalizeSopHoleIdentities(IEnumerable<SopActionItem> actions)
        {
            var orderedActions = (actions ?? Enumerable.Empty<SopActionItem>())
                .Where(item => item != null)
                .OrderBy(item => item.StepNo)
                .ToList();
            var existingIds = orderedActions.Select(item => item.HoleId).ToList();
            var requiresMigration = existingIds.Any(string.IsNullOrWhiteSpace)
                || existingIds.Distinct(StringComparer.OrdinalIgnoreCase).Count() != existingIds.Count;
            if (!requiresMigration)
            {
                return;
            }

            for (var index = 0; index < orderedActions.Count; index++)
            {
                var action = orderedActions[index];
                var holeId = string.Format("H{0:00}", index + 1);
                var holeName = string.Format("孔位{0}", index + 1);
                action.ActionName = holeName;
                action.Roi = action.Roi ?? new HoleRoiDefinition();
                action.Roi.HoleId = holeId;
                action.Roi.HoleName = holeName;
                action.CameraObservations = action.CameraObservations ?? new List<CameraObservationDefinition>();
                foreach (var observation in action.CameraObservations.Where(item => item != null))
                {
                    observation.Roi = observation.Roi ?? new HoleRoiDefinition();
                    observation.Roi.HoleId = holeId;
                    observation.Roi.HoleName = holeName;
                }
            }
        }

        /// <summary>
        /// 校验当前启用配置是否为完整的2路单工件或4路双工件拓扑。
        /// </summary>
        public static IReadOnlyList<string> ValidateProductionTopology(ProjectParameters parameters)
        {
            Normalize(parameters);
            var errors = new List<string>();
            var enabledCameras = parameters.Cameras.Where(item => item != null && item.Enabled).ToList();
            if (enabledCameras.Count != 2 && enabledCameras.Count != 4)
            {
                errors.Add(string.Format("当前启用{0}台相机，生产模式只允许2台或4台。", enabledCameras.Count));
            }

            var duplicateSources = enabledCameras
                .GroupBy(BuildSourceKey, StringComparer.OrdinalIgnoreCase)
                .Where(group => group.Count() > 1)
                .ToList();
            if (duplicateSources.Count > 0)
            {
                errors.Add("启用相机中存在重复的设备地址、通道和码流配置。");
            }

            foreach (var workpiece in parameters.WorkpieceSlots.Where(item => item != null && item.Enabled))
            {
                var assigned = enabledCameras.Where(camera => string.Equals(
                    camera.WorkpieceSlotId,
                    workpiece.SlotId,
                    StringComparison.OrdinalIgnoreCase)).ToList();
                if (assigned.Count != 2)
                {
                    errors.Add(string.Format("工件{0}必须绑定并启用2台相机，当前为{1}台。", workpiece.SlotId, assigned.Count));
                }

                if (assigned.Select(item => item.ViewRole).Distinct().Count() != assigned.Count)
                {
                    errors.Add(string.Format("工件{0}的两台相机必须分别设置为主视角和补盲视角。", workpiece.SlotId));
                }
            }

            return errors;
        }

        /// <summary>
        /// 将新的相机集合同步到旧版双相机字段，保证旧窗口和旧项目文件仍可工作。
        /// </summary>
        public static void SynchronizeLegacyFields(ProjectParameters parameters)
        {
            if (parameters == null || parameters.Cameras == null)
            {
                return;
            }

            var camera1 = FindCamera(parameters, "CAM1");
            var camera2 = FindCamera(parameters, "CAM2");
            if (camera1 != null)
            {
                parameters.CameraConfig = camera1.Device == null ? new HikCameraParameterInfo() : camera1.Device.Clone();
                parameters.Camera1Config = camera1.Tuning == null ? new CameraTuningParameters() : camera1.Tuning.Clone();
            }

            if (camera2 != null)
            {
                parameters.Camera2DeviceConfig = camera2.Device == null ? new HikCameraParameterInfo() : camera2.Device.Clone();
                parameters.Camera2Config = camera2.Tuning == null ? new CameraTuningParameters() : camera2.Tuning.Clone();
            }
        }

        /// <summary>
        /// 按相机编号查找槽位配置。
        /// </summary>
        public static CameraSlotDefinition FindCamera(ProjectParameters parameters, string cameraId)
        {
            return parameters == null || parameters.Cameras == null
                ? null
                : parameters.Cameras.FirstOrDefault(item => item != null
                    && string.Equals(item.CameraId, cameraId, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// 添加缺失的相机槽位，并保留已经存在的用户配置。
        /// </summary>
        private static void EnsureCamera(
            ProjectParameters parameters,
            int index,
            string workpieceSlotId,
            CameraViewRole viewRole,
            HikCameraParameterInfo device,
            CameraTuningParameters tuning,
            bool enabled)
        {
            var cameraId = "CAM" + index;
            if (FindCamera(parameters, cameraId) != null)
            {
                return;
            }

            var deviceCopy = device == null ? CreateDefaultDevice(index) : device.Clone();
            deviceCopy.CameraName = "相机" + index;
            parameters.Cameras.Add(new CameraSlotDefinition
            {
                Enabled = enabled,
                CameraId = cameraId,
                DisplayName = "相机" + index,
                WorkpieceSlotId = workpieceSlotId,
                ViewRole = viewRole,
                Device = deviceCopy,
                Tuning = tuning == null ? new CameraTuningParameters() : tuning.Clone(),
                Localization = new WorkpieceLocalizationDefinition()
            });
        }

        /// <summary>
        /// 添加缺失的工件执行槽位，并配置默认相机和拉铆枪绑定。
        /// </summary>
        private static void EnsureWorkpiece(
            ProjectParameters parameters,
            string slotId,
            string displayName,
            string toolId,
            IEnumerable<string> cameraIds,
            bool enabled)
        {
            var existing = parameters.WorkpieceSlots.FirstOrDefault(item => item != null
                && string.Equals(item.SlotId, slotId, StringComparison.OrdinalIgnoreCase));
            if (existing != null)
            {
                existing.CameraIds = existing.CameraIds ?? new List<string>();
                return;
            }

            parameters.WorkpieceSlots.Add(new WorkpieceSlotDefinition
            {
                Enabled = enabled,
                SlotId = slotId,
                DisplayName = displayName,
                ToolId = toolId,
                CameraIds = new List<string>(cameraIds),
                StopWhenAnyCameraOffline = true
            });
        }

        /// <summary>
        /// 为新增的第三、第四相机生成不会与默认相机地址重复的初始连接参数。
        /// </summary>
        private static HikCameraParameterInfo CreateDefaultDevice(int index)
        {
            return new HikCameraParameterInfo
            {
                CameraName = "相机" + index,
                DeviceAddress = "192.168.1." + (63 + index),
                DevicePort = 8000,
                UserName = "admin",
                Password = string.Empty,
                Channel = 1,
                StreamType = HikStreamType.MainStream,
                TriggerMode = HikTriggerMode.Continuous
            };
        }

        /// <summary>
        /// 保持孔位中心不变，并按用户明确设置的全局扩散像素重建正方形ROI。
        /// </summary>
        private static void ResizeConfiguredRoi(HoleRoiDefinition roi, int radius)
        {
            if (roi == null || !roi.IsConfigured)
            {
                return;
            }

            var centerX = roi.X + roi.Width / 2;
            var centerY = roi.Y + roi.Height / 2;
            roi.X = Math.Max(0, centerX - radius);
            roi.Y = Math.Max(0, centerY - radius);
            roi.Width = radius * 2;
            roi.Height = radius * 2;
        }

        /// <summary>
        /// 生成设备源唯一键，用于阻止同一设备通道被多个槽位重复打开。
        /// </summary>
        private static string BuildSourceKey(CameraSlotDefinition camera)
        {
            var device = camera == null ? null : camera.Device;
            return device == null
                ? string.Empty
                : string.Join("|", device.DeviceAddress ?? string.Empty, device.DevicePort, device.Channel, device.StreamType);
        }

        /// <summary>
        /// 判断指定相机槽位是否已在当前项目中启用。
        /// </summary>
        private static bool IsCameraEnabled(ProjectParameters parameters, string cameraId)
        {
            var camera = FindCamera(parameters, cameraId);
            return camera != null && camera.Enabled;
        }
    }
}
