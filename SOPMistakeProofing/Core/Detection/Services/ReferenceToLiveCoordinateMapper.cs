using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using SOPMistakeProofing.Common.Models;

namespace SOPMistakeProofing.Core.Detection.Services
{
    /// <summary>
    /// 使用四点单应变换或三点刚性匹配计算参考图到实际图的映射，并映射孔位ROI。
    /// </summary>
    public sealed class ReferenceToLiveCoordinateMapper
    {
        private const double MaximumRotationDegrees = 45D; // 来料方向一致，仅允许相对参考姿态正负45度偏转。
        private const double RotationToleranceDegrees = 0.00001D; // 容纳PointF在45度边界的浮点舍入误差。
        private readonly double[] _matrix;

        private ReferenceToLiveCoordinateMapper(double[] matrix)
        {
            _matrix = matrix;
        }

        /// <summary>三点和四点均限制相对旋转不超过45度；三点仅在角度合格的候选中比较误差并拒绝歧义。</summary>
        public static bool TryCreateDynamic(
            IReadOnlyList<PointF> referencePoints,
            IReadOnlyList<PointF> livePoints,
            int minimumCornerCount,
            out ReferenceToLiveCoordinateMapper mapper,
            out string reason)
        {
            mapper = null;
            reason = string.Empty;
            if (minimumCornerCount != 3 && minimumCornerCount != 4)
            {
                reason = "动态定位最少匹配jd数量只能设置为3或4。";
                return false;
            }
            if (referencePoints == null || referencePoints.Count != 4 || livePoints == null
                || livePoints.Count < minimumCornerCount || livePoints.Count > 4)
            {
                reason = $"参考图必须提供4个基准点，实际图至少需要{minimumCornerCount}个且不超过4个jd。";
                return false;
            }
            if (livePoints.Count == 4)
            {
                return TryCreate(referencePoints, livePoints, out mapper, out reason);
            }
            if (referencePoints.Any(point => !float.IsFinite(point.X) || !float.IsFinite(point.Y))
                || livePoints.Any(point => !float.IsFinite(point.X) || !float.IsFinite(point.Y))
                || Math.Abs(CalculatePolygonArea(livePoints)) < 1D)
            {
                reason = "三点定位需要有限坐标且不共线的jd点。";
                return false;
            }

            double scale = 0D;
            for (var first = 0; first < 3; first++)
            {
                for (var second = first + 1; second < 3; second++)
                {
                    scale = Math.Max(scale, Math.Sqrt(SquaredDistance(livePoints[first], livePoints[second])));
                }
            }
            // 三点RMS容差取可见点最大间距的1%，限制在1~5像素；候选差距不足容差的1/4（至少0.5像素）视为歧义。
            var tolerance = Math.Max(1D, Math.Min(5D, scale * 0.01D));
            var ambiguityMargin = Math.Max(0.5D, tolerance * 0.25D);
            var bestError = double.PositiveInfinity;
            var secondError = double.PositiveInfinity;
            var rejectedRotation = false;
            ReferenceToLiveCoordinateMapper bestMapper = null;
            for (var first = 0; first < 4; first++)
            {
                for (var second = 0; second < 4; second++)
                {
                    for (var third = 0; third < 4; third++)
                    {
                        if (first == second || first == third || second == third)
                        {
                            continue;
                        }
                        var source = new[] { referencePoints[first], referencePoints[second], referencePoints[third] };
                        if (!TryFitRigid(source, livePoints, out var candidate, out var error, out var rotationDegrees))
                        {
                            continue;
                        }
                        if (Math.Abs(rotationDegrees) > MaximumRotationDegrees + RotationToleranceDegrees)
                        {
                            rejectedRotation |= error <= tolerance;
                            continue;
                        }
                        if (error < bestError)
                        {
                            secondError = bestError;
                            bestError = error;
                            bestMapper = candidate;
                        }
                        else if (error < secondError)
                        {
                            secondError = error;
                        }
                    }
                }
            }
            if (bestMapper == null || bestError > tolerance)
            {
                reason = rejectedRotation
                    ? "三个jd的可靠匹配相对参考姿态旋转超过45°，拒绝定位。"
                    : "三个jd无法与参考点形成可靠的无缩放刚性匹配，请检查点位或等待4个jd。";
                return false;
            }
            if (secondError - bestError <= ambiguityMargin)
            {
                reason = "三个jd存在多个近似匹配，对应关系不确定，请等待4个jd。";
                return false;
            }
            mapper = bestMapper;
            return true;
        }

