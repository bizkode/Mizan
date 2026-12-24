namespace Mizan.ViewModels.Infrastructure;

/// <summary>
/// Runs slow work (a search through years of tickets) away from the screen's thread, so typing, scrolling and the live weight
/// never stall. The code that awaits the result continues on the screen's thread again.
/// </summary>
public interface IBackground
{
    Task<T> RunAsync<T>(Func<T> work);
}

/// <summary>The real thing: the work runs on a pool thread.</summary>
public sealed class ThreadPoolBackground : IBackground
{
    public Task<T> RunAsync<T>(Func<T> work) => Task.Run(work);
}

/// <summary>Runs the work right where it is called. Used by the tests, so a search is finished when the call returns.</summary>
public sealed class InlineBackground : IBackground
{
    public Task<T> RunAsync<T>(Func<T> work)
    {
        try { return Task.FromResult(work()); }
        catch (Exception ex) { return Task.FromException<T>(ex); }
    }
}

/// <summary>
/// "Newest request wins": every request takes a ticket number, and an answer is only shown while its number is still the latest.
/// A slow search that finishes after a newer one therefore can never overwrite the newer result. Used on the screen's thread only.
/// </summary>
public sealed class LatestOnly
{
    int latest;
    public int Begin() => ++latest;
    public bool IsCurrent(int ticket) => ticket == latest;
}
