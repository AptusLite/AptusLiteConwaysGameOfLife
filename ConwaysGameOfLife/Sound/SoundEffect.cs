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
using System.Runtime.InteropServices;
using System.Threading;

namespace ConwaysGameOfLife.Sound
{
    /// <summary>
    /// Plays short sounds, mixed together, on top of anything else that is playing.
    /// SoundPlayer cannot do this, as it stops one sound to play another. This uses the sound functions built into Windows.
    /// </summary>
    public static class SoundEffect
    {
        public const int SampleRate = 44100;
        public const int Channels = 2;

        private const int BytesPerSample = 2;
        private const int BufferLength = 1024;      //Samples for each speaker, lasting about 23 milliseconds.
        private const int BufferCount = 4;          //One plays while the others wait, so there are no gaps.
        private const int QuietBuffers = 40;        //Stop after about a second with nothing to play.
        private const int MostVoices = 96;
        private const int DefaultDevice = -1;
        private const int SignalWhenDone = 0x50000; //Ask Windows to set an event each time a buffer has been played.
        private const int Done = 1;                 //Set in Flags by Windows, once a buffer has been played.

        /// <summary>
        /// One sound being played.
        /// </summary>
        private class Voice
        {
            public double[] Samples;
            public double LeftVolume;
            public double RightVolume;
            public int Position; //Less than 0 while waiting to start.
        }

        private static readonly List<Voice> s_voices = new List<Voice>(); //Also the lock for everything below.
        private static long s_mixed = 0;    //Samples for each speaker, since the game opened.
        private static bool s_isRunning = false;
        private static bool s_isStopping = false;

        [StructLayout(LayoutKind.Sequential)]
        private struct Format
        {
            public short Tag;
            public short Channels;
            public int SamplesPerSecond;
            public int BytesPerSecond;
            public short BlockSize;
            public short BitsPerSample;
            public short ExtraSize;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Header
        {
            public IntPtr Data;
            public int Length;
            public int Recorded;
            public IntPtr User;
            public int Flags;
            public int Loops;
            public IntPtr Next;
            public IntPtr Reserved;
        }

        [DllImport("winmm.dll")]
        private static extern int waveOutOpen(out IntPtr device, int deviceId, ref Format format, IntPtr callback, IntPtr instance, int flags);
        [DllImport("winmm.dll")]
        private static extern int waveOutPrepareHeader(IntPtr device, IntPtr header, int size);
        [DllImport("winmm.dll")]
        private static extern int waveOutWrite(IntPtr device, IntPtr header, int size);
        [DllImport("winmm.dll")]
        private static extern int waveOutReset(IntPtr device);
        [DllImport("winmm.dll")]
        private static extern int waveOutUnprepareHeader(IntPtr device, IntPtr header, int size);
        [DllImport("winmm.dll")]
        private static extern int waveOutClose(IntPtr device);

        /// <summary>
        /// Seconds of sound mixed so far. It only moves on while something is playing.
        /// For a steady rhythm, use this instead of a clock, as sounds are mixed in blocks and not at an even pace.
        /// </summary>
        public static double Time
        {
            get
            {
                lock (s_voices)
                {
                    return (double)s_mixed / SampleRate;
                }
            }
        }

        /// <summary>
        /// Play a sound once, starting at exactly this Time.
        /// </summary>
        public static void PlayAt(double time, double[] samples, double volume, double position)
        {
            lock (s_voices)
            {
                Play(samples, volume, position, Math.Max(0, time - Time));
            }
        }

        /// <summary>
        /// Play a sound once. Returns straight away.
        /// </summary>
        /// <param name="samples">From -1 to 1. Must not be changed afterwards</param>
        /// <param name="position">From 0 on the left to 1 on the right</param>
        /// <param name="delay">Seconds to wait before it starts</param>
        public static void Play(double[] samples, double volume, double position, double delay = 0)
        {
            lock (s_voices)
            {
                if (s_voices.Count >= MostVoices)
                {
                    return; //Too busy for one more to be heard.
                }

                s_voices.Add(new Voice
                {
                    Samples = samples,
                    LeftVolume = volume * Math.Sqrt(1 - position),
                    RightVolume = volume * Math.Sqrt(position),
                    Position = -(int)(delay * SampleRate)
                });
                if (!s_isRunning)
                {
                    s_isRunning = true;
                    new Thread(Run) { IsBackground = true, Priority = ThreadPriority.AboveNormal, Name = "Sound effects" }.Start();
                }
            }
        }

