using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.Json;

namespace SOPMistakeProofing.Core.Detection.Models
{
    /// <summary>
    /// 保存主程序实际使用的AIDT设备级SOP字段，同时保留完整原始state JSON供追溯。
    /// </summary>
    public sealed class AidtSopBusinessState
    {
        public string DeviceId { get; private set; } = string.Empty;

        public string FeedBootId { get; private set; } = string.Empty;

        public long Cursor { get; private set; }

        public bool IsSnapshot { get; private set; }

        public bool Ready { get; private set; }

        public int? ExpectedSequence { get; private set; }

        public int ConfirmedCount { get; private set; }

        public int TotalHoles { get; private set; }

        public string ProgressText { get; private set; } = string.Empty;

        public IReadOnlyDictionary<string, string> CameraRequestIds { get; private set; }
            = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public IReadOnlyDictionary<string, AidtSopCameraMappingState> CameraMappings { get; private set; }
            = new Dictionary<string, AidtSopCameraMappingState>(StringComparer.OrdinalIgnoreCase);

        public IReadOnlyList<AidtSopHoleBusinessState> HoleStates { get; private set; }
            = new List<AidtSopHoleBusinessState>();

        public string RawStateJson { get; private set; } = string.Empty;

        /// <summary>
        /// 从完整state JSON提取业务确认和原图关联字段；不使用SendBgr通用回执推导SOP状态。
        /// </summary>
        public static AidtSopBusinessState Parse(
            string feedBootId,
            long cursor,
            bool isSnapshot,
            string stateJson)
        {
            if (string.IsNullOrWhiteSpace(stateJson))
            {
                throw new ArgumentException("AIDT完整state JSON不能为空。", nameof(stateJson));
            }

            using (var document = JsonDocument.Parse(stateJson))
            {
                var root = document.RootElement;
                if (root.ValueKind != JsonValueKind.Object)
                {
                    throw new InvalidOperationException("AIDT完整state必须是JSON对象。");
                }

                return new AidtSopBusinessState
                {
                    DeviceId = ReadString(root, "device_id"),
                    FeedBootId = feedBootId ?? string.Empty,
                    Cursor = cursor,
                    IsSnapshot = isSnapshot,
                    Ready = ReadBoolean(root, "ready"),
                    ExpectedSequence = ReadNullableInt32(root, "expected_sequence"),
                    ConfirmedCount = ReadInt32(root, "confirmed_count"),
                    TotalHoles = ReadInt32(root, "total_holes"),
                    ProgressText = ReadString(root, "progress_text"),
                    CameraRequestIds = ParseCameraRequestIds(root),
                    CameraMappings = ParseCameraMappings(root),
                    HoleStates = ParseHoleStates(root),
                    RawStateJson = stateJson
                };
            }
        }

