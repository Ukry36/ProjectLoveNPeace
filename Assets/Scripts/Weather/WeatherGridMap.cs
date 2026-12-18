using System;
using System.IO;

namespace LoveNPeace.Weather
{
    internal sealed class WeatherGridMap
    {
        private readonly WeatherGridDatabase.Grid grid;
        private readonly WeatherGridDatabase.SeaMask mask;
        private readonly byte[] sea;
        private readonly float[] scales;
        private readonly int[] nodeByGridIndex;
        private readonly int[] nearestNode;
        private readonly int ratio;

        internal int FieldCount => scales.Length;
        internal int SeaNodeCount => grid.seaIndices.Length;

        internal WeatherGridMap(WeatherGridDatabase.Grid grid, WeatherGridDatabase.SeaMask mask,
            byte[] sea, float[] scales)
        {
            this.grid = grid;
            this.mask = mask;
            this.sea = sea;
            this.scales = scales;
            ratio = (int)Math.Round(grid.stepDegrees / mask.stepDegrees);
            if (ratio < 1 || Math.Abs(ratio * mask.stepDegrees - grid.stepDegrees) > 1e-9 ||
                mask.width != (grid.width - 1) * ratio + 1 || mask.height != (grid.height - 1) * ratio + 1)
                throw new InvalidDataException("Weather grid and coastline mask are misaligned.");

            nodeByGridIndex = new int[grid.width * grid.height];
            Array.Fill(nodeByGridIndex, -1);
            nearestNode = BuildNearestNodeMap();
        }

        internal bool Contains(double latitude, double longitude) =>
            TryGetSeaCoordinates(latitude, longitude, out _, out _);

        internal bool TrySample(double latitude, double longitude, ReadOnlySpan<short> first,
            ReadOnlySpan<short> second, float timeBlend, out WeatherGridSample result)
        {
            result = default;
            if (!TryGetSeaCoordinates(latitude, longitude, out double x, out double y))
                return false;

            int centerX = (int)Math.Round(x), centerY = (int)Math.Round(y);
            int left = (int)x, bottom = (int)y;
            Span<WeightedNode> stencil = stackalloc WeightedNode[16];
            int count = 0;
            float total = 0;
            for (int row = bottom; row <= bottom + 1; row++)
            {
                for (int column = left; column <= left + 1; column++)
                {
                    float weight = BilinearWeight(x, y, column, row);
                    if (weight <= 0 || !IsSea(column, row) || nearestNode[row * mask.width + column] < 0 ||
                        !HasWaterPath(centerX, centerY, column, row))
                        continue;

                    AddCoarseNodes(column, row, weight, stencil, ref count);
                    total += weight;
                }
            }

            if (count == 0)
                return false;

            Span<float> fields = stackalloc float[FieldCount];
            for (int field = 0; field < fields.Length; field++)
            {
                int start = field * SeaNodeCount;
                float value = 0;
                for (int i = 0; i < count; i++)
                {
                    int index = start + stencil[i].Index;
                    value += stencil[i].Weight * (first[index] + (second[index] - first[index]) * timeBlend);
                }
                fields[field] = value * (scales[field] / total);
            }
            result = new WeatherGridSample(fields);
            return true;
        }

        private void AddCoarseNodes(int column, int row, float fineWeight, Span<WeightedNode> stencil, ref int count)
        {
            double x = (double)column / ratio, y = (double)row / ratio;
            int left = (int)x, bottom = (int)y;
            int first = count;
            float total = 0;
            for (int coarseY = bottom; coarseY <= bottom + 1 && coarseY < grid.height; coarseY++)
            {
                for (int coarseX = left; coarseX <= left + 1 && coarseX < grid.width; coarseX++)
                {
                    int node = nodeByGridIndex[coarseY * grid.width + coarseX];
                    float weight = BilinearWeight(x, y, coarseX, coarseY);
                    if (node < 0 || weight <= 0 || !HasWaterPath(column, row, coarseX * ratio, coarseY * ratio))
                        continue;

                    stencil[count++] = new WeightedNode(node, weight);
                    total += weight;
                }
            }

            if (count == first)
            {
                stencil[count++] = new WeightedNode(nearestNode[row * mask.width + column], fineWeight);
                return;
            }

            float scale = fineWeight / total;
            for (int i = first; i < count; i++)
                stencil[i] = new WeightedNode(stencil[i].Index, stencil[i].Weight * scale);
        }

