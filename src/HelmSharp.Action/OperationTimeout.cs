namespace HelmSharp.Action;

/// <summary>Own only the timer and its link. The caller's token is always borrowed.</summary>
internal sealed class OperationTimeout : IDisposable
{
    private readonly CancellationTokenSource? _timer;
    private readonly CancellationTokenSource? _linked;

    private OperationTimeout(CancellationToken caller, int? seconds)
    {
        if (seconds is null)
        {
            Token = caller;
            return;
        }

        _timer = new CancellationTokenSource(TimeSpan.FromSeconds(seconds.Value));
        try
        {
            _linked = CancellationTokenSource.CreateLinkedTokenSource(caller, _timer.Token);
            Token = _linked.Token;
        }
        catch
        {
            _timer.Dispose();
            throw;
        }
    }

    public CancellationToken Token { get; }
    public bool HasTimedOut => _timer?.IsCancellationRequested == true;

    // Install/upgrade and rollback always construct a timer, even for a configured zero.
    public static OperationTimeout Start(CancellationToken caller, int seconds)
        => new(caller, seconds);

    // Uninstall uses the explicit request; tests use the resolved timeout.
    public static OperationTimeout StartIfPositive(CancellationToken caller, int? seconds)
        => new(caller, seconds is > 0 ? seconds : null);

    public void Dispose()
    {
        _linked?.Dispose();
        _timer?.Dispose();
    }
}
