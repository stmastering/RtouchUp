using System.ComponentModel;
using System.Collections.ObjectModel;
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
 private Stack<BitmapSource> _undoStack=new();
 private string _status="Откройте фотографию, чтобы начать.";
 private string? _currentFile;
 public ObservableCollection<PhotoEntry> Photos { get; } = new();
 public bool IsAllPhotosSelected
 {
  get=>Photos.Count>0 && Photos.All(p=>p.IsRetouchSelected);
  set { foreach(var photo in Photos) photo.IsRetouchSelected=value; OnPropertyChanged(); OnPropertyChanged(nameof(SelectedPhotoCount)); }
 }
 public int SelectedPhotoCount=>Photos.Count(p=>p.IsRetouchSelected);
 private void OnPhotoSelectionChanged(object? sender,PropertyChangedEventArgs e)
 {
  if(e.PropertyName==nameof(PhotoEntry.IsRetouchSelected))
  { OnPropertyChanged(nameof(IsAllPhotosSelected)); OnPropertyChanged(nameof(SelectedPhotoCount)); }
 }
 private PhotoEntry? _selectedPhoto;
 public PhotoEntry? SelectedPhoto { get=>_selectedPhoto; set { if(ReferenceEquals(_selectedPhoto,value))return; _selectedPhoto=value; OnPropertyChanged(); if(value is not null) ActivatePhoto(value); } }
 private bool _isBusy;
 private bool _isExporting;
 private int _exportProgress;
 private string _selectedExportFormat="jpg";
 public bool IsExporting { get=>_isExporting; private set { _isExporting=value; OnPropertyChanged(); } }
 public int ExportProgress { get=>_exportProgress; private set { _exportProgress=value; OnPropertyChanged(); } }
 public string SelectedExportFormat { get=>_selectedExportFormat; set { _selectedExportFormat=value; OnPropertyChanged(); } }
 private double _retouchStrengthPercent=70;
 public double RetouchStrengthPercent { get=>_retouchStrengthPercent; set { var next=Math.Clamp(value,0,100); if(Math.Abs(_retouchStrengthPercent-next)<0.001)return; _retouchStrengthPercent=next; if(SelectedPhoto is { } current) current.RetouchStrengthPercent=next; OnPropertyChanged(); OnPropertyChanged(nameof(RetouchStrengthLabel)); OnPropertyChanged(nameof(RetouchStrengthOpacity)); } }
 public string RetouchStrengthLabel=>$"Сила ретуши: {RetouchStrengthPercent:0}%";
 public double RetouchStrengthOpacity=>RetouchStrengthPercent/100.0;
 public BitmapSource? OriginalDisplayImage=>_originalImage??PreviewImage;
 public Brush BeforeAfterButtonBackground=>ShowOriginal?new SolidColorBrush(Color.FromRgb(52,58,67)):new SolidColorBrush(Color.FromRgb(242,140,40));
 public MainViewModel(IImageProcessor processor)
 {
  _processor=processor;
  OpenCommand=new AsyncRelayCommand(OpenAsync,()=>!IsBusy);
  SaveCommand=new AsyncRelayCommand(SaveAsync,()=>PreviewImage is not null&&!IsBusy);
  AutoSkinSmoothingCommand=new AsyncRelayCommand(ProcessSelectedPhotosAsync,()=>PreviewImage is not null&&!IsBusy);
  UndoCommand=new AsyncRelayCommand(()=>{Undo();return Task.CompletedTask;},()=>_undoStack.Count>0&&!IsBusy);
  BeforeAfterCommand=new AsyncRelayCommand(()=>{ShowMask=false;ShowOriginal=!ShowOriginal;return Task.CompletedTask;},()=>PreviewImage is not null&&!IsBusy);
  ToggleMaskCommand=new AsyncRelayCommand(()=>{ShowOriginal=false;ShowMask=!ShowMask;return Task.CompletedTask;},()=>HasMask&&!IsBusy);
 }
 public event PropertyChangedEventHandler? PropertyChanged;
 public BitmapSource? PreviewImage {get=>_previewImage;private set{_previewImage=value;OnPropertyChanged();OnPropertyChanged(nameof(DisplayImage));OnPropertyChanged(nameof(OriginalDisplayImage));((AsyncRelayCommand)SaveCommand).NotifyCanExecuteChanged();((AsyncRelayCommand)AutoSkinSmoothingCommand).NotifyCanExecuteChanged();((AsyncRelayCommand)UndoCommand).NotifyCanExecuteChanged();((AsyncRelayCommand)BeforeAfterCommand).NotifyCanExecuteChanged();}}
 public BitmapSource? DisplayImage=>ShowMask?_maskImage:ShowOriginal?_originalImage:PreviewImage;
 public bool HasMask=>_maskImage is not null;
 public string MaskButtonText=>ShowMask?"Показать фото":"Показать маску";
 public double PanX {get=>_panX;private set{_panX=value;OnPropertyChanged();}}
 public double PanY {get=>_panY;private set{_panY=value;OnPropertyChanged();}}
 public void SetPan(double x,double y){PanX=x;PanY=y;}
 public bool ShowOriginal {get=>_showOriginal;private set{_showOriginal=value;OnPropertyChanged();OnPropertyChanged(nameof(DisplayImage));OnPropertyChanged(nameof(BeforeAfterButtonText));OnPropertyChanged(nameof(BeforeAfterButtonBackground));}}
 public bool ShowMask {get=>_showMask;private set{_showMask=value;OnPropertyChanged();OnPropertyChanged(nameof(DisplayImage));OnPropertyChanged(nameof(MaskButtonText));}}
 public string BeforeAfterButtonText=>ShowOriginal?"Показать ПОСЛЕ":"Показать ДО";
 public double ZoomScale {get=>_zoomScale;private set{_zoomScale=Math.Clamp(value,0.1,8.0);OnPropertyChanged();OnPropertyChanged(nameof(ZoomLabel));}}
 public string ZoomLabel=>$"Масштаб: {ZoomScale:P0}";
 public void ChangeZoom(int wheelDelta){ZoomScale=wheelDelta>0?ZoomScale*1.15:ZoomScale/1.15;if(ZoomScale<=1.0){PanX=0;PanY=0;}}
 public string Status {get=>_status;private set{_status=value;OnPropertyChanged();}}
 public bool IsBusy {get=>_isBusy;private set{_isBusy=value;OnPropertyChanged();((AsyncRelayCommand)OpenCommand).NotifyCanExecuteChanged();((AsyncRelayCommand)SaveCommand).NotifyCanExecuteChanged();((AsyncRelayCommand)AutoSkinSmoothingCommand).NotifyCanExecuteChanged();((AsyncRelayCommand)UndoCommand).NotifyCanExecuteChanged();((AsyncRelayCommand)BeforeAfterCommand).NotifyCanExecuteChanged();((AsyncRelayCommand)ToggleMaskCommand).NotifyCanExecuteChanged();}}
 public ICommand OpenCommand{get;}
 public ICommand SaveCommand{get;}
 public ICommand AutoSkinSmoothingCommand{get;}
 public ICommand UndoCommand{get;}
 public ICommand BeforeAfterCommand{get;}
 public ICommand ToggleMaskCommand{get;}
 private void Undo()
 {
  if(SelectedPhoto is not { } photo)return;
  ShowOriginal=false; ShowMask=false;
  var restored=photo.OriginalImage;
  _undoStack.Clear(); photo.Image=restored; photo.Thumbnail=CreateThumbnail(restored); photo.MaskImage=null; photo.IsRetouched=false;
  _maskImage=null; OnPropertyChanged(nameof(HasMask)); PreviewImage=restored;
  ((AsyncRelayCommand)UndoCommand).NotifyCanExecuteChanged();
  Status="Фотография возвращена к исходному состоянию.";
 }
 private async Task ProcessSelectedPhotosAsync()
 {
  var targets=Photos.Where(p=>p.IsRetouchSelected).ToArray();
  if(targets.Length==0 && SelectedPhoto is { } active) targets=new[]{active};
  if(targets.Length==0)return;
  var completed=0;
  var failed=0;
  foreach(var photo in targets)
  {
   SelectedPhoto=photo;
   if(await AutoSkinSmoothingAsync(photo)) completed++;
   else failed++;
  }
  Status=failed==0
   ? $"AI +: успешно обработано фотографий {completed} из {targets.Length}."
   : $"AI +: успешно {completed}, с ошибкой {failed} из {targets.Length}. Подробности — в статусе выбранного фото.";
 }
 private async Task<bool> AutoSkinSmoothingAsync(PhotoEntry? target=null)
 {
  var photo=target??SelectedPhoto;
  var image=photo?.OriginalImage ?? PreviewImage;
  if(image is null)return false;
  IsBusy=true;
  if(photo is not null){photo.IsProcessing=true;photo.ProcessingCompleted=false;photo.ProcessingProgress=2;}
  IProgress<int> passProgress=new Progress<int>(value=>{if(photo is not null)photo.ProcessingProgress=value;});
  try
  {
   var detectorPath=_modelManager.GetModelPath(ModelManager.UltraFaceRfb320);
   var parserPath=_modelManager.GetModelPath(ModelManager.FaceParsingBiSeNet);
   if(!await _modelManager.IsInstalledAsync(ModelManager.UltraFaceRfb320) ||
      !await _modelManager.IsInstalledAsync(ModelManager.FaceParsingBiSeNet))
    throw new InvalidOperationException("Встроенные AI-модели не найдены или повреждены. Переустановите приложение.");
   var converted=new FormatConvertedBitmap(image,PixelFormats.Bgra32,null,0);
   converted.Freeze();
   var stride=checked(converted.PixelWidth*4);
   var bgra=new byte[checked(stride*converted.PixelHeight)];
   converted.CopyPixels(bgra,stride,0);
   var strengthPercent=photo?.RetouchStrengthPercent ?? RetouchStrengthPercent;
   var strength=(float)(strengthPercent/100.0);
   Status="Обнаружение лиц, построение маски и ретушь ABPN…";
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
    var faces=detector.Detect(rgb,width,height);
    var maskValues=parser.CreateSkinMask(rgb,width,height,faces.Select(x=>x.Region).ToArray());
    var selected=maskValues.Count(x=>x!=0);
    if(selected==0) throw new InvalidOperationException("Лица не обнаружены или маска кожи пуста. Проверьте освещение и установку моделей.");
    var generatorPath=Path.Combine(Path.GetDirectoryName(parserPath)!,"retouch_generator.onnx");
    if(!File.Exists(generatorPath)) throw new FileNotFoundException("Модель ретуши ABPN не найдена.",generatorPath);
    using var abpn=new AbpnRetouchSession(generatorPath);
    var faceRegions=faces.Select(x=>x.Region).ToArray();
    // Always infer once from the untouched original; the slider controls the blend strength.
    var retouched=abpn.Retouch(bgra,width,height,stride,maskValues,faceRegions,strength);
    passProgress.Report(95);
    var output=new PixelBuffer(width,height,stride,retouched);
    return (Output:output,FacePixels:selected,Mask:maskValues,Passes:1);
   });
   var bitmap=BitmapSource.Create(processed.Output.Width,processed.Output.Height,image.DpiX,image.DpiY,
    PixelFormats.Bgra32,null,processed.Output.Pixels,processed.Output.Stride);
   bitmap.Freeze();
   var maskBgra=new byte[checked(processed.Mask.Length*4)];
   for(var i=0;i<processed.Mask.Length;i++){var value=processed.Mask[i];maskBgra[i*4]=value;maskBgra[i*4+1]=value;maskBgra[i*4+2]=value;maskBgra[i*4+3]=255;}
   var maskBitmap=BitmapSource.Create(image.PixelWidth,image.PixelHeight,image.DpiX,image.DpiY,PixelFormats.Bgra32,null,maskBgra,image.PixelWidth*4);maskBitmap.Freeze();
   _maskImage=maskBitmap;OnPropertyChanged(nameof(HasMask));OnPropertyChanged(nameof(DisplayImage));OnPropertyChanged(nameof(MaskButtonText));((AsyncRelayCommand)ToggleMaskCommand).NotifyCanExecuteChanged();
   _undoStack.Push(image); ShowOriginal=false; ShowMask=false; PreviewImage=bitmap;
   if(photo is not null){photo.Image=bitmap;photo.MaskImage=maskBitmap;photo.Thumbnail=CreateThumbnail(bitmap);photo.IsRetouched=true;photo.ProcessingProgress=100;photo.ProcessingCompleted=true;}
   ((AsyncRelayCommand)UndoCommand).NotifyCanExecuteChanged();
   Status=$"Ретушь завершена. Сила: {strengthPercent:0}%. AI-проходов: {processed.Passes}. Пикселей маски: {processed.FacePixels:N0}.";
   return true;
  }
  catch(Exception ex){if(photo is not null){photo.ProcessingProgress=0;photo.ProcessingCompleted=false;}Status=$"Автосглаживание не выполнено: {ex.Message}";return false;}
  finally{if(photo is not null)photo.IsProcessing=false;IsBusy=false;((AsyncRelayCommand)AutoSkinSmoothingCommand).NotifyCanExecuteChanged();}
 }
 private Task OpenAsync()=>OpenFilesAsync(null);
 public void OpenDroppedFile(string path){if(!IsBusy)_ = OpenFilesAsync(new[]{path});}
 public void OpenDroppedFiles(IEnumerable<string> paths){if(!IsBusy)_ = OpenFilesAsync(paths);}
 private async Task OpenFilesAsync(IEnumerable<string>? paths)
 {
  IsBusy=true;
  try
  {
   var selectedFiles=paths?.ToArray();
   if(selectedFiles is null || selectedFiles.Length==0)
   {
    var dialog=new OpenFileDialog{Title="Добавить фотографии в фотоленту",Filter="Изображения|*.jpg;*.jpeg;*.png;*.tif;*.tiff;*.bmp",Multiselect=true};
    if(dialog.ShowDialog()!=true)return;
    selectedFiles=dialog.FileNames;
   }
   var existingPaths=Photos.Select(p=>p.FilePath).ToHashSet(StringComparer.OrdinalIgnoreCase);
   var validFiles=selectedFiles.Where(IsSupportedImage).Select(Path.GetFullPath)
    .Where(p=>!existingPaths.Contains(p)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
   if(validFiles.Length==0){Status=selectedFiles.Any(IsSupportedImage)
    ? "Эти фотографии уже добавлены в фотоленту."
    : "Не выбраны поддерживаемые изображения.";return;}
   var added=0;
   foreach(var file in validFiles)
   {
    try
    {
     Status=$"Добавление {Path.GetFileName(file)}…";
     var entry=await Task.Run(()=>LoadPhoto(file));
     entry.PropertyChanged+=OnPhotoSelectionChanged; Photos.Add(entry); OnPropertyChanged(nameof(IsAllPhotosSelected)); OnPropertyChanged(nameof(SelectedPhotoCount)); added++;
     SelectedPhoto=entry;
    }
    catch(Exception ex){Status=$"Не удалось открыть {Path.GetFileName(file)}: {ex.Message}";}
   }
   if(added>0) Status=$"Добавлено фотографий: {added}. В фотоленте: {Photos.Count}.";
  }
  catch(Exception ex){Status=$"Ошибка открытия фотографий: {ex.Message}";}
  finally{IsBusy=false;}
 }
 private static bool IsSupportedImage(string path)=>Path.GetExtension(path).ToLowerInvariant() is ".jpg" or ".jpeg" or ".png" or ".tif" or ".tiff" or ".bmp";
 private PhotoEntry LoadPhoto(string path)
 {
  var decoder=BitmapDecoder.Create(new Uri(Path.GetFullPath(path)),BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
  var frame=decoder.Frames[0]; var converted=new FormatConvertedBitmap(frame,PixelFormats.Bgra32,null,0); converted.Freeze();
  var stride=checked(converted.PixelWidth*4); var pixels=new byte[checked(stride*converted.PixelHeight)]; converted.CopyPixels(pixels,stride,0);
  var processed=_processor.Process(new ImageProcessingRequest(new PixelBuffer(converted.PixelWidth,converted.PixelHeight,stride,pixels),new RetouchSettings()));
  var bitmap=BitmapSource.Create(processed.Width,processed.Height,converted.DpiX,converted.DpiY,PixelFormats.Bgra32,null,processed.Pixels,processed.Stride); bitmap.Freeze();
  return new PhotoEntry(Path.GetFullPath(path),bitmap,CreateThumbnail(bitmap));
 }
 private static BitmapSource CreateThumbnail(BitmapSource bitmap)
 {
  var scale=Math.Min(1.0,112.0/Math.Max(bitmap.PixelWidth,bitmap.PixelHeight));
  var thumbnail=new TransformedBitmap(bitmap,new ScaleTransform(scale,scale)); thumbnail.Freeze(); return thumbnail;
 }
 public void ClosePhoto(PhotoEntry photo)
 {
  var index=Photos.IndexOf(photo); if(index<0)return;
  var wasSelected=ReferenceEquals(SelectedPhoto,photo);
  photo.PropertyChanged-=OnPhotoSelectionChanged; Photos.RemoveAt(index); OnPropertyChanged(nameof(IsAllPhotosSelected)); OnPropertyChanged(nameof(SelectedPhotoCount));
  if(!wasSelected)return;
  SelectedPhoto=null;
  if(Photos.Count>0) SelectedPhoto=Photos[Math.Min(index,Photos.Count-1)];
  else { _originalImage=null; _maskImage=null; _currentFile=null; _undoStack=new(); PreviewImage=null; OnPropertyChanged(nameof(OriginalDisplayImage)); OnPropertyChanged(nameof(HasMask)); Status="Откройте фотографию, чтобы начать."; }
 }
 private void ActivatePhoto(PhotoEntry photo)
 {
  _retouchStrengthPercent=photo.RetouchStrengthPercent; OnPropertyChanged(nameof(RetouchStrengthPercent)); OnPropertyChanged(nameof(RetouchStrengthLabel)); OnPropertyChanged(nameof(RetouchStrengthOpacity));
  _undoStack=photo.UndoStack; _originalImage=photo.OriginalImage; _maskImage=photo.MaskImage; OnPropertyChanged(nameof(OriginalDisplayImage)); OnPropertyChanged(nameof(HasMask));
  ((AsyncRelayCommand)ToggleMaskCommand).NotifyCanExecuteChanged(); ShowMask=false; ShowOriginal=false;
  ZoomScale=1.0; PanX=0; PanY=0; PreviewImage=photo.Image; _currentFile=photo.FilePath;
  ((AsyncRelayCommand)UndoCommand).NotifyCanExecuteChanged();
  Status=$"Открыто: {Path.GetFileName(_currentFile)} — {photo.Image.PixelWidth} × {photo.Image.PixelHeight}.";
 }

 private async Task SaveAsync()
 {
  IsBusy=true;
  try
  {
   var selected=Photos.Where(p=>p.IsRetouchSelected).ToArray();
   if(selected.Length>0)
   {
    var folderDialog=new OpenFolderDialog{Title="Выберите папку для экспорта фотографий"};
    if(folderDialog.ShowDialog()!=true)return;
    IsExporting=true;ExportProgress=0;
    Status=$"Экспорт: 0 из {selected.Length}";
    var exported=0;
    var extension=SelectedExportFormat.ToLowerInvariant();
    foreach(var photo in selected)
    {
     var outputPath=Path.Combine(folderDialog.FolderName,Path.GetFileNameWithoutExtension(photo.FilePath)+"_HumanPro."+extension);
     var exportImage=photo.Image;
     await Task.Run(() =>
     {
      BitmapEncoder encoder=extension switch
      {
       "png"=>new PngBitmapEncoder(),
       "tif"=>new TiffBitmapEncoder(),
       _=>new JpegBitmapEncoder{QualityLevel=95}
      };
      encoder.Frames.Add(BitmapFrame.Create(exportImage));
      using var stream=File.Create(outputPath);
      encoder.Save(stream);
     });
     exported++;
     ExportProgress=(int)Math.Round(exported*100.0/selected.Length);
     Status=$"Экспорт: {exported} из {selected.Length}";
    }
    Status=$"Экспортировано фотографий: {exported}. Папка: {folderDialog.FolderName}";
    return;
   }
   var image=PreviewImage;
   if(image is null)return;
   var defaultName=string.IsNullOrWhiteSpace(_currentFile)
    ? "Image_HumanPro.jpg"
    : Path.GetFileNameWithoutExtension(_currentFile)+"_HumanPro.jpg";
   var dialog=new SaveFileDialog{Title="Сохранить фотографию",FileName=defaultName,Filter="JPEG|*.jpg;*.jpeg|PNG|*.png|TIFF|*.tif;*.tiff",DefaultExt=".jpg",AddExtension=true};
   if(dialog.ShowDialog()!=true)return;

   IsExporting=true;ExportProgress=0;Status="Экспорт: 0 из 1";
   await Task.Run(() => {
    BitmapEncoder encoder=Path.GetExtension(dialog.FileName).ToLowerInvariant() switch {".png"=>new PngBitmapEncoder(),".tif" or ".tiff"=>new TiffBitmapEncoder(),_=>new JpegBitmapEncoder{QualityLevel=95}};
    encoder.Frames.Add(BitmapFrame.Create(image)); using var stream=File.Create(dialog.FileName); encoder.Save(stream);
   });
   ExportProgress=100;Status=$"Сохранено: {dialog.FileName}";
  }
  catch(Exception ex){Status="Не удалось сохранить изображение.";MessageBox.Show(ex.Message,"HumanPro — ошибка",MessageBoxButton.OK,MessageBoxImage.Error);}
  finally{IsExporting=false;IsBusy=false;}
 }
 private void OnPropertyChanged([CallerMemberName]string? propertyName=null)=>PropertyChanged?.Invoke(this,new PropertyChangedEventArgs(propertyName));
}
internal sealed class PhotoEntry : INotifyPropertyChanged
{
 private bool _isRetouchSelected;
 public bool IsRetouchSelected { get=>_isRetouchSelected; set { if(_isRetouchSelected==value)return; _isRetouchSelected=value; OnPropertyChanged(); } }
 private BitmapSource _image;
 private BitmapSource _thumbnail;
 private BitmapSource? _maskImage;
 public PhotoEntry(string filePath, BitmapSource image, BitmapSource thumbnail)
 { FilePath=filePath; OriginalImage=image; _image=image; _thumbnail=thumbnail; }
 public string FilePath { get; }
 public string FileName => Path.GetFileName(FilePath);
 public double RetouchStrengthPercent { get; set; }=70;
 private bool _isRetouched;
 private int _processingProgress;
 private bool _isProcessing;
 private bool _processingCompleted;
 public int ProcessingProgress { get=>_processingProgress; set { _processingProgress=value; OnPropertyChanged(); OnPropertyChanged(nameof(ShowProcessingProgress)); } }
 public bool IsProcessing { get=>_isProcessing; set { _isProcessing=value; OnPropertyChanged(); OnPropertyChanged(nameof(ShowProcessingProgress)); } }
 public bool ProcessingCompleted { get=>_processingCompleted; set { _processingCompleted=value; OnPropertyChanged(); } }
 public bool ShowProcessingProgress=>IsProcessing||ProcessingCompleted;
 public bool IsRetouched { get=>_isRetouched; set { if(_isRetouched==value)return; _isRetouched=value; OnPropertyChanged(); } }
 public BitmapSource OriginalImage { get; }
 public BitmapSource Image { get=>_image; set { if(ReferenceEquals(_image,value))return; _image=value; OnPropertyChanged(); } }
 public BitmapSource Thumbnail { get=>_thumbnail; set { if(ReferenceEquals(_thumbnail,value))return; _thumbnail=value; OnPropertyChanged(); } }
 public BitmapSource? MaskImage { get=>_maskImage; set { if(ReferenceEquals(_maskImage,value))return; _maskImage=value; OnPropertyChanged(); } }
 public Stack<BitmapSource> UndoStack { get; } = new();
 public event PropertyChangedEventHandler? PropertyChanged;
 private void OnPropertyChanged([CallerMemberName]string? name=null)=>PropertyChanged?.Invoke(this,new PropertyChangedEventArgs(name));
}
