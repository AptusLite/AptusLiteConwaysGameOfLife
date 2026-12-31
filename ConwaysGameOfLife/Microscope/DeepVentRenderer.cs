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
using System.Numerics;
using System.Threading.Tasks;

namespace ConwaysGameOfLife.Microscope
{
    /// <summary>
    /// Draws the board as realistic organisms in dark, hot water.
    /// Each organism is treated as a wet surface with a height at every pixel. Light passes through it, bends, and shines off it:
    /// cool light from the top left, and warm light from the vent below.
    /// Colours are worked out as amounts of light (0 is none, 1 is bright), and only turned into pixels at the end, like a camera.
    /// </summary>
    public class DeepVentRenderer : ILensRenderer
    {
        private const int Size = MicroscopeRenderer.Size;
        private const float LensRadius = Size / 2f * 0.968f;
        private const float Exposure = 1.18f;           //Raise for a brighter picture.
        private const float CellBrightness = 1.15f;     //Raise to make the organisms stand out more.
        private const float BlobRadius = 1.38f;         //In cells, so that blobs overlap their neighbours.
        private const float Threshold = 0.42f;          //Density needed for there to be an organism.
        private const float Thickest = 1.37f;           //Density at which an organism is as thick as it gets.
        private const float Steepness = 4.2f;           //Higher makes the edges look rounder.
        private const float Bending = 11;               //Pixels that an organism bends the view of what is behind it.
        private const float VignetteWidth = 70;         //Pixels that darken towards the rim.
        private const int GlowScale = 4;                //The glow is blurry, so it is worked out in blocks of pixels to save time.
        private const int GlowSize = Size / GlowScale + 1;
        private const int GlowSpread = 2;               //Blocks, three times over.
        private const int GlowReach = 32;               //Pixels. As far as the glow or a shadow can spread from an organism.

        private static readonly Vector3 CoolLight = new Vector3(0.55f, 0.75f, 0.95f);
        private static readonly Vector3 GlowColour = new Vector3(0.80f, 0.17f, 0.07f) * 0.2f;
        private static readonly Vector3 Towards = Vector3.Normalize(Vector3.Normalize(new Vector3(-0.5f, -0.65f, 0.75f)) + Vector3.UnitZ); //Halfway between the cool light and us.

        //The same for every size of grid, so only worked out once, when first needed.
        private static readonly Lazy<Vector3[]> sWater = new Lazy<Vector3[]>(CreateWater);
        private static readonly Lazy<int[]> sWaterPixels = new Lazy<int[]>(CreateWaterPixels);
        private static readonly Lazy<Texture[]> sTextures = new Lazy<Texture[]>(CreateTextures);
        private static readonly byte[] sCamera = CreateCamera();
        private const int CameraSteps = 1024;           //For each unit of light
        private const int BrightestLight = 4;

        /// <summary>
        /// What makes one pixel of an organism a little different from the next.
        /// </summary>
        private struct Texture
        {
            public float WobbleX;       //Pixels. Bends the outline to look less regular.
            public float WobbleY;
            public float SlopeX;        //Unevenness of the surface.
            public float SlopeY;
            public float Cloudiness;
            public float Grains;        //0 is none, 1 is a bright grain.
        }

        private readonly int mCellByCell;
        private readonly float mCellSize; //In pixels
        private readonly Vector3[] mBackground;     //The water, with grid lines.
        private readonly int[] mBackgroundPixels;

        //Worked out for every picture, but only for the part of each row that is in use, as most of the dish is only water.
        private readonly int[] mCellsStart = new int[Size];
        private readonly int[] mCellsEnd = new int[Size];
        private readonly int[] mLightStart = new int[Size]; //Includes the light around the organisms.
        private readonly int[] mLightEnd = new int[Size];
        private readonly float[] mDensity = new float[Size * Size];
        private readonly float[] mGhostDensity = new float[Size * Size];
        private readonly float[] mNucleus = new float[Size * Size];
        private readonly float[] mHeight = new float[Size * Size];
        private readonly float[] mGlow = new float[GlowSize * GlowSize];
        private readonly float[] mGlowCopy = new float[GlowSize * GlowSize];
        private readonly int[] mPixels = new int[Size * Size];

