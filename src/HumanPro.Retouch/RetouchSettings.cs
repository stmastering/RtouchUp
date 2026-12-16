namespace HumanPro.Retouch;
/// <summary>Non-destructive effect strengths. No retouch algorithm is enabled by default.</summary>
public sealed record RetouchSettings(double CleanupStrength=0, double SmoothingStrength=0, double AiStrength=0)
{
 public RetouchSettings Validate()
 {
  ValidateRange(CleanupStrength,nameof(CleanupStrength)); ValidateRange(SmoothingStrength,nameof(SmoothingStrength)); ValidateRange(AiStrength,nameof(AiStrength)); return this;
 }
 private static void ValidateRange(double value,string name)
 { if (!double.IsFinite(value) || value is < 0 or > 1) throw new ArgumentOutOfRangeException(name,"Strength must be between 0 and 1."); }
}
