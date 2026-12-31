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
using System.Numerics;
using System.Threading.Tasks;
using System.Windows.Media;

namespace ConwaysGameOfLife.Microscope
{
    /// <summary>
    /// Draws the board as organisms seen through a round lens.
    /// Each live cell adds a soft blob to a "density" map. Where the density is above a threshold there is an organism,
    /// so the blobs of neighbouring cells flow together into one body.
    /// </summary>
    public class MicroscopeRenderer : ILensRenderer
    {
        public const int Size = 900; //Width and height of the picture in pixels. Shown at half this size, to keep it sharp.

        private const float LensRadius = Size / 2f * 0.968f;    //The rest is the metal rim.
        private const float LensRadiusPerCell = 25f / 45f;      //Radius of the lens in cells, for each cell along the board.
        private const float BlobRadius = 1.3f;                  //In cells, so that blobs overlap their neighbours.
        private const float Threshold = 0.5f;
        public const int GhostGenerations = 4;                  //Generations a dead cell leaves a faint outline for.
        public const int GrowGenerations = 10;                  //Generations a nucleus takes to grow to full size.
        private const int TableSteps = 256;                     //Table entries per unit of density
        private const int TableSize = 8 * TableSteps;

        private readonly MicroscopeLook mLook;
        private readonly int mCellByCell;
        private readonly float mCellSize; //In pixels

        //Worked out once, as they never change.
        private readonly int[] mBackgroundPixels = new int[Size * Size];
        private readonly Vector3[] mBackground = new Vector3[Size * Size];
        private readonly float[] mBrightness = new float[Size * Size];  //0 outside the lens, darker towards the rim
        private readonly bool[] mSpeckled = new bool[Size * Size];
        private readonly float[] mWobble = new float[Size];             //Bends straight edges, to look less regular
        private readonly float[] mMembraneTable = new float[TableSize]; //Strength at each density
        private readonly float[] mShineTable = new float[TableSize];
        private readonly float[] mGhostTable = new float[TableSize];

        //Worked out for every picture, but only between the start and end of the part of each row that is in use.
        private readonly int[] mRowStart = new int[Size];
        private readonly int[] mRowEnd = new int[Size];
        private readonly float[] mDensity = new float[Size * Size];
        private readonly float[] mGhostDensity = new float[Size * Size];
        private readonly int[] mPixels = new int[Size * Size];

        public MicroscopeRenderer(MicroscopeLook look, int cellByCell)
        {
            mLook = look;
            mCellByCell = cellByCell;
            mCellSize = GetCellSize(cellByCell);
            CreateTables();
            Parallel.For(0, Size, CreateBackgroundRow);
            Array.Copy(mBackgroundPixels, mPixels, mPixels.Length);
        }

        /// <summary>
        /// Size of a cell in pixels. A smaller board is magnified to fill the lens.
        /// </summary>
        public static float GetCellSize(int cellByCell)
        {
            return LensRadius / (cellByCell * LensRadiusPerCell);
        }

        public static bool IsInLens(double x, double y)
        {
            return Math.Pow(x - Size / 2.0, 2) + Math.Pow(y - Size / 2.0, 2) < LensRadius * LensRadius;
        }

        /// <param name="bodySizes">Size of each cell's body, row by row. 0 is not there, 1 is full size</param>
        /// <param name="ghostSizes">Size of the ghost left by each cell</param>
        /// <param name="generations">Generations since each cell was born, or since it died</param>
        /// <returns>Pixels in Pbgra32 format, reused by the next call</returns>
        public int[] Draw(float[] bodySizes, float[] ghostSizes, int[] generations)
        {
            Parallel.For(0, Size, y =>
            {
                ClearRow(y);
                AddDensityRow(y, bodySizes, ghostSizes);
            });
            Parallel.For(0, Size, DrawBodyRow);
            for (int i = 0; i < bodySizes.Length; i++)
            {
                if (bodySizes[i] > 0)
                {
                    DrawNucleus(i, bodySizes[i], generations[i]);
                }
            }
            return mPixels;
        }

