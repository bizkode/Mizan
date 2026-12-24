using Mizan.Core.Common;
using Mizan.Core.Domain;

namespace Mizan.Core.Licensing;

/// <summary>
/// The free trial and the activation key, in one place.
///
///  * The first time the program runs, a trial starts: all paid features work until the trial hours have passed OR the trial
///    tickets are used up, whichever comes first. The Agent sets both numbers (0 = that limit is not used; both 0 = no trial).
///  * A valid activation key (made for this PC, not expired) unlocks everything until it ends; a lifetime key never ends.
///  * Otherwise the paid features are locked.
///
/// The service keeps the state in memory and saves it only when it changes (and at most every few minutes for the clock).
/// All methods are meant for the screen's thread; the lock makes them safe if a background task asks too.
/// </summary>
public sealed class LicenseService
{
    static readonly TimeSpan SaveClockEvery = TimeSpan.FromMinutes(5);

    readonly ILicenseStorage storage;
    readonly LicenseKeyCodec codec;
    readonly IClock clock;
    readonly Func<int> weighedTickets;
    readonly object gate = new();

    LicenseState? state;           // null = the files exist but nothing in them can be trusted
    LicenseStatus status;

    public string MachineCode { get; }

    /// <summary>Raised after the status changed (trial ended, key activated, limits edited ...). May come from any thread.</summary>
    public event Action? Changed;

    public LicenseService(ILicenseStorage storage, IMachineId machine, LicenseKeyCodec codec, IClock clock, Func<int> weighedTickets)
    {
        this.storage = storage;
        this.codec = codec;
        this.clock = clock;
        this.weighedTickets = weighedTickets;
        MachineCode = Licensing.MachineCode.From(machine);
        LoadState();
        status = Compute(clock.Now);
    }

    public LicenseStatus Status { get { lock (gate) return status; } }

    /// <summary>The numbers the Agent set (for the settings card).</summary>
    public (int Hours, int Tickets) TrialLimits
    {
        get { lock (gate) return (state?.TrialHours ?? LicenseDefaults.TrialHours, state?.TrialTickets ?? LicenseDefaults.TrialTickets); }
    }

    public bool IsUnlocked(PaidFeature feature) => Status.IsUnlocked;

    /// <summary>Stops a locked feature (the screens also grey it out; this is the second line of defence).</summary>
    public void Require(PaidFeature feature)
    {
        if (!IsUnlocked(feature)) throw new BusinessRuleException("err.feature_locked");
    }

    /// <summary>Recomputes the status from the clock and the ticket count. Call it now and then (the shell does, every few seconds).</summary>
    public LicenseStatus Refresh()
    {
        LicenseStatus before, after;
        lock (gate)
        {
            before = status;
            DateTime now = clock.Now;
            if (state != null && now - state.LastSeen >= SaveClockEvery)
            {
                state.LastSeen = now;   // only moves forward; a clock put back leaves LastSeen where it was
                Save();
            }
            status = Compute(now);
            after = status;
        }
        if (!after.SameSituationAs(before)) Changed?.Invoke();
        return after;
    }

    /// <summary>Checks and installs an activation key. Raises a business-rule error that says what is wrong with it.</summary>
    public LicenseStatus Activate(string? keyText)
    {
        lock (gate)
        {
            LicenseKeyData? key = codec.TryRead(keyText);
            if (key == null) throw new BusinessRuleException("err.key_invalid");
            if (key.MachineCode != MachineCode) throw new BusinessRuleException("err.key_wrong_machine");

            DateTime today = Today(clock.Now);
            if (today > key.End) throw new BusinessRuleException("err.key_expired", TimeFormat.Date(key.End));

            LicenseKeyData? current = CurrentKey();
            if (current != null && today <= current.End && current.End > key.End) throw new BusinessRuleException("err.key_not_newer");

            state ??= FreshState();   // damaged files: a valid key starts a clean record
            state.Key = Base32.Group(Base32.Normalize(keyText), 8);
            Save();
            status = Compute(clock.Now);
        }
        Changed?.Invoke();
        return Status;
    }