        public DeepVentRenderer(int cellByCell)
        {
            mCellByCell = cellByCell;
            mCellSize = MicroscopeRenderer.GetCellSize(cellByCell);
            mBackground = (Vector3[])sWater.Value.Clone();
            mBackgroundPixels = (int[])sWaterPixels.Value.Clone();
            Parallel.For(0, Size, AddGridLines);
            Array.Copy(mBackgroundPixels, mPixels, mPixels.Length);
        }

        /// <summary>
        /// Do the slow work that is only needed once, so that there is no wait when this look is first chosen.
        /// </summary>
        public static void Prepare()
        {
            new DeepVentRenderer(1).Draw(new float[1] { 1 }, new float[1], new int[1]);
        }

        public int[] Draw(float[] bodySizes, float[] ghostSizes, int[] generations)
        {
            Parallel.For(0, Size, y =>
            {
                ClearRow(y);
                AddCellsRow(y, bodySizes, ghostSizes, generations);
                for (int i = y * Size + mCellsStart[y]; i < y * Size + mCellsEnd[y]; i++)
                {
                    float thin = 1 - Math.Clamp((mDensity[i] - Threshold) / (Thickest - Threshold), 0, 1);
                    mHeight[i] = mDensity[i] > Threshold ? MathF.Sqrt(1 - thin * thin) : 0; //Rounded, like a drop of water.
                }
            });
            CreateGlow();
            Parallel.For(1, Size - 1, DrawRow);
            return mPixels;
        }

        /// <summary>
        /// Remove what was drawn in this row last time.
        /// </summary>
        private void ClearRow(int y)
        {
            int cells = Math.Max(0, mCellsEnd[y] - mCellsStart[y]);
            if (cells > 0)
            {
                int start = y * Size + mCellsStart[y];
                Array.Clear(mDensity, start, cells);
                Array.Clear(mGhostDensity, start, cells);
                Array.Clear(mNucleus, start, cells);
                Array.Clear(mHeight, start, cells);
            }
            int light = Math.Max(0, mLightEnd[y] - mLightStart[y]);
            Array.Copy(mBackgroundPixels, y * Size + mLightStart[y], mPixels, y * Size + mLightStart[y], light);
            mCellsStart[y] = Size;
            mCellsEnd[y] = 0;
        }

        /// <summary>
        /// Find the part of this row that organisms in this row, or in those nearby, could light up.
        /// </summary>
        private void FindLight(int y)
        {
            int start = Size;
            int end = 0;
            for (int near = Math.Max(0, y - GlowReach); near <= Math.Min(Size - 1, y + GlowReach); near++)
            {
                start = Math.Min(start, mCellsStart[near]);
                end = Math.Max(end, mCellsEnd[near]);
            }
            float fromMiddle = y - Size / 2f;
            int halfWidth = (int)MathF.Sqrt(Math.Max(0, LensRadius * LensRadius - fromMiddle * fromMiddle)) - 1;
            bool isEmpty = end == 0 || halfWidth <= 0;
            mLightStart[y] = isEmpty ? 0 : Math.Max(Size / 2 - halfWidth, start - GlowReach);
            mLightEnd[y] = isEmpty ? 0 : Math.Min(Size / 2 + halfWidth + 1, end + GlowReach);
        }

        private void AddCellsRow(int y, float[] bodySizes, float[] ghostSizes, int[] generations)
        {
            float boardY = (y - Size / 2f) / mCellSize + mCellByCell / 2f;
            int firstCellY = Math.Max(0, (int)Math.Floor(boardY - BlobRadius - 1.5f));
            int lastCellY = Math.Min(mCellByCell - 1, (int)Math.Ceiling(boardY + BlobRadius + 1.5f));
            for (int cell = firstCellY * mCellByCell; cell < (lastCellY + 1) * mCellByCell; cell++)
            {
                if (bodySizes[cell] <= 0 && ghostSizes[cell] <= 0)
                {
                    continue;
                }

                float centreX = GetCentre(cell % mCellByCell) + (Noise.GetRandom(cell, 3) - 0.5f) * 0.22f * mCellSize;
                float centreY = GetCentre(cell / mCellByCell) + (Noise.GetRandom(cell, 7) - 0.5f) * 0.22f * mCellSize;
                float reach = BlobRadius * mCellSize * (0.94f + 0.12f * Noise.GetRandom(cell, 9));
                if (bodySizes[cell] > 0)
                {
                    float grown = Math.Min(1, generations[cell] / (float)MicroscopeRenderer.GrowGenerations);
                    float nucleus = mCellSize * bodySizes[cell] * (0.17f + 0.07f * grown + 0.05f * Noise.GetRandom(cell, 12));
                    AddBlobRow(mDensity, y, centreX, centreY, reach * bodySizes[cell], nucleus);
                }
                if (ghostSizes[cell] > 0)
                {
                    AddBlobRow(mGhostDensity, y, centreX, centreY, reach * ghostSizes[cell], 0);
                }
            }
        }

