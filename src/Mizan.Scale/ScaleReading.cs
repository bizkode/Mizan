namespace Mizan.Scale;

/// <summary>Motion flag sent by the indicator itself, when it sends one.</summary>
public enum ScaleStability { Unknown, Stable, Unstable }

/// <summary>A snapshot of what the indicator is showing right now.</summary>
public sealed class ScaleReading
{
    public double? WeightKg { get; init; }
    public bool IsStable { get; init; }
    /// <summary>Last alibi number the indicator sent, if any.</summary>
    public long? AlibiNr { get; init; }
    public string RawLine { get; init; } = "";
    /// <summary>A fresh numeric reading arrived recently.</summary>
    public bool HasSignal { get; init; }

    /// <summary>Translation key of the reason the reading may not be captured; null when it may be captured.</summary>
    public string? CaptureProblemKey
    {
        get
        {
            if (!HasSignal || !WeightKg.HasValue) return "capture.no_signal";
            if (WeightKg.Value <= 0) return "capture.zero";
            if (!IsStable) return "capture.moving";
            return null;
        }
    }
}

/// <summary>What the weighing screens need from the serial reader (keeps them independent of Win32Serial).</summary>
public interface IScaleSource
{
    ScaleReading GetReading();
    /// <summary>Called after a capture so the same alibi number is not attached to two weighings.</summary>
    void AcknowledgeCapture();
}
