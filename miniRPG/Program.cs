using System.Globalization;
using miniRPG.Forms;

namespace miniRPG;

static class Program
{
    private const float DefaultPerformanceSeconds = 15f;

    /// <summary>
    ///  The main entry point for the application.
    /// </summary>
    [STAThread]
    static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();

        // First show the load screen only
        // using (Load loadScreen = new Load())
        // {
        //     loadScreen.ShowDialog();
        // }
        // Uncomment when done!
        
        Application.Run(new MainForm(ParsePerformanceSeconds(args))); 
        // Application.Run(new Load()); // Only testing purposes
    }

    private static float ParsePerformanceSeconds(string[] args)
    {
        foreach (var arg in args)
        {
            if (TryParsePerformanceArgument(arg, out var seconds))
                return seconds;
        }

        return DefaultPerformanceSeconds;
    }

    private static bool TryParsePerformanceArgument(string arg, out float seconds)
    {
        seconds = DefaultPerformanceSeconds;

        const string prefix = "--perf-seconds=";
        const string shortPrefix = "--perf=";

        if (arg.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            return float.TryParse(arg[prefix.Length..], NumberStyles.Float, CultureInfo.InvariantCulture, out seconds);

        if (arg.StartsWith(shortPrefix, StringComparison.OrdinalIgnoreCase))
            return float.TryParse(arg[shortPrefix.Length..], NumberStyles.Float, CultureInfo.InvariantCulture, out seconds);

        return false;
    }
}