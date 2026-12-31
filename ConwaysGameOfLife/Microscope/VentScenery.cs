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
    /// Paints the sea floor around a hydrothermal vent: rough chimneys, and tube worms with feathery plumes.
    /// The rock is a real three dimensional shape. For each pixel, a ray is followed from our eye until it hits something,
    /// then the light reaching that point is worked out. This takes a while, so it is only done once.
    /// One unit is 50 of WPF's units. X is from the left, Y is up from the sea floor, and Z is away from us.
    /// </summary>
    public class VentScenery
    {
        public const int PixelsEach = 2;                //For each of WPF's units, to keep it sharp on a high resolution screen.
        public const float UnitSize = 50;
        private const float PixelsPerUnit = UnitSize * PixelsEach;
        private const float Furthest = 7;
        private const int MostSteps = 110;              //Along each ray.
        private const int Hairs = 260;                  //In each plume.

        private static readonly Vector3 TowardsLight = Vector3.Normalize(new Vector3(-0.45f, 0.75f, -0.6f)); //Cool light from the top left.
        private static readonly Quaternion sTurn = Quaternion.CreateFromYawPitchRoll(0.7f, 0.5f, 0.6f); //Noise lies on a grid, which would show in the rock if it were not tilted.
        private static readonly Vector3 CoolLight = new Vector3(0.59f, 0.78f, 0.95f);
        private static readonly Vector3 WarmLight = new Vector3(1.15f, 0.41f, 0.115f);

        /// <summary>
        /// A stack of rock, built up by the minerals in the hot water.
        /// </summary>
        public record Chimney(float X, float Z, float Height, float FootRadius, float TopRadius, float Lean)
        {
            public bool IsSmoking => Z < 5; //Not the distant ones.
            public float MouthX => X + Lean;
        }

        private record Worm(Vector3 Foot, Vector3 Bend, Vector3 Top);
        private enum Material { None, Rock, Tube };

        public IReadOnlyList<Chimney> Chimneys { get; }
        private readonly List<Worm> mWorms = new List<Worm>();
        private readonly List<Vector3> mHeat = new List<Vector3>(); //Places on the sea floor that glow.
        private readonly int mWidth;
        private readonly int mHeight;
        private readonly Vector2 mLensCentre;   //In pixels.
        private readonly float mLensRadius;
        private readonly ParallelOptions mOptions = new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) }; //Leave room for the game.

        /// <param name="width">In WPF's units, as are the rest</param>
        public VentScenery(double width, double height, double lensX, double lensY, double lensRadius)
        {
            mWidth = (int)(width * PixelsEach);
            mHeight = (int)(height * PixelsEach);
            mLensCentre = new Vector2((float)lensX, (float)lensY) * PixelsEach;
            mLensRadius = (float)lensRadius * PixelsEach;

            float left = (float)(lensX - lensRadius) / UnitSize; //Everything stands in the corners below the lens.
            float right = (float)width / UnitSize;
            Chimneys = new[]
            {
                new Chimney(left + 0.43f, 3.2f, 2.05f, 0.42f, 0.13f, 0.10f),
                new Chimney(left + 0.10f, 3.6f, 1.35f, 0.36f, 0.12f, -0.10f),
                new Chimney(left + 0.88f, 3.0f, 1.25f, 0.30f, 0.10f, 0.10f),
                new Chimney(right - 0.63f, 3.2f, 2.65f, 0.50f, 0.15f, 0.08f),
                new Chimney(right - 1.23f, 2.9f, 1.45f, 0.36f, 0.12f, -0.12f),
                new Chimney(right - 0.08f, 3.5f, 1.90f, 0.45f, 0.14f, 0.05f),
                new Chimney(0.6f, 5.2f, 1.50f, 0.60f, 0.20f, 0.10f),
                new Chimney(1.6f, 5.6f, 1.00f, 0.50f, 0.20f, -0.10f)
            };
            mHeat.AddRange(new[]
            {
                new Vector3(left + 1.48f, 0.35f, 1.2f), new Vector3(right - 2.08f, 0.35f, 1.1f),
                new Vector3(left - 0.12f, 0.10f, 2.0f), new Vector3(right - 0.28f, 0.20f, 1.8f)
            });

            Random random = new Random(4);
            AddWorms(random, left + 1.03f, 2.2f);
            AddWorms(random, right - 1.73f, 2.1f);
        }

        private void AddWorms(Random random, float x, float z)
        {
            for (int i = 0; i < 17; i++)
            {
                Vector3 foot = new Vector3(x + (random.NextSingle() - 0.5f) * 0.85f, 0.05f, z + (random.NextSingle() - 0.5f) * 0.7f);
                float height = 0.30f + 0.65f * random.NextSingle();
                Vector3 bend = foot + new Vector3((random.NextSingle() - 0.5f) * 0.32f, height * 0.6f, 0);
                Vector3 top = bend + new Vector3((foot.X - x) * 0.4f + (random.NextSingle() - 0.5f) * 0.16f, height * 0.5f, -0.08f);
                mWorms.Add(new Worm(foot, bend, top));
            }
            mWorms.Sort((a, b) => b.Top.Z.CompareTo(a.Top.Z)); //Furthest first, so that nearer plumes are painted over them.
        }

        /// <returns>Pixels in Pbgra32 format, row by row</returns>
        public int[] Paint(out int width, out int height)
        {
            Vector3[] light = new Vector3[mWidth * mHeight];
            float[] depth = new float[mWidth * mHeight];
            Parallel.For(0, mHeight, mOptions, y =>
            {
                for (int x = 0; x < mWidth; x++)
                {
                    if (!IsHidden(x, y))
                    {
                        light[y * mWidth + x] = GetLight(x, y, out depth[y * mWidth + x]);
                    }
                }
            });
            foreach (Worm worm in mWorms)
            {
                PaintPlume(light, depth, worm);
            }

            int[] pixels = new int[mWidth * mHeight];
            Parallel.For(0, mHeight, mOptions, y =>
            {
                for (int x = 0; x < mWidth; x++)
                {
                    float fromLens = Vector2.Distance(new Vector2(x, y), mLensCentre) - mLensRadius;
                    float shadow = 1 - 0.55f * MathF.Exp(-Math.Max(0, fromLens) * 0.07f); //Cast by the microscope.
                    pixels[y * mWidth + x] = Camera.ToPixel(light[y * mWidth + x] * shadow, Camera.GetGrain(x, y));
                }
            });
            width = mWidth;
            height = mHeight;
            return pixels;
        }

        /// <summary>
        /// Behind the lens, so there is no need to paint it.
        /// </summary>
        private bool IsHidden(int x, int y)
        {
            return Vector2.Distance(new Vector2(x, y), mLensCentre) < mLensRadius - 6;
        }

        private Vector3 GetLight(int x, int y, out float depth)
        {
            float worldX = x / PixelsPerUnit;
            float worldY = (mHeight - y) / PixelsPerUnit;
            Vector3 water = GetWaterLight(worldX, worldY);
            depth = Furthest;
            if (worldY > 3)
            {
                return water; //Above everything.
            }

            float z = 0.6f;
            Material material = Material.None;
            for (int step = 0; step < MostSteps && z < Furthest; step++)
            {
                Vector3 place = new Vector3(worldX, worldY, z);
                float toRock = GetRockDistance(place, 3);
                float toTube = GetTubeDistance(place, out _);
                float nearest = Math.Min(toRock, toTube);
                if (nearest < 0.004f)
                {
                    material = toTube < toRock ? Material.Tube : Material.Rock;
                    break;
                }
                z += Math.Max(nearest, 0.006f);
            }
            if (material == Material.None)
            {
                return water;
            }

            depth = z;
            Vector3 light = GetSurfaceLight(new Vector3(worldX, worldY, z), material);
            float murk = 1 - MathF.Exp(-Math.Max(0, z - 1.4f) * 0.26f); //Things further away fade into the water.
            return Vector3.Lerp(light, water * 1.1f, murk);
        }

        /// <summary>
        /// Nearly black above, with a dull glow over the sea floor.
        /// </summary>
        private Vector3 GetWaterLight(float x, float y)
        {
            float cloud = Noise.GetCloudy(x * 0.55f, y * 0.5f, 2, 4);
            Vector3 light = Vector3.Lerp(new Vector3(0.005f, 0.011f, 0.019f), new Vector3(0.020f, 0.011f, 0.010f), Noise.Step(5.5f, 0.2f, y)) * (0.55f + 1.1f * cloud);
            light += new Vector3(0.17f, 0.052f, 0.013f) * MathF.Exp(-y * 1.25f) * (0.15f + 1.3f * cloud);
            foreach (Chimney chimney in Chimneys)
            {
                if (chimney.IsSmoking)
                {
                    float acrossX = x - chimney.MouthX;
                    float acrossY = y - chimney.Height;
                    light += new Vector3(0.06f, 0.023f, 0.0054f) * MathF.Exp(-(acrossX * acrossX + acrossY * acrossY) * 28);
                }
            }
            return light;
        }

        /// <summary>
        /// Roughly how far a place is from the nearest rock. Negative is inside it.
        /// </summary>
        /// <param name="detail">Layers of roughness</param>
        private float GetRockDistance(Vector3 place, int detail)
        {
            float distance = place.Y - 0.16f * (place.Z - 1.3f) - 0.34f * Noise.GetSmooth(place.X * 0.8f, 0, place.Z * 0.8f); //The sea floor, sloping down towards us.
            foreach (Chimney chimney in Chimneys)
            {
                if (Math.Abs(place.X - chimney.X) > 1.6f)
                {
                    continue;
                }
                float up = Math.Clamp(place.Y / chimney.Height, 0, 1);
                float x = chimney.X + chimney.Lean * up + 0.16f * (Noise.GetSmooth(place.Y * 2.1f, chimney.X * 7, 1) - 0.5f);
                float bulge = 1 + 0.28f * MathF.Sin(place.Y * 9 + chimney.X * 5) * Noise.GetSmooth(place.Y * 3, chimney.X, 4);
                float radius = Noise.Mix(chimney.FootRadius, chimney.TopRadius, MathF.Pow(up, 0.75f)) * bulge;
                float fromMiddle = new Vector2(place.X - x, place.Z - chimney.Z).Length() - radius;
                distance = Blend(distance, Math.Max(fromMiddle, place.Y - chimney.Height), 0.16f);
            }
            if (distance > 0.3f)
            {
                distance -= 0.15f; //Too far away for the roughness to matter.
            }
            else
            {
                Vector3 turned = Vector3.Transform(place, sTurn);
                distance -= 0.22f * (Noise.GetCloudy(turned.X * 4.6f, turned.Y * 4.6f, turned.Z * 4.6f, detail) - 0.45f);
                turned = Vector3.Transform(turned, sTurn);
                float knobs = Noise.GetSmooth(turned.X * 12, turned.Y * 12, turned.Z * 12);
                distance -= 0.06f * knobs * knobs;
            }
            return distance * 0.62f; //Smaller steps, as roughness makes this only a rough guess.
        }

        /// <summary>
        /// The smaller of two distances, but joined by a smooth curve instead of a sharp crease.
        /// </summary>
        private static float Blend(float a, float b, float width)
        {
            float mix = Math.Clamp(0.5f + 0.5f * (b - a) / width, 0, 1);
            return Noise.Mix(b, a, mix) - width * mix * (1 - mix);
        }

        /// <param name="along">How far up the nearest worm, from 0 to 1</param>
        private float GetTubeDistance(Vector3 place, out float along)
        {
            float nearest = Furthest;
            along = 0;
            foreach (Worm worm in mWorms)
            {
                float toBend = Vector3.Distance(place, worm.Bend);
                if (toBend > 0.9f)
                {
                    nearest = Math.Min(nearest, toBend - 0.6f); //Too far away to need the exact distance.
                    continue;
                }
                float lower = GetDistanceToLine(place, worm.Foot, worm.Bend, out float alongLower);
                float upper = GetDistanceToLine(place, worm.Bend, worm.Top, out float alongUpper);
                float up = (lower < upper ? alongLower : 1 + alongUpper) / 2;
                float distance = Blend(lower, upper, 0.03f) - 0.027f - 0.0018f * MathF.Sin(up * 70 + 3 * MathF.Sin(up * 9)); //Ribbed.
                if (distance < nearest)
                {
                    nearest = distance;
                    along = up;
                }
            }
            return nearest;
        }

        private static float GetDistanceToLine(Vector3 place, Vector3 from, Vector3 to, out float along)
        {
            Vector3 line = to - from;
            along = Math.Clamp(Vector3.Dot(place - from, line) / line.LengthSquared(), 0, 1);
            return Vector3.Distance(place, from + line * along);
        }

        private Vector3 GetSurfaceLight(Vector3 place, Material material)
        {
            float along = 0;
            Func<Vector3, float> getDistance = material == Material.Rock
                ? p => GetRockDistance(p, 5)
                : p => GetTubeDistance(p, out along);
            float here = getDistance(place);
            float reach = material == Material.Rock ? 0.008f : 0.005f;
            Vector3 facing = Vector3.Normalize(new Vector3(
                getDistance(place + new Vector3(reach, 0, 0)) - here,
                getDistance(place + new Vector3(0, reach, 0)) - here,
                getDistance(place + new Vector3(0, 0, reach)) - here) + new Vector3(0.000001f, 0, 0));

            float open = 1; //Darker in cracks and corners, where less light can get in.
            for (int i = 1; i < 5; i++)
            {
                float outwards = 0.05f * i * i;
                Vector3 further = place + facing * outwards;
                open -= (outwards - Math.Min(GetRockDistance(further, 2), GetTubeDistance(further, out _))) * 0.55f / i;
            }
            open = Math.Clamp(open, 0.06f, 1);

            float lit = 1; //0 is in shadow.
            for (float distance = 0.06f; distance < 1.6f; distance += 0.12f)
            {
                lit = Math.Min(lit, Math.Clamp(0.3f + 9 * GetRockDistance(place + TowardsLight * distance, 2) / distance, 0, 1));
            }

            here = getDistance(place); //So that along is for this place again.
            Vector3 colour = material == Material.Rock ? GetRockColour(place, facing, out float gloss) : GetTubeColour(place, along, out gloss);
            Vector3 light = CoolLight * Math.Clamp(Vector3.Dot(facing, TowardsLight), 0, 1) * lit + GetHeat(place, facing) + new Vector3(0.03f, 0.045f, 0.06f);
            Vector3 halfway = Vector3.Normalize(TowardsLight - Vector3.UnitZ);
            float shine = MathF.Pow(Math.Clamp(Vector3.Dot(facing, halfway), 0, 1), 28) * gloss * lit;
            return colour * light * open + new Vector3(0.4f, 0.45f, 0.5f) * shine;
        }

        private Vector3 GetHeat(Vector3 place, Vector3 facing)
        {
            Vector3 light = Vector3.Zero;
            foreach (Vector3 heat in mHeat)
            {
                Vector3 towards = heat - place;
                float squared = towards.LengthSquared();
                light += WarmLight * Math.Clamp(0.25f + 0.75f * Vector3.Dot(facing, towards / MathF.Sqrt(squared)), 0, 1) / (1 + 2.2f * squared);
            }
            foreach (Chimney chimney in Chimneys)
            {
                if (chimney.IsSmoking)
                {
                    Vector3 towards = new Vector3(chimney.MouthX, chimney.Height + 0.12f, chimney.Z - 0.1f) - place;
                    float squared = towards.LengthSquared();
                    light += WarmLight * 0.06f * Math.Clamp(0.3f + 0.7f * Vector3.Dot(facing, towards / MathF.Sqrt(squared)), 0, 1) / (0.03f + squared);
                }
            }
            return light;
        }

        /// <summary>
        /// Dark rock, stained with rust, with pale crusts of minerals on top.
        /// </summary>
        private static Vector3 GetRockColour(Vector3 place, Vector3 facing, out float gloss)
        {
            float stain = Noise.GetCloudy(place.X * 2.3f, place.Y * 2.3f, place.Z * 2.3f, 4);
            float crust = Noise.GetCloudy(place.X * 9 + 5, place.Y * 9 + 5, place.Z * 9 + 5, 3);
            Vector3 colour = Vector3.Lerp(new Vector3(0.10f, 0.085f, 0.08f), new Vector3(0.34f, 0.17f, 0.075f), Noise.Step(0.42f, 0.62f, stain));
            colour = Vector3.Lerp(colour, new Vector3(0.62f, 0.52f, 0.36f), Noise.Step(0.52f, 0.72f, crust) * 0.55f * Noise.Step(0, 0.6f, facing.Y + 0.35f));
            gloss = 0.12f + 0.3f * crust;
            return colour * (0.55f + 0.9f * Noise.GetSmooth(place.X * 31, place.Y * 31, place.Z * 31));
        }

        private static Vector3 GetTubeColour(Vector3 place, float along, out float gloss)
        {
            gloss = 0.25f;
            return Vector3.Lerp(new Vector3(0.20f, 0.16f, 0.12f), new Vector3(0.50f, 0.45f, 0.37f), along)
                * (0.6f + 0.6f * Noise.GetSmooth(place.X * 40, place.Y * 16, place.Z * 40));
        }

        /// <summary>
        /// A feather of fine red hairs, fanning out from a pale stem at the top of a tube.
        /// </summary>
        private void PaintPlume(Vector3[] light, float[] depth, Worm worm)
        {
            Random random = new Random((int)(worm.Top.X * 1000));
            Vector2 top = new Vector2(worm.Top.X * PixelsPerUnit, mHeight - worm.Top.Y * PixelsPerUnit);
            Vector2 bend = new Vector2(worm.Bend.X * PixelsPerUnit, mHeight - worm.Bend.Y * PixelsPerUnit);
            Vector2 up = Vector2.Normalize(top - bend);
            Vector2 across = new Vector2(-up.Y, up.X);
            float size = 24 + 14 * random.NextSingle();
            float curl = (random.NextSingle() - 0.5f) * 1.1f;
            float tone = 0.55f + 0.45f * random.NextSingle();
            float distance = worm.Top.Z;
            float murk = MathF.Exp(-Math.Max(0, distance - 1.4f) * 0.26f);
            Vector3 GetStem(float along) => new Vector3(top + up * size * along + across * curl * size * along * along, 0);

            for (int i = 0; i < Hairs; i++)
            {
                float from = i / (float)Hairs; //Lowest first, so that the tip lies on top.
                float side = (i % 2 == 0 ? 1 : -1) * (0.25f + 0.75f * random.NextSingle());
                float length = size * (0.10f + 0.36f * MathF.Sin(MathF.PI * (0.12f + 0.80f * from))) * (0.45f + 0.8f * random.NextSingle());
                Vector3 root = GetStem(from * 0.86f);
                float bright = 0.45f + 0.75f * random.NextSingle();
                int steps = (int)(length * 1.4f) + 1;
                for (int step = 0; step <= steps; step++)
                {
                    float outwards = step / (float)steps;
                    float spread = side * (0.95f * outwards - 0.28f * outwards * outwards); //Curving back towards the tip of the plume.
                    Vector2 place = new Vector2(root.X, root.Y) + (across * spread + up * (0.12f * outwards + 0.62f * outwards * outwards)) * length;
                    float cool = Math.Clamp(0.5f - 0.5f * side * across.X, 0, 1) * (0.4f + 0.6f * from);
                    Vector3 colour = Vector3.Lerp(new Vector3(0.085f, 0.004f, 0.005f), new Vector3(0.36f, 0.040f, 0.030f), outwards * bright);
                    colour += new Vector3(0.10f, 0.045f, 0.05f) * cool * outwards * bright;
                    colour *= (0.4f + 0.75f * from) * tone;
                    PaintDot(light, depth, place, distance, colour * murk, 0.62f * (1 - 0.75f * outwards));
                }
            }
            for (float along = 0; along < 0.55f; along += 0.02f)
            {
                Vector3 stem = GetStem(along);
                PaintDot(light, depth, new Vector2(stem.X, stem.Y), distance, new Vector3(0.36f, 0.13f, 0.10f) * murk, 0.5f * (1 - along / 0.55f));
            }
        }

        /// <summary>
        /// Paint a soft dot, about a pixel across, unless there is something in front of it.
        /// </summary>
        private void PaintDot(Vector3[] light, float[] depth, Vector2 place, float distance, Vector3 colour, float opacity)
        {
            int left = (int)MathF.Floor(place.X - 0.5f);
            int top = (int)MathF.Floor(place.Y - 0.5f);
            for (int y = top; y <= top + 1; y++)
            {
                for (int x = left; x <= left + 1; x++)
                {
                    if (x < 0 || y < 0 || x >= mWidth || y >= mHeight || IsHidden(x, y) || depth[y * mWidth + x] < distance - 0.12f)
                    {
                        continue;
                    }
                    float cover = (1 - Math.Abs(place.X - 0.5f - x)) * (1 - Math.Abs(place.Y - 0.5f - y));
                    light[y * mWidth + x] = Vector3.Lerp(light[y * mWidth + x], colour, Math.Clamp(cover * opacity, 0, 1));
                }
            }
        }
    }
}
