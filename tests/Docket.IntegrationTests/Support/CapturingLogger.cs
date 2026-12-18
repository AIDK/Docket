using Microsoft.Extensions.Logging;

namespace Docket.IntegrationTests.Support;

/// <summary>A typed logger that writes into a <see cref="CapturingLoggerProvider"/>.</summary>
internal sealed class CapturingLogger<T>(CapturingLoggerProvider provider) : ILogger<T>
{
    private readonly ILogger _inner = provider.CreateLogger(typeof(T).Name);

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        => _inner.Log(logLevel, eventId, state, exception, formatter);
}
