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

namespace ConwaysGameOfLife.Notebook
{
    public record Count(Species Species, int Number);
    public record Observation(int Generation, string Text);

    /// <summary>
    /// Everything written on the page at one moment.
    /// </summary>
    /// <param name="Changing">Clumps of cells that are not recognised, or not yet</param>
    public record Page(string Dish, IReadOnlyList<Count> InDish, int Changing, IReadOnlyList<Observation> Observations, int MostAlive, int SpeciesFound,
        Graph Graph);

    /// <summary>
    /// Watches the board, and decides what to write in the lab notebook.
    /// </summary>
    public class LabNotes
    {
        private const int LongEnough = 4;           //Generations something must last before it is believed.
        private const double FurthestMove = 2;      //Cells that something can move in a generation and still be the same one.
        private const int QuickRepeat = 3;          //Generations. In a slower repeat, shapes can still come and go.
        private const int LongestRepeat = 64;       //Generations.
        private const int MostObservations = 40;
        private const string Travelled = "Travelled to here";
        private static readonly int[] Milestones = { 2, 5, 10, 20 };

        /// <summary>
        /// Something recognised, and followed from one generation to the next.
        /// </summary>
        private class Subject
        {
            public Sighting Sighting;
            public int Age;                 //Generations it has been followed for.
            public bool WasPutThere;        //By the user, so there is no need to wait before believing it.

            public bool IsBelieved
            {
                get
                {
                    return WasPutThere || Age >= LongEnough;
                }
            }
        }

        private readonly object mLock = new object();
        private readonly HashSet<Species> mFound = new HashSet<Species>(); //Since the game was opened.
        private readonly Dictionary<Species, int> mMostAtOnce = new Dictionary<Species, int>();
        private readonly List<Observation> mObservations = new List<Observation>();
        private readonly List<bool[]> mHistory = new List<bool[]>();       //Most recent last.
        private readonly PopulationHistory mPopulations = new PopulationHistory();
        private List<Subject> mSubjects = new List<Subject>();
        private string mDish = null;
        private int mGeneration = 0;
        private int mUnknown = 0;
        private int mMostAlive = 0;
        private bool mIsRepeating = false;
        private volatile bool mIsChanged = true;

        /// <summary>
        /// Is there anything new since the last call to GetPage?
        /// </summary>
        public bool IsChanged
        {
            get
            {
                return mIsChanged;
            }
        }

        public LabNotes()
        {
            StartDish(null);
        }

        /// <summary>
        /// Turn to a fresh page.
        /// </summary>
        /// <param name="name">Name of the starting pattern, or null if there is none</param>
        public void StartDish(string name)
        {
            lock (mLock)
            {
                mDish = name;
                StartPage(name == null ? "New dish" : "Pattern added");
            }
        }

        /// <param name="generation">Leave out for the generation last looked at</param>
        public void Write(string text, int? generation = null)
        {
            lock (mLock)
            {
                Add(text, generation);
            }
        }

        /// <summary>
        /// Write down something the user did, and mark it on the graph.
        /// </summary>
        public void Write(string text, Mark mark)
        {
            lock (mLock)
            {
                Add(text);
                mPopulations.AddMark(mGeneration, mark);
            }
        }

        /// <summary>
        /// The dish has been put back, or forward, to how it was at another generation. Nothing already written is lost.
        /// </summary>
        /// <param name="populations">Generations up to that one, with how many cells were alive in each</param>
        public void Travel(int generation, IEnumerable<(int Generation, int Population)> populations)
        {
            lock (mLock)
            {
                mGeneration = generation;
                mIsRepeating = false;
                mSubjects.Clear();
                mHistory.Clear();
                mPopulations.GoBackTo(generation, true);
                foreach (var (each, population) in populations)
                {
                    mPopulations.Add(each, population);
                }

                if (mObservations.LastOrDefault()?.Text == Travelled)
                {
                    mObservations.RemoveAt(mObservations.Count - 1); //One line is enough for a whole journey.
                }
                Add(Travelled);
            }
        }

        /// <summary>
        /// After travelling back, the dish has turned out differently from last time.
        /// </summary>
        public void StartNewHistory(int generation)
        {
            lock (mLock)
            {
                mPopulations.GoBackTo(generation, false);
                Add("A new history begins", generation);
            }
        }

        public Page GetPage()
        {
            lock (mLock)
            {
                mIsChanged = false;
                List<Count> inDish = SpeciesCatalogue.All
                    .Select(s => new Count(s, mSubjects.Count(x => x.Sighting.Species == s && x.IsBelieved)))
                    .Where(c => c.Number > 0)
                    .ToList();
                int changing = mUnknown + mSubjects.Count(s => !s.IsBelieved);
                return new Page(mDish, inDish, changing, mObservations.ToList(), mMostAlive, mFound.Count, mPopulations.GetGraph());
            }
        }

        /// <summary>
        /// Where every one of a species is, counting only those listed on the page.
        /// </summary>
        /// <returns>Middle of each, in cells from the top left of the board</returns>
        public IReadOnlyList<(double X, double Y)> Find(Species species)
        {
            lock (mLock)
            {
                return mSubjects.Where(s => s.Sighting.Species == species && s.IsBelieved)
                    .Select(s => (s.Sighting.X + 0.5, s.Sighting.Y + 0.5))
                    .ToList();
            }
        }