        /// <summary>
        /// Remove what was drawn in this row last time.
        /// </summary>
        private void ClearRow(int y)
        {
            int length = mRowEnd[y] - mRowStart[y];
            if (length > 0)
            {
                int start = y * Size + mRowStart[y];
                Array.Copy(mBackgroundPixels, start, mPixels, start, length);
                Array.Clear(mDensity, start, length);
                Array.Clear(mGhostDensity, start, length);
            }
            mRowStart[y] = Size;
            mRowEnd[y] = 0;
        }

        private void AddDensityRow(int y, float[] bodySizes, float[] ghostSizes)
        {
            float boardY = (y - Size / 2f) / mCellSize + mCellByCell / 2f;
            int firstCellY = Math.Max(0, (int)Math.Floor(boardY - BlobRadius - 1));
            int lastCellY = Math.Min(mCellByCell - 1, (int)Math.Ceiling(boardY + BlobRadius + 1));
            for (int cellY = firstCellY; cellY <= lastCellY; cellY++)
            {
                for (int cellX = 0; cellX < mCellByCell; cellX++)
                {
                    int cell = cellY * mCellByCell + cellX;
                    if (bodySizes[cell] > 0)
                    {
                        AddBlobRow(mDensity, y, GetCentre(cellX), GetCentre(cellY), BlobRadius * mCellSize * bodySizes[cell]);
                    }
                    if (ghostSizes[cell] > 0)
                    {
                        AddBlobRow(mGhostDensity, y, GetCentre(cellX), GetCentre(cellY), BlobRadius * mCellSize * ghostSizes[cell]);
                    }
                }
            }
        }

        private void AddBlobRow(float[] density, int y, float centreX, float centreY, float reach)
        {
            float widest = reach + 0.1f * mCellSize; //Allow for the wobble.
            int first = Math.Max(0, (int)(centreX - widest));
            int last = Math.Min(Size - 1, (int)(centreX + widest) + 1);
            mRowStart[y] = Math.Min(mRowStart[y], first);
            mRowEnd[y] = Math.Max(mRowEnd[y], last + 1);
            for (int x = first; x <= last; x++)
            {
                float distanceX = x + mWobble[y] - centreX;
                float distanceY = y + mWobble[x] - centreY;
                float distance = (distanceX * distanceX + distanceY * distanceY) / (reach * reach);
                if (distance < 1)
                {
                    density[y * Size + x] += (1 - distance) * (1 - distance);
                }
            }
        }

        private void DrawBodyRow(int y)
        {
            Vector3 body = ToVector(mLook.Body);
            Vector3 membrane = ToVector(mLook.Membrane);
            for (int i = y * Size + mRowStart[y]; i < y * Size + mRowEnd[y]; i++)
            {
                float density = mDensity[i];
                float ghost = mGhostDensity[i];
                if ((density <= 0 && ghost <= Threshold) || mBrightness[i] <= 0)
                {
                    continue;
                }

                Vector3 colour = mBackground[i];
                if (density >= Threshold)
                {
                    int entry = Math.Min(TableSize - 1, (int)(density * TableSteps));
                    float depth = Math.Min(1, (density - Threshold) / 1.2f);
                    colour = Vector3.Lerp(colour, body, mLook.BodyOpacity * (0.55f + 0.45f * depth));
                    if (mSpeckled[i])
                    {
                        colour = Vector3.Lerp(colour, membrane, 0.22f);
                    }
                    colour = Vector3.Lerp(colour, membrane, mMembraneTable[entry]);
                    colour = Vector3.Lerp(colour, new Vector3(255), mShineTable[entry] * GetLight(i));
                }
                else
                {
                    if (ghost > Threshold)
                    {
                        colour = Vector3.Lerp(colour, membrane, mGhostTable[Math.Min(TableSize - 1, (int)(ghost * TableSteps))]);
                    }
                    if (mLook.Glows)
                    {
                        colour = Vector3.Lerp(colour, body, 0.25f * density / Threshold);
                    }
                }
                mPixels[i] = ToPixel(colour * mBrightness[i]);
            }
        }

