#region Using Directives
using System.ComponentModel;
using System.Diagnostics;
using System.Text;
#endregion

namespace TrainingSetup.Core.Processes;

/// <summary>
/// Runs external programs and streams their output. Standard input is closed at once, so a program that asks for input ends instead of hanging.
/// </summary>
public sealed class ProcessRunner : IProcessRunner
{
    #region Public Methods
    /// <summary>
    /// Runs a program and waits for it to finish. If the token is cancelled, the program and its child processes are stopped.
    /// </summary>
    /// <param name="request">The program to run.</param>
    /// <param name="onOutputLine">Called for each output line as it arrives, or <see langword="null"/>.</param>
    /// <param name="cancellationToken">Stops the program when cancelled.</param>
    /// <returns>The exit code and the captured output.</returns>
    /// <exception cref="Win32Exception">The program could not be started, for example because it is not installed.</exception>
    public async Task<ProcessResult> RunAsync(
        ProcessRequest request,
        Action<string>? onOutputLine = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var startInfo = new ProcessStartInfo(request.FileName)
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = request.WorkingDirectory ?? string.Empty,

            // Programs such as node and git write UTF-8. Without this, .NET decodes them with the ANSI code page, so symbols like ℹ and curly quotes garble.
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };

        foreach (var argument in request.Arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        if (request.Environment is not null)
        {
            foreach (var pair in request.Environment)
            {
                startInfo.Environment[pair.Key] = pair.Value;
            }
        }

        using var process = new Process { StartInfo = startInfo };
        var output = new StringBuilder();
        var outputLock = new object();
        Exception? callbackError = null;

        // Output arrives on a background thread. An exception thrown here would end the whole app, so it is kept and rethrown below.
        void OnData(string? line)
        {
            if (line is null)
            {
                return;
            }

            lock (outputLock)
            {
                output.AppendLine(line);
            }

            try
            {
                onOutputLine?.Invoke(line);
            }
            catch (Exception ex)
            {
                lock (outputLock)
                {
                    callbackError ??= ex;
                }
            }
        }

        process.OutputDataReceived += (_, e) => OnData(e.Data);
        process.ErrorDataReceived += (_, e) => OnData(e.Data);

        process.Start();
        process.StandardInput.Close();
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        using var registration = cancellationToken.Register(() => StopProcess(process));
        await process.WaitForExitAsync(cancellationToken);

        string text;
        lock (outputLock)
        {
            text = output.ToString();
        }

        if (callbackError is not null)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(callbackError).Throw();
        }

        return new ProcessResult(process.ExitCode, text);
    }
    #endregion

    #region Private Methods
    // Kills the program and everything it started. Ignores a program that has already exited.
    private static void StopProcess(Process process)
    {
        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception)
        {
            // The program exited between the check and the kill, so there is nothing left to stop.
        }
    }
    #endregion
}