        /// <summary>从camera_results读取与原图同坐标系的四角点、映射孔位和枪嘴位置。</summary>
        private static IReadOnlyDictionary<string, AidtSopCameraMappingState> ParseCameraMappings(JsonElement root)
        {
            var result = new Dictionary<string, AidtSopCameraMappingState>(StringComparer.OrdinalIgnoreCase);
            JsonElement cameras;
            if (!root.TryGetProperty("camera_results", out cameras) || cameras.ValueKind != JsonValueKind.Object)
            {
                return result;
            }

            foreach (var camera in cameras.EnumerateObject())
            {
                if (camera.Value.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                result[camera.Name] = new AidtSopCameraMappingState
                {
                    CameraId = camera.Name,
                    RequestId = ReadString(camera.Value, "request_id"),
                    Available = ReadBoolean(camera.Value, "available"),
                    Fresh = ReadBoolean(camera.Value, "fresh"),
                    Online = ReadBoolean(camera.Value, "online"),
                    MappingValid = ReadBoolean(camera.Value, "mapping_valid"),
                    JdPoints = ReadPointArray(camera.Value, "jd_points"),
                    MappedHoles = ParseMappedHoles(camera.Value),
                    ToolDetections = ParseToolDetections(camera.Value)
                };
            }
            return result;
        }

        /// <summary>读取AIDT已映射孔位，供界面显示和映射一致性核对。</summary>
        private static IReadOnlyList<AidtMappedHoleState> ParseMappedHoles(JsonElement camera)
        {
            var result = new List<AidtMappedHoleState>();
            JsonElement holes;
            if (!camera.TryGetProperty("mapped_holes", out holes) || holes.ValueKind != JsonValueKind.Array)
            {
                return result;
            }

            foreach (var hole in holes.EnumerateArray())
            {
                if (hole.ValueKind == JsonValueKind.Object)
                {
                    result.Add(new AidtMappedHoleState
                    {
                        HoleId = ReadString(hole, "hole_id"),
                        Sequence = ReadInt32(hole, "sequence"),
                        Center = ReadPoint(hole, "center_xy"),
                        Polygon = ReadPointArray(hole, "polygon_xy")
                    });
                }
            }
            return result;
        }

        /// <summary>读取AIDT枪嘴坐标和置信度。</summary>
        private static IReadOnlyList<AidtToolDetectionState> ParseToolDetections(JsonElement camera)
        {
            var result = new List<AidtToolDetectionState>();
            JsonElement tools;
            if (camera.TryGetProperty("tool_detections", out tools) && tools.ValueKind == JsonValueKind.Array)
            {
                foreach (var tool in tools.EnumerateArray())
                {
                    if (tool.ValueKind == JsonValueKind.Object)
                    {
                        JsonElement score;
                        result.Add(new AidtToolDetectionState
                        {
                            Tip = ReadPoint(tool, "tip_xy"),
                            Score = tool.TryGetProperty("score", out score) && score.ValueKind == JsonValueKind.Number
                                ? score.GetSingle()
                                : 0F
                        });
                    }
                }
            }
            if (result.Count > 0)
            {
                return result;
            }

            JsonElement matches;
            if (!camera.TryGetProperty("maoqiang_matches", out matches) || matches.ValueKind != JsonValueKind.Array)
            {
                return result;
            }
            foreach (var match in matches.EnumerateArray())
            {
                if (match.ValueKind == JsonValueKind.Object)
                {
                    JsonElement score;
                    result.Add(new AidtToolDetectionState
                    {
                        Tip = ReadPoint(match, "keypoint_xy"),
                        Score = match.TryGetProperty("keypoint_score", out score) && score.ValueKind == JsonValueKind.Number
                            ? score.GetSingle()
                            : 0F
                    });
                }
            }
            return result;
        }

        /// <summary>读取一个二维坐标，格式异常时返回空坐标。</summary>
        private static PointF ReadPoint(JsonElement value, string propertyName)
        {
            JsonElement point;
            return value.TryGetProperty(propertyName, out point)
                   && point.ValueKind == JsonValueKind.Array
                   && point.GetArrayLength() >= 2
                   && point[0].ValueKind == JsonValueKind.Number
                   && point[1].ValueKind == JsonValueKind.Number
                ? new PointF(point[0].GetSingle(), point[1].GetSingle())
                : PointF.Empty;
        }

        /// <summary>读取二维坐标数组并忽略格式不完整的成员。</summary>
        private static IReadOnlyList<PointF> ReadPointArray(JsonElement value, string propertyName)
        {
            var result = new List<PointF>();
            JsonElement points;
            if (!value.TryGetProperty(propertyName, out points) || points.ValueKind != JsonValueKind.Array)
            {
                return result;
            }

            foreach (var point in points.EnumerateArray())
            {
                if (point.ValueKind == JsonValueKind.Array
                    && point.GetArrayLength() >= 2
                    && point[0].ValueKind == JsonValueKind.Number
                    && point[1].ValueKind == JsonValueKind.Number)
                {
                    result.Add(new PointF(point[0].GetSingle(), point[1].GetSingle()));
                }
            }
            return result;
        }

        /// <summary>从camera_results读取每台相机原样返回的request_id。</summary>
        private static IReadOnlyDictionary<string, string> ParseCameraRequestIds(JsonElement root)
        {
            var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            JsonElement cameras;
            if (!root.TryGetProperty("camera_results", out cameras)
                || cameras.ValueKind != JsonValueKind.Object)
            {
                return result;
            }

            foreach (var camera in cameras.EnumerateObject())
            {
                if (camera.Value.ValueKind == JsonValueKind.Object)
                {
                    result[camera.Name] = ReadString(camera.Value, "request_id");
                }
            }
            return result;
        }

        /// <summary>从hole_states读取设备级确认标志、状态和确认相机列表。</summary>
        private static IReadOnlyList<AidtSopHoleBusinessState> ParseHoleStates(JsonElement root)
        {
            var result = new List<AidtSopHoleBusinessState>();
            JsonElement holes;
            if (!root.TryGetProperty("hole_states", out holes)
                || holes.ValueKind != JsonValueKind.Array)
            {
                return result;
            }

            foreach (var hole in holes.EnumerateArray())
            {
                if (hole.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }
                result.Add(new AidtSopHoleBusinessState(
                    ReadInt32(hole, "sequence"),
                    ReadBoolean(hole, "device_confirmed"),
                    ReadString(hole, "status"),
                    ReadStringArray(hole, "confirmed_by")));
            }
            return result.OrderBy(item => item.Sequence).ToList();
        }

        /// <summary>读取可选字符串属性。</summary>
        private static string ReadString(JsonElement value, string propertyName)
        {
            JsonElement property;
            return value.TryGetProperty(propertyName, out property)
                   && property.ValueKind == JsonValueKind.String
                ? property.GetString() ?? string.Empty
                : string.Empty;
        }

        /// <summary>读取可选布尔属性。</summary>
        private static bool ReadBoolean(JsonElement value, string propertyName)
        {
            JsonElement property;
            return value.TryGetProperty(propertyName, out property)
                   && (property.ValueKind == JsonValueKind.True || property.ValueKind == JsonValueKind.False)
                   && property.GetBoolean();
        }

        /// <summary>读取可选Int32属性。</summary>
        private static int ReadInt32(JsonElement value, string propertyName)
        {
            JsonElement property;
            int parsed;
            return value.TryGetProperty(propertyName, out property)
                   && property.TryGetInt32(out parsed)
                ? parsed
                : 0;
        }

        /// <summary>读取可为空的Int32属性。</summary>
        private static int? ReadNullableInt32(JsonElement value, string propertyName)
        {
            JsonElement property;
            int parsed;
            return value.TryGetProperty(propertyName, out property)
                   && property.ValueKind == JsonValueKind.Number
                   && property.TryGetInt32(out parsed)
                ? (int?)parsed
                : null;
        }

        /// <summary>读取字符串数组属性并忽略非字符串成员。</summary>
        private static IReadOnlyList<string> ReadStringArray(JsonElement value, string propertyName)
        {
            var result = new List<string>();
            JsonElement array;
            if (!value.TryGetProperty(propertyName, out array)
                || array.ValueKind != JsonValueKind.Array)
            {
                return result;
            }
            foreach (var item in array.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.String)
                {
                    result.Add(item.GetString() ?? string.Empty);
                }
            }
            return result;
        }
    }