        /// <summary>
        /// How much a surface faces the light, which shines from the top left. 0 is not at all, 1 is directly.
        /// </summary>
        private float GetLight(int i)
        {
            float slopeX = mDensity[i + 1] - mDensity[i - 1];
            float slopeY = mDensity[i + Size] - mDensity[i - Size];
            float length = MathF.Sqrt(slopeX * slopeX + slopeY * slopeY) + 0.000001f;
            return Math.Clamp((slopeX * 0.6f + slopeY * 0.8f) / length, 0, 1);
        }

        private void DrawNucleus(int cell, float size, int generations)
        {
            float scale = mCellSize * size;
            float radius = scale * (0.17f + 0.11f * Math.Min(1, generations / (float)GrowGenerations));
            float centreX = GetCentre(cell % mCellByCell) + (GetNoise(cell, 3) - 0.5f) * scale * 0.34f;
            float centreY = GetCentre(cell / mCellByCell) + (GetNoise(cell, 7) - 0.5f) * scale * 0.34f;
            Vector3 nucleus = ToVector(mLook.Nucleus);

            for (int y = Math.Max(0, (int)(centreY - radius - 1)); y <= Math.Min(Size - 1, centreY + radius + 1); y++)
            {
                for (int x = Math.Max(0, (int)(centreX - radius - 1)); x <= Math.Min(Size - 1, centreX + radius + 1); x++)
                {
                    int i = y * Size + x;
                    float cover = GetCover(x - centreX, y - centreY, radius) * 0.78f;
                    if (cover > 0 && mBrightness[i] > 0)
                    {
                        float shine = GetCover(x - centreX + radius * 0.2f, y - centreY + radius * 0.2f, radius * 0.4f) * 0.45f;
                        Vector3 colour = Vector3.Lerp(FromPixel(mPixels[i]), nucleus * mBrightness[i], cover);
                        mPixels[i] = ToPixel(Vector3.Lerp(colour, new Vector3(255 * mBrightness[i]), shine));
                    }
                }
            }
        }

        /// <summary>
        /// How much of a pixel is covered by a disc, from 0 to 1, for smooth edges.
        /// </summary>
        private static float GetCover(float x, float y, float radius)
        {
            return Math.Clamp(radius - MathF.Sqrt(x * x + y * y) + 0.5f, 0, 1);
        }

        private float GetCentre(int cell)
        {
            return Size / 2f + (cell - (mCellByCell - 1) / 2f) * mCellSize;
        }

        private void CreateTables()
        {
            for (int i = 0; i < TableSize; i++)
            {
                double depth = (double)i / TableSteps - Threshold;
                mMembraneTable[i] = (float)(0.85 * Math.Exp(-Math.Max(0, depth) / 0.13));
                mShineTable[i] = (float)(mLook.Shine * Math.Exp(-Math.Pow((depth - 0.32) / 0.16, 2)));
                mGhostTable[i] = (float)(0.1 + 0.22 * Math.Exp(-depth * depth / 0.012));
            }
            for (int i = 0; i < Size; i++)
            {
                mWobble[i] = 0.1f * mCellSize * MathF.Sin(i / mCellSize * 1.8f);
            }
        }

