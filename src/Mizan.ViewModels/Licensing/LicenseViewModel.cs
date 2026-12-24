using System.Collections.ObjectModel;
using System.Globalization;
using Mizan.Core.Common;
using Mizan.Core.Licensing;
using Mizan.Core.Localization;
using Mizan.ViewModels.Infrastructure;

namespace Mizan.ViewModels.Licensing;

/// <summary>One activation offer (monthly, annual, lifetime) as a card in the activation window.</summary>
public sealed class OfferViewModel : ObservableObject
{
    bool selected;

    /// <param name="select">What a click on the card does (the window marks this card as the chosen one).</param>
    public OfferViewModel(LicenseOffer offer, Action<OfferViewModel> select)
    {
        Offer = offer;
        SelectCommand = new RelayCommand(() => select(this));
    }

    /// <summary>A click on the card.</summary>
    public RelayCommand SelectCommand { get; }

    public LicenseOffer Offer { get; }
    public LicensePlan Plan => Offer.Plan;
    public string Title => Localizer.Instance.Get(Offer.TitleKey);
    public string Hint => Localizer.Instance.Get(Offer.DurationKey);
    public string PriceText => Offer.Price ?? Localizer.Instance.Get("license.contact_for_price");
    public bool IsSelected { get => selected; set => SetProperty(ref selected, value); }
    public void LanguageChanged() { OnPropertyChanged(nameof(Title)); OnPropertyChanged(nameof(Hint)); OnPropertyChanged(nameof(PriceText)); }
}

/// <summary>
/// Everything the screens need to know about the licence:
///  - the status ("Licensed until ...", "Free trial ended") for the header chip and the settings card. While the free trial runs
///    NOTHING about it is shown (no countdown, no chip, no prompt): the end of the trial is noticed only when it comes, as the
///    padlocks over the paid features. Only the Agent, who sets the trial, sees the trial boxes in the settings.
///  - <see cref="Allow"/>: the one question every paid feature asks before it runs (it opens the activation window when locked),
///  - the activation window itself (machine code, offers, contact details, key box),
///  - the Agent's trial settings.
/// </summary>
public sealed class LicenseViewModel : ObservableObject
{
    /// <summary>How often the status is recomputed (the screen's 1-second tick counts these).</summary>
    const int RefreshEverySeconds = 15;
    /// <summary>100 ms ticks to wait after the last key press in a trial box (about 0.8 s).</summary>
    const int TypingPauseTicks = 8;

    readonly AppSession session;
    readonly LicenseService service;

    bool activationOpen;
    string keyText = "";
    int secondsSinceRefresh;
    OfferViewModel? selectedOffer;

    // the Agent's trial boxes (saved after a typing pause, like every other setting)
    string trialHours = "", trialTickets = "";
    int pendingTicks;
    bool loadingTrial;

