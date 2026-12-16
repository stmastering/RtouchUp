using HumanPro.Imaging;
using HumanPro.Masks;
using HumanPro.Retouch;

namespace HumanPro.Application;

/// <summary>Validated, non-destructive input for one image-processing operation.</summary>
public sealed record ImageProcessingRequest
{
    public ImageProcessingRequest(PixelBuffer source, RetouchSettings? settings = null, MaskBuffer? mask = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        Source = source;
        Settings = (settings ?? new RetouchSettings()).Validate();
        if (mask is not null && (mask.Width != source.Width || mask.Height != source.Height))
            throw new ArgumentException("Mask dimensions must match the source image.", nameof(mask));
        Mask = mask;
    }

    public PixelBuffer Source { get; }
    public RetouchSettings Settings { get; }
    public MaskBuffer? Mask { get; }
}
