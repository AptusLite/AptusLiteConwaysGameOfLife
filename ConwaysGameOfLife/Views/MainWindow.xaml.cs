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
using ConwaysGameOfLife.ViewModels;

namespace ConwaysGameOfLife
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        public MainWindow()
        {
            InitializeComponent();
        }

        private void Board_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            board.CaptureMouse(); //Keep receiving mouse moves until the button is released.
            ((ViewModelCells)DataContext).StartDrawing(e.GetPosition(board));
        }

        private void Board_MouseMove(object sender, MouseEventArgs e)
        {
            if (board.IsMouseCaptured)
            {
                ((ViewModelCells)DataContext).ContinueDrawing(e.GetPosition(board));
            }
        }

        private void Board_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            board.ReleaseMouseCapture();
        }
    }
}
