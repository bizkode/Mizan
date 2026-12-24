namespace Mizan.Scale;

/// <summary>
/// Decides whether a weight is "stable": the same value (within a tolerance) for at least a number of consecutive readings
/// spanning at least a hold time, with no motion flag, and still fresh. An explicit indicator flag (ST / US) overrides the
/// sample logic. Time is passed in, so it can be tested without waiting.
/// </summary>
public sealed class StableWeightTracker
{
    readonly int minSamples;
    readonly TimeSpan holdTime;
    readonly TimeSpan maxAge;
    readonly double toleranceKg;

    double? current;
    double anchor;
    DateTime anchorTime;
    DateTime lastTime;
    int sameCount;
    ScaleStability flag;

    public StableWeightTracker() : this(3, TimeSpan.FromSeconds(1.0), TimeSpan.FromSeconds(3.0), 0.0) { }

    public StableWeightTracker(int minSamples, TimeSpan holdTime, TimeSpan maxAge, double toleranceKg)
    {
        this.minSamples = minSamples;
        this.holdTime = holdTime;
        this.maxAge = maxAge;
        this.toleranceKg = toleranceKg;
    }

    public double? Value => current;

    public void Push(double kg, ScaleStability indicatorFlag, DateTime now)
    {
        if (!current.HasValue || Math.Abs(kg - anchor) > toleranceKg || indicatorFlag == ScaleStability.Unstable)
        {
            anchor = kg; anchorTime = now; sameCount = 1;
        }
        else sameCount++;

        current = kg;
        lastTime = now;
        flag = indicatorFlag;
    }

    /// <summary>The indicator sent something that is not a weight (OL, ERR...): forget the last value.</summary>
    public void Invalidate() { current = null; sameCount = 0; }

    public bool HasSignal(DateTime now) => current.HasValue && (now - lastTime) <= maxAge;

    public bool IsStable(DateTime now)
    {
        if (!HasSignal(now)) return false;
        if (flag == ScaleStability.Unstable) return false;
        if (flag == ScaleStability.Stable) return true;
        return sameCount >= minSamples && (lastTime - anchorTime) >= holdTime;
    }
}
