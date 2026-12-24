using Avalonia.Threading;
using Mizan.ViewModels.Infrastructure;

namespace Mizan.App.Services;

/// <summary>Runs an action on the screen's thread (the serial port reports from another thread).</summary>
public sealed class AvaloniaDispatcher : IUiDispatcher
{
    public void Post(Action action) => Dispatcher.UIThread.Post(action);
}
