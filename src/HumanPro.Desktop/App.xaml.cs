using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Threading;

namespace HumanPro.Desktop;

public partial class App : System.Windows.Application
{
    private static readonly string StartupLogPath = Path.Combine(Path.GetTempPath(), "HumanPro-startup.log");

    protected override void OnStartup(StartupEventArgs e)
    {
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            WriteStartupError("AppDomain unhandled exception", args.ExceptionObject as Exception);
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            WriteStartupError("Unobserved task exception", args.Exception);
            args.SetObserved();
        };

        base.OnStartup(e);
    }

    private static void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        WriteStartupError("WPF dispatcher exception", e.Exception);
    }

    private static void WriteStartupError(string source, Exception? exception)
    {
        try
        {
            var details = new StringBuilder()
                .AppendLine($"[{DateTimeOffset.Now:O}] {source}")
                .AppendLine(exception?.ToString() ?? "No exception details available.")
                .AppendLine();
            File.AppendAllText(StartupLogPath, details.ToString());
        }
        catch
        {
            // Diagnostics must never replace the original startup exception.
        }
    }
}