        /// <summary>
        /// Quickly fade out every sound effect that is playing.
        /// </summary>
        public static void StopAll()
        {
            lock (s_voices)
            {
                s_isStopping = true;
            }
        }

        /// <summary>
        /// Keep the buffers filled until there is nothing left to play.
        /// </summary>
        private static void Run()
        {
            Format format = new Format
            {
                Tag = 1, //Uncompressed.
                Channels = Channels,
                SamplesPerSecond = SampleRate,
                BytesPerSecond = SampleRate * Channels * BytesPerSample,
                BlockSize = Channels * BytesPerSample,
                BitsPerSample = BytesPerSample * 8
            };
            using (AutoResetEvent bufferDone = new AutoResetEvent(false))
            {
                IntPtr callback = bufferDone.SafeWaitHandle.DangerousGetHandle();
                if (waveOutOpen(out IntPtr device, DefaultDevice, ref format, callback, IntPtr.Zero, SignalWhenDone) != 0)
                {
                    Finish(); //Nothing to play it on, such as a PC with no speakers.
                    return;
                }

                int headerSize = Marshal.SizeOf<Header>();
                int dataSize = BufferLength * Channels * BytesPerSample;
                IntPtr[] headers = new IntPtr[BufferCount];
                for (int i = 0; i < BufferCount; i++)
                {
                    headers[i] = Marshal.AllocHGlobal(headerSize + dataSize);
                    Marshal.StructureToPtr(new Header { Data = headers[i] + headerSize, Length = dataSize }, headers[i], false);
                    waveOutPrepareHeader(device, headers[i], headerSize);
                }

                FillBuffers(device, headers, headerSize, bufferDone);

                waveOutReset(device);
                foreach (IntPtr header in headers)
                {
                    waveOutUnprepareHeader(device, header, headerSize);
                    Marshal.FreeHGlobal(header);
                }
                waveOutClose(device);
            }
        }

        private static void FillBuffers(IntPtr device, IntPtr[] headers, int headerSize, AutoResetEvent bufferDone)
        {
            short[] mixed = new short[BufferLength * Channels];
            int flags = (int)Marshal.OffsetOf<Header>(nameof(Header.Flags));
            int quiet = 0;
            for (int i = 0; ; i++)
            {
                IntPtr header = headers[i % BufferCount];
                while (i >= BufferCount && (Marshal.ReadInt32(header, flags) & Done) == 0)
                {
                    if (!bufferDone.WaitOne(1000))
                    {
                        Finish(); //The speakers have gone, such as headphones being unplugged.
                        return;
                    }
                }

                quiet = Mix(mixed) ? 0 : quiet + 1;
                if (quiet > QuietBuffers && FinishIfQuiet())
                {
                    return;
                }
                Marshal.Copy(mixed, 0, header + headerSize, mixed.Length);
                if (waveOutWrite(device, header, headerSize) != 0)
                {
                    Finish();
                    return;
                }
            }
        }

        private static void Finish()
        {
            lock (s_voices)
            {
                s_voices.Clear();
                s_isStopping = false;
                s_isRunning = false;
            }
        }

        private static bool FinishIfQuiet()
        {
            lock (s_voices)
            {
                s_isRunning = s_voices.Count > 0; //One may have been added a moment ago.
                return !s_isRunning;
            }
        }

        /// <summary>
        /// Add together the next part of every sound.
        /// </summary>
        /// <returns>False if there was nothing to play</returns>
        private static bool Mix(short[] mixed)
        {
            double[] totals = new double[mixed.Length];
            bool isStopping;
            bool isAnything;
            lock (s_voices)
            {
                isAnything = s_voices.Count > 0;
                s_mixed += BufferLength;
                foreach (Voice voice in s_voices)
                {
                    for (int i = Math.Max(0, -voice.Position); i < BufferLength && voice.Position + i < voice.Samples.Length; i++)
                    {
                        double sample = voice.Samples[voice.Position + i];
                        totals[i * 2] += sample * voice.LeftVolume;
                        totals[i * 2 + 1] += sample * voice.RightVolume;
                    }
                    voice.Position += BufferLength;
                }
                isStopping = s_isStopping;
                s_isStopping = false;
                s_voices.RemoveAll(v => isStopping || v.Position >= v.Samples.Length);
            }

            for (int i = 0; i < totals.Length; i++)
            {
                double fade = isStopping ? 1 - (double)i / totals.Length : 1;
                mixed[i] = (short)(Math.Tanh(totals[i] * fade) * short.MaxValue); //Tanh rounds off anything too loud, instead of distorting.
            }
            return isAnything;
        }
    }
}
