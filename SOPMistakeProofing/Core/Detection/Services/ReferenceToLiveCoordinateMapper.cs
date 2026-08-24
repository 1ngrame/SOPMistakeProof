using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using SOPMistakeProofing.Common.Models;

namespace SOPMistakeProofing.Core.Detection.Services
{
    /// <summary>
    /// 使用四组对应点计算参考图到实际图的单应变换，并映射孔位ROI。
    /// </summary>
    public sealed class ReferenceToLiveCoordinateMapper
    {
        private readonly double[] _matrix;

        private ReferenceToLiveCoordinateMapper(double[] matrix)
        {
            _matrix = matrix;
        }

        /// <summary>按左上、右上、右下、左下顺序创建四点单应变换。</summary>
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