    /// <summary>保存一台相机当前帧的AIDT定位与枪嘴中性结果。</summary>
    public sealed class AidtSopCameraMappingState
    {
        public string CameraId { get; set; } = string.Empty;
        public string RequestId { get; set; } = string.Empty;
        public bool Available { get; set; }
        public bool Fresh { get; set; }
        public bool Online { get; set; }
        public bool MappingValid { get; set; }
        public IReadOnlyList<PointF> JdPoints { get; set; } = new List<PointF>();
        public IReadOnlyList<AidtMappedHoleState> MappedHoles { get; set; } = new List<AidtMappedHoleState>();
        public IReadOnlyList<AidtToolDetectionState> ToolDetections { get; set; } = new List<AidtToolDetectionState>();
    }

    /// <summary>保存AIDT映射后的单个孔位显示数据。</summary>
    public sealed class AidtMappedHoleState
    {
        public string HoleId { get; set; } = string.Empty;
        public int Sequence { get; set; }
        public PointF Center { get; set; }
        public IReadOnlyList<PointF> Polygon { get; set; } = new List<PointF>();
    }

    /// <summary>保存AIDT返回的一次枪嘴检测。</summary>
    public sealed class AidtToolDetectionState
    {
        public PointF Tip { get; set; }
        public float Score { get; set; }
    }

    /// <summary>表示一个物理孔位的设备级业务确认结果。</summary>
    public sealed class AidtSopHoleBusinessState
    {
        /// <summary>保存孔位顺序、最终确认标志、状态以及确认相机。</summary>
        public AidtSopHoleBusinessState(
            int sequence,
            bool deviceConfirmed,
            string status,
            IReadOnlyList<string> confirmedBy)
        {
            Sequence = sequence;
            DeviceConfirmed = deviceConfirmed;
            Status = status ?? string.Empty;
            ConfirmedBy = confirmedBy ?? new List<string>();
        }

        public int Sequence { get; private set; }

        public bool DeviceConfirmed { get; private set; }

        public string Status { get; private set; }

        public IReadOnlyList<string> ConfirmedBy { get; private set; }
    }
}