    /// <summary>The Agent sets how long the free trial lasts. 0 hours = no time limit, 0 tickets = no ticket limit, both 0 = no trial.</summary>
    public void ConfigureTrial(UserAccount actor, int hours, int tickets)
    {
        RequireAgent(actor);
        if (hours < 0 || hours > LicenseDefaults.MaxTrialHours || tickets < 0 || tickets > LicenseDefaults.MaxTrialTickets)
            throw new BusinessRuleException("err.trial_range", LicenseDefaults.MaxTrialHours, LicenseDefaults.MaxTrialTickets);
        lock (gate)
        {
            EnsureState();
            state!.TrialHours = hours;
            state.TrialTickets = tickets;
            Save();
            status = Compute(clock.Now);
        }
        Changed?.Invoke();
    }

    /// <summary>The Agent starts the trial again from now (new customer, demo, support case).</summary>
    public void RestartTrial(UserAccount actor)
    {
        RequireAgent(actor);
        lock (gate)
        {
            EnsureState();
            DateTime now = clock.Now;
            state!.TrialStart = now > state.LastSeen ? now : state.LastSeen;
            state.BaselineTickets = weighedTickets();
            Save();
            status = Compute(clock.Now);
        }
        Changed?.Invoke();
    }

    // ------------------------------------------------------------------ internals
    static void RequireAgent(UserAccount actor)
    {
        if (actor == null || !actor.IsActive || !actor.IsAgent) throw new BusinessRuleException("err.agent_required");
    }

    static DateTime Today(DateTime now) => now.Date;

    LicenseState FreshState()
    {
        DateTime now = clock.Now;
        return new LicenseState { TrialStart = now, LastSeen = now, BaselineTickets = weighedTickets() };
    }

    void LoadState()
    {
        IReadOnlyList<string?> raws = storage.ReadAll();
        LicenseState? best = null;
        bool anyFile = false;
        foreach (string? raw in raws)
        {
            if (raw == null) continue;
            anyFile = true;
            LicenseState? parsed = LicenseStateCodec.TryParse(raw);
            if (parsed != null && (best == null || parsed.Revision > best.Revision)) best = parsed;
        }

        if (best != null) { state = best; HealCopies(raws); }
        else if (anyFile) state = null;                               // files exist but none can be trusted
        else { state = FreshState(); Save(); }                        // first run: the trial starts now
    }

    /// <summary>Copies that are missing, damaged or older are brought up to date again.</summary>
    void HealCopies(IReadOnlyList<string?> raws)
    {
        string current = LicenseStateCodec.Serialize(state!);
        if (raws.Any(r => r != current)) storage.WriteAll(current);
    }

    void EnsureState()
    {
        state ??= FreshState();   // the Agent repairs damaged files by setting the trial or restarting it
    }

    void Save()
    {
        if (state == null) return;
        state.Revision++;
        storage.WriteAll(LicenseStateCodec.Serialize(state));
    }

    LicenseKeyData? CurrentKey()
    {
        if (state?.Key == null) return null;
        LicenseKeyData? key = codec.TryRead(state.Key);
        return key != null && key.MachineCode == MachineCode ? key : null;
    }

    LicenseStatus Compute(DateTime now)
    {
        if (state == null)
            return new LicenseStatus(LicenseMode.Locked, LockReason.StateDamaged, null, null, null, null);

        // time never runs backwards for the licence
        DateTime effective = now > state.LastSeen ? now : state.LastSeen;

        LicenseKeyData? key = CurrentKey();
        if (key != null && Today(effective) <= key.End)
            return new LicenseStatus(LicenseMode.Licensed, LockReason.None, key.Plan, key.ExpiresOn, null, null);

        bool timeLimited = state.TrialHours > 0, ticketLimited = state.TrialTickets > 0;
        if (!timeLimited && !ticketLimited)
            return new LicenseStatus(LicenseMode.Locked, key != null ? LockReason.LicenseExpired : LockReason.TrialOff, key?.Plan, key?.ExpiresOn, null, null);

        TimeSpan? timeLeft = timeLimited ? TimeSpan.FromHours(state.TrialHours) - (effective - state.TrialStart) : null;
        int? ticketsLeft = ticketLimited ? state.TrialTickets - Math.Max(0, weighedTickets() - state.BaselineTickets) : null;

        bool running = (timeLeft == null || timeLeft > TimeSpan.Zero) && (ticketsLeft == null || ticketsLeft > 0);
        if (running)
            return new LicenseStatus(LicenseMode.Trial, LockReason.None, null, null, timeLeft, ticketsLeft);

        return new LicenseStatus(LicenseMode.Locked, key != null ? LockReason.LicenseExpired : LockReason.TrialEnded, key?.Plan, key?.ExpiresOn, null, null);
    }
}