        private int[] BuildNearestNodeMap()
        {
            var nodes = new int[sea.Length];
            Array.Fill(nodes, -1);
            var queue = new int[sea.Length];
            int head = 0, tail = 0;

            for (int i = 0; i < grid.seaIndices.Length; i++)
            {
                int gridIndex = grid.seaIndices[i];
                if ((uint)gridIndex >= nodeByGridIndex.Length || nodeByGridIndex[gridIndex] >= 0)
                    throw new InvalidDataException("Invalid node index in weather grid manifest.");

                int x = gridIndex % grid.width * ratio, y = gridIndex / grid.width * ratio;
                if (!IsSea(x, y))
                    throw new InvalidDataException("A weather grid node lies outside the sea mask.");

                nodeByGridIndex[gridIndex] = i;
                int index = y * mask.width + x;
                nodes[index] = i;
                queue[tail++] = index;
            }

            // Flood only through seawater so shallow bays can use the nearest connected weather node.
            while (head < tail)
            {
                int index = queue[head++];
                int x = index % mask.width, y = index / mask.width;
                Visit(x - 1, y, nodes[index]);
                Visit(x + 1, y, nodes[index]);
                Visit(x, y - 1, nodes[index]);
                Visit(x, y + 1, nodes[index]);
            }
            return nodes;

            void Visit(int x, int y, int node)
            {
                if (!IsSea(x, y))
                    return;

                int index = y * mask.width + x;
                if (nodes[index] >= 0)
                    return;

                nodes[index] = node;
                queue[tail++] = index;
            }
        }

        private bool HasWaterPath(int x, int y, int targetX, int targetY)
        {
            int dx = targetX - x, dy = targetY - y;
            int steps = Math.Max(Math.Abs(dx), Math.Abs(dy));
            int lastX = x, lastY = y;
            for (int i = 1; i <= steps; i++)
            {
                int nextX = x + (int)Math.Round((double)dx * i / steps);
                int nextY = y + (int)Math.Round((double)dy * i / steps);
                if (!IsSea(nextX, nextY) || !IsSea(nextX, lastY) || !IsSea(lastX, nextY))
                    return false;
                lastX = nextX;
                lastY = nextY;
            }
            return true;
        }

        private bool TryGetSeaCoordinates(double latitude, double longitude, out double x, out double y)
        {
            x = (longitude - grid.west) / mask.stepDegrees;
            y = (latitude - grid.south) / mask.stepDegrees;
            const double tolerance = 1e-8;
            if (!(x >= -tolerance && x <= mask.width - 1 + tolerance &&
                  y >= -tolerance && y <= mask.height - 1 + tolerance))
                return false;

            x = Math.Clamp(x, 0, mask.width - 1);
            y = Math.Clamp(y, 0, mask.height - 1);
            return nearestNode[(int)Math.Round(y) * mask.width + (int)Math.Round(x)] >= 0;
        }

        private bool IsSea(int x, int y) => (uint)x < mask.width && (uint)y < mask.height &&
            sea[y * mask.width + x] == 1;

        private static float BilinearWeight(double x, double y, int column, int row) =>
            (float)((1 - Math.Abs(x - column)) * (1 - Math.Abs(y - row)));

        private readonly struct WeightedNode
        {
            internal readonly int Index;
            internal readonly float Weight;

            internal WeightedNode(int index, float weight) => (Index, Weight) = (index, weight);
        }
    }
}