        private void AddBlobRow(float[] density, int y, float centreX, float centreY, float reach, float nucleus)
        {
            Texture[] textures = sTextures.Value;
            int first = Math.Max(0, (int)(centreX - reach - 2));
            int last = Math.Min(Size - 1, (int)(centreX + reach + 2));
            mCellsStart[y] = Math.Min(mCellsStart[y], first);
            mCellsEnd[y] = Math.Max(mCellsEnd[y], last + 1);
            for (int x = first; x <= last; x++)
            {
                int i = y * Size + x;
                float distanceX = x + textures[i].WobbleX - centreX;
                float distanceY = y + textures[i].WobbleY - centreY;
                float squared = distanceX * distanceX + distanceY * distanceY;
                float distance = squared / (reach * reach);
                if (distance < 1)
                {
                    density[i] += (1 - distance) * (1 - distance);
                    if (nucleus > 0)
                    {
                        float softness = 0.18f * mCellSize;
                        mNucleus[i] = Math.Max(mNucleus[i], Noise.Step(nucleus + softness, nucleus - softness, MathF.Sqrt(squared)));
                    }
                }
            }
        }

        /// <summary>
        /// The light that spreads into the water around each organism.
        /// </summary>
        private void CreateGlow()
        {
            Parallel.For(0, GlowSize, row =>
            {
                for (int column = 0; column < GlowSize; column++)
                {
                    int x = Math.Min(Size - 1, column * GlowScale);
                    int y = Math.Min(Size - 1, row * GlowScale);
                    mGlow[row * GlowSize + column] = mHeight[y * Size + x];
                }
            });
            for (int i = 0; i < 3; i++) //Three simple blurs together look like a smooth one.
            {
                Blur(mGlow, mGlowCopy, 1, GlowSize);
                Blur(mGlowCopy, mGlow, GlowSize, 1);
            }
        }

        /// <param name="along">Distance between values next to each other in the direction of the blur</param>
        /// <param name="between">Distance between one line and the next</param>
        private static void Blur(float[] from, float[] to, int along, int between)
        {
            Parallel.For(0, GlowSize, line =>
            {
                for (int i = 0; i < GlowSize; i++)
                {
                    float total = 0;
                    for (int j = Math.Max(0, i - GlowSpread); j <= Math.Min(GlowSize - 1, i + GlowSpread); j++)
                    {
                        total += from[line * between + j * along];
                    }
                    to[line * between + i * along] = total / (2 * GlowSpread + 1);
                }
            });
        }

        private float GetGlow(int x, int y)
        {
            int i = y / GlowScale * GlowSize + x / GlowScale;
            float acrossX = x % GlowScale / (float)GlowScale;
            float acrossY = y % GlowScale / (float)GlowScale;
            return Noise.Mix(
                Noise.Mix(mGlow[i], mGlow[i + 1], acrossX),
                Noise.Mix(mGlow[i + GlowSize], mGlow[i + GlowSize + 1], acrossX),
                acrossY);
        }

        private void DrawRow(int y)
        {
            FindLight(y);
            for (int x = mLightStart[y]; x < mLightEnd[y]; x++)
            {
                int i = y * Size + x;
                float glow = GetGlow(x, y);
                bool isGhost = mGhostDensity[i] > Threshold - 0.04f;
                if (glow < 0.002f && !isGhost && mHeight[i] == 0)
                {
                    continue; //Only water.
                }

                Vector3 light = mBackground[i];
                float cover = Noise.Step(Threshold, Threshold + 0.08f, mDensity[i]);
                if (cover < 1)
                {
                    if (isGhost)
                    {
                        light += GetGhostLight(mGhostDensity[i]);
                    }
                    light *= 1 - 0.45f * mHeight[Math.Max(0, y - 7) * Size + x - 5]; //Shadow.
                }
                if (cover > 0)
                {
                    light = Vector3.Lerp(light, GetBodyLight(x, y, i) * CellBrightness, cover);
                }
                mPixels[i] = ToPixel((light + GlowColour * glow) * GetVignette(x, y), GetGrain(x, y));
            }
        }