        /// <summary>
        /// Look at the board. Can be called as often as you like, as it does nothing if the board is the same as last time.
        /// </summary>
        /// <param name="wasFoodEaten">If so, the dish is not really repeating even if it looks the same as before</param>
        public void Observe(bool[] alive, int cellByCell, bool wrap, int generation, bool wasFoodEaten = false)
        {
            lock (mLock)
            {
                if (generation < mGeneration)
                {
                    StartPage("Started again");
                }
                bool isSameGeneration = generation == mGeneration;
                if (isSameGeneration && mHistory.Count > 0 && alive.SequenceEqual(mHistory[^1]))
                {
                    return;
                }

                mIsChanged = true;
                mGeneration = generation;
                if (isSameGeneration || wasFoodEaten)
                {
                    mHistory.Clear(); //Changed by the user or by food, so what came before no longer matters.
                    mIsRepeating = false;
                }
                Follow(Recogniser.Look(alive, cellByCell, wrap), cellByCell, wrap, isSameGeneration);
                int population = alive.Count(a => a);
                mMostAlive = Math.Max(mMostAlive, population);
                mPopulations.Add(generation, population);
                if (!isSameGeneration)
                {
                    int period = FindPeriod(alive);
                    BelieveRepeats(period);
                    WriteSpecies();
                    WriteRepeats(alive, period);
                }

                mHistory.Add(alive);
                if (mHistory.Count > LongestRepeat)
                {
                    mHistory.RemoveAt(0);
                }
            }
        }

        private void StartPage(string firstObservation)
        {
            mGeneration = 0;
            mUnknown = 0;
            mMostAlive = 0;
            mIsRepeating = false;
            mSubjects.Clear();
            mMostAtOnce.Clear();
            mObservations.Clear();
            mHistory.Clear();
            mPopulations.Clear();
            Add(firstObservation);
        }

        private void Add(string text, int? generation = null)
        {
            mIsChanged = true;
            mObservations.Add(new Observation(generation ?? mGeneration, text));
            if (mObservations.Count > MostObservations)
            {
                mObservations.RemoveAt(0);
            }
        }

        /// <summary>
        /// Match what is on the board now with what was there before.
        /// </summary>
        private void Follow((List<Sighting> Sightings, int Unknown) seen, int cellByCell, bool wrap, bool isSameGeneration)
        {
            List<Subject> before = mSubjects;
            mSubjects = new List<Subject>();
            mUnknown = seen.Unknown;
            foreach (Sighting sighting in seen.Sightings)
            {
                Subject same = before.Find(s => s.Sighting.Species == sighting.Species
                    && GetDistance(s.Sighting.X, sighting.X, cellByCell, wrap) <= FurthestMove
                    && GetDistance(s.Sighting.Y, sighting.Y, cellByCell, wrap) <= FurthestMove);
                if (same == null)
                {
                    same = new Subject { WasPutThere = isSameGeneration && sighting.IsAlone };
                }
                else
                {
                    before.Remove(same);
                    same.Age += isSameGeneration ? 0 : 1;
                }
                same.Sighting = sighting;
                mSubjects.Add(same);
            }
        }

        private static double GetDistance(double from, double to, int cellByCell, bool wrap)
        {
            double distance = Math.Abs(from - to);
            return wrap ? Math.Min(distance % cellByCell, cellByCell - distance % cellByCell) : distance;
        }

        private void WriteSpecies()
        {
            foreach (var group in mSubjects.Where(s => s.Age >= LongEnough).GroupBy(s => s.Sighting.Species))
            {
                Species species = group.Key;
                int number = group.Count();
                int most = mMostAtOnce.GetValueOrDefault(species);
                if (mFound.Add(species))
                {
                    Add("New: " + species.Name + "!");
                }
                else if (most == 0)
                {
                    Add("First " + species.Name);
                }

                int milestone = Milestones.LastOrDefault(m => m <= number);
                if (milestone > most)
                {
                    Add(milestone + " " + species.Plural + " at once");
                }
                mMostAtOnce[species] = Math.Max(most, number);
            }
        }

        /// <summary>
        /// Compare the dish with recent generations.
        /// </summary>
        /// <returns>Generations since it last looked exactly like this, or 0 if it has not</returns>
        private int FindPeriod(bool[] alive)
        {
            int last = mHistory.FindLastIndex(h => h.AsSpan().SequenceEqual(alive));
            return last < 0 ? 0 : mHistory.Count - last;
        }

        /// <summary>
        /// Once the dish repeats quickly, whatever is in it will last, so there is no need to wait any longer.
        /// </summary>
        private void BelieveRepeats(int period)
        {
            foreach (Subject subject in mSubjects.Where(s => period == 1 || (period > 1 && period <= QuickRepeat && s.Sighting.IsAlone)))
            {
                subject.Age = Math.Max(subject.Age, LongEnough);
            }
        }

        /// <summary>
        /// Note when the dish has settled down.
        /// </summary>
        private void WriteRepeats(bool[] alive, int period)
        {
            bool isEmpty = !alive.Contains(true);
            bool isRepeating = period > 0 || isEmpty;
            if (isRepeating && !mIsRepeating)
            {
                Add(isEmpty ? "All life has gone" : period == 1 ? "Everything is still" : "Repeats every " + period);
            }
            mIsRepeating = isRepeating;
        }
    }
}
