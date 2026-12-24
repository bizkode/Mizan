using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using Mizan.Core.Common;
using Mizan.Core.Localization;
using Mizan.Scale;
using Mizan.ViewModels.Infrastructure;

namespace Mizan.ViewModels.Shell;

public enum LinkTone { Neutral, Good, Warning, Bad }

/// <summary>
/// The live weight and the state of the COM connection. The screen calls <see cref="Tick"/> a few times per second; nothing is
/// pushed from the serial thread, so heavy traffic from the indicator can never slow the interface down.
/// The big number is digits only - everything else (stable / moving, port, errors) is shown separately next to it.
/// </summary>
public sealed class LiveWeightViewModel : ObservableObject
{
    readonly IScaleLink link;
    readonly ConcurrentQueue<string> incoming = new();
    string weightText = "0";
    bool hasSignal, isStable;
    ScaleStatus status;

    public LiveWeightViewModel(IScaleLink link, IUiDispatcher ui)
    {
        this.link = link;
        status = link.Status;
        link.StatusChanged += s => ui.Post(() => { status = s; RaiseStatus(); });
        link.LineReceived += (line, valid) =>
        {
            if (!MonitorEnabled) return;
            incoming.Enqueue((valid ? "RX: " : "?? ") + line);
            while (incoming.Count > 200) incoming.TryDequeue(out _);
        };
        link.PrintKeyPressed += () => ui.Post(() => PrintKeyPressed?.Invoke());
        Localizer.Instance.PropertyChanged += (_, e) => { if (e.PropertyName == "Item[]") RaiseStatus(); };
    }

    /// <summary>The indicator's PRINT key (already debounced). The weighing screen treats it as "capture".</summary>
    public event Action? PrintKeyPressed;

    /// <summary>The live reading (read on demand by the weighing screen when capturing).</summary>
    public ScaleReading Reading => link.GetReading();
    public void AcknowledgeCapture() => link.AcknowledgeCapture();

    // ---------------------------------------------------------------- the number
    /// <summary>Digits only: "38250". Shows "0" while there is no signal.</summary>
    public string WeightText { get => weightText; private set => SetProperty(ref weightText, value); }
    public bool HasSignal { get => hasSignal; private set { if (SetProperty(ref hasSignal, value)) RaiseState(); } }
    /// <summary>A reading arrives but the weight is still changing (the number turns amber).</summary>
    public bool IsMoving => hasSignal && !isStable;
    public bool IsStable { get => isStable; private set { if (SetProperty(ref isStable, value)) RaiseState(); } }

    public string StateText => Localizer.Instance.Get(!hasSignal ? "live.no_signal" : isStable ? "live.stable" : "live.moving");
    public LinkTone StateTone => !hasSignal ? LinkTone.Bad : isStable ? LinkTone.Good : LinkTone.Warning;

    // ---------------------------------------------------------------- the connection
    public string LinkText
    {
        get
        {
            var tr = Localizer.Instance;
            return status.State switch
            {
                LinkState.NoPort => tr.Get("link.no_port"),
                LinkState.Listening => tr.Format("link.listening", status.PortName),
                LinkState.Receiving => hasSignal ? tr.Format("link.receiving", status.PortName) : tr.Format("link.silent", status.PortName),
                LinkState.Busy => tr.Format("link.busy", status.PortName),
                _ => tr.Format("link.error", status.PortName)
            };
        }
    }

    public LinkTone LinkTone => status.State switch
    {
        LinkState.Receiving => hasSignal ? LinkTone.Good : LinkTone.Warning,
        LinkState.Listening => LinkTone.Warning,
        _ => LinkTone.Bad
    };

    /// <summary>"COM5 - 9600 8N1" - the line settings in use (empty when no port is open).</summary>
    public string PortDetail => status.Detail;
    public bool HasPortDetail => status.Detail.Length > 0;

    // ---------------------------------------------------------------- serial monitor (Settings page)
    public bool MonitorEnabled { get; set; }
    public ObservableCollection<string> MonitorLines { get; } = new();

    public void ClearMonitor() { MonitorLines.Clear(); while (incoming.TryDequeue(out _)) { } }

    // ---------------------------------------------------------------- refresh
    /// <summary>Called by the screen's timer (about 10 times a second).</summary>
    public void Tick()
    {
        ScaleReading r = link.GetReading();
        HasSignal = r.HasSignal;
        IsStable = r.IsStable;
        string text = r.HasSignal && r.WeightKg.HasValue ? TextUtil.Kg(r.WeightKg.Value) : "0";
        WeightText = text;

        if (MonitorEnabled)
        {
            while (incoming.TryDequeue(out string? line))
            {
                MonitorLines.Add(line);
                if (MonitorLines.Count > 80) MonitorLines.RemoveAt(0);
            }
        }
    }

    void RaiseState()
    {
        OnPropertyChanged(nameof(IsMoving));
        OnPropertyChanged(nameof(StateText));
        OnPropertyChanged(nameof(StateTone));
        RaiseStatus();
    }

    void RaiseStatus()
    {
        OnPropertyChanged(nameof(LinkText));
        OnPropertyChanged(nameof(LinkTone));
        OnPropertyChanged(nameof(PortDetail));
        OnPropertyChanged(nameof(HasPortDetail));
        OnPropertyChanged(nameof(StateText));
    }
}