        /// <summary>
        /// An empty skin left behind, brightest at its edge.
        /// </summary>
        private static Vector3 GetGhostLight(float density)
        {
            float edge = MathF.Exp(-Math.Max(0, density - Threshold) / 0.10f);
            return new Vector3(0.42f, 0.24f, 0.17f) * (0.025f + 0.16f * edge) * Noise.Step(Threshold - 0.04f, Threshold + 0.04f, density);
        }

        private Vector3 GetBodyLight(int x, int y, int i)
        {
            Texture texture = sTextures.Value[i];
            float height = mHeight[i];
            float steepness = Steepness * mCellSize / 17.4f; //The same shape however much it is magnified.
            Vector3 facing = Vector3.Normalize(new Vector3(
                (mHeight[i - 1] - mHeight[i + 1]) * steepness + texture.SlopeX,
                (mHeight[i - Size] - mHeight[i + Size]) * steepness + texture.SlopeY,
                1));

            //The water behind, bent by the body, and losing its blue and green on the way through.
            int behindX = Math.Clamp((int)(x - facing.X * Bending), 0, Size - 1);
            int behindY = Math.Clamp((int)(y - facing.Y * Bending), 0, Size - 1);
            Vector3 light = mBackground[behindY * Size + behindX] * 1.25f
                * new Vector3(MathF.Exp(-0.6f * height), MathF.Exp(-2.3f * height), MathF.Exp(-2.9f * height));

            //Light scattered inside, most of it near the thin edges.
            float fromBelow = 0.5f + 0.5f * facing.Y;
            light += Vector3.Lerp(new Vector3(0.40f, 0.055f, 0.045f), new Vector3(0.66f, 0.17f, 0.06f), fromBelow)
                * (0.035f + 0.17f * texture.Cloudiness * texture.Cloudiness + 0.34f * MathF.Pow(1 - height, 1.4f));
            light += new Vector3(1, 0.50f, 0.27f) * 0.085f * texture.Grains * height;

            float nucleus = mNucleus[i];
            if (nucleus > 0)
            {
                Vector3 inside = new Vector3(1, 0.55f, 0.27f) * (0.10f + 0.24f * nucleus * (0.6f + 0.6f * texture.Cloudiness));
                light = Vector3.Lerp(light, inside, nucleus * 0.66f);
            }

            //Light caught by the sloping edges, then shining off the wet surface.
            float edge = MathF.Pow(1 - facing.Z, 1.25f);
            light += new Vector3(1, 0.50f, 0.30f) * edge * (0.12f + 0.62f * Math.Clamp(facing.Y * 0.8f + 0.30f, 0, 1));
            light += CoolLight * edge * 0.42f * Math.Clamp(-facing.X * 0.6f - facing.Y * 0.7f, 0, 1);
            float shine = Math.Clamp(Vector3.Dot(facing, Towards), 0, 1);
            light += new Vector3(0.92f, 0.97f, 1) * MathF.Pow(shine, 90) * 0.7f;
            return light + new Vector3(0.5f, 0.6f, 0.7f) * MathF.Pow(shine, 9) * 0.06f;
        }

        private float GetCentre(int cell)
        {
            return Size / 2f + (cell - (mCellByCell - 1) / 2f) * mCellSize;
        }

        private void AddGridLines(int y)
        {
            for (int x = 0; x < Size; x++)
            {
                float strength = GetGridLine(x, y);
                if (strength > 0 && GetDistance(x, y) < LensRadius)
                {
                    int i = y * Size + x;
                    mBackground[i] += new Vector3(0.0085f, 0.0065f, 0.0062f) * strength;
                    mBackgroundPixels[i] = GetWaterPixel(x, y, mBackground[i]);
                }
            }
        }

        /// <returns>0 is no line, 1 is the middle of one</returns>
        private float GetGridLine(int x, int y)
        {
            float boardX = (x - Size / 2f) / mCellSize + mCellByCell / 2f;
            float boardY = (y - Size / 2f) / mCellSize + mCellByCell / 2f;
            bool isOnBoard = Math.Min(boardX, boardY) > -0.05f && Math.Max(boardX, boardY) < mCellByCell + 0.05f;
            float nearest = Math.Min(Math.Abs(boardX - MathF.Round(boardX)), Math.Abs(boardY - MathF.Round(boardY))) * mCellSize;
            return isOnBoard ? Math.Clamp(1.1f - nearest, 0, 1) : 0;
        }

