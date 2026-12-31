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
using ConwaysGameOfLife.Colours;
using ConwaysGameOfLife.Commands;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Configuration;
using System.Diagnostics;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using ConwaysGameOfLife.Feeding;
using ConwaysGameOfLife.Core;
using ConwaysGameOfLife.Notebook;
using ConwaysGameOfLife.Patterns;
using ConwaysGameOfLife.Sound;

namespace ConwaysGameOfLife.ViewModels
{
    public class Cell : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;

        public double X { get; set; }
        public double Y { get; set; }

        private static readonly Random ran = new Random();

        private static readonly string[] colours = { "Pink", "Blue", "Yellow", "Purple", "Green", "Orange", "Red", "Black"};

        private string DefaultAliveColour { get; set; } = ConfigurationManager.AppSettings["DefaultAliveColour"];
        private string DefaultDeadColour { get; set; } = ConfigurationManager.AppSettings["DefaultDeadColour"];

        public string ColourStr
        {
            get
            {
                switch (ViewModelCells.CurrentColourMode)
                {
                    case ColourMode.Techno:
                        return Alive ? GetRandomAliveColour() : DefaultDeadColour;
                    case ColourMode.Fire:
                        return AgePalette.Fire.GetColour(Alive, mGenerationsSinceChange, DefaultDeadColour);
                    case ColourMode.Ice:
                        return AgePalette.Ice.GetColour(Alive, mGenerationsSinceChange, DefaultDeadColour);
                    default:
                        return Alive ? DefaultAliveColour : DefaultDeadColour;
                }
            }
        }

        private string GetRandomAliveColour()
        {
            string randomAliveColour = colours[ran.Next(0, colours.Length)];
            while(randomAliveColour == DefaultDeadColour)
            {
                randomAliveColour = colours[ran.Next(0, colours.Length)];
            }
            return randomAliveColour;
        }

        private ICommand _toggleCmd = null;
        public ICommand ToggleCmd
        {
            get
            {
                if (_toggleCmd == null)
                {
                    _toggleCmd = new RelayCommand(
                        p => this.Toggle(),
                        p => this.CanToggle());
                }
                return _toggleCmd;
            }
        }

        public bool CanToggle()
        {
            return true;
        }

        public void Toggle()
        {
            Alive = !Alive;
            TempStateDuringNextStepCalculation = Alive;
            NotifyPropertyChanged("ColourStr");
        }

        private ICommand _makeAliveCmd = null;
        public ICommand MakeAliveCmd
        {
            get
            {
                if (_makeAliveCmd == null)
                {
                    _makeAliveCmd = new RelayCommand(
                        p => this.MakeAlive(),
                        p => this.CanMakeAlive());
                }
                return _makeAliveCmd;
            }
        }

        public bool CanMakeAlive()
        {
            if(!Alive)
            {
                return true;
            }
            return false;
        }

        public void MakeAlive()
        {
            Alive = true;
            TempStateDuringNextStepCalculation = true;
            NotifyPropertyChanged("ColourStr");
        }

        private const int LongAgo = 1000; //Far more generations than any colour takes to fade.
        private int mGenerationsSinceChange = LongAgo; //Generations since this cell was born, or since it died.

        public int GenerationsSinceChange
        {
            get
            {
                return mGenerationsSinceChange;
            }
        }

        private bool _mAlive;
        public bool Alive 
        { 
            get
            {
                return _mAlive;
            }
            set
            {
                if(_mAlive != value)
                {
                    _mAlive = value;
                    mGenerationsSinceChange = value ? 0 : LongAgo; //Only cells that die during the game leave an ember.
                    NotifyPropertyChanged("ColourStr");
                }
                
            }
        }

        private bool _mTempStateDuringNextStepCalculation;
        public bool TempStateDuringNextStepCalculation
        {
            get
            {
                return _mTempStateDuringNextStepCalculation;
            }
            set
            {
                _mTempStateDuringNextStepCalculation = value;
            }
        }

        /// <summary>
        /// Move on to the state worked out for the next generation, and age by one generation.
        /// </summary>
        public void NextGeneration()
        {
            bool isChanging = _mAlive != TempStateDuringNextStepCalculation;
            _mAlive = TempStateDuringNextStepCalculation;
            mGenerationsSinceChange = isChanging ? 0 : Math.Min(mGenerationsSinceChange + 1, LongAgo);

            bool isFading = ViewModelCells.IsColouredByAge && mGenerationsSinceChange <= AgePalette.LastChange;
            if (isChanging || isFading)
            {
                RefreshColour();
            }
        }

        /// <summary>
        /// Set the cell as if it were new, with no age and no ember.
        /// </summary>
        public void Reset(bool alive)
        {
            _mAlive = TempStateDuringNextStepCalculation = alive;
            mGenerationsSinceChange = alive ? 0 : LongAgo;
            RefreshColour();
        }