        /// <summary>通过对应点去中心化后的点积和叉积拟合刚性变换，返回相对旋转角及RMS残差；四点仅借此校验整体姿态。</summary>
        private static bool TryFitRigid(IReadOnlyList<PointF> source, IReadOnlyList<PointF> target,
            out ReferenceToLiveCoordinateMapper mapper, out double error, out double rotationDegrees)
        {
            mapper = null;
            error = double.PositiveInfinity;
            rotationDegrees = double.NaN;
            if (Math.Abs(CalculatePolygonArea(source)) < 1D)
            {
                return false;
            }
            var sourceX = source.Average(point => (double)point.X);
            var sourceY = source.Average(point => (double)point.Y);
            var targetX = target.Average(point => (double)point.X);
            var targetY = target.Average(point => (double)point.Y);
            double dot = 0D;
            double cross = 0D;
            for (var index = 0; index < source.Count; index++)
            {
                var sx = source[index].X - sourceX;
                var sy = source[index].Y - sourceY;
                var tx = target[index].X - targetX;
                var ty = target[index].Y - targetY;
                dot += sx * tx + sy * ty;
                cross += sx * ty - sy * tx;
            }
            var magnitude = Math.Sqrt(dot * dot + cross * cross);
            if (magnitude < 1E-9)
            {
                return false;
            }
            var cosine = dot / magnitude;
            var sine = cross / magnitude;
            rotationDegrees = Math.Atan2(sine, cosine) * 180D / Math.PI;
            var offsetX = targetX - cosine * sourceX + sine * sourceY;
            var offsetY = targetY - sine * sourceX - cosine * sourceY;
            double sum = 0D;
            for (var index = 0; index < source.Count; index++)
            {
                var dx = cosine * source[index].X - sine * source[index].Y + offsetX - target[index].X;
                var dy = sine * source[index].X + cosine * source[index].Y + offsetY - target[index].Y;
                sum += dx * dx + dy * dy;
            }
            error = Math.Sqrt(sum / source.Count);
            mapper = new ReferenceToLiveCoordinateMapper(new[] { cosine, -sine, offsetX, sine, cosine, offsetY, 0D, 0D, 1D });
            return double.IsFinite(error);
        }

        /// <summary>使用双精度计算两点距离平方，供三点匹配的尺度容差使用。</summary>
        private static double SquaredDistance(PointF first, PointF second)
        {
            var dx = (double)first.X - second.X;
            var dy = (double)first.Y - second.Y;
            return dx * dx + dy * dy;
        }

        /// <summary>按左上、右上、右下、左下的对应关系校验整体旋转不超过45度，再创建四点单应变换。</summary>
        public static bool TryCreate(
            IReadOnlyList<PointF> referencePoints,
            IReadOnlyList<PointF> livePoints,
            out ReferenceToLiveCoordinateMapper mapper,
            out string reason)
        {
            mapper = null;
            reason = string.Empty;
            if (referencePoints == null || livePoints == null || referencePoints.Count != 4 || livePoints.Count != 4)
            {
                reason = "参考图和实际图都必须提供4个对应基准点。";
                return false;
            }
            if (Math.Abs(CalculatePolygonArea(referencePoints)) < 1D
                || Math.Abs(CalculatePolygonArea(livePoints)) < 1D)
            {
                reason = "四个基准点共线或区域过小，无法计算坐标变换。";
                return false;
            }

            if (!TryFitRigid(referencePoints, livePoints, out _, out _, out var rotationDegrees))
            {
                reason = "四个jd无法确定相对参考姿态，拒绝定位。";
                return false;
            }
            if (Math.Abs(rotationDegrees) > MaximumRotationDegrees + RotationToleranceDegrees)
            {
                reason = $"四个jd相对参考姿态旋转{rotationDegrees:0.###}°，超过45°限制，拒绝定位。";
                return false;
            }

            var equations = new double[8, 9];
            for (var index = 0; index < 4; index++)
            {
                var source = referencePoints[index];
                var target = livePoints[index];
                var row = index * 2;
                equations[row, 0] = source.X;
                equations[row, 1] = source.Y;
                equations[row, 2] = 1D;
                equations[row, 6] = -target.X * source.X;
                equations[row, 7] = -target.X * source.Y;
                equations[row, 8] = target.X;
                equations[row + 1, 3] = source.X;
                equations[row + 1, 4] = source.Y;
                equations[row + 1, 5] = 1D;
                equations[row + 1, 6] = -target.Y * source.X;
                equations[row + 1, 7] = -target.Y * source.Y;
                equations[row + 1, 8] = target.Y;
            }

            double[] solution;
            if (!TrySolve(equations, out solution))
            {
                reason = "四点单应矩阵求解失败，请检查点位顺序和间距。";
                return false;
            }
            mapper = new ReferenceToLiveCoordinateMapper(new[]
            {
                solution[0], solution[1], solution[2],
                solution[3], solution[4], solution[5],
                solution[6], solution[7], 1D
            });
            return true;
        }