        private static int[] CreateWaterPixels()
        {
            Vector3[] water = sWater.Value;
            int[] pixels = new int[Size * Size];
            Parallel.For(0, Size, y =>
            {
                for (int x = 0; x < Size; x++)
                {
                    pixels[y * Size + x] = GetWaterPixel(x, y, water[y * Size + x]);
                }
            });
            return pixels;
        }

        /// <summary>
        /// Water inside the lens, metal around it, and nothing outside.
        /// </summary>
        private static int GetWaterPixel(int x, int y, Vector3 water)
        {
            float distance = GetDistance(x, y);
            float rim = Math.Clamp(distance - LensRadius + 0.5f, 0, 1);
            float opacity = Math.Clamp(Size / 2f - distance, 0, 1);
            Vector3 light = water * GetVignette(x, y);
            if (rim > 0)
            {
                light = Vector3.Lerp(light, GetRimLight(x, y, distance), rim);
            }
            return ToPixel(light, GetGrain(x, y), opacity);
        }

        private static float GetDistance(int x, int y)
        {
            return new Vector2(x - Size / 2f, y - Size / 2f).Length();
        }

        /// <summary>
        /// Darker towards the rim, as in a real microscope.
        /// </summary>
        private static float GetVignette(int x, int y)
        {
            return 0.25f + 0.75f * MathF.Sqrt(Math.Clamp((LensRadius - GetDistance(x, y)) / VignetteWidth, 0, 1));
        }

        /// <summary>
        /// A metal ring, reflecting cool light from the top left and the glow of the vent from below.
        /// </summary>
        private static Vector3 GetRimLight(int x, int y, float distance)
        {
            float across = Math.Clamp((distance - LensRadius) / (Size / 2f - LensRadius), 0, 1); //0 inside, 1 outside.
            Vector2 outwards = new Vector2(x - Size / 2f, y - Size / 2f) / distance;
            Vector3 facing = Vector3.Normalize(new Vector3(outwards * (across - 0.45f) * 2.3f, 1));
            float cool = MathF.Pow(Math.Clamp(Vector3.Dot(facing, Vector3.Normalize(new Vector3(-0.5f, -0.72f, 0.62f))), 0, 1), 7);
            float warm = MathF.Pow(Math.Clamp(Vector3.Dot(facing, Vector3.Normalize(new Vector3(0.1f, 0.9f, 0.5f))), 0, 1), 6);
            float brushed = 0.85f + 0.3f * Noise.GetSmooth(distance * 2.2f, MathF.Atan2(outwards.Y, outwards.X) * 3, 1);
            Vector3 light = new Vector3(0.035f, 0.037f, 0.042f) + CoolLight * 0.55f * cool + new Vector3(0.75f, 0.30f, 0.08f) * warm;
            return light * brushed * (0.35f + 0.65f * Noise.Step(0, 0.18f, across) * Noise.Step(1, 0.86f, across));
        }

        /// <summary>
        /// Dark, cloudy water lit from below, with specks floating out of focus.
        /// </summary>
        private static Vector3[] CreateWater()
        {
            List<(Vector2 Place, float Radius)> specks = CreateSpecks();
            Vector3[] water = new Vector3[Size * Size];
            Parallel.For(0, Size, y =>
            {
                for (int x = 0; x < Size; x++)
                {
                    float distance = GetDistance(x, y) / LensRadius;
                    if (distance > 1.02f)
                    {
                        continue;
                    }

                    float acrossX = (x - Size / 2f) / LensRadius * 2.2f;
                    float acrossY = (y - Size / 2f) / LensRadius * 2.2f;
                    float swirlX = Noise.GetCloudy(acrossX, acrossY, 3, 3) * 1.4f;
                    float swirlY = Noise.GetCloudy(acrossX + 4, acrossY + 4, 7, 3) * 1.4f;
                    float cloud = Noise.GetCloudy(acrossX + swirlX, acrossY + swirlY, 3, 4);
                    float fromBelow = MathF.Pow(Math.Clamp((acrossY / 2.2f + 0.55f) / 1.55f, 0, 1), 3);
                    Vector3 light = Vector3.Lerp(new Vector3(0.021f, 0.012f, 0.014f), new Vector3(0.004f, 0.004f, 0.007f), Math.Min(1, MathF.Pow(distance, 4)))
                        * (0.5f + 1.2f * cloud);
                    light += new Vector3(0.27f, 0.066f, 0.013f) * fromBelow * (0.15f + 1.5f * cloud);
                    foreach (var (place, radius) in specks)
                    {
                        float fromSpeck = Vector2.Distance(new Vector2(x, y), place);
                        if (fromSpeck < radius + 2.5f) //A disc, brighter at its edge, as a lens shows anything out of focus.
                        {
                            light += new Vector3(0.0153f, 0.0071f, 0.0029f) * Noise.Step(radius + 2.5f, radius - 2, fromSpeck) * (0.5f + 0.8f * Math.Min(1, fromSpeck / radius));
                        }
                    }
                    water[y * Size + x] = light;
                }
            });
            return water;
        }

