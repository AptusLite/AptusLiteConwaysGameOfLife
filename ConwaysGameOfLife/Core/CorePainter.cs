//   AptusLite - Conway's Game of Life Implementation
//   Copyright(C) 2021 - Brendan Price 
//
//   This program is free software: you can redistribute it and/or modify
//   it under the terms of the GNU General Public License as published by
//   the Free Software Foundation, either version 3 of the License, or
//   (at your option) any later version.
//
//   This program is distributed in the hope that it will be useful,
//   but WITHOUT ANY WARRANTY; without even the implied warranty of
//   MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE. See the
//   GNU General Public License for more details.
//
//   You should have received a copy of the GNU General Public License
//   along with this program. If not, see<https://www.gnu.org/licenses/>.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using ConwaysGameOfLife.Microscope;

namespace ConwaysGameOfLife.Core
{
    /// <summary>
    /// Paints a core sample in a glass tube. Life leaves pale fossils in the mud, which glow until they have been buried for a while.
    /// Each layer is only painted when it settles. After that it just cools, and moves down once the tube is full.
    /// If the user has gone back, the layers that came later are faint.
    /// </summary>
    public class CorePainter
    {
        public const int Width = 126;                   //Pixels
        public const int LayerHeight = 3;
        public const int Height = CoreSample.MostLayers * LayerHeight;

        private const int LayerSize = Width * LayerHeight;
        private const int Reach = 4;                    //Layers. The edges of a fossil can wander this far up or down.
        private const float CoolingTime = 22;           //Generations
        private const int HotLayers = 70;               //Any deeper are cold.
        private const int AshLayers = 3;                //Left by lightning.
        private const float Faintness = 0.72f;          //Of layers later than the one in the dish. 1 would hide them.
        private const float Faint = -1;                 //Used in place of the heat of a layer.

        private static readonly Vector3 PaleMud = new Vector3(0.115f, 0.072f, 0.050f);
        private static readonly Vector3 DarkMud = new Vector3(0.030f, 0.024f, 0.026f);
        private static readonly Vector3 Fossil = new Vector3(0.70f, 0.52f, 0.32f);
        private static readonly Vector3 Ember = new Vector3(1.05f, 0.27f, 0.055f);
        private static readonly Vector3 Ash = new Vector3(0.55f, 0.53f, 0.50f);
        private static readonly Vector3 Glass = new Vector3(0.75f, 0.9f, 1);
        private static readonly Vector3 Water = new Vector3(0.006f, 0.010f, 0.016f);
        private static readonly int[] sWaterRow = CreateWaterRow();

        /// <summary>
        /// A layer that has been painted. Its light is Cold + Heat * how hot it still is.
        /// </summary>
        private class PaintedLayer
        {
            public readonly Vector3[] Cold = new Vector3[LayerSize];
            public readonly Vector3[] Heat = new Vector3[LayerSize];
            public readonly int[] Pixels = new int[LayerSize];
            public float? HeatShown = null;             //In Pixels at the moment.
        }

        private Dictionary<Layer, PaintedLayer> mPainted = new Dictionary<Layer, PaintedLayer>();
        private IReadOnlyList<Layer> mLayers = Array.Empty<Layer>();
        private readonly int[] mPixels = new int[Width * Height];

        /// <param name="current">Which layer is in the dish now</param>
        /// <returns>Pixels in Pbgra32 format, row by row. They change when this is next called</returns>
        public int[] Paint(IReadOnlyList<Layer> layers, int current)
        {
            HashSet<Layer> old = mLayers.ToHashSet();
            Dictionary<Layer, PaintedLayer> painted = new Dictionary<Layer, PaintedLayer>();
            List<int> unpainted = new List<int>();
            for (int i = 0; i < layers.Count; i++)
            {
                bool isAnyNew = Enumerable.Range(i, Reach + 1).Any(j => j < layers.Count && !old.Contains(layers[j])); //New layers change the edges of those just below.
                if (isAnyNew || !mPainted.TryGetValue(layers[i], out PaintedLayer done))
                {
                    done = new PaintedLayer();
                    unpainted.Add(i);
                }
                painted.Add(layers[i], done);
            }
            mPainted = painted;
            mLayers = layers;

            Parallel.ForEach(unpainted, i => PaintLayer(i, painted[layers[i]]));
            Parallel.For(0, layers.Count, i =>
            {
                PaintedLayer layer = painted[layers[i]];
                Light(layer, i > current ? Faint : GetHeat(layers[current].Generation - layers[i].Generation), layers[i].Generation);
                Array.Copy(layer.Pixels, 0, mPixels, (Height - (i + 1) * LayerHeight) * Width, LayerSize);
            });
            for (int y = 0; y < Height - layers.Count * LayerHeight; y++)
            {
                Array.Copy(sWaterRow, 0, mPixels, y * Width, Width);
            }
            return mPixels;
        }

        /// <param name="age">Generations since the layer settled</param>
        /// <returns>1 if it is new, down to 0 when it is cold</returns>
        private static float GetHeat(int age)
        {
            float coldest = MathF.Exp(-HotLayers / CoolingTime);
            return Math.Max(0, (MathF.Exp(-age / CoolingTime) - coldest) / (1 - coldest));
        }

