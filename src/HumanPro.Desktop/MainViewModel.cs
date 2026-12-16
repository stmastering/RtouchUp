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
using HumanPro.Masks;
using HumanPro.AI;
namespace HumanPro.Desktop;
internal sealed class MainViewModel:INotifyPropertyChanged
{
 private readonly IImageProcessor _processor;
 private readonly ModelManager _modelManager = new();
 private BitmapSource? _previewImage;
 private BitmapSource? _originalImage;
 private bool _showOriginal;
 private double _zoomScale=1.0;
 private double _panX,_panY;
 private BitmapSource? _maskImage;
 private bool _showMask;
 private readonly Stack<BitmapSource> _undoStack=new();
 private string _status="Откройте фотографию, чтобы начать.";
 private string? _currentFile;
 private bool _isBusy;
 public MainViewModel(IImageProcessor processor)
 {
  _processor=processor;
  OpenCommand=new AsyncRelayCommand(OpenAsync,()=>!IsBusy);
  SaveCommand=new AsyncRelayCommand(SaveAsync,()=>PreviewImage is not null&&!IsBusy);
  InstallAiModelCommand=new AsyncRelayCommand(InstallAiModelAsync,()=>!IsBusy);
  AutoSkinSmoothingCommand=new AsyncRelayCommand(AutoSkinSmoothingAsync,()=>PreviewImage is not null&&!IsBusy);
  UndoCommand=new AsyncRelayCommand(()=>{Undo();return Task.CompletedTask;},()=>_undoStack.Count>0&&!IsBusy);
  BeforeAfterCommand=new AsyncRelayCommand(()=>{ShowMask=false;ShowOriginal=!ShowOriginal;return Task.CompletedTask;},()=>PreviewImage is not null&&!IsBusy);
  ToggleMaskCommand=new AsyncRelayCommand(()=>{ShowOriginal=false;ShowMask=!ShowMask;return Task.CompletedTask;},()=>HasMask&&!IsBusy);
 }
 public event PropertyChangedEventHandler? PropertyChanged;
 public BitmapSource? PreviewImage {get=>_previewImage;private set{_previewImage=value;OnPropertyChanged();OnPropertyChanged(nameof(DisplayImage));((AsyncRelayCommand)SaveCommand).NotifyCanExecuteChanged();((AsyncRelayCommand)InstallAiModelCommand).NotifyCanExecuteChanged();((AsyncRelayCommand)AutoSkinSmoothingCommand).NotifyCanExecuteChanged();((AsyncRelayCommand)UndoCommand).NotifyCanExecuteChanged();((AsyncRelayCommand)BeforeAfterCommand).NotifyCanExecuteChanged();}}
 public BitmapSource? DisplayImage=>ShowMask?_maskImage:ShowOriginal?_originalImage:PreviewImage;
 public bool HasMask=>_maskImage is not null;
 public string MaskButtonText=>ShowMask?"Показать фото":"Показать маску";
 public double PanX {get=>_panX;private set{_panX=value;OnPropertyChanged();}}
 public double PanY {get=>_panY;private set{_panY=value;OnPropertyChanged();}}
 public void SetPan(double x,double y){PanX=x;PanY=y;}
 public bool ShowOriginal {get=>_showOriginal;private set{_showOriginal=value;OnPropertyChanged();OnPropertyChanged(nameof(DisplayImage));OnPropertyChanged(nameof(BeforeAfterButtonText));}}
 public bool ShowMask {get=>_showMask;private set{_showMask=value;OnPropertyChanged();OnPropertyChanged(nameof(DisplayImage));OnPropertyChanged(nameof(MaskButtonText));}}
 public string BeforeAfterButtonText=>ShowOriginal?"Показать ПОСЛЕ":"Показать ДО";
 public double ZoomScale {get=>_zoomScale;private set{_zoomScale=Math.Clamp(value,0.1,8.0);OnPropertyChanged();OnPropertyChanged(nameof(ZoomLabel));}}
 public string ZoomLabel=>$"Масштаб: {ZoomScale:P0}";
 public void ChangeZoom(int wheelDelta){ZoomScale=wheelDelta>0?ZoomScale*1.15:ZoomScale/1.15;if(ZoomScale<=1.0){PanX=0;PanY=0;}}
 public string Status {get=>_status;private set{_status=value;OnPropertyChanged();}}
 public bool IsBusy {get=>_isBusy;private set{_isBusy=value;OnPropertyChanged();((AsyncRelayCommand)OpenCommand).NotifyCanExecuteChanged();((AsyncRelayCommand)SaveCommand).NotifyCanExecuteChanged();((AsyncRelayCommand)InstallAiModelCommand).NotifyCanExecuteChanged();((AsyncRelayCommand)AutoSkinSmoothingCommand).NotifyCanExecuteChanged();((AsyncRelayCommand)UndoCommand).NotifyCanExecuteChanged();((AsyncRelayCommand)BeforeAfterCommand).NotifyCanExecuteChanged();((AsyncRelayCommand)ToggleMaskCommand).NotifyCanExecuteChanged();}}
 public ICommand OpenCommand{get;}
 public ICommand SaveCommand{get;}
 public ICommand InstallAiModelCommand{get;}
 public ICommand AutoSkinSmoothingCommand{get;}
 public ICommand UndoCommand{get;}
 public ICommand BeforeAfterCommand{get;}
 public ICommand ToggleMaskCommand{get;}
 private void Undo(){if(_undoStack.Count==0)return;ShowOriginal=false;PreviewImage=_undoStack.Pop();Status="Последнее действие отменено.";((AsyncRelayCommand)UndoCommand).NotifyCanExecuteChanged();}
 private async Task InstallAiModelAsync()
 {
  IsBusy=true;
  try
  {
   var models=new[]{ModelManager.UltraFaceRfb320,ModelManager.FaceParsingBiSeNet};
   foreach(var model in models)
   {
    if(await _modelManager.IsInstalledAsync(model)) continue;
    Status=$"Загрузка {model.DisplayName}…";
    await _modelManager.InstallAsync(model,new Progress<double>(p=>Status=$"{model.DisplayName}: {p:P0}"));
   }
   Status="Обе AI-модели установлены и проверены. Можно запускать маску кожи и сглаживание.";
  }
  catch(Exception ex){Status=$"Не удалось установить AI-модели: {ex.Message}";}
  finally{IsBusy=false;((AsyncRelayCommand)InstallAiModelCommand).NotifyCanExecuteChanged();((AsyncRelayCommand)AutoSkinSmoothingCommand).NotifyCanExecuteChanged();}
 }
 private async Task AutoSkinSmoothingAsync()
 {
  var image=PreviewImage;
  if(image is null)return;
  IsBusy=true;
  try
  {
   var detectorPath=_modelManager.GetModelPath(ModelManager.UltraFaceRfb320);
   var parserPath=_modelManager.GetModelPath(ModelManager.FaceParsingBiSeNet);
   if(!await _modelManager.IsInstalledAsync(ModelManager.UltraFaceRfb320) ||
      !await _modelManager.IsInstalledAsync(ModelManager.FaceParsingBiSeNet))
    throw new InvalidOperationException("Сначала установите обе AI-модели.");
   var converted=new FormatConvertedBitmap(image,PixelFormats.Bgra32,null,0);
   converted.Freeze();
   var stride=checked(converted.PixelWidth*4);
   var bgra=new byte[checked(stride*converted.PixelHeight)];
   converted.CopyPixels(bgra,stride,0);
   Status="Обнаружение лиц и построение маски кожи…";
   var processed=await Task.Run(() =>
   {
    var width=converted.PixelWidth; var height=converted.PixelHeight;
    var rgb=new byte[checked(width*height*3)];
    for(var i=0;i<width*height;i++)
    {
     rgb[i*3]=bgra[i*4+2]; rgb[i*3+1]=bgra[i*4+1]; rgb[i*3+2]=bgra[i*4];
    }
    using var detector=new FaceDetectionSession(detectorPath);
    using var parser=new FaceParsingSession(parserPath);
    var maskValues=parser.CreateSkinMask(rgb,width,height,detector);
    var selected=maskValues.Count(x=>x!=0);
    if(selected==0) throw new InvalidOperationException("Лица не обнаружены или маска кожи пуста. Проверьте освещение и установку моделей.");
    var source=new PixelBuffer(width,height,stride,bgra);
    var request=new ImageProcessingRequest(source,new RetouchSettings(CleanupStrength:0.65,SmoothingStrength:0.20),new MaskBuffer(width,height,maskValues));
    var output=_processor.Process(request);
    return (Output:output,FacePixels:selected,Mask:maskValues);
   });
   var bitmap=BitmapSource.Create(processed.Output.Width,processed.Output.Height,image.DpiX,image.DpiY,
    PixelFormats.Bgra32,null,processed.Output.Pixels,processed.Output.Stride);
   bitmap.Freeze();
   var maskBgra=new byte[checked(processed.Mask.Length*4)];
   for(var i=0;i<processed.Mask.Length;i++){var value=processed.Mask[i];maskBgra[i*4]=value;maskBgra[i*4+1]=value;maskBgra[i*4+2]=value;maskBgra[i*4+3]=255;}
   var maskBitmap=BitmapSource.Create(image.PixelWidth,image.PixelHeight,image.DpiX,image.DpiY,PixelFormats.Bgra32,null,maskBgra,image.PixelWidth*4);maskBitmap.Freeze();
   _maskImage=maskBitmap;OnPropertyChanged(nameof(HasMask));OnPropertyChanged(nameof(DisplayImage));OnPropertyChanged(nameof(MaskButtonText));((AsyncRelayCommand)ToggleMaskCommand).NotifyCanExecuteChanged();
   _undoStack.Push(image); ShowOriginal=false; ShowMask=false; PreviewImage=bitmap; ((AsyncRelayCommand)UndoCommand).NotifyCanExecuteChanged();
   Status=$"Экспериментальная локальная коррекция мелких цветовых дефектов и мягкое сглаживание применены по маске кожи. Пикселей маски: {processed.FacePixels:N0}. Коррекция тона и кругов под глазами пока не реализована.";
  }
  catch(Exception ex){Status=$"Автосглаживание не выполнено: {ex.Message}";}
  finally{IsBusy=false;((AsyncRelayCommand)AutoSkinSmoothingCommand).NotifyCanExecuteChanged();}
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
   _undoStack.Clear(); _originalImage=result.Bitmap; _maskImage=null;OnPropertyChanged(nameof(HasMask));((AsyncRelayCommand)ToggleMaskCommand).NotifyCanExecuteChanged();ShowMask=false;ShowOriginal=false; ZoomScale=1.0;PanX=0;PanY=0; PreviewImage=result.Bitmap; _currentFile=result.FileName; ((AsyncRelayCommand)UndoCommand).NotifyCanExecuteChanged();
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