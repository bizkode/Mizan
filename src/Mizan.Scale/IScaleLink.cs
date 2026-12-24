using Mizan.Core.Settings;

namespace Mizan.Scale;

/// <summary>
/// Everything the screens need from the serial connection. <see cref="ScaleConnection"/> is the real one;
/// the self-check program uses a fake so screens can be tested without a scale.
/// </summary>
public interface IScaleLink : IScaleSource
{
    ScaleStatus Status { get; }
    IReadOnlyList<string> Ports { get; }
    string ActivePort { get; }

    event Action<ScaleStatus>? StatusChanged;
    event Action<IReadOnlyList<string>>? PortsChanged;
    event Action<string, bool>? LineReceived;
    event Action? PrintKeyPressed;

    void Apply(SerialSettings serial, ScaleReadingSettings reading);
    void Rescan();
}
