using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using HumanPro.Application;
using HumanPro.Imaging;
using HumanPro.Retouch;
using HumanPro.AI;
namespace HumanPro.Desktop;
internal sealed class MainViewModel:INotifyPropertyChanged
{
 private readonly IImageProcessor _processor;
 private readonly ModelManager _modelManager = new();
 private BitmapSource? _previewImage;
 private string _status="Откройте фотографию, чтобы начать.";
 private string? _currentFile;
 private bool _isBusy;
 public MainViewModel(IImageProcessor processor)
 {
  _processor=processor;
  OpenCommand=new AsyncRelayCommand(OpenAsync,()=>!IsBusy);
  SaveCommand=new AsyncRelayCommand(SaveAsync,()=>PreviewImage is not null&&!IsBusy);
  InstallAiModelCommand=new AsyncRelayCommand(InstallAiModelAsync,()=>!IsBusy);
 }
 public event PropertyChangedEventHandler? PropertyChanged;
 public BitmapSource? PreviewImage {get=>_previewImage;private set{_previewImage=value;OnPropertyChanged();((AsyncRelayCommand)SaveCommand).NotifyCanExecuteChanged();((AsyncRelayCommand)InstallAiModelCommand).NotifyCanExecuteChanged();}}
 public string Status {get=>_status;private set{_status=value;OnPropertyChanged();}}
 public bool IsBusy {get=>_isBusy;private set{_isBusy=value;OnPropertyChanged();((AsyncRelayCommand)OpenCommand).NotifyCanExecuteChanged();((AsyncRelayCommand)SaveCommand).NotifyCanExecuteChanged();}}
 public ICommand OpenCommand{get;}
 public ICommand SaveCommand{get;}
 public ICommand InstallAiModelCommand{get;}
 private async Task InstallAiModelAsync()
 {
  IsBusy=true;
  try
  {
   Status="Загрузка Face Parsing BiSeNet (50,7 МБ)…";
   var path=await _modelManager.InstallAsync(ModelManager.FaceParsingBiSeNet,
    new Progress<double>(p=>Status=$"Загрузка AI-модели: {p:P0}"));
   Status=$"AI-модель установлена и проверена: {Path.GetFileName(path)}. Следующий шаг — подключить сегментацию к маске.";
  }
  catch(Exception ex){Status=$"Не удалось установить AI-модель: {ex.Message}";}
  finally{IsBusy=false;((AsyncRelayCommand)InstallAiModelCommand).NotifyCanExecuteChanged();}
 }
 private Task OpenAsync()=>OpenFileAsync(null);
 public void OpenDroppedFile(string path){if(!IsBusy)_ = OpenFileAsync(path);}
 private async Task OpenFileAsync(string? filePath)
 {
  IsBusy=true;
  string? selectedFile=filePath;
  try
  {
   if(string.IsNullOrWhiteSpace(selectedFile))
   {
    var dialog=new OpenFileDialog{Title="Открыть фотографию",Filter="Изображения|*.jpg;*.jpeg;*.png;*.tif;*.tiff;*.bmp|Все файлы|*.*"};
    if(dialog.ShowDialog()!=true)return;
    selectedFile=dialog.FileName;
   }

   Status="Загрузка и передача изображения в C++ Engine…";
   var result=await Task.Run(() => {
    var decoder=BitmapDecoder.Create(new Uri(selectedFile!),BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
    var frame=decoder.Frames[0]; var converted=new FormatConvertedBitmap(frame,PixelFormats.Bgra32,null,0); converted.Freeze();
    var stride=checked(converted.PixelWidth*4); var pixels=new byte[checked(stride*converted.PixelHeight)]; converted.CopyPixels(pixels,stride,0);
    var request=new ImageProcessingRequest(new PixelBuffer(converted.PixelWidth,converted.PixelHeight,stride,pixels),new RetouchSettings());
    var processed=_processor.Process(request);
    var bitmap=BitmapSource.Create(processed.Width,processed.Height,converted.DpiX,converted.DpiY,PixelFormats.Bgra32,null,processed.Pixels,processed.Stride); bitmap.Freeze();
    return (Bitmap:bitmap,FileName:selectedFile!);
   });
   PreviewImage=result.Bitmap; _currentFile=result.FileName;
   Status=$"Готово: {Path.GetFileName(_currentFile)} — {result.Bitmap.PixelWidth} × {result.Bitmap.PixelHeight}. Native pass-through проверен.";
  }
  catch(Exception ex){Status=$"Ошибка открытия: {ex.Message}";MessageBox.Show($"Не удалось открыть файл:\n{selectedFile ?? "выбранное изображение"}\n\n{ex.Message}","HumanPro — ошибка",MessageBoxButton.OK,MessageBoxImage.Error);}
  finally{IsBusy=false;}
 }
 private async Task SaveAsync()
 {
  IsBusy=true;
  try
  {
   var image=PreviewImage;
   if(image is null)return;
   var defaultName=string.IsNullOrWhiteSpace(_currentFile)
    ? "Image_HumanPro.jpg"
    : Path.GetFileNameWithoutExtension(_currentFile)+"_HumanPro.jpg";
   var dialog=new SaveFileDialog{Title="Сохранить фотографию",FileName=defaultName,Filter="JPEG|*.jpg;*.jpeg|PNG|*.png|TIFF|*.tif;*.tiff",DefaultExt=".jpg",AddExtension=true};
   if(dialog.ShowDialog()!=true)return;

   Status="Сохранение…";
   await Task.Run(() => {
    BitmapEncoder encoder=Path.GetExtension(dialog.FileName).ToLowerInvariant() switch {".png"=>new PngBitmapEncoder(),".tif" or ".tiff"=>new TiffBitmapEncoder(),_=>new JpegBitmapEncoder{QualityLevel=95}};
    encoder.Frames.Add(BitmapFrame.Create(image)); using var stream=File.Create(dialog.FileName); encoder.Save(stream);
   });
   Status=$"Сохранено: {dialog.FileName}";
  }
  catch(Exception ex){Status="Не удалось сохранить изображение.";MessageBox.Show(ex.Message,"HumanPro — ошибка",MessageBoxButton.OK,MessageBoxImage.Error);}
  finally{IsBusy=false;}
 }
 private void OnPropertyChanged([CallerMemberName]string? propertyName=null)=>PropertyChanged?.Invoke(this,new PropertyChangedEventArgs(propertyName));
}
