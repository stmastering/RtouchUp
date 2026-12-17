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
 private void ShowAbout_Click(object sender,RoutedEventArgs e)
 {
  MessageBox.Show("Human Pro — приложение для профессиональной ретуши портретных фотографий.\n\nИнструменты: просмотр и сравнение До/После, AI-сглаживание кожи с настройкой силы, фотолента, отмена и сохранение результата.\n\nОбработка выполняется локально на компьютере.", "О программе Human Pro", MessageBoxButton.OK, MessageBoxImage.Information);
 }
 private void PhotoStrip_PreviewMouseWheel(object sender,MouseWheelEventArgs e)
 {
  var scrollViewer=FindVisualChild<System.Windows.Controls.ScrollViewer>(PhotoStripList);
  if(scrollViewer is null)return;
  scrollViewer.ScrollToHorizontalOffset(scrollViewer.HorizontalOffset-e.Delta);
  e.Handled=true;
 }
 private static T? FindVisualChild<T>(DependencyObject parent) where T:DependencyObject
 {
  for(int i=0;i<System.Windows.Media.VisualTreeHelper.GetChildrenCount(parent);i++)
  {
   var child=System.Windows.Media.VisualTreeHelper.GetChild(parent,i);
   if(child is T match)return match;
   var nested=FindVisualChild<T>(child);
   if(nested is not null)return nested;
  }
  return null;
 }
 private void PhotoStrip_SelectionChanged(object sender,System.Windows.Controls.SelectionChangedEventArgs e)
 {
  if(sender is System.Windows.Controls.ListBox list && list.SelectedItem is not null) list.ScrollIntoView(list.SelectedItem);
 }
 private void PhotoThumbnail_PreviewMouseLeftButtonDown(object sender,MouseButtonEventArgs e)
 {
  if((Keyboard.Modifiers & ModifierKeys.Control)==0)return;
  if(sender is FrameworkElement { DataContext: PhotoEntry photo })
  {
   photo.IsRetouchSelected=!photo.IsRetouchSelected;
   e.Handled=true;
  }
 }
 private void ClosePhoto_Click(object sender,RoutedEventArgs e)
 {
  if(sender is FrameworkElement { DataContext: PhotoEntry photo } && DataContext is MainViewModel vm) vm.ClosePhoto(photo);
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
  ((MainViewModel)DataContext).OpenDroppedFiles(files);
 }
}
