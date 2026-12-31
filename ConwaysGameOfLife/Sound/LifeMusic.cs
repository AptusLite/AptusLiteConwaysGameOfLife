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
using System.Windows;

namespace ConwaysGameOfLife.Sound
{
    /// <summary>
    /// Plays the board like a music box. Each birth plucks a note: the higher up the board, the higher the note,
    /// and it is heard from where the cell is, left or right. Each generation is a beat.
    /// </summary>
    public static class LifeMusic
    {
        private const double LowestNote = 130.81;       //Cycles per second. This is C, an octave below the middle of a piano.
        private const int NoteCount = 16;               //From the bottom of the board to the top. Five for each octave.
        private const int MostNotesAtOnce = 5;
        private const double FastestBeat = 8;           //Beats per second. Above this speed, some generations are not played.
        private const double Volume = 0.2;
        private const double LongestNote = 1.8;         //Seconds. Higher notes are shorter.
        private const double Lookahead = 0.05;          //Seconds each beat is held back, so that one arriving a little late can still be on time.

        private static readonly int[] s_scale = { 0, 2, 4, 7, 9 }; //Semitones above C. These five go well together in any order.
        private static readonly double[][] s_notes = Enumerable.Range(0, NoteCount).Select(CreateNote).ToArray();

        private static double s_nextBeat = 0;           //Compare with SoundEffect.Time.

        /// <param name="births">Where each cell was born. 0,0 is the top left of the board, and 1,1 is the bottom right</param>
        /// <param name="speed">Generations per second</param>
        public static void Play(IReadOnlyList<Point> births, int generation, int speed)
        {
            int generationsPerBeat = (int)Math.Ceiling(speed / FastestBeat);
            if (generation % generationsPerBeat != 0)
            {
                return;
            }

            double time = GetBeatTime((double)generationsPerBeat / speed);
            var candidates = births
                .GroupBy(p => Math.Clamp((int)((1 - p.Y) * NoteCount), 0, NoteCount - 1))
                .OrderByDescending(n => n.Count())      //The same births always choose the same notes, so repeating patterns repeat their tune.
                .ThenByDescending(n => n.Key)
                .ToList();
            var notes = candidates.Take(0).ToList();
            foreach (var note in candidates)
            {
                bool isCrowded = candidates.Count > 2 && notes.Any(n => Math.Abs(n.Key - note.Key) == 1); //Neighbours blur together in a large chord.
                if (!isCrowded && notes.Count < MostNotesAtOnce)
                {
                    notes.Add(note);
                }
            }
            foreach (var note in notes)
            {
                double loudness = Math.Min(1.5, 0.8 + 0.1 * note.Count()) / Math.Sqrt(Math.Max(1, notes.Count / 2.0)); //A chord is not much louder than one note.
                SoundEffect.PlayAt(time, s_notes[note.Key], Volume * loudness, 0.1 + 0.8 * note.Average(p => p.X));
            }
        }

        /// <summary>
        /// Generations arrive a little early or late, which would spoil the rhythm. Move each beat to where it should be.
        /// </summary>
        /// <param name="beatLength">Seconds</param>
        private static double GetBeatTime(double beatLength)
        {
            double expected = SoundEffect.Time + Lookahead;
            s_nextBeat += beatLength;
            double early = s_nextBeat - expected;
            if (Math.Abs(early) > Lookahead)
            {
                s_nextBeat = expected;      //The first beat, or the speed has changed.
            }
            else
            {
                s_nextBeat -= early * 0.05; //Stay in step with the game, but gently.
            }
            return s_nextBeat;
        }

        /// <summary>
        /// A metal strip being plucked, as in a music box or kalimba: a clear note, with higher ones above it that quickly fade.
        /// </summary>
        /// <param name="number">0 is the lowest</param>
        private static double[] CreateNote(int number)
        {
            double octaves = number / s_scale.Length + s_scale[number % s_scale.Length] / 12.0;
            double frequency = LowestNote * Math.Pow(2, octaves);
            double duration = LongestNote * Math.Pow(0.8, octaves);
            double[] samples = new double[(int)(duration * SoundEffect.SampleRate)];
            for (int i = 0; i < samples.Length; i++)
            {
                double time = (double)i / SoundEffect.SampleRate;
                double turn = 2 * Math.PI * frequency * time;
                double fadeIn = Math.Min(1, time / 0.003);
                double fadeOut = Math.Min(1, (duration - time) / 0.05); //No click at the end.
                samples[i] = fadeIn * fadeOut * (
                    Math.Sin(turn) * Math.Exp(-4.5 * time / duration)
                    + 0.22 * Math.Sin(2 * turn) * Math.Exp(-9 * time / duration)
                    + 0.10 * Math.Sin(5.4 * turn) * Math.Exp(-22 * time / duration));
            }
            return samples;
        }
    }
}
