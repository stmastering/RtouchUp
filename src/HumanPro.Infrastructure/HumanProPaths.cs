namespace HumanPro.Infrastructure;
public static class HumanProPaths
{
 public static string ModelsDirectory
 {
  get
  {
   var localAppData=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
   if (string.IsNullOrWhiteSpace(localAppData)) throw new InvalidOperationException("The Windows Local Application Data directory is unavailable.");
   return Path.Combine(localAppData,"HumanPro","Models");
  }
 }
}
