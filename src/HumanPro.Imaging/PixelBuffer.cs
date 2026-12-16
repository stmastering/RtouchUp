namespace HumanPro.Imaging;
/// <summary>
/// Describes an 8-bit BGRA pixel buffer backed by the supplied byte array.
/// </summary>
/// <remarks>
/// The array is retained without copying and is exposed through <see cref="Pixels"/>.
/// Callers must coordinate access and avoid modifying the array while another
/// operation is reading or processing it.
/// </remarks>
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
 /// <summary>Gets the mutable backing array; the array is not copied by this type.</summary>
 public byte[] Pixels { get; }
}
