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
using System.Linq;
using System.Windows;
using System.Windows.Media;
using ConwaysGameOfLife.Microscope;
using ConwaysGameOfLife.ViewModels;

namespace ConwaysGameOfLife.Feeding
{
    /// <summary>
    /// Draws the food in the dish as golden grains, which shrink away as they are eaten.
    /// </summary>
    public class FoodView : FrameworkElement
    {
        private const int MostGrains = 3;           //For each cell.
        private const double GrainRadius = 0.15;    //Compared to a cell.
        private const double SettleTime = 0.15;     //Seconds, roughly, for a grain to appear or shrink away.

        private static readonly Brush Grain = CreateBrush(Color.FromRgb(255, 200, 84));
        private static readonly Pen Outline = CreatePen(Color.FromArgb(170, 74, 40, 4), 0.8); //So that the grains show up on pale looks.

        /// <summary>
        /// Used to work out where things appear when the board is seen through the lens.
        /// </summary>
        public MicroscopeView Microscope { get; set; }

        private double[] mShown = new double[0];    //Helpings drawn for each cell, which catch up with what is really there.
        private TimeSpan mLastUpdate;
        private bool mIsUpdating = false;

        public FoodView()
        {
            IsHitTestVisible = false; //So that the mouse can still draw underneath.
            DataContextChanged += (sender, e) =>
            {
                if (e.NewValue is ViewModelCells viewModel)
                {
                    viewModel.Food.Dropped += StartUpdating;
                }
            };
        }

        private void StartUpdating()
        {
            if (!mIsUpdating)
            {
                mIsUpdating = true;
                mLastUpdate = TimeSpan.Zero;
                CompositionTarget.Rendering += Update;
            }
        }

        /// <summary>
        /// Called every time the screen is about to be drawn, while there is any food to be seen.
        /// </summary>
        private void Update(object sender, EventArgs e)
        {
            TimeSpan now = ((RenderingEventArgs)e).RenderingTime;
            double seconds = mLastUpdate == TimeSpan.Zero ? 0 : (now - mLastUpdate).TotalSeconds;
            mLastUpdate = now;
            double catchUp = SystemParameters.ClientAreaAnimation ? 1 - Math.Exp(-seconds / SettleTime) : 1;

            ViewModelCells viewModel = (ViewModelCells)DataContext;
            int[] helpings = viewModel.Food.GetHelpings();
            if (mShown.Length != helpings.Length)
            {
                mShown = new double[helpings.Length];
            }
            for (int i = 0; i < mShown.Length; i++)
            {
                double wanted = viewModel.Cells[i].Alive ? 0 : Math.Min(MostGrains, helpings[i]); //Hidden underneath a live cell.
                mShown[i] += (wanted - mShown[i]) * catchUp;
                if (Math.Abs(wanted - mShown[i]) < 0.02)
                {
                    mShown[i] = wanted;
                }
            }
            InvalidateVisual();

            if (viewModel.Food.Total == 0 && mShown.All(s => s == 0))
            {
                mIsUpdating = false;
                CompositionTarget.Rendering -= Update;
            }
        }

        protected override void OnRender(DrawingContext drawingContext)
        {
            if (!(DataContext is ViewModelCells viewModel) || mShown.Length != viewModel.Cells.Count)
            {
                return;
            }

            int cellByCell = viewModel.CellByCell;
            double cellSize = (ToView(viewModel, new Point(1, 0)) - ToView(viewModel, new Point(0, 0))).Length;
            for (int i = 0; i < mShown.Length; i++)
            {
                for (int grain = 0; grain < mShown[i]; grain++)
                {
                    Random random = new Random(i * MostGrains + grain); //So that each grain stays in the same place.
                    Point place = ToView(viewModel, new Point(
                        i % cellByCell + 0.15 + 0.7 * random.NextDouble(),
                        i / cellByCell + 0.15 + 0.7 * random.NextDouble()));
                    if (!viewModel.IsMicroscope || Microscope.IsInLens(place))
                    {
                        double radius = cellSize * GrainRadius * (0.8 + 0.4 * random.NextDouble()) * Math.Min(1, mShown[i] - grain);
                        drawingContext.DrawEllipse(Grain, Outline, place, radius, radius);
                    }
                }
            }
        }

        /// <param name="place">In cells, from the top left of the board</param>
        private Point ToView(ViewModelCells viewModel, Point place)
        {
            Point onBoard = (Point)((Vector)place * ViewModelCells.RatioOfCellToCanvas);
            return viewModel.IsMicroscope ? Microscope.FromBoardPosition(onBoard, viewModel.CellByCell) : onBoard;
        }

        private static Brush CreateBrush(Color colour)
        {
            Brush brush = new SolidColorBrush(colour);
            brush.Freeze();
            return brush;
        }

        private static Pen CreatePen(Color colour, double thickness)
        {
            Pen pen = new Pen(CreateBrush(colour), thickness);
            pen.Freeze();
            return pen;
        }
    }
}
