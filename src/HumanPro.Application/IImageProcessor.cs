using HumanPro.Imaging;
namespace HumanPro.Application;
/// <summary>Application-facing contract; implementation details remain behind the native boundary.</summary>
public interface IImageProcessor { PixelBuffer Process(PixelBuffer source, CancellationToken cancellationToken=default); }