        private void CreateBackgroundRow(int y)
        {
            for (int x = 0; x < Size; x++)
            {
                int i = y * Size + x;
                float distanceX = x - Size / 2f;
                float distanceY = y - Size / 2f;
                float distance = MathF.Sqrt(distanceX * distanceX + distanceY * distanceY);
                float shadow = Math.Clamp(1 - (LensRadius - distance) / (Size * 0.024f), 0, 1);
                bool isInLens = distance < LensRadius && x > 0 && y > 0 && x < Size - 1 && y < Size - 1;

                mBackground[i] = Vector3.Lerp(ToVector(mLook.Centre), ToVector(mLook.Edge), MathF.Pow(Math.Min(1, distance / LensRadius), 3));
                mBackground[i] += ToVector(mLook.FromBelow) * MathF.Pow(Math.Clamp((distanceY / LensRadius + 0.3f) / 1.3f, 0, 1), 2);
                if (IsOnGridLine(distanceX, distanceY))
                {
                    mBackground[i] += new Vector3(mLook.GridLines);
                }
                mBrightness[i] = isInLens ? 1 - 0.45f * shadow : 0;
                mSpeckled[i] = IsSpeckled(x, y);

                float rim = Math.Clamp(distance - LensRadius + 0.5f, 0, 1);
                float opacity = Math.Clamp(Size / 2f - distance, 0, 1);
                Vector3 colour = Vector3.Lerp(mBackground[i] * (1 - 0.45f * shadow), GetRimColour(distanceX, distanceY, distance), rim);
                mBackgroundPixels[i] = ToPixel(colour * opacity, opacity);
            }
        }

        /// <summary>
        /// Scatter small round specks, by putting one in some of the squares of a fine grid.
        /// </summary>
        private bool IsSpeckled(int x, int y)
        {
            float speckX = x / (mCellSize * 0.13f);
            float speckY = y / (mCellSize * 0.13f);
            float fromCentreX = speckX - MathF.Floor(speckX) - 0.5f;
            float fromCentreY = speckY - MathF.Floor(speckY) - 0.5f;
            bool isInSpeck = fromCentreX * fromCentreX + fromCentreY * fromCentreY < 0.25f;
            return isInSpeck && GetNoise((int)speckX, (int)speckY) > 0.86f;
        }

        private bool IsOnGridLine(float distanceX, float distanceY)
        {
            float boardX = distanceX / mCellSize + mCellByCell / 2f;
            float boardY = distanceY / mCellSize + mCellByCell / 2f;
            bool isOnBoard = Math.Min(boardX, boardY) > -0.05f && Math.Max(boardX, boardY) < mCellByCell + 0.05f;
            float nearest = Math.Min(Math.Abs(boardX - MathF.Round(boardX)), Math.Abs(boardY - MathF.Round(boardY)));
            return isOnBoard && nearest * mCellSize < 0.75f;
        }

        private static Vector3 GetRimColour(float distanceX, float distanceY, float distance)
        {
            float angle = MathF.Atan2(distanceY, distanceX);
            float across = (distance - LensRadius) / (Size / 2f - LensRadius);
            float grey = 46 + 34 * MathF.Cos(angle * 2 + 1.2f) + 26 * MathF.Cos(across * MathF.PI);
            return new Vector3(grey, grey, grey + 10);
        }

        /// <summary>
        /// A random looking number from 0 to 1, that is always the same for the same place.
        /// </summary>
        private static float GetNoise(int a, int b)
        {
            unchecked
            {
                uint hash = (uint)(a * 374761393 + b * 668265263);
                hash = (hash ^ (hash >> 13)) * 1274126177;
                return ((hash ^ (hash >> 16)) & 0xffff) / 65535f;
            }
        }

        private static Vector3 ToVector(Color colour)
        {
            return new Vector3(colour.R, colour.G, colour.B);
        }

        private static Vector3 FromPixel(int pixel)
        {
            return new Vector3((pixel >> 16) & 255, (pixel >> 8) & 255, pixel & 255);
        }

        private static int ToPixel(Vector3 colour, float opacity = 1)
        {
            Vector3 limited = Vector3.Clamp(colour, Vector3.Zero, new Vector3(255 * opacity));
            return ((int)(255 * opacity) << 24) | ((int)limited.X << 16) | ((int)limited.Y << 8) | (int)limited.Z;
        }
    }
}
