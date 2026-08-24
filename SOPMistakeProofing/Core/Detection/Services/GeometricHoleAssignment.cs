using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using SOPMistakeProofing.Core.Detection.Models;

namespace SOPMistakeProofing.Core.Detection.Services
{
    /// <summary>仅按两组孔位的归一化几何位置建立一对一关联，不使用AIDT孔位顺序作为业务孔号。</summary>
    public static class GeometricHoleAssignment
    {
        /// <summary>把本地参考图孔位与AIDT当前帧孔多边形按几何位置一对一匹配。</summary>
        public static bool TryAssign(
            IReadOnlyList<KeyValuePair<string, PointF>> referenceHoles,
            IReadOnlyList<AidtMappedHoleState> liveHoles,
            out IReadOnlyDictionary<string, AidtMappedHoleState> assignments,
            out double averageResidual,
            out double maximumResidual,
            out string reason)
        {
            assignments = new Dictionary<string, AidtMappedHoleState>(StringComparer.OrdinalIgnoreCase);
            averageResidual = double.MaxValue;
            maximumResidual = double.MaxValue;
            reason = string.Empty;
            if (referenceHoles == null || liveHoles == null || referenceHoles.Count < 4
                || referenceHoles.Count != liveHoles.Count)
            {
                reason = "参考孔与实际孔数量不一致，无法建立一对一几何映射。";
                return false;
            }

            var referencePoints = Normalize(referenceHoles.Select(item => item.Value).ToList());
            var livePoints = Normalize(liveHoles.Select(item => item.Center).ToList());
            if (referencePoints == null || livePoints == null)
            {
                reason = "孔位点云宽度或高度为零，无法归一化。";
                return false;
            }

            var costs = new double[referencePoints.Count, livePoints.Count];
            for (var row = 0; row < referencePoints.Count; row++)
            {
                for (var column = 0; column < livePoints.Count; column++)
                {
                    var deltaX = referencePoints[row].X - livePoints[column].X;
                    var deltaY = referencePoints[row].Y - livePoints[column].Y;
                    costs[row, column] = deltaX * deltaX + deltaY * deltaY;
                }
            }

            var columns = SolveMinimumAssignment(costs);
            var result = new Dictionary<string, AidtMappedHoleState>(StringComparer.OrdinalIgnoreCase);
            var residuals = new List<double>(columns.Length);
            for (var row = 0; row < columns.Length; row++)
            {
                result[referenceHoles[row].Key] = liveHoles[columns[row]];
                residuals.Add(Math.Sqrt(costs[row, columns[row]]));
            }
            averageResidual = residuals.Average();
            maximumResidual = residuals.Max();
            if (averageResidual > 0.08D || maximumResidual > 0.20D)
            {
                reason = string.Format("孔位几何匹配残差过大，平均={0:0.000}，最大={1:0.000}。", averageResidual, maximumResidual);
                return false;
            }

            assignments = result;
            return true;
        }

        /// <summary>把点集分别缩放到0到1包围盒坐标，消除工件整体平移和尺度变化。</summary>
        private static List<PointF> Normalize(IReadOnlyList<PointF> points)
        {
            var minimumX = points.Min(point => point.X);
            var maximumX = points.Max(point => point.X);
            var minimumY = points.Min(point => point.Y);
            var maximumY = points.Max(point => point.Y);
            var width = maximumX - minimumX;
            var height = maximumY - minimumY;
            if (width < 1F || height < 1F)
            {
                return null;
            }
            return points.Select(point => new PointF(
                (point.X - minimumX) / width,
                (point.Y - minimumY) / height)).ToList();
        }

        /// <summary>使用匈牙利算法求解方阵最小费用一对一分配，返回每行对应的列索引。</summary>
        private static int[] SolveMinimumAssignment(double[,] costs)
        {
            var count = costs.GetLength(0);
            var rowPotentials = new double[count + 1];
            var columnPotentials = new double[count + 1];
            var matchedRows = new int[count + 1];
            var predecessors = new int[count + 1];
            for (var row = 1; row <= count; row++)
            {
                matchedRows[0] = row;
                var minimums = Enumerable.Repeat(double.MaxValue, count + 1).ToArray();
                var used = new bool[count + 1];
                var currentColumn = 0;
                do
                {
                    used[currentColumn] = true;
                    var currentRow = matchedRows[currentColumn];
                    var delta = double.MaxValue;
                    var nextColumn = 0;
                    for (var column = 1; column <= count; column++)
                    {
                        if (used[column])
                        {
                            continue;
                        }
                        var reducedCost = costs[currentRow - 1, column - 1]
                                          - rowPotentials[currentRow] - columnPotentials[column];
                        if (reducedCost < minimums[column])
                        {
                            minimums[column] = reducedCost;
                            predecessors[column] = currentColumn;
                        }
                        if (minimums[column] < delta)
                        {
                            delta = minimums[column];
                            nextColumn = column;
                        }
                    }
                    for (var column = 0; column <= count; column++)
                    {
                        if (used[column])
                        {
                            rowPotentials[matchedRows[column]] += delta;
                            columnPotentials[column] -= delta;
                        }
                        else
                        {
                            minimums[column] -= delta;
                        }
                    }
                    currentColumn = nextColumn;
                }
                while (matchedRows[currentColumn] != 0);

                do
                {
                    var previousColumn = predecessors[currentColumn];
                    matchedRows[currentColumn] = matchedRows[previousColumn];
                    currentColumn = previousColumn;
                }
                while (currentColumn != 0);
            }

            var result = new int[count];
            for (var column = 1; column <= count; column++)
            {
                result[matchedRows[column] - 1] = column - 1;
            }
            return result;
        }
    }
}
