namespace HumanPro.Masks;
/// <summary>Single-channel 8-bit mask: zero excludes a pixel, 255 applies fully.</summary>
public sealed class MaskBuffer
{
 public MaskBuffer(int width, int height, byte[] values)
 {
  ArgumentNullException.ThrowIfNull(values);
  if (width <= 0 || height <= 0) throw new ArgumentOutOfRangeException(nameof(width));
  if (values.Length != checked(width * height)) throw new ArgumentException("A mask must contain exactly width × height values.", nameof(values));
  Width=width; Height=height; Values=values;
 }
 public int Width { get; }
 public int Height { get; }
 public byte[] Values { get; }
}