    public LicenseViewModel(AppSession session)
    {
        this.session = session;
        service = session.Services.License;

        Offers = new ObservableCollection<OfferViewModel>(LicenseOffers.All.Select(o => new OfferViewModel(o, SelectOffer)));
        SelectOffer(Offers.FirstOrDefault(o => o.Plan == LicensePlan.Annual) ?? Offers[0]);

        OpenCommand = new RelayCommand(Open);
        CloseCommand = new RelayCommand(Close);
        ActivateCommand = new RelayCommand(Activate, () => keyText.Trim().Length > 0);
        PasteKeyCommand = new AsyncCommand(PasteKeyAsync);
        CopyMachineCodeCommand = new AsyncCommand(() => CopyAsync(MachineCode, "license.copied_code"));
        CopyEmailCommand = new AsyncCommand(() => CopyAsync(ContactEmail, "license.copied_email"));
        RequestKeyCommand = new RelayCommand(RequestKey);
        OpenEmailCommand = new RelayCommand(() => session.Services.Files.OpenUrl("mailto:" + ContactEmail));
        OpenTelegramCommand = new RelayCommand(() => session.Services.Files.OpenUrl(LicenseContact.TelegramUrl));
        SelectOfferCommand = new RelayCommand(p => { if (p is OfferViewModel o) SelectOffer(o); });
        RestartTrialCommand = new RelayCommand(RestartTrial);

        service.Changed += RaiseStatus;
        session.PropertyChanged += (_, _) => { OnPropertyChanged(nameof(IsAgent)); OnPropertyChanged(nameof(ShowLicenseCard)); LoadTrialBoxes(); };
        Localizer.Instance.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName != "Item[]") return;
            foreach (var o in Offers) o.LanguageChanged();
            RaiseStatus();
        };
        LoadTrialBoxes();
    }

    public LocalizedMessage Message { get; } = new();
    public LocalizedMessage TrialMessage { get; } = new();

    // ---------------------------------------------------------------- status
    public LicenseStatus Status => service.Status;
    public bool IsUnlocked => service.Status.IsUnlocked;
    public bool IsLocked => !IsUnlocked;
    public bool IsTrial => service.Status.Mode == LicenseMode.Trial;
    public bool IsLicensed => service.Status.Mode == LicenseMode.Licensed;
    public string StatusIconKey => IsLicensed ? "key" : IsTrial ? "clock" : "lock";

    // ---- what the screens show about the licence (nothing at all while the free trial runs)
    /// <summary>The header chip: only when licensed or locked, never during the trial.</summary>
    public bool ShowStatusChip => !IsTrial;
    /// <summary>The status line and the "paid features" caption of the settings card and the activation window: never during the trial.</summary>
    public bool ShowStatusLine => !IsTrial;
    /// <summary>The licence card of the settings page: hidden during the trial, except for the Agent who sets the trial there.</summary>
    public bool ShowLicenseCard => !IsTrial || session.IsAgent;

    /// <summary>One line for the header chip and the settings card. Empty during the free trial (it is never shown there).</summary>
    public string StatusText
    {
        get
        {
            var tr = Localizer.Instance;
            LicenseStatus s = service.Status;
            switch (s.Mode)
            {
                case LicenseMode.Trial:
                    return "";
                case LicenseMode.Licensed:
                    return s.IsLifetime
                        ? tr.Get("license.status_lifetime")
                        : tr.Format("license.status_licensed", PlanName(s.Plan), TimeFormat.Date(s.ExpiresOn ?? DateTime.Today));
                default:
                    return s.Reason switch
                    {
                        LockReason.LicenseExpired => tr.Format("license.status_expired", s.ExpiresOn.HasValue ? TimeFormat.Date(s.ExpiresOn.Value) : ""),
                        LockReason.StateDamaged => tr.Get("license.status_damaged"),
                        LockReason.TrialOff => tr.Get("license.status_trial_off"),
                        _ => tr.Get("license.status_trial_ended")
                    };
            }
        }
    }

    public string MachineCode => service.MachineCode;

    static string PlanName(LicensePlan? plan) => Localizer.Instance.Get(plan switch
    {
        LicensePlan.Monthly => "license.plan_monthly",
        LicensePlan.Annual => "license.plan_annual",
        _ => "license.plan_lifetime"
    });

    void RaiseStatus()
    {
        foreach (string n in new[] { nameof(Status), nameof(IsUnlocked), nameof(IsLocked), nameof(IsTrial), nameof(IsLicensed), nameof(StatusIconKey), nameof(StatusText), nameof(MachineCode),
                                  nameof(ShowStatusChip), nameof(ShowStatusLine), nameof(ShowLicenseCard) })
            OnPropertyChanged(n);
    }

    /// <summary>Recomputes the status now (after a ticket was completed, or before a locked feature is refused).</summary>
    public void Refresh()
    {
        service.Refresh();
        secondsSinceRefresh = 0;
        RaiseStatus();
    }

    /// <summary>
    /// Called by the window once a second. Every 15 seconds it re-reads the licence so a trial that has just ended locks the paid
    /// features at once. Nothing is announced while the trial runs, so there is no per-second screen update at all.
    /// </summary>
    public void Tick()
    {
        if (++secondsSinceRefresh >= RefreshEverySeconds) Refresh();
    }

    // ---------------------------------------------------------------- the question every paid feature asks
    /// <summary>
    /// True when the feature may run. When it is locked the activation window opens and false comes back, so the caller
    /// simply returns. (The service checks again inside the feature, so a bug here cannot unlock anything.)
    /// </summary>
    public bool Allow(PaidFeature feature)
    {
        service.Refresh();
        if (service.IsUnlocked(feature)) return true;
        RaiseStatus();
        Open();
        return false;
    }

    // ---------------------------------------------------------------- activation window
    public bool IsActivationOpen { get => activationOpen; private set => SetProperty(ref activationOpen, value); }
    public string KeyText
    {
        get => keyText;
        set { if (SetProperty(ref keyText, value)) { ActivateCommand.RaiseCanExecuteChanged(); if (Message.IsVisible) Message.Clear(); } }
    }

    public ObservableCollection<OfferViewModel> Offers { get; }
    public OfferViewModel? SelectedOffer { get => selectedOffer; private set => SetProperty(ref selectedOffer, value); }

    public string ContactEmail => LicenseContact.Email;
    public string ContactPhone => LicenseContact.Phone;
    public string ContactTelegram => LicenseContact.Telegram;

    public RelayCommand OpenCommand { get; }
    public RelayCommand CloseCommand { get; }
    public RelayCommand ActivateCommand { get; }
    public AsyncCommand PasteKeyCommand { get; }
    public AsyncCommand CopyMachineCodeCommand { get; }
    public AsyncCommand CopyEmailCommand { get; }
    public RelayCommand RequestKeyCommand { get; }
    public RelayCommand OpenEmailCommand { get; }
    public RelayCommand OpenTelegramCommand { get; }
    public RelayCommand SelectOfferCommand { get; }

    public void Open()
    {
        Message.Clear();
        KeyText = "";
        RaiseStatus();
        IsActivationOpen = true;
    }

    public void Close() => IsActivationOpen = false;

    void SelectOffer(OfferViewModel offer)
    {
        foreach (var o in Offers) o.IsSelected = o == offer;
        SelectedOffer = offer;
    }

    void Activate()
    {
        try
        {
            LicenseStatus s = service.Activate(keyText);
            RaiseStatus();
            KeyText = "";
            Message.Success(s.IsLifetime ? "license.activated_lifetime" : "license.activated", PlanName(s.Plan), s.ExpiresOn.HasValue ? TimeFormat.Date(s.ExpiresOn.Value) : "");
        }
        catch (Exception ex) { Message.Error(ex); }
    }

    async Task PasteKeyAsync()
    {
        try
        {
            string? text = await session.Services.Clipboard.GetTextAsync();
            if (!string.IsNullOrWhiteSpace(text)) KeyText = text.Trim();
        }
        catch (Exception ex) { Message.Error(ex); }
    }

    async Task CopyAsync(string text, string doneKey)
    {
        try
        {
            await session.Services.Clipboard.SetTextAsync(text);
            Message.Success(doneKey);
        }
        catch (Exception ex) { Message.Error(ex); }
    }

    /// <summary>Opens a new e-mail to the seller with the machine code and the chosen offer already written in.</summary>
    void RequestKey()
    {
        var tr = Localizer.Instance;
        string company = "";
        try { company = session.Services.Master.GetCompanySettings().CompanyName; } catch { /* the e-mail still works without it */ }
        string plan = selectedOffer == null ? "" : selectedOffer.Title;
        string subject = tr.Format("license.mail_subject", plan);
        string body = tr.Format("license.mail_body", plan, MachineCode, company);
        session.Services.Files.OpenUrl(LicenseContact.MailtoUrl(MachineCode, subject, body));
    }

    // ---------------------------------------------------------------- the Agent's trial settings
    public bool IsAgent => session.IsAgent;

    public string TrialHoursText
    {
        get => trialHours;
        set { if (SetProperty(ref trialHours, value) && !loadingTrial) pendingTicks = TypingPauseTicks; }
    }

    public string TrialTicketsText
    {
        get => trialTickets;
        set { if (SetProperty(ref trialTickets, value) && !loadingTrial) pendingTicks = TypingPauseTicks; }
    }

    public RelayCommand RestartTrialCommand { get; }

    /// <summary>Shows the numbers that are stored (when the settings screen opens).</summary>
    public void LoadTrialBoxes()
    {
        loadingTrial = true;
        try
        {
            var (hours, tickets) = service.TrialLimits;
            TrialHoursText = hours.ToString(CultureInfo.InvariantCulture);
            TrialTicketsText = tickets.ToString(CultureInfo.InvariantCulture);
            pendingTicks = 0;
        }
        finally { loadingTrial = false; }
    }

    /// <summary>Called by the window's 100 ms timer: saves the trial boxes once the Agent stops typing.</summary>
    public void TickLive()
    {
        if (pendingTicks > 0 && --pendingTicks == 0) FlushNow();
    }

    void FlushNow()
    {
        pendingTicks = 1;
        FlushPending();
    }

    public void FlushPending()
    {
        if (pendingTicks <= 0) return;
        if (session.CurrentUser == null) { pendingTicks = 0; return; }   // signed out in the meantime: nothing to save for
        SaveTrial();
    }

    void SaveTrial()
    {
        pendingTicks = 0;
        try
        {
            if (!int.TryParse(trialHours.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int hours) ||
                !int.TryParse(trialTickets.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int tickets))
                throw new BusinessRuleException("err.trial_range", LicenseDefaults.MaxTrialHours, LicenseDefaults.MaxTrialTickets);
            service.ConfigureTrial(session.CurrentUser!, hours, tickets);
            RaiseStatus();
            TrialMessage.Success("license.trial_saved");
        }
        catch (Exception ex) { TrialMessage.Error(ex); }
    }

    void RestartTrial()
    {
        try
        {
            FlushPending();
            service.RestartTrial(session.CurrentUser!);
            RaiseStatus();
            TrialMessage.Success("license.trial_restarted");
        }
        catch (Exception ex) { TrialMessage.Error(ex); }
    }
}
