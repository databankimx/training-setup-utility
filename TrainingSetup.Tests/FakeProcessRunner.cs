#region Using Directives
using TrainingSetup.Core.Processes;
#endregion

namespace TrainingSetup.Tests;

/// <summary>
/// A process runner for tests. It records every request and returns scripted replies, so no program is started.
/// </summary>
public sealed class FakeProcessRunner : IProcessRunner
{
    #region Fields
    // Scripted replies, keyed by the joined arguments.
    private readonly Dictionary<string, ProcessResult> _replies = new(StringComparer.Ordinal);

    // Scripted failures, keyed by the joined arguments.
    private readonly Dictionary<string, Exception> _failures = new(StringComparer.Ordinal);
    #endregion

    #region Properties
    /// <summary>
    /// Every request the runner has received, in order.
    /// </summary>
    public List<ProcessRequest> Requests { get; } = new();
    #endregion

    #region Public Methods
    /// <summary>
    /// Sets the reply for a request with these arguments. Unscripted requests exit with 0 and no output.
    /// </summary>
    /// <param name="arguments">The arguments joined with single spaces.</param>
    /// <param name="exitCode">The exit code to return.</param>
    /// <param name="output">The output to return.</param>
    public void Reply(string arguments, int exitCode, string output = "")
    {
        _replies[arguments] = new ProcessResult(exitCode, output);
    }

    /// <summary>
    /// Makes a request with these arguments throw, as it would when a program is missing.
    /// </summary>
    /// <param name="arguments">The arguments joined with single spaces.</param>
    /// <param name="exception">The exception to throw.</param>
    public void Fail(string arguments, Exception exception)
    {
        _failures[arguments] = exception;
    }

    /// <inheritdoc />
    public Task<ProcessResult> RunAsync(
        ProcessRequest request,
        Action<string>? onOutputLine = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        Requests.Add(request);

        var key = string.Join(" ", request.Arguments);
        if (_failures.TryGetValue(key, out var failure))
        {
            throw failure;
        }

        var result = _replies.TryGetValue(key, out var reply) ? reply : new ProcessResult(0, string.Empty);
        return Task.FromResult(result);
    }
    #endregion
}