        /// <param name="heat">From 0 to 1, or Faint</param>
        private static void Light(PaintedLayer layer, float heat, int generation)
        {
            if (layer.HeatShown == heat)
            {
                return;
            }

            for (int i = 0; i < LayerSize; i++)
            {
                Vector3 light = heat == Faint
                    ? Vector3.Lerp(layer.Cold[i], Water, Faintness)
                    : layer.Cold[i] + layer.Heat[i] * heat;
                layer.Pixels[i] = Camera.ToPixel(light, Camera.GetGrain(i, generation));
            }
            layer.HeatShown = heat;
        }

        private void PaintLayer(int index, PaintedLayer painted)
        {
            float ash = GetAsh(index);
            for (int y = 0; y < LayerHeight; y++)
            {
                float up = mLayers[index].Generation * LayerHeight + LayerHeight - 1 - y; //Pixels above the first generation, so that the mud moves with its layer.
                for (int x = 0; x < Width; x++)
                {
                    PaintPixel(painted, y * Width + x, x, up, index + (LayerHeight - 1 - y + 0.5f) / LayerHeight - 0.5f, ash);
                }
            }
        }

        /// <param name="place">Position among the layers. A whole number is the middle of a layer</param>
        private void PaintPixel(PaintedLayer painted, int i, int x, float up, float place, float ash)
        {
            int size = mLayers[(int)(place + 0.5f)].Columns.Length;
            float cell = (float)Width / size;
            float generation = up / LayerHeight;

            //Let the edges wander a little, as nothing in mud is perfectly straight.
            float wander = 0.9f / Math.Min(cell, 8);
            float column = (x + 0.5f) / cell - 0.5f + (Noise.GetCloudy(x * wander, up * wander, 11, 3) - 0.45f) * 3 / cell;
            float bend = (Noise.GetCloudy(x * 0.022f, up * 0.012f, 1, 3) - 0.45f) * 3 + (Noise.GetCloudy(x * wander, up * wander, 21, 3) - 0.45f) * 0.8f;
            float life = GetLife(place + bend, column);

            float grain = Noise.GetCloudy(x * 0.17f, up * 0.17f, 2, 3);
            float band = Noise.GetCloudy(generation * 0.11f, 2.3f, 4, 4);
            Vector3 mud = Vector3.Lerp(DarkMud, PaleMud, Noise.Step(0.3f, 0.65f, band))
                * (0.65f + 0.35f * Noise.GetRandom((int)generation, 3, 9)) * (0.55f + 0.9f * grain);
            float ashHere = ash * Noise.Step(0.25f, 0.45f, grain + 0.1f);
            mud = Vector3.Lerp(mud, Ash * (0.5f + grain), ashHere);

            float across = (x + 0.5f) / Width * 2 - 1; //-1 is the left edge of the tube, and 1 is the right.
            float round = MathF.Sqrt(1 - across * across);
            float light = 0.22f + 0.95f * round * Math.Clamp(0.72f - 0.38f * across, 0, 1);
            float cover = Math.Min(1, Noise.Step(0.08f, 0.30f, life) * (0.80f + 0.25f * grain));
            Vector3 fossil = Fossil * (0.30f + 1.05f * life) * (0.45f + 0.85f * grain) * light;
            Vector3 ember = Ember * (0.45f + 0.8f * life) * (0.7f + 0.6f * grain) * (0.45f + 0.55f * round);

            painted.Cold[i] = Vector3.Lerp(mud * light, fossil, cover) + Glass * GetShine(across);
            painted.Heat[i] = (ember - fossil) * cover + new Vector3(0.12f, 0.03f, 0.006f) * round * (0.3f + life) + Ember * ashHere * (1 - cover) * 0.6f;
        }

        /// <summary>
        /// How much life was here, blended smoothly between the columns and layers around it.
        /// </summary>
        private float GetLife(float place, float column)
        {
            int layer = (int)MathF.Floor(place);
            int left = (int)MathF.Floor(column);
            float across = Noise.Step(0, 1, column - left);
            return Noise.Mix(
                Noise.Mix(GetLife(layer, left), GetLife(layer, left + 1), across),
                Noise.Mix(GetLife(layer + 1, left), GetLife(layer + 1, left + 1), across),
                Noise.Step(0, 1, place - layer));
        }

        private float GetLife(int layer, int column)
        {
            float[] columns = mLayers[Math.Clamp(layer, 0, mLayers.Count - 1)].Columns;
            return column >= 0 && column < columns.Length ? columns[column] : 0;
        }

        /// <returns>1 where lightning struck, fading to 0 in the layers above</returns>
        private float GetAsh(int index)
        {
            for (int i = 0; i < AshLayers && i <= index; i++)
            {
                if (mLayers[index - i].IsSpark)
                {
                    return 1 - (float)i / AshLayers;
                }
            }
            return 0;
        }

        /// <summary>
        /// Light reflected by the glass: a bright streak on the left, a faint one on the right, and the edges.
        /// </summary>
        private static float GetShine(float across)
        {
            float left = (across + 0.62f) / 0.07f;
            float right = (across - 0.80f) / 0.04f;
            return 0.13f * MathF.Exp(-left * left) + 0.05f * MathF.Exp(-right * right) + 0.16f * MathF.Pow(Math.Abs(across), 14);
        }

        private static int[] CreateWaterRow()
        {
            return Enumerable.Range(0, Width)
                .Select(x => Camera.ToPixel(Water + Glass * GetShine((x + 0.5f) / Width * 2 - 1), 0))
                .ToArray();
        }
    }
}