        private static List<(Vector2, float)> CreateSpecks()
        {
            const int Spacing = 95;
            List<(Vector2, float)> specks = new List<(Vector2, float)>();
            for (int row = 0; row <= Size / Spacing; row++)
            {
                for (int column = 0; column <= Size / Spacing; column++)
                {
                    if (Noise.GetRandom(column, row, 40) > 0.55f)
                    {
                        Vector2 place = new Vector2(column + Noise.GetRandom(column, row, 41), row + Noise.GetRandom(column, row, 42)) * Spacing;
                        specks.Add((place, 3 + 13 * Noise.GetRandom(column, row, 43) * Noise.GetRandom(column, row, 44)));
                    }
                }
            }
            return specks;
        }

        private static Texture[] CreateTextures()
        {
            Texture[] textures = new Texture[Size * Size];
            Parallel.For(0, Size, y =>
            {
                for (int x = 0; x < Size; x++)
                {
                    textures[y * Size + x] = new Texture
                    {
                        WobbleX = 2.6f * (Noise.GetSmooth(x * 0.075f, y * 0.075f, 1) - 0.5f),
                        WobbleY = 2.6f * (Noise.GetSmooth(x * 0.075f, y * 0.075f, 8) - 0.5f),
                        SlopeX = 0.12f * (Noise.GetSmooth(x * 0.16f, y * 0.16f, 20) - 0.5f),
                        SlopeY = 0.12f * (Noise.GetSmooth(x * 0.16f, y * 0.16f, 30) - 0.5f),
                        Cloudiness = Noise.GetCloudy(x * 0.21f, y * 0.21f, 5, 3),
                        Grains = Noise.Step(0.47f, 0.68f, Noise.GetCloudy(x * 0.36f + y * 0.11f, y * 0.34f - x * 0.13f, 14, 2)),
                    };
                }
            });
            return textures;
        }

        /// <summary>
        /// A slight speckle all over, as in a photo taken in the dark.
        /// </summary>
        private static float GetGrain(int x, int y)
        {
            return (Noise.GetRandom(x, y, 77) - 0.5f) * 4;
        }

        /// <summary>
        /// How bright each amount of light looks in a photo. Very bright light fades to white instead of being cut off.
        /// </summary>
        private static byte[] CreateCamera()
        {
            byte[] camera = new byte[BrightestLight * CameraSteps];
            for (int i = 0; i < camera.Length; i++)
            {
                double light = Exposure * i / CameraSteps;
                double shown = light * (2.51 * light + 0.03) / (light * (2.43 * light + 0.59) + 0.14); //A curve widely used for films and games.
                camera[i] = (byte)(255 * Math.Pow(Math.Clamp(shown, 0, 1), 1 / 1.9));
            }
            return camera;
        }

        private static int ToPixel(Vector3 light, float grain, float opacity = 1)
        {
            int red = ToByte(light.X, grain, opacity);
            int green = ToByte(light.Y, grain, opacity);
            int blue = ToByte(light.Z, grain, opacity);
            return ((int)(255 * opacity) << 24) | (red << 16) | (green << 8) | blue;
        }

        private static int ToByte(float light, float grain, float opacity)
        {
            int entry = Math.Clamp((int)(light * CameraSteps), 0, BrightestLight * CameraSteps - 1);
            return (int)(Math.Clamp(sCamera[entry] + grain, 0, 255) * opacity);
        }
    }
}
