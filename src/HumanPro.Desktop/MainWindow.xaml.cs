using System.Windows;
using HumanPro.NativeAPI;
namespace HumanPro.Desktop;
public partial class MainWindow:Window
{
 public MainWindow(){InitializeComponent();DataContext=new MainViewModel(new NativeImageProcessor());}
 private void Image_PreviewMouseWheel(object sender,System.Windows.Input.MouseWheelEventArgs e)
 {
  ((MainViewModel)DataContext).ChangeZoom(e.Delta);
  e.Handled=true;
 }
 private void Window_DragOver(object sender,DragEventArgs e)
 {
  e.Effects=e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None;
  e.Handled=true;
 }
 private void Window_Drop(object sender,DragEventArgs e)
 {
  if(!e.Data.GetDataPresent(DataFormats.FileDrop))return;
  if(e.Data.GetData(DataFormats.FileDrop) is not string[] files || files.Length==0)return;
  var file=files[0];
  var extension=System.IO.Path.GetExtension(file).ToLowerInvariant();
  if(extension is ".jpg" or ".jpeg" or ".png" or ".tif" or ".tiff" or ".bmp")
   ((MainViewModel)DataContext).OpenDroppedFile(file);
 }
}
