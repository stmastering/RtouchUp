using System.Windows;
using HumanPro.NativeAPI;
namespace HumanPro.Desktop;
public partial class MainWindow:Window
{
 public MainWindow(){InitializeComponent();DataContext=new MainViewModel(new NativeImageProcessor());}
}
