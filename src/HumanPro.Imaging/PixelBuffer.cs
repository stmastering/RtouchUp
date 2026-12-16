namespace HumanPro.Imaging;
/// <summary>Owned 8-bit BGRA pixel data used at the managed/native boundary.</summary>
public sealed class PixelBuffer
{
 public PixelBuffer(int width, int height, int stride, byte[] pixels)
 {
  ArgumentNullException.ThrowIfNull(pixels);
  if (width <= 0) throw new ArgumentOutOfRangeException(nameof(width));
  if (height <= 0) throw new ArgumentOutOfRangeException(nameof(height));
  if (stride < checked(width * 4)) throw new ArgumentOutOfRangeException(nameof(stride));
  if (pixels.Length < checked(stride * height)) throw new ArgumentException("Pixel data is shorter than stride × height.", nameof(pixels));
  Width=width; Height=height; Stride=stride; Pixels=pixels;
 }
 public int Width { get; }
 public int Height { get; }
 public int Stride { get; }
 public byte[] Pixels { get; }
}
