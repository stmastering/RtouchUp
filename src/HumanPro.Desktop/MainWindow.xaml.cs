using System.Windows;
using System.Windows.Input;
using HumanPro.NativeAPI;
namespace HumanPro.Desktop;
public partial class MainWindow:Window
{
 private Point _dragStart;
 private double _panStartX,_panStartY;
 private bool _isPanning;
 public MainWindow(){InitializeComponent();DataContext=new MainViewModel(new NativeImageProcessor());}
 private void Image_PreviewMouseWheel(object sender,System.Windows.Input.MouseWheelEventArgs e)
 {
  ((MainViewModel)DataContext).ChangeZoom(e.Delta);
  e.Handled=true;
 }
 private void Image_MouseLeftButtonDown(object sender,MouseButtonEventArgs e)
 {
  var vm=(MainViewModel)DataContext;
  if(vm.ZoomScale<=1.0)return;
  _isPanning=true;_dragStart=e.GetPosition(this);_panStartX=vm.PanX;_panStartY=vm.PanY;
  ((UIElement)sender).CaptureMouse();((FrameworkElement)sender).Cursor=Cursors.Hand;e.Handled=true;
 }
 private void Image_MouseMove(object sender,MouseEventArgs e)
 {
  if(!_isPanning)return;
  var vm=(MainViewModel)DataContext;var point=e.GetPosition(this);
  vm.SetPan(_panStartX+point.X-_dragStart.X,_panStartY+point.Y-_dragStart.Y);
 }
 private void Image_MouseLeftButtonUp(object sender,MouseButtonEventArgs e)
 {
  if(!_isPanning)return;_isPanning=false;((UIElement)sender).ReleaseMouseCapture();((FrameworkElement)sender).Cursor=Cursors.Arrow;e.Handled=true;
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
