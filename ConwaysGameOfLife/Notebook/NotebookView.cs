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
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace ConwaysGameOfLife.Notebook
{
    /// <summary>
    /// Draws the lab notebook: a spiral bound page, with what is in the dish and a diary of what has happened.
    /// </summary>
    public class NotebookView : FrameworkElement
    {
        private const double LineSpacing = 20;
        private const double TallestRow = 34;       //For each species. Shorter if there are many to fit in.
        private const double RoomForSpecies = 232;
        private const double GraphHeight = 46;
        private const int ShortestGraph = 60;       //Generations across the page, so that a new line starts small and grows.
        private const double RedLine = 30;          //From the edge of the paper to the red line.
        private const double TextLeft = 38;

        private static readonly Typeface Handwriting = new Typeface(
            new FontFamily("Segoe Print, Ink Free, Comic Sans MS"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
        private static readonly Typeface HeavyHandwriting = new Typeface(
            new FontFamily("Segoe Print, Ink Free, Comic Sans MS"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
        private static readonly Brush Ink = CreateBrush(Color.FromRgb(38, 52, 104));
        private static readonly Brush RedInk = CreateBrush(Color.FromRgb(176, 44, 40));
        private static readonly Brush Pencil = CreateBrush(Color.FromRgb(84, 80, 84));
        private static readonly Brush Highlighter = CreateBrush(Color.FromArgb(120, 255, 232, 60));
        private static readonly Brush FoodBrush = CreateBrush(Color.FromRgb(226, 150, 30));
        private static readonly Brush CellBrush = CreateBrush(Color.FromArgb(60, 176, 60, 44));

        public static readonly DependencyProperty PageProperty = DependencyProperty.Register(
            "Page", typeof(Page), typeof(NotebookView), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

        public Page Page
        {
            get { return (Page)GetValue(PageProperty); }
            set { SetValue(PageProperty, value); }
        }

        public static readonly DependencyProperty PointedSpeciesProperty = DependencyProperty.Register(
            "PointedSpecies", typeof(Species), typeof(NotebookView), new FrameworkPropertyMetadata(null,
                FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

        /// <summary>
        /// The species that the mouse is pointing at, or null.
        /// </summary>
        public Species PointedSpecies
        {
            get { return (Species)GetValue(PointedSpeciesProperty); }
            set { SetValue(PointedSpeciesProperty, value); }
        }

        private readonly List<(Rect Area, Species Species)> mRows = new List<(Rect, Species)>(); //Where each species is on the page.
        private Drawing mPaper = null; //Drawn once, as it never changes.
        private Size mPaperSize;

        protected override void OnMouseMove(MouseEventArgs e)
        {
            //Only when the mouse moves, so that it stays on the same species if the list changes underneath it.
            SetCurrentValue(PointedSpeciesProperty, GetSpeciesAt(e.GetPosition(this)));
            Cursor = PointedSpecies == null ? null : Cursors.Hand;
        }

        protected override void OnMouseLeave(MouseEventArgs e)
        {
            SetCurrentValue(PointedSpeciesProperty, null);
        }

        private Species GetSpeciesAt(Point position)
        {
            return mRows.Find(row => row.Area.Contains(position)).Species;
        }

        protected override void OnRender(DrawingContext drawingContext)
        {
            if (mPaper == null || mPaperSize != RenderSize)
            {
                mPaperSize = RenderSize;
                mPaper = CreatePaper();
            }
            drawingContext.DrawDrawing(mPaper);

            if (Page == null)
            {
                return;
            }

            DrawText(drawingContext, "Lab Notebook", TextLeft, 2, 17, Ink, HeavyHandwriting);
            DrawText(drawingContext, "Dish: " + (Page.Dish ?? "unnamed sample"), TextLeft, 27, 11, Pencil, Handwriting);
            double y = DrawSpecies(drawingContext, 56);
            DrawObservations(drawingContext, y + 6, ActualHeight - 128);
            DrawGraph(drawingContext, new Rect(TextLeft + 4, ActualHeight - 106, ActualWidth - TextLeft - 18, GraphHeight));
            DrawText(drawingContext, "Most alive: " + Page.MostAlive, TextLeft, ActualHeight - 52, 11.5, Pencil, Handwriting, -3);
            DrawText(drawingContext, "Species found: " + Page.SpeciesFound + " of " + SpeciesCatalogue.All.Count,
                TextLeft, ActualHeight - 31, 11.5, Pencil, Handwriting, -2);
        }

        /// <returns>Where to carry on writing</returns>
        private double DrawSpecies(DrawingContext drawingContext, double y)
        {
            double rowHeight = Math.Min(TallestRow, RoomForSpecies / Math.Max(1, Page.InDish.Count));
            double fontSize = Math.Min(13.5, rowHeight * 0.6);
            mRows.Clear();
            foreach (Count count in Page.InDish)
            {
                Rect row = new Rect(RedLine, y, ActualWidth - RedLine, rowHeight);
                mRows.Add((row, count.Species));
                if (count.Species == PointedSpecies)
                {
                    double stroke = Math.Min(24, rowHeight);
                    drawingContext.DrawRectangle(Highlighter, null, new Rect(78, y + (rowHeight - stroke) / 2, ActualWidth - 84, stroke));
                }

                double textTop = y + (rowHeight - fontSize * 1.75) / 2;
                DrawSketch(drawingContext, count.Species, new Point(56, y + rowHeight / 2), new Size(36, rowHeight - 7));
                DrawText(drawingContext, count.Species.Name, 82, textTop, fontSize, Ink, Handwriting, 0, ActualWidth - 82 - 42);
                DrawText(drawingContext, "x " + count.Number, ActualWidth - 38, textTop, fontSize, RedInk, HeavyHandwriting);
                y += rowHeight;
            }

            string rest = Page.Changing > 0 ? "+ " + Page.Changing + " unidentified..."
                : Page.InDish.Count == 0 ? "Nothing to see yet..."
                : null;
            if (rest != null)
            {
                DrawText(drawingContext, rest, TextLeft + 2, y, 11.5, Pencil, Handwriting);
            }
            return y + LineSpacing;
        }

        private void DrawObservations(DrawingContext drawingContext, double y, double bottom)
        {
            DrawText(drawingContext, "Observations", TextLeft, y, 14, Ink, HeavyHandwriting);
            drawingContext.DrawLine(new Pen(Ink, 1.2), new Point(TextLeft, y + 25), new Point(TextLeft + 104, y + 23));
            y += 28;

            int lines = Math.Max(1, (int)((bottom - y) / LineSpacing));
            foreach (Observation observation in Page.Observations.TakeLast(lines))
            {
                DrawText(drawingContext, observation.Generation.ToString(), RedLine + 5, y, 11, RedInk, Handwriting, 0, 30);
                DrawText(drawingContext, observation.Text, RedLine + 38, y, 11.5, Ink, Handwriting, 0, ActualWidth - RedLine - 44);
                y += LineSpacing;
            }
        }

        /// <summary>
        /// The population from generation 0 until now, in pencil.
        /// </summary>
        private void DrawGraph(DrawingContext drawingContext, Rect area)
        {
            Graph graph = Page.Graph;
            Pen axis = new Pen(Pencil, 1);
            drawingContext.DrawLine(axis, new Point(area.Left, area.Top - 2), new Point(area.Left - 1, area.Bottom + 3));
            drawingContext.DrawLine(axis, new Point(area.Left - 4, area.Bottom), new Point(area.Right, area.Bottom + 1));
            DrawText(drawingContext, "Population", area.Left - 2, area.Top - 20, 10, Pencil, Handwriting);

            double perGeneration = area.Width / Math.Max(ShortestGraph, graph.LastGeneration);
            int highest = Math.Max(1, graph.Populations.DefaultIfEmpty().Max());
            List<Point> points = graph.Populations.Select((population, i) => new Point(
                area.Left + Math.Min(i * graph.GenerationsEach, graph.LastGeneration) * perGeneration,
                area.Bottom - population * area.Height / highest)).ToList();
            if (points.Count > 1)
            {
                StreamGeometry line = new StreamGeometry();
                using (StreamGeometryContext shape = line.Open())
                {
                    shape.BeginFigure(points[0], false, false);
                    shape.PolyLineTo(points.Skip(1).ToList(), true, true);
                }
                drawingContext.DrawGeometry(null, new Pen(Pencil, 1.3) { LineJoin = PenLineJoin.Round }, line);
            }

            foreach (var (generation, mark) in graph.Marks)
            {
                DrawMark(drawingContext, mark, new Point(area.Left + generation * perGeneration, area.Bottom));
            }
        }

        /// <summary>
        /// A golden grain for food, or a red bolt for a spark.
        /// </summary>
        private static void DrawMark(DrawingContext drawingContext, Mark mark, Point place)
        {
            if (mark == Mark.Fed)
            {
                drawingContext.DrawEllipse(FoodBrush, new Pen(Pencil, 0.7), place, 3, 3);
                return;
            }

            StreamGeometry bolt = new StreamGeometry();
            using (StreamGeometryContext shape = bolt.Open())
            {
                shape.BeginFigure(place + new Vector(2, -8), false, false);
                shape.PolyLineTo(new[] { place + new Vector(-2.5, -1), place + new Vector(2.5, -2), place + new Vector(-1.5, 5) }, true, true);
            }
            drawingContext.DrawGeometry(null, new Pen(RedInk, 1.6), bolt);
        }

        /// <summary>
        /// A quick sketch of a species, a little uneven as if done by hand.
        /// </summary>
        private static void DrawSketch(DrawingContext drawingContext, Species species, Point centre, Size room)
        {
            int width = species.Cells.Max(c => c.X) + 1;
            int height = species.Cells.Max(c => c.Y) + 1;
            double size = Math.Min(6.2, Math.Min(room.Width / width, room.Height / height));
            Pen pen = new Pen(Pencil, Math.Min(1, size * 0.2));
            Random random = new Random(species.Cells.Count); //So that it is always sketched the same way.
            foreach (var (x, y) in species.Cells)
            {
                Point place = new Point(
                    centre.X + (x + 0.5 - width / 2.0 + (random.NextDouble() - 0.5) * 0.14) * size,
                    centre.Y + (y + 0.5 - height / 2.0 + (random.NextDouble() - 0.5) * 0.14) * size);
                drawingContext.DrawEllipse(CellBrush, pen, place, size * 0.5, size * 0.48);
            }
        }

        /// <param name="turn">Degrees</param>
        /// <param name="room">Writes smaller if the text is wider than this</param>
        private void DrawText(DrawingContext drawingContext, string text, double x, double y, double size, Brush brush, Typeface typeface,
            double turn = 0, double room = double.MaxValue)
        {
            FormattedText formatted = new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, typeface, size, brush,
                VisualTreeHelper.GetDpi(this).PixelsPerDip);
            if (formatted.Width > room)
            {
                double smaller = size * room / formatted.Width;
                y += (size - smaller) * 0.9; //Stay on the same line.
                formatted.SetFontSize(smaller);
            }
            drawingContext.PushTransform(new RotateTransform(turn, x, y));
            drawingContext.DrawText(formatted, new Point(x, y));
            drawingContext.Pop();
        }

        private Drawing CreatePaper()
        {
            DrawingGroup paper = new DrawingGroup();
            using (DrawingContext context = paper.Open())
            {
                double width = ActualWidth;
                double height = ActualHeight;
                context.DrawRectangle(CreateBrush(Color.FromArgb(90, 0, 0, 0)), null, new Rect(4, 4, width, height)); //Shadow.
                context.DrawRectangle(new LinearGradientBrush(Color.FromRgb(252, 246, 226), Color.FromRgb(240, 229, 200), 70), null, new Rect(0, 0, width, height));

                Pen line = new Pen(CreateBrush(Color.FromArgb(70, 90, 140, 190)), 0.8);
                for (double y = 46; y < height - 6; y += LineSpacing)
                {
                    context.DrawLine(line, new Point(0, y), new Point(width, y));
                }
                context.DrawLine(new Pen(CreateBrush(Color.FromArgb(120, 210, 80, 80)), 1), new Point(RedLine, 0), new Point(RedLine, height));

                Point coffee = new Point(width - 42, height - 54);
                context.DrawEllipse(CreateBrush(Color.FromArgb(26, 120, 70, 20)), new Pen(CreateBrush(Color.FromArgb(46, 120, 70, 20)), 2.5), coffee, 27, 26);

                Pen wire = new Pen(CreateBrush(Color.FromRgb(168, 168, 176)), 2);
                for (double y = 14; y < height - 8; y += 24)
                {
                    context.DrawEllipse(CreateBrush(Color.FromRgb(40, 26, 26)), null, new Point(11, y), 4, 4);
                    StreamGeometry loop = new StreamGeometry();
                    using (StreamGeometryContext shape = loop.Open())
                    {
                        shape.BeginFigure(new Point(11, y), false, false);
                        shape.BezierTo(new Point(4, y - 9), new Point(-7, y - 6), new Point(-5, y + 2), true, true);
                    }
                    context.DrawGeometry(null, wire, loop);
                }
            }
            paper.Freeze();
            return paper;
        }

        private static Brush CreateBrush(Color colour)
        {
            Brush brush = new SolidColorBrush(colour);
            brush.Freeze();
            return brush;
        }
    }
}
