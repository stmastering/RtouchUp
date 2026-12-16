using System.Threading;
using HumanPro.Imaging;

namespace HumanPro.Application;

/// <summary>Application-facing processing contract; native implementation details remain behind the adapter.</summary>
public interface IImageProcessor
{
    PixelBuffer Process(ImageProcessingRequest request, CancellationToken cancellationToken = default);
}
