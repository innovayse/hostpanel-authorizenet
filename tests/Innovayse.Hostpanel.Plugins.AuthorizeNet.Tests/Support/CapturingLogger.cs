using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.AuthorizeNet.Tests.Support;

/// <summary>A logger that keeps what was written, so a test can assert a warning was raised and that no secret reached
/// a line.</summary>
/// <typeparam name="T">The category of the logger.</typeparam>
internal sealed class CapturingLogger<T> : ILogger<T>
{
    /// <summary>Gets every line written, in order.</summary>
    public List<(LogLevel Level, string Message)> Entries { get; } = new();

    /// <inheritdoc/>
    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull
    {
        return null;
    }

    /// <inheritdoc/>
    public bool IsEnabled(LogLevel logLevel)
    {
        return true;
    }

    /// <inheritdoc/>
    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
        Entries.Add((logLevel, formatter(state, exception)));
    }
}