        /// <summary>
        /// Set the cell back to how it was.
        /// </summary>
        public void Restore(bool alive, int generationsSinceChange)
        {
            _mAlive = TempStateDuringNextStepCalculation = alive;
            mGenerationsSinceChange = generationsSinceChange;
            RefreshColour();
        }

        public void RefreshColour()
        {
            NotifyPropertyChanged("ColourStr");
        }

        private void NotifyPropertyChanged([CallerMemberName] String propertyName = "")
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

    }

    public class ViewModelCells : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;

        public enum STATE { START, STEP, PAUSE, STOP, CLEAR};
        public enum STATUS { EXTINCT, STABLE, RUNNING, MAX_GENERATION };

        private const int MinSpeed = 1;
        private const int MaxSpeed = 30;
        private static readonly int TimeBetweenGenerationsInMilliseconds = Convert.ToInt32(ConfigurationManager.AppSettings["TimeBetweenGenerationsInMilliseconds"]);
        private const int MaxCellByCell = 45; //Maximum amount of X-by-Y cells.
        private const int PatternMargin = 5; //Empty cells wanted on each side of a pattern, so it has room to move.
        private static int mCellByCell = MaxCellByCell; //Default amount of X-by-Y cells.
        public static int RatioOfCellToCanvas = 10; 
        public int Width { get; set; } = mCellByCell * RatioOfCellToCanvas;
        public int Height { get; set; } = mCellByCell * RatioOfCellToCanvas;
        
        public IDictionary<Cell, List<Cell>> CellToNeighboursMapping { get; set; } = new Dictionary<Cell, List<Cell>>();//Faciliate list of neighbours per cell key
        public ObservableCollection<Cell> Cells { get; set; } = new ObservableCollection<Cell>();//WPF requirement

        public ViewModelCells()
        {
            CreateCells();
            State = STATE.STOP;
            Task.Run(GameLoop);
            UpdateSound();
        }

        private void GameLoop()
        {
            TimeSpan startFrameTime = mClock.Elapsed;        //Time at start of this frame
            while (true)
            {
                ApplyPendingWrapEdges();
                LoadPendingPattern();
                LoadPendingLayer();
                if (StrikePendingSpark())
                {
                    startFrameTime = FrameSleep(mClock.Elapsed); //Show where it struck, before the first generation.
                    continue;
                }
                switch (State)
                {
                    case STATE.START:
                        {
                            CalculateNextStep();
                            GridSizeSliderEnabled = false;
                            break;
                        }
                    case STATE.STEP:
                        {
                            CalculateNextStep();
                            State = STATE.PAUSE;
                            GridSizeSliderEnabled = false;
                            break;
                        }
                    case STATE.CLEAR:
                        {
                            App.Current.Dispatcher.Invoke(() =>
                            {
                                CreateCells();
                                ClearSelectedPattern();
                            });
                            State = STATE.STOP;
                            Status = STATUS.EXTINCT;
                            GridSizeSliderEnabled = true;
                            break;
                        }
                    case STATE.STOP:
                        {
                            GenerationNumber = 0;
                            PopulationCount = 0;
                            GridSizeSliderEnabled = true;
                            break;
                        }
                    case STATE.PAUSE:
                        {
                            FadeFinishedGame();
                            GridSizeSliderEnabled = true;
                            break;
                        }
                }
                UpdateNotebook();
                startFrameTime = FrameSleep(startFrameTime); //Sleep between frames.
            }
        }

        private static readonly TimeSpan TimeBetweenPages = TimeSpan.FromSeconds(0.2); //Any faster would be a blur.
        private readonly LabNotes mNotes = new LabNotes();
        private TimeSpan mLastPage = -TimeBetweenPages;

        private Page mNotebookPage = null;
        /// <summary>
        /// What is written in the lab notebook at the moment.
        /// </summary>
        public Page NotebookPage
        {
            get
            {
                return mNotebookPage;
            }
            private set
            {
                mNotebookPage = value;
                NotifyPropertyChanged("NotebookPage");
            }
        }

        private Species mPointedSpecies = null;
        /// <summary>
        /// The species that the user is pointing at in the lab notebook, or null.
        /// </summary>
        public Species PointedSpecies
        {
            get
            {
                return mPointedSpecies;
            }
            set
            {
                if (mPointedSpecies != value)
                {
                    mPointedSpecies = value;
                    NotifyPropertyChanged("PointedSpecies");
                }
            }
        }

        /// <returns>Positions on the board of every one of a species</returns>
        public IEnumerable<Point> FindSpecies(Species species)
        {
            return mNotes.Find(species).Select(p => new Point(WrapPosition(p.X), WrapPosition(p.Y)));
        }

        /// <summary>
        /// Something that crosses a joined edge can have its middle just off the board, so bring it back on.
        /// </summary>
        private static double WrapPosition(double cells)
        {
            return (cells + mCellByCell) % mCellByCell * RatioOfCellToCanvas;
        }

        private bool mIsNotebookOpen = true;
        public bool IsNotebookOpen
        {
            get
            {
                return mIsNotebookOpen;
            }
            set
            {
                if (mIsNotebookOpen != value)
                {
                    mIsNotebookOpen = value;
                    NotifyPropertyChanged("IsNotebookOpen");
                }
            }
        }

        /// <summary>
        /// The history of the dish, in layers.
        /// </summary>
        public CoreSample Core { get; } = new CoreSample();

        private Layer mPendingLayer = null; //Chosen by the user, but not yet on the board.

        /// <summary>
        /// Put the dish back to how it was when this layer settled, and pause. Pressing START carries on from there.
        /// </summary>
        public void TravelTo(Layer layer)
        {
            Interlocked.Exchange(ref mPendingLayer, layer);
            mWakeGameLoop.Set();
        }

        /// <summary>
        /// Called by the game loop, so that the board is never changed part way through a generation.
        /// </summary>
        private void LoadPendingLayer()
        {
            Layer layer = Interlocked.Exchange(ref mPendingLayer, null);
            if (layer != null)
            {
                App.Current.Dispatcher.Invoke(() => PlaceLayer(layer));
            }
        }

        private void PlaceLayer(Layer layer)
        {
            if (State == STATE.CLEAR || !Core.GoTo(layer))
            {
                return; //It has gone, or is about to.
            }

            for (int i = 0; i < Cells.Count; i++)
            {
                Cells[i].Restore(layer.Cells[i], layer.Ages[i]);
            }
            Food.Restore(layer.Food);
            mWasFoodEaten = false;
            GenerationNumber = layer.Generation;
            PopulationCount = HowManyAreAlive();
            Status = PopulationCount == 0 ? STATUS.EXTINCT : STATUS.RUNNING;
            State = STATE.PAUSE;
            mNotes.Travel(layer.Generation, Core.GetLayers(out int current).Take(current + 1).Select(l => (l.Generation, l.Cells.Count(c => c))));
        }

        private bool mIsCoreOpen = true;
        public bool IsCoreOpen
        {
            get
            {
                return mIsCoreOpen;
            }
            set
            {
                if (mIsCoreOpen != value)
                {
                    mIsCoreOpen = value;
                    NotifyPropertyChanged("IsCoreOpen");
                }
            }
        }

        /// <summary>
        /// Called by the game loop after each generation, and while the game is stopped in case the user has drawn something.
        /// </summary>
        private void UpdateNotebook()
        {
            if (State == STATE.START)
            {
                ObserveBoard();
            }
            else
            {
                App.Current.Dispatcher.Invoke(ObserveBoard); //As the user can change the size of the board while the game is stopped.
            }

            if (mNotes.IsChanged && mClock.Elapsed - mLastPage >= TimeBetweenPages)
            {
                mLastPage = mClock.Elapsed;
                NotebookPage = mNotes.GetPage();
            }
        }

        private void ObserveBoard()
        {
            bool[] cells = Cells.Select(c => c.Alive).ToArray();
            int[] ages = Cells.Select(c => c.GenerationsSinceChange).ToArray();
            if (Core.Observe(cells, ages, Food.GetHelpings(), CellByCell, GenerationNumber))
            {
                mNotes.StartNewHistory(GenerationNumber);
            }
            mNotes.Observe(cells, CellByCell, WrapEdges, GenerationNumber, mWasFoodEaten);
        }

        private void CreateCells()
        {
            ClearGameOfLifeBoard();

            for (int y = 0; y < CellByCell; y++)
            {
                for (int x = 0; x < CellByCell; x++)
                {
                    Cells.Add(new Cell {X=x*RatioOfCellToCanvas,  Y=y*RatioOfCellToCanvas});
                }
            }

            CalculateNeighbours();
            Food.Clear(CellByCell);
            mNotes.StartDish(null);
            Core.Clear();
        }

        private void ClearGameOfLifeBoard()
        {
            Cells.Clear();
            GenerationNumber = PopulationCount = 0;
        }

        public int CellByCell
        {
            get
            {
                return mCellByCell;
            }
            set
            {
                if(mCellByCell != value)
                {
                    ResizeGrid(value);
                    ClearSelectedPattern();
                }
            }
        }

        private void ResizeGrid(int cellByCell)
        {
            mCellByCell = cellByCell;
            CreateCells();
            NotifyPropertyChanged("CellByCell");
        }

        private Pattern mPendingPattern = null; //Chosen by the user, but not yet on the board.
        private Pattern mSelectedPattern = null;
        /// <summary>
        /// The starting pattern chosen by the user. Choosing one stops the game and puts the pattern on the board.
        /// </summary>
        public Pattern SelectedPattern
        {
            get
            {
                return mSelectedPattern;
            }
            set
            {
                if (mSelectedPattern != value)
                {
                    mSelectedPattern = value;
                    if (value != null)
                    {
                        State = STATE.STOP;
                        Interlocked.Exchange(ref mPendingPattern, value);
                        mWakeGameLoop.Set();
                    }
                    NotifyPropertyChanged("SelectedPattern");
                }
            }
        }

        /// <summary>
        /// Empty the selection, so that the same pattern can be chosen again.
        /// </summary>
        private void ClearSelectedPattern()
        {
            SelectedPattern = null;
        }

        /// <summary>
        /// Called by the game loop, so that the board is never changed part way through a generation.
        /// </summary>
        private void LoadPendingPattern()
        {
            Pattern pattern = Interlocked.Exchange(ref mPendingPattern, null);
            if (pattern != null)
            {
                App.Current.Dispatcher.Invoke(() => PlacePattern(pattern));
            }
        }

        /// <summary>
        /// Replace whatever is on the board with the pattern, in the centre.
        /// </summary>
        private void PlacePattern(Pattern pattern)
        {
            if (CellByCell < Math.Min(MaxCellByCell, Math.Max(pattern.Width, pattern.Height) + 2 * PatternMargin))
            {
                ResizeGrid(MaxCellByCell);
            }

            int left = (CellByCell - pattern.Width) / 2;
            int top = (CellByCell - pattern.Height) / 2;
            HashSet<int> liveCells = pattern.LiveCells.Select(c => (top + c.Y) * CellByCell + left + c.X).ToHashSet();
            for (int i = 0; i < Cells.Count; i++)
            {
                Cells[i].Reset(liveCells.Contains(i));
            }
            GenerationNumber = PopulationCount = 0;
            Food.Clear(CellByCell);
            mNotes.StartDish(pattern.Name);
            Core.Clear();
        }

        public Food Food { get; } = new Food();
        private bool mWasFoodEaten = false; //In the latest generation.

        /// <summary>
        /// Drop some food into the dish. If everything has gone still, set the game going again to see what happens.
        /// </summary>
        /// <param name="point">Position on the board</param>
        public void Feed(Point point)
        {
            if (GetCellAt(point) == null)
            {
                return; //Missed the board.
            }

            Food.Drop((Point)((Vector)point / RatioOfCellToCanvas), WrapEdges);
            mNotes.Write("Fed the dish", Mark.Fed);
            if (State == STATE.PAUSE && Status == STATUS.STABLE)
            {
                State = STATE.START;
            }
        }

        private static readonly TimeSpan SparkRecharge = TimeSpan.FromSeconds(0.5); //Also keeps flashes to a safe two per second.
        private static readonly Random ran = new Random();
        private volatile bool mSparkPending = false; //Asked for by the user, but has not yet struck.
        private TimeSpan mLastSpark = -SparkRecharge;

        /// <summary>
        /// A spark has struck. Gives the places it hit, as positions on the board, starting with the largest.
        /// </summary>
        public event Action<IReadOnlyList<Point>> SparkStruck;

        private ICommand _sparkCmd = null;
        public ICommand SparkCmd
        {
            get
            {
                if (_sparkCmd == null)
                {
                    _sparkCmd = new RelayCommand(
                        p => Spark(),
                        p => ReturnTrue());
                }
                return _sparkCmd;
            }
        }

        public void Spark()
        {
            if (mClock.Elapsed - mLastSpark >= SparkRecharge)
            {
                mLastSpark = mClock.Elapsed;
                mSparkPending = true;
                mWakeGameLoop.Set();
            }
        }

        /// <summary>
        /// Called by the game loop, so that the board is never changed part way through a generation.
        /// </summary>
        /// <returns>True if a spark struck</returns>
        private bool StrikePendingSpark()
        {
            return mSparkPending && App.Current.Dispatcher.Invoke(() =>
            {
                if (State == STATE.CLEAR)
                {
                    return false; //Wait until the board has been cleared.
                }

                mSparkPending = false;
                CreateLife();
                State = STATE.START;
                mWakeGameLoop.Reset(); //Changing State woke the game loop, but there is no hurry.
                return true;
            });
        }

        /// <summary>
        /// Scatter live cells around a few places near the middle of the board, adding to any already there.
        /// </summary>
        private void CreateLife()
        {
            double radius = Math.Max(2, CellByCell * 0.15);
            Point centre = new Point(CellByCell / 2.0, CellByCell / 2.0);
            Point main = centre + GetRandomDirection() * CellByCell * 0.2 * ran.NextDouble();
            List<Point> strikes = new List<Point> { main };
            ScatterCells(main, radius);

            int forks = ran.Next(2, 4);
            for (int i = 0; i < forks; i++)
            {
                Point fork = main + GetRandomDirection() * CellByCell * (0.16 + 0.1 * ran.NextDouble());
                strikes.Add(fork);
                ScatterCells(fork, radius * 0.55);
            }

            PopulationCount = HowManyAreAlive();
            Status = STATUS.RUNNING;
            mNotes.Write("Spark struck!", Mark.Spark);
            Core.AddSpark();
            if (Sound && IsMicroscope)
            {
                SoundManager.PlayThunder();
            }
            SparkStruck?.Invoke(strikes.Select(s => new Point(s.X * RatioOfCellToCanvas, s.Y * RatioOfCellToCanvas)).ToList());
        }

        private static Vector GetRandomDirection()
        {
            double angle = ran.NextDouble() * 2 * Math.PI;
            return new Vector(Math.Cos(angle), Math.Sin(angle));
        }

        /// <summary>
        /// Bring cells to life at random, most of them close to where the spark hit.
        /// </summary>
        private void ScatterCells(Point strike, double radius)
        {
            for (int i = 0; i < Cells.Count; i++)
            {
                Point cellCentre = new Point(i % CellByCell + 0.5, i / CellByCell + 0.5);
                double distance = (cellCentre - strike).Length / radius; //0 where it hit, 1 at the edge.
                if (distance < 1 && ran.NextDouble() < 0.6 * (1 - distance / 2))
                {
                    Cells[i].MakeAlive();
                }
            }
        }

        private bool mGridSizeSliderEnabled = true;
        public bool GridSizeSliderEnabled
        {
            get
            {
                return mGridSizeSliderEnabled;
            }
            set
            {
                if(mGridSizeSliderEnabled != value)
                {
                    mGridSizeSliderEnabled = value;
                    NotifyPropertyChanged("GridSizeSliderEnabled");
                }
            }
        }

        private volatile bool mWrapEdgesPending = false; //Changed by the user, but the neighbours are not yet recalculated.
        private bool mWrapEdges = false;
        /// <summary>
        /// If true, opposite edges of the board are joined, so a cell on one edge has neighbours on the other.
        /// </summary>
        public bool WrapEdges
        {
            get
            {
                return mWrapEdges;
            }
            set
            {
                if (mWrapEdges != value)
                {
                    mWrapEdges = value;
                    mWrapEdgesPending = true;
                    NotifyPropertyChanged("WrapEdges");
                }
            }
        }

        /// <summary>
        /// Called by the game loop, so that neighbours never change part way through a generation.
        /// </summary>
        private void ApplyPendingWrapEdges()
        {
            if (mWrapEdgesPending)
            {
                mWrapEdgesPending = false;
                App.Current.Dispatcher.Invoke(() => CalculateNeighbours());
            }
        }

        /// <summary>
        /// Populate Dictionary of key 'cell', and value 'List<Cell>' which are the key cell's neighbours.
        /// Relies on Cells being in order, row by row.
        /// </summary>
        private void CalculateNeighbours()
        {
            CellToNeighboursMapping.Clear();
            for (int y = 0; y < CellByCell; y++)
            {
                for (int x = 0; x < CellByCell; x++)
                {
                    CellToNeighboursMapping.Add(Cells[y * CellByCell + x], GetNeighbours(x, y));
                }
            }
        }

        private List<Cell> GetNeighbours(int x, int y)
        {
            List<Cell> neighbours = new List<Cell>();
            for (int neighbourY = y - 1; neighbourY <= y + 1; neighbourY++)
            {
                for (int neighbourX = x - 1; neighbourX <= x + 1; neighbourX++)
                {
                    bool isSameCell = neighbourX == x && neighbourY == y;
                    if (!isSameCell && (WrapEdges || (IsOnBoard(neighbourX) && IsOnBoard(neighbourY))))
                    {
                        neighbours.Add(Cells[Wrap(neighbourY) * CellByCell + Wrap(neighbourX)]);
                    }
                }
            }
            return neighbours;
        }

        private static bool IsOnBoard(int position)
        {
            return position >= 0 && position < mCellByCell;
        }

        private static int Wrap(int position)
        {
            return (position + mCellByCell) % mCellByCell;
        }

        private volatile int mSpeed = Math.Clamp(1000 / Math.Max(1, TimeBetweenGenerationsInMilliseconds), MinSpeed, MaxSpeed);
        /// <summary>
        /// Generations per second. Starts at the speed set by TimeBetweenGenerationsInMilliseconds in App.config.
        /// </summary>
        public int Speed
        {
            get
            {
                return mSpeed;
            }
            set
            {
                if (mSpeed != value)
                {
                    mSpeed = value;
                    NotifyPropertyChanged("Speed");
                }
            }
        }

        private readonly Stopwatch mClock = Stopwatch.StartNew();
        private readonly AutoResetEvent mWakeGameLoop = new AutoResetEvent(false); //Set to act on user input without waiting for the next frame.

        /// <summary>
        /// Frame should last as long as Speed asks for, unless the game loop is woken early.
        /// </summary>
        /// <param name="startFrameTime"></param>
        /// <returns>Start time of the next frame</returns>
        private TimeSpan FrameSleep(TimeSpan startFrameTime)
        {
            TimeSpan nextFrameTime = startFrameTime + TimeSpan.FromSeconds(1.0 / Speed);
            TimeSpan timeLeft = nextFrameTime - mClock.Elapsed;
            if (timeLeft <= TimeSpan.Zero || mWakeGameLoop.WaitOne(timeLeft))
            {
                return mClock.Elapsed; //Running late, or woken early, so start afresh from now.
            }
            return nextFrameTime; //Not the time now, as waits overrun slightly and that would add up.
        }

        private bool mDrawAlive;        //True if this drag draws cells, false if it erases them.
        private Point mLastDrawPoint;

        /// <summary>
        /// Start on a dead cell to draw, or on a live cell to erase.
        /// </summary>
        public void StartDrawing(Point point)
        {
            mDrawAlive = !(GetCellAt(point)?.Alive ?? false);
            mLastDrawPoint = point;
            ContinueDrawing(point);
        }

        /// <summary>
        /// Draw a line from the last point, as a fast mouse skips over cells.
        /// </summary>
        public void ContinueDrawing(Point point)
        {
            Vector move = point - mLastDrawPoint;
            int steps = (int)(move.Length / (RatioOfCellToCanvas / 4.0)) + 1; //About four per cell, so none are missed.
            for (int i = 1; i <= steps; i++)
            {
                Cell cell = GetCellAt(mLastDrawPoint + move * i / steps);
                if (cell != null)
                {
                    cell.Alive = cell.TempStateDuringNextStepCalculation = mDrawAlive;
                }
            }
            mLastDrawPoint = point;
        }

        /// <summary>
        /// Move to a point without drawing, for when the mouse is somewhere the board cannot be seen.
        /// </summary>
        public void SkipDrawing(Point point)
        {
            mLastDrawPoint = point;
        }

        private Cell GetCellAt(Point point)
        {
            int x = (int)Math.Floor(point.X / RatioOfCellToCanvas);
            int y = (int)Math.Floor(point.Y / RatioOfCellToCanvas);
            return IsOnBoard(x) && IsOnBoard(y) ? Cells[y * CellByCell + x] : null;
        }

        private ICommand _startCmd = null;
        public ICommand StartCmd
        {
            get
            {
                if (_startCmd == null)
                {
                    _startCmd = new RelayCommand(
                        p => Start(),
                        p => ReturnTrue());
                }
                return _startCmd;
            }
        }

        public void Start()
        {
            State = STATE.START;
        }

        private ICommand _stepCmd = null;
        public ICommand StepCmd
        {
            get
            {
                if (_stepCmd == null)
                {
                    _stepCmd = new RelayCommand(
                        p => Step(),
                        p => ReturnTrue());
                }
                return _stepCmd;
            }
        }

        public void Step()
        {
            State = STATE.STEP;
        }

        private ICommand _stopCmd = null;
        public ICommand StopCmd
        {
            get
            {
                if (_stopCmd == null)
                {
                    _stopCmd = new RelayCommand(
                        p => Stop(),
                        p => ReturnTrue());
                }
                return _stopCmd;
            }
        }

        public void Stop()
        {
            State = STATE.STOP;
        }

        private ICommand _pauseCmd = null;
        public ICommand PauseCmd
        {
            get
            {
                if (_pauseCmd == null)
                {
                    _pauseCmd = new RelayCommand(
                        p => Pause(),
                        p => ReturnTrue());
                }
                return _pauseCmd;
            }
        }

        public void Pause()
        {
            State = STATE.PAUSE;
        }

        private ICommand _clearCmd = null;
        public ICommand ClearCmd
        {
            get
            {
                if (_clearCmd == null)
                {
                    _clearCmd = new RelayCommand(
                        p => Clear(),
                        p => ReturnTrue());
                }
                return _clearCmd;
            }
        }

        public void Clear()
        {
            State = STATE.CLEAR;
        }

        private ICommand _exitCmd = null;
        public ICommand ExitCmd
        {
            get
            {
                if (_exitCmd == null)
                {
                    _exitCmd = new RelayCommand(
                        p => Exit(),
                        p => ReturnTrue());
                }
                return _exitCmd;
            }
        }

        private void Exit()
        {
            System.Windows.Application.Current.Shutdown();
        }

        private static volatile ColourMode mColourMode = ColourMode.Vent; //Look when the game is opened.
        public static ColourMode CurrentColourMode
        {
            get
            {
                return mColourMode;
            }
        }

        public static bool IsColouredByAge
        {
            get
            {
                return mColourMode == ColourMode.Fire || mColourMode == ColourMode.Ice;
            }
        }

        public ColourMode[] ColourModes { get; } = Enum.GetValues<ColourMode>();

        public ColourMode SelectedColourMode
        {
            get
            {
                return mColourMode;
            }
            set
            {
                if (mColourMode != value)
                {
                    mColourMode = value;
                    Cells.ToList().ForEach(c => c.RefreshColour());
                    NotifyPropertyChanged("SelectedColourMode");
                    NotifyPropertyChanged("IsMicroscope");
                    NotifyPropertyChanged("IsSunlit");
                    NotifyPropertyChanged("IsVent");
                    NotifyPropertyChanged("IsDeepVent");
                    UpdateSound();
                }
            }
        }

        public bool IsMicroscope
        {
            get
            {
                return IsSunlit || IsVent || IsDeepVent;
            }
        }

        /// <summary>
        /// Is the microscope surrounded by sunlit water?
        /// </summary>
        public bool IsSunlit
        {
            get
            {
                return mColourMode == ColourMode.Pond || mColourMode == ColourMode.Darkfield || mColourMode == ColourMode.Stained;
            }
        }

        /// <summary>
        /// Is the microscope surrounded by a hydrothermal vent?
        /// </summary>
        public bool IsVent
        {
            get
            {
                return mColourMode == ColourMode.Vent;
            }
        }

        /// <summary>
        /// Is the microscope surrounded by a realistic hydrothermal vent?
        /// </summary>
        public bool IsDeepVent
        {
            get
            {
                return mColourMode == ColourMode.DeepVent;
            }
        }

        private STATE mState = STATE.STOP;
        public STATE State
        {
            get
            {
                return mState;
            }
            set
            {
                if(mState != value)
                {
                    mState = value;
                    mWakeGameLoop.Set();
                    NotifyPropertyChanged("State");
                }
            }
        }

        private STATUS mStatus = STATUS.EXTINCT;
        public STATUS Status
        {
            get
            {
                return mStatus;
            }
            set
            {
                if (mStatus != value)
                {
                    mStatus = value;
                    NotifyPropertyChanged("Status");
                }
            }
        }

        private int mPopulationCount;
        public int PopulationCount 
        {
            get
            {
                return mPopulationCount;
            }
            set
            {
                if(mPopulationCount != value)
                {
                    mPopulationCount = value;
                    NotifyPropertyChanged("PopulationCount");
                }
            }
        }

        private int mGenerationNumber;
        public int GenerationNumber
        {
            get
            {
                return mGenerationNumber;
            }
            set
            {
                if (mGenerationNumber != value)
                {
                    mGenerationNumber = value;
                    NotifyPropertyChanged("GenerationNumber");
                }
            }
        }

        private int mMaxGenerationNumber = Convert.ToInt32(ConfigurationManager.AppSettings["MaxGeneration"]);
        public int MaxGenerationNumber
        {
            get
            {
                return mMaxGenerationNumber;
            }
            set
            {
                if (mMaxGenerationNumber != value)
                {
                    mMaxGenerationNumber = value;
                    NotifyPropertyChanged("MaxGenerationNumber");
                }
            }
        }

        /// <summary>
        /// Determine which cells die, and which live.
        /// </summary>
        private void CalculateNextStep()
        {
            bool isStable = true;
            foreach (Cell cell in Cells.ToList().Where(c => c.Alive && (HowManyNeighboursAreAlive(c) < 2 || HowManyNeighboursAreAlive(c) > 3)))
            {
                    cell.TempStateDuringNextStepCalculation = false;
                    isStable = false;
            }

            mWasFoodEaten = false;
            for (int i = 0; i < Cells.Count; i++)
            {
                int neighbours = Cells[i].Alive ? 0 : HowManyNeighboursAreAlive(Cells[i]);
                bool isFed = (neighbours == 2 || neighbours == 3) && Food.Eat(i);
                if (neighbours == 3 || isFed) //With food, two neighbours are enough.
                {
                    Cells[i].TempStateDuringNextStepCalculation = true;
                    isStable = false;
                    mWasFoodEaten |= isFed;
                }
            }

            Cells.ToList().ForEach(c => c.NextGeneration());
            PlayLifeSounds();
            PlayMusic();
            UpdateStateAndStatus(isStable, ++GenerationNumber);
            if (mWasFoodEaten && Food.Total == 0)
            {
                mNotes.Write("Food all eaten", GenerationNumber);
            }
        }

        /// <summary>
        /// Let the cells that have just been born, or just died, be heard from where they are on the board.
        /// </summary>
        private void PlayLifeSounds()
        {
            if (Sound && IsMicroscope && !Music)
            {
                double boardWidth = CellByCell * RatioOfCellToCanvas;
                List<Cell> changed = Cells.Where(c => c.GenerationsSinceChange == 0).ToList();
                LifeSounds.Play(
                    changed.Where(c => c.Alive).Select(c => c.X / boardWidth).ToList(),
                    changed.Where(c => !c.Alive).Select(c => c.X / boardWidth).ToList(),
                    Speed);
            }
        }

        /// <summary>
        /// Let each birth in this generation play a note.
        /// </summary>
        private void PlayMusic()
        {
            if (Music)
            {
                double boardWidth = CellByCell * RatioOfCellToCanvas;
                double middle = RatioOfCellToCanvas / 2.0;
                LifeMusic.Play(
                    Cells.Where(c => c.Alive && c.GenerationsSinceChange == 0).Select(c => new Point((c.X + middle) / boardWidth, (c.Y + middle) / boardWidth)).ToList(),
                    GenerationNumber,
                    Speed);
            }
        }

        /// <summary>
        /// Once nothing more can happen, let the colours carry on ageing so that no embers are left glowing.
        /// </summary>
        private void FadeFinishedGame()
        {
            if (Status == STATUS.STABLE || Status == STATUS.EXTINCT)
            {
                Cells.ToList().ForEach(c => c.NextGeneration());
            }
        }

        /// <summary>
        /// Update The State and Status.
        /// </summary>
        /// <param name="isStable"></param>
        private void UpdateStateAndStatus(bool isStable, int GenerationNumber)
        {
            PopulationCount = HowManyAreAlive();

            if(MaxGenerationNumber > 0 && GenerationNumber >= MaxGenerationNumber) //0 means no limit
            {
                State = STATE.PAUSE;
                Status = STATUS.MAX_GENERATION;
            }
            else if(PopulationCount == 0)
            {
                State = STATE.PAUSE;
                Status = STATUS.EXTINCT;
            }
            else if(isStable)
            {
                State = STATE.PAUSE;
                Status = STATUS.STABLE;
            }
            else
            {
                Status = STATUS.RUNNING;
            }
        }

        private int HowManyNeighboursAreAlive(Cell cell)
        {
            CellToNeighboursMapping.TryGetValue(cell, out var neighbours);
            return neighbours.Where(c => c.Alive).Count();
        }

        private int HowManyAreAlive()
        {
            return Cells.Where(c => c.Alive).Count();
        }

        private static volatile bool m_sound = true;
        public bool Sound
        {
            get
            {
                return m_sound;
            }
            set
            {
                if (m_sound != value)
                {
                    m_sound = value;
                    UpdateSound();
                    if (!m_sound && !Music)
                    {
                        SoundManager.StopEffects();
                    }
                    NotifyPropertyChanged();
                }
            }
        }

        private bool mMusic = false;
        /// <summary>
        /// Should births play notes? This takes the place of the other sounds, apart from thunder.
        /// </summary>
        public bool Music
        {
            get
            {
                return mMusic;
            }
            set
            {
                if (mMusic != value)
                {
                    mMusic = value;
                    UpdateSound();
                    SoundManager.StopEffects();
                    NotifyPropertyChanged();
                }
            }
        }

        private readonly object mSoundLock = new object();

        /// <summary>
        /// Play the sound that goes with the look, or none if Sound is not ticked or there is music.
        /// </summary>
        private void UpdateSound()
        {
            Task.Run(() =>
            {
                lock (mSoundLock) //One at a time, each using the latest choices, so quick changes always end up right.
                {
                    Track track = IsMicroscope ? Track.PrimordialSoup : Track.Theme;
                    SoundManager.Play(Sound && !Music ? track : Track.None);
                }
            });
        }

        private ICommand _about = null;
        public ICommand AboutCmd
        {
            get
            {
                if (_about == null)
                {
                    _about = new RelayCommand(
                        p => About(),
                        p => ReturnTrue());
                }
                return _about;
            }
        }


        private static void About()
        {
            new About().Show();
        }
        

        private static bool ReturnTrue()
        {
            return true;
        }

        private void NotifyPropertyChanged([CallerMemberName] String propertyName = "")
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}