        /// <summary>把参考图中的一个点转换到当前实际图坐标。</summary>
        public bool TryTransform(PointF source, out PointF target)
        {
            var denominator = _matrix[6] * source.X + _matrix[7] * source.Y + _matrix[8];
            if (Math.Abs(denominator) < 1E-9)
            {
                target = PointF.Empty;
                return false;
            }
            target = new PointF(
                (float)((_matrix[0] * source.X + _matrix[1] * source.Y + _matrix[2]) / denominator),
                (float)((_matrix[3] * source.X + _matrix[4] * source.Y + _matrix[5]) / denominator));
            return float.IsFinite(target.X) && float.IsFinite(target.Y);
        }

        /// <summary>把参考图矩形ROI转换为当前实际图中的四边形。</summary>
        public bool TryTransformRoi(HoleRoiDefinition roi, out IReadOnlyList<PointF> polygon)
        {
            polygon = Array.Empty<PointF>();
            if (roi == null || !roi.IsConfigured)
            {
                return false;
            }

            var source = new[]
            {
                new PointF(roi.X, roi.Y),
                new PointF(roi.X + roi.Width, roi.Y),
                new PointF(roi.X + roi.Width, roi.Y + roi.Height),
                new PointF(roi.X, roi.Y + roi.Height)
            };
            var mapped = new List<PointF>(4);
            foreach (var point in source)
            {
                PointF target;
                if (!TryTransform(point, out target))
                {
                    return false;
                }
                mapped.Add(target);
            }
            polygon = mapped;
            return true;
        }

        /// <summary>判断枪嘴点是否位于映射后的孔位多边形内，边界视为命中。</summary>
        public static bool Contains(IReadOnlyList<PointF> polygon, PointF point)
        {
            if (polygon == null || polygon.Count < 3)
            {
                return false;
            }
            var inside = false;
            for (int current = 0, previous = polygon.Count - 1; current < polygon.Count; previous = current++)
            {
                var a = polygon[previous];
                var b = polygon[current];
                if (DistanceToSegment(point, a, b) <= 0.75D)
                {
                    return true;
                }
                if ((a.Y > point.Y) != (b.Y > point.Y)
                    && point.X < (b.X - a.X) * (point.Y - a.Y) / (b.Y - a.Y) + a.X)
                {
                    inside = !inside;
                }
            }
            return inside;
        }

        /// <summary>使用带部分主元的高斯消元求解8元线性方程。</summary>
        private static bool TrySolve(double[,] augmented, out double[] solution)
        {
            const int size = 8;
            solution = new double[size];
            for (var pivot = 0; pivot < size; pivot++)
            {
                var bestRow = pivot;
                for (var row = pivot + 1; row < size; row++)
                {
                    if (Math.Abs(augmented[row, pivot]) > Math.Abs(augmented[bestRow, pivot]))
                    {
                        bestRow = row;
                    }
                }
                if (Math.Abs(augmented[bestRow, pivot]) < 1E-9)
                {
                    return false;
                }
                if (bestRow != pivot)
                {
                    for (var column = pivot; column <= size; column++)
                    {
                        var temporary = augmented[pivot, column];
                        augmented[pivot, column] = augmented[bestRow, column];
                        augmented[bestRow, column] = temporary;
                    }
                }
                for (var row = pivot + 1; row < size; row++)
                {
                    var factor = augmented[row, pivot] / augmented[pivot, pivot];
                    for (var column = pivot; column <= size; column++)
                    {
                        augmented[row, column] -= factor * augmented[pivot, column];
                    }
                }
            }
            for (var row = size - 1; row >= 0; row--)
            {
                var value = augmented[row, size];
                for (var column = row + 1; column < size; column++)
                {
                    value -= augmented[row, column] * solution[column];
                }
                solution[row] = value / augmented[row, row];
            }
            return solution.All(double.IsFinite);
        }

        /// <summary>计算多边形有向面积，用于拒绝退化基准点。</summary>
        private static double CalculatePolygonArea(IReadOnlyList<PointF> points)
        {
            double area = 0D;
            for (var current = 0; current < points.Count; current++)
            {
                var next = (current + 1) % points.Count;
                area += points[current].X * points[next].Y - points[next].X * points[current].Y;
            }
            return area / 2D;
        }

        /// <summary>计算点到线段的最短距离。</summary>
        private static double DistanceToSegment(PointF point, PointF start, PointF end)
        {
            double dx = end.X - start.X;
            double dy = end.Y - start.Y;
            if (Math.Abs(dx) < 1E-9 && Math.Abs(dy) < 1E-9)
            {
                dx = point.X - start.X;
                dy = point.Y - start.Y;
                return Math.Sqrt(dx * dx + dy * dy);
            }
            var ratio = Math.Max(0D, Math.Min(1D,
                ((point.X - start.X) * dx + (point.Y - start.Y) * dy) / (dx * dx + dy * dy)));
            var nearestX = start.X + ratio * dx;
            var nearestY = start.Y + ratio * dy;
            dx = point.X - nearestX;
            dy = point.Y - nearestY;
            return Math.Sqrt(dx * dx + dy * dy);
        }
    }
}
