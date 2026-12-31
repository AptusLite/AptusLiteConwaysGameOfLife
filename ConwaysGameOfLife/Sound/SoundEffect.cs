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
using System.Runtime.InteropServices;
using System.Threading;

namespace ConwaysGameOfLife.Sound
{
    /// <summary>
    /// Plays a short sound once, on top of anything else that is playing.
    /// SoundPlayer cannot do this, as it stops one sound to play another. This uses the sound functions built into Windows.
    /// </summary>
    public static class SoundEffect
    {
        public const int SampleRate = 44100;
        public const int Channels = 2;

        private const int BytesPerSample = 2;
        private const int DefaultDevice = -1;
        private const int Finished = 1; //Set in Flags by Windows, once the sound has been played.
        private static volatile int s_stops = 0;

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
        /// Stop every sound effect that is playing.
        /// </summary>
        public static void StopAll()
        {
            Interlocked.Increment(ref s_stops);
        }

        /// <summary>
        /// Play a sound, and return when it ends.
        /// </summary>
        /// <returns>False if there is nothing to play it on, such as a PC with no speakers</returns>
        public static bool Play(short[] samples)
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
            if (waveOutOpen(out IntPtr device, DefaultDevice, ref format, IntPtr.Zero, IntPtr.Zero, 0) != 0)
            {
                return false;
            }

            int size = Marshal.SizeOf<Header>();
            IntPtr header = Marshal.AllocHGlobal(size);
            GCHandle data = GCHandle.Alloc(samples, GCHandleType.Pinned); //Must not move while Windows is reading it.
            try
            {
                Marshal.StructureToPtr(new Header { Data = data.AddrOfPinnedObject(), Length = samples.Length * BytesPerSample }, header, false);
                bool isPlaying = waveOutPrepareHeader(device, header, size) == 0 && waveOutWrite(device, header, size) == 0;
                if (isPlaying)
                {
                    WaitUntilFinished(header);
                }
                return isPlaying;
            }
            finally
            {
                waveOutReset(device);
                waveOutUnprepareHeader(device, header, size);
                waveOutClose(device);
                data.Free();
                Marshal.FreeHGlobal(header);
            }
        }

        private static void WaitUntilFinished(IntPtr header)
        {
            int stops = s_stops;
            int flags = (int)Marshal.OffsetOf<Header>(nameof(Header.Flags));
            while (stops == s_stops && (Marshal.ReadInt32(header, flags) & Finished) == 0)
            {
                Thread.Sleep(20);
            }
        }
    }
}
