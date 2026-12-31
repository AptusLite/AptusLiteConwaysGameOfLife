using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;
using ConwaysGameOfLife.Core;
using ConwaysGameOfLife.ViewModels;

namespace ConwaysGameOfLife
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        private const double NotebookWidth = 236; //The same as in MainWindow.xaml.
        private const double CoreWidth = 113;

        public MainWindow()
        {
            InitializeComponent();
            ViewModelCells viewModel = (ViewModelCells)DataContext;
            viewModel.SparkStruck += strikes =>
                lightning.Strike(strikes.Select(s => microscope.FromBoardPosition(s, viewModel.CellByCell)).ToList());
            viewModel.PropertyChanged += (sender, e) =>
            {
                if (e.PropertyName == "IsNotebookOpen")
                {
                    Width += viewModel.IsNotebookOpen ? NotebookWidth : -NotebookWidth;
                }
                if (e.PropertyName == "IsCoreOpen")
                {
                    Width += viewModel.IsCoreOpen ? CoreWidth : -CoreWidth;
                }
            };
        }

        private void Core_LayerChosen(Core.Layer layer)
        {
            ((ViewModelCells)DataContext).TravelTo(layer);
        }

        private void Board_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            ((UIElement)sender).CaptureMouse(); //Keep receiving mouse moves until the button is released.
            ((ViewModelCells)DataContext).StartDrawing(GetBoardPosition(sender, e));
        }

        private void Board_MouseMove(object sender, MouseEventArgs e)
        {
            if (!((UIElement)sender).IsMouseCaptured)
            {
                return;
            }

            bool isInView = sender != microscope || microscope.IsInLens(e.GetPosition(microscope));
            if (isInView)
            {
                ((ViewModelCells)DataContext).ContinueDrawing(GetBoardPosition(sender, e));
            }
            else
            {
                ((ViewModelCells)DataContext).SkipDrawing(GetBoardPosition(sender, e));
            }
        }

        private void Board_MouseRightButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (sender != microscope || microscope.IsInLens(e.GetPosition(microscope)))
            {
                ((ViewModelCells)DataContext).Feed(GetBoardPosition(sender, e));
            }
        }

        private Point GetBoardPosition(object sender, MouseEventArgs e)
        {
            return sender == microscope
                ? microscope.ToBoardPosition(e.GetPosition(microscope), ((ViewModelCells)DataContext).CellByCell)
                : e.GetPosition(board);
        }

        private void Board_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            ((UIElement)sender).ReleaseMouseCapture();
        }
    }
}
