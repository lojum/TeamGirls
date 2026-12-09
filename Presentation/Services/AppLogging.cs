using System.IO;
using Serilog;
using Serilog.Core;
using Serilog.Events;

namespace Presentation.Services;

public static class AppLogging
{
    public const string FileNamePattern = "smartlib-.log";
    public const int RetainedDays = 14;

    public static string DefaultDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SmartLib", "logs");

    public static Logger CreateLogger(string directory) =>
        new LoggerConfiguration()
            .MinimumLevel.Information()
            .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
            .Enrich.FromLogContext()
            .WriteTo.File(
                Path.Combine(directory, FileNamePattern),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: RetainedDays,
                outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] {SourceContext}: {Message:lj}{NewLine}{Exception}")
            .CreateLogger();
}
