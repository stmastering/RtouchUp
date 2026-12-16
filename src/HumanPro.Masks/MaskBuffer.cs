namespace HumanPro.Masks;
/// <summary>
/// Single-channel 8-bit mask backed by the supplied byte array:
/// zero excludes a pixel, 255 applies fully.
/// </summary>
/// <remarks>
/// The array is retained without copying and is exposed through <see cref="Values"/>.
/// Callers must coordinate access and avoid modifying the array while another
/// operation is reading or processing it.
/// </remarks>
public sealed class MaskBuffer
{
    public MaskBuffer(int width, int height, byte[] values)
    {
        ArgumentNullException.ThrowIfNull(values);
        if (width <= 0) throw new ArgumentOutOfRangeException(nameof(width));
        if (height <= 0) throw new ArgumentOutOfRangeException(nameof(height));
        if (values.Length != checked(width * height))
            throw new ArgumentException("A mask must contain exactly width × height values.", nameof(values));

        Width = width;
        Height = height;
        Values = values;
    }

    public int Width { get; }
    public int Height { get; }

    /// <summary>Gets the mutable backing array; the array is not copied by this type.</summary>
    public byte[] Values { get; }
}
