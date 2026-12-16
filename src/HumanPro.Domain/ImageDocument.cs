namespace HumanPro.Domain;
public sealed record ImageDocument(Guid Id, string SourcePath, int Width, int Height)
{
 public static ImageDocument FromFile(string path, int width, int height)
 {
  ArgumentException.ThrowIfNullOrWhiteSpace(path);
  if (width <= 0) throw new ArgumentOutOfRangeException(nameof(width));
  if (height <= 0) throw new ArgumentOutOfRangeException(nameof(height));
  return new ImageDocument(Guid.NewGuid(), Path.GetFullPath(path), width, height);
 }
}
