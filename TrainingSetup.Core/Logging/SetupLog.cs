#region Using Directives
using Microsoft.Extensions.Configuration;
using Serilog;
using Serilog.Core;
using Serilog.Events;
#endregion

namespace TrainingSetup.Core.Logging;

/// <summary>
/// Starts the logger for one setup run. The file settings come from serilog.json. The code sets each run's file name
/// and adds a sink that sends each message to the output pane.
/// </summary>
public static class SetupLog
{
    #region Constants
    // The sink name in serilog.json for file output. Only these entries get the run's file path.
    private const string FileSinkName = "File";
    #endregion

    #region Public Methods
    /// <summary>
    /// Starts logging for a setup run, and returns the full path of the run's log file.
    /// </summary>
    /// <param name="settingsPath">The full path of serilog.json.</param>
    /// <param name="logsDirectory">The folder for the run's log file. It is created when missing.</param>
    /// <param name="repositoryName">The tutorial repository name, used in the file name.</param>
    /// <param name="startedAt">When the run started, used in the file name.</param>
    /// <param name="onLine">Receives each log message for the output pane. May be <see langword="null"/>.</param>
    /// <returns>The full path of the log file.</returns>
    public static string Start(
        string settingsPath,
        string logsDirectory,
        string repositoryName,
        DateTimeOffset startedAt,
        Action<string>? onLine = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(settingsPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(logsDirectory);
        ArgumentException.ThrowIfNullOrWhiteSpace(repositoryName);

        Directory.CreateDirectory(logsDirectory);
        var logPath = Path.Combine(logsDirectory, FileName(repositoryName, startedAt));

        // Initialize sets up the logger that the extension methods use. Close it straight away, so its file is released
        // and it cannot replace the run's logger when an extension method is first called.
        Databank.Extensions.Logging.Initialize(settingsPath);
        Log.CloseAndFlush();

        var configuration = new LoggerConfiguration()
            .ReadFrom.Configuration(BuildConfiguration(settingsPath, logPath))
            .Enrich.FromLogContext();

        if (onLine is not null)
        {
            configuration = configuration.WriteTo.Sink(new CallbackSink(onLine));
        }

        Log.Logger = configuration.CreateLogger();
        return logPath;
    }

    /// <summary>
    /// Flushes and closes the run's logger, so the log file is complete. Call it when the run ends.
    /// </summary>
    public static void Stop() => Log.CloseAndFlush();
    #endregion

    #region Private Methods
    // Builds a file name for the run, such as setup-utility-training-typescript-20261128-091500.log.
    private static string FileName(string repositoryName, DateTimeOffset startedAt)
    {
        var safeName = repositoryName;
        foreach (var invalid in Path.GetInvalidFileNameChars())
        {
            safeName = safeName.Replace(invalid, '_');
        }

        return $"setup-utility-{safeName}-{startedAt:yyyyMMdd-HHmmss}.log";
    }

    // Reads serilog.json, and replaces the path of every File sink with the run's log file.
    private static IConfiguration BuildConfiguration(string settingsPath, string logPath)
    {
        var fullPath = Path.GetFullPath(settingsPath);
        var directory = Path.GetDirectoryName(fullPath)!;
        var file = Path.GetFileName(fullPath);

        var source = new ConfigurationBuilder()
            .SetBasePath(directory)
            .AddJsonFile(file, optional: false)
            .Build();

        var overrides = new Dictionary<string, string?>();
        foreach (var sink in source.GetSection("Serilog:WriteTo").GetChildren())
        {
            if (string.Equals(sink["Name"], FileSinkName, StringComparison.OrdinalIgnoreCase))
            {
                overrides[$"Serilog:WriteTo:{sink.Key}:Args:path"] = logPath;
            }
        }

        return new ConfigurationBuilder()
            .SetBasePath(directory)
            .AddJsonFile(file, optional: false)
            .AddInMemoryCollection(overrides)
            .Build();
    }
    #endregion

    #region Nested Types
    // Sends each rendered log message to the output pane.
    private sealed class CallbackSink : ILogEventSink
    {
        // Receives each message.
        private readonly Action<string> _onLine;

        // Stores the callback that receives each message.
        public CallbackSink(Action<string> onLine) => _onLine = onLine;

        // Renders the message and passes it to the callback.
        public void Emit(LogEvent logEvent) => _onLine(logEvent.RenderMessage());
    }
    #endregion
}
