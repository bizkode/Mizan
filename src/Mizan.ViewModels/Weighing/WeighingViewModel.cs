using System.Collections.ObjectModel;
using System.Globalization;
using Mizan.Core.Common;
using Mizan.Core.Domain;
using Mizan.Core.Licensing;
using Mizan.Core.Localization;
using Mizan.Core.Services;
using Mizan.Scale;
using Mizan.ViewModels.Infrastructure;
using Mizan.ViewModels.Shell;

namespace Mizan.ViewModels.Weighing;

/// <summary>
/// The weighing screen. One truck visit has two weighings:
///  - 1st weighing: type the plate, capture the weight (or type it in manual mode) -> an OPEN ticket;
///  - 2nd weighing: the plate matches an open ticket -> capture again -> the ticket is COMPLETED and the receipt can be printed.
/// Manual mode lets an operator type the weights; the first and the second weight can both be typed, in one go, and are then locked.
/// Customer, material and truck type must not be empty at the 2nd weighing or in manual mode; the truck type decides the weighing fee.
/// </summary>
public sealed class WeighingViewModel : ObservableObject
{
    /// <summary>How long the success animation stays on screen: 24 ticks of the 100 ms timer (2.4 seconds).</summary>
    const int SuccessTicks = 24;

    readonly AppSession session;
    readonly LiveWeightViewModel live;
    readonly ReceiptActions receipts;

    string plate = "", trailer = "", customer = "", material = "", comeFrom = "", goTo = "", explanation = "";
    string manualFirst = "", manualSecond = "";
    bool isManual;
    bool customerInvalid, materialInvalid, truckInvalid;
    string? truckType;
    FeeSchedule fees = new(new Dictionary<string, decimal>());
    WeighingTicket? active;
    TicketRow? selectedOpen;
    WeighingTicket? lastCompleted;
    bool loadingForm;

    // success animation: shown for a moment after a ticket is created or completed
    bool showSuccess, restartSuccess;
    int successTicksLeft;
    string successTitle = "", successDetail = "";
    string successKey = "", successSubKey = "";
    object[] successArgs = Array.Empty<object>(), successSubArgs = Array.Empty<object>();

    public WeighingViewModel(AppSession session, LiveWeightViewModel live)
    {
        this.session = session;
        this.live = live;
        receipts = new ReceiptActions(session);
        TruckOptions = TruckTypes.All.Select(k => new TruckOption(k, SelectTruck)).ToArray();

        CaptureCommand = new AsyncCommand(CaptureAsync);
        SaveManualCommand = new AsyncCommand(SaveManualAsync);
        ClearCommand = new RelayCommand(ClearForm);
        VoidSelectedCommand = new AsyncCommand(VoidSelectedAsync, () => selectedOpen != null);
        PrintLastCommand = new AsyncCommand(PrintLastAsync, () => lastCompleted != null);
        SavePdfLastCommand = new AsyncCommand(SavePdfLastAsync, () => lastCompleted != null);
        RefreshCommand = new RelayCommand(Reload);
        OpenTickets.CollectionChanged += (_, _) => OnPropertyChanged(nameof(IsInsideEmpty));
        UseScaleCommand = new RelayCommand(() => IsManual = false);
        UseManualCommand = new RelayCommand(() => IsManual = true);

        live.PrintKeyPressed += OnScalePrintKey;
        Localizer.Instance.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName != "Item[]") return;
            foreach (var r in OpenTickets) r.LanguageChanged();
            foreach (TruckOption o in TruckOptions) o.LanguageChanged();
            OnPropertyChanged(nameof(TruckFeeText));
            RaiseStepChanged();
            RaiseResultChanged();
            RefreshSuccessText();
        };
        session.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(AppSession.CurrentUser)) OnPropertyChanged(nameof(OperatorName)); };
        session.License.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(Licensing.LicenseViewModel.IsUnlocked)) OnTruckFeesLockChanged(); };
    }

    // ---------------------------------------------------------------- bindable state
    public LiveWeightViewModel Live => live;
    public LocalizedMessage Message { get; } = new();
    /// <summary>Lock state of the paid "save receipt as PDF" button.</summary>
    public Licensing.LicenseViewModel License => session.License;

    // ---------------------------------------------------------------- success animation
    /// <summary>True for a moment after a ticket was created or completed: the screen plays its success animation.</summary>
    public bool ShowSuccess { get => showSuccess; private set => SetProperty(ref showSuccess, value); }
    public string SuccessTitle { get => successTitle; private set => SetProperty(ref successTitle, value); }
    public string SuccessDetail { get => successDetail; private set => SetProperty(ref successDetail, value); }

    /// <summary>Plays the animation (again, when one is still showing). The words follow the language, also while it is on screen.</summary>
    void Celebrate(string titleKey, object[] titleArgs, string detailKey, object[] detailArgs)
    {
        successKey = titleKey; successArgs = titleArgs;
        successSubKey = detailKey; successSubArgs = detailArgs;
        RefreshSuccessText();
        successTicksLeft = SuccessTicks;
        if (showSuccess)
        {
            // already showing: switch off for one tick so the screen restarts the animation for the new ticket
            ShowSuccess = false;
            restartSuccess = true;
        }
        else ShowSuccess = true;
    }

    void RefreshSuccessText()
    {
        if (successKey.Length == 0) return;
        SuccessTitle = Localizer.Instance.Format(successKey, successArgs);
        SuccessDetail = successSubKey.Length == 0 ? "" : Localizer.Instance.Format(successSubKey, successSubArgs);
    }

    /// <summary>Called by the window's 100 ms timer: starts a restarted animation and hides it again after a moment.</summary>
    public void Tick()
    {
        if (restartSuccess) { restartSuccess = false; ShowSuccess = true; return; }
        if (showSuccess && --successTicksLeft <= 0) ShowSuccess = false;
    }

    public BulkObservableCollection<TicketRow> OpenTickets { get; } = new();
    /// <summary>True when no truck is inside (the list then shows a friendly "no truck inside" text).</summary>
    public bool IsInsideEmpty => OpenTickets.Count == 0;
    public BulkObservableCollection<string> CustomerNames { get; } = new();
    public BulkObservableCollection<string> MaterialNames { get; } = new();
    public BulkObservableCollection<string> LocationNames { get; } = new();
    public BulkObservableCollection<string> PlateNames { get; } = new();

    public string OperatorName => session.UserDisplay;

    /// <summary>True while this screen is the one on display (the PRINT key only captures here).</summary>
    public bool IsActivePage { get; set; }

    public string Plate { get => plate; set { if (SetProperty(ref plate, value)) OnPlateChanged(); } }
    public string Trailer { get => trailer; set => SetProperty(ref trailer, value); }
    public string Customer { get => customer; set { if (SetProperty(ref customer, value)) CustomerInvalid = false; } }
    public string Material { get => material; set { if (SetProperty(ref material, value)) MaterialInvalid = false; } }
    public string ComeFrom { get => comeFrom; set => SetProperty(ref comeFrom, value); }
    public string GoTo { get => goTo; set => SetProperty(ref goTo, value); }
    public string Explanation { get => explanation; set => SetProperty(ref explanation, value); }

    public bool CustomerInvalid { get => customerInvalid; private set => SetProperty(ref customerInvalid, value); }
    public bool MaterialInvalid { get => materialInvalid; private set => SetProperty(ref materialInvalid, value); }
    public bool TruckInvalid { get => truckInvalid; private set => SetProperty(ref truckInvalid, value); }

    // ---------------------------------------------------------------- truck type (decides the weighing fee)
    /// <summary>The picker tiles, in screen order: the four trucks with an icon, then "Other". Created once.</summary>
    public IReadOnlyList<TruckOption> TruckOptions { get; }

    /// <summary>The chosen truck type (one of <see cref="TruckTypes"/>), or null while none is chosen.</summary>
    public string? TruckType
    {
        get => truckType;
        private set
        {
            if (!SetProperty(ref truckType, value)) return;
            foreach (TruckOption o in TruckOptions) o.IsSelected = o.Key == value;
            TruckInvalid = false;
            OnPropertyChanged(nameof(TruckFeeText));
        }
    }

    /// <summary>
    /// Truck types and their fees are a paid feature. While it is locked the tiles are covered, no type is needed, and every ticket
    /// pays the standard fee: weighing itself never stops.
    /// </summary>
    public bool TruckFeesLocked => session.License.IsLocked;

    /// <summary>The operator taps a tile (or code sets the type): the type decides the fee shown under the tiles. Ignored while locked.</summary>
    public void SelectTruck(string? type)
    {
        if (TruckFeesLocked) return;
        TruckType = TruckTypes.Normalize(type);
    }

    /// <summary>"Weighing fee: 250.00 ETB" for the chosen type, or a hint to pick one. While locked: the standard fee every ticket pays.</summary>
    public string TruckFeeText => TruckFeesLocked
        ? Localizer.Instance.Format("weigh.truck_fee", TextUtil.Money(fees.For(TruckTypes.Other)))
        : truckType == null
            ? Localizer.Instance.Get("weigh.truck_fee_choose")
            : Localizer.Instance.Format("weigh.truck_fee", TextUtil.Money(fees.For(truckType)));

    void OnTruckFeesLockChanged()
    {
        if (TruckFeesLocked && truckType != null) TruckType = null;   // a type chosen during the trial is not used any more
        TruckInvalid = false;
        OnPropertyChanged(nameof(TruckFeesLocked));
        OnPropertyChanged(nameof(TruckRequired));
        OnPropertyChanged(nameof(TruckFeeText));
    }

    /// <summary>Manual weight entry (typed instead of read from the scale). Allowed for operators and administrators.</summary>
    public bool IsManual
    {
        get => isManual;
        set
        {
            if (!SetProperty(ref isManual, value)) return;
            Message.Clear();
            OnPropertyChanged(nameof(IsScaleMode));
            OnPropertyChanged(nameof(CustomerRequired));
            OnPropertyChanged(nameof(MaterialRequired));
            OnPropertyChanged(nameof(TruckRequired));
            OnPropertyChanged(nameof(CanTypeFirst));
            OnPropertyChanged(nameof(CanTypeSecond));
        }
    }
    public bool IsScaleMode => !isManual;

    public string ManualFirst { get => manualFirst; set { SetProperty(ref manualFirst, value); Message.Clear(); } }
    public string ManualSecond { get => manualSecond; set { SetProperty(ref manualSecond, value); Message.Clear(); } }

    /// <summary>The truck is already inside: this is its 2nd weighing.</summary>
    public bool IsSecondWeighing => active != null;
    public WeighingTicket? ActiveTicket => active;

    /// <summary>In manual mode the 1st weight can be typed only while there is no ticket yet (it is locked after that).</summary>
    public bool CanTypeFirst => isManual && active == null;
    public bool CanTypeSecond => isManual;

    public string StepKey => active == null ? "weigh.step_first" : "weigh.step_second";
    public string CaptureKey => active == null ? "weigh.capture_first" : "weigh.capture_second";
    /// <summary>"1st weighing" / "2nd weighing", "Capture 1st weight" / "Capture 2nd weight" and the manual-entry hint, in the chosen language.</summary>
    public string StepText => Localizer.Instance.Get(StepKey);
    public string CaptureText => Localizer.Instance.Get(CaptureKey);
    public string ManualHint => Localizer.Instance.Get(active == null ? "weigh.manual_hint" : "weigh.manual_hint_second");
    public string FirstWeightText => active == null ? "" : TextUtil.Kg(active.FirstWeightKg);
    public string FirstWeightSource => active == null ? "" : TicketLabels(active.FirstIsManual);
    public string ActiveInfo => active == null ? "" : Localizer.Instance.Format("weigh.ticket_inside", active.TicketNr, TimeFormat.DateTime(active.EnterDateTime));

    /// <summary>Customer and material are mandatory at the 2nd weighing and for every manual entry (the star next to the field).</summary>
    public bool CustomerRequired => isManual || active != null;
    public bool MaterialRequired => isManual || active != null;
    public bool TruckRequired => (isManual || active != null) && !TruckFeesLocked;

    public TicketRow? SelectedOpenTicket
    {
        get => selectedOpen;
        set
        {
            if (!SetProperty(ref selectedOpen, value)) return;
            VoidSelectedCommand.RaiseCanExecuteChanged();
            if (value != null) Plate = value.Plate;
        }
    }

    // ---- result of the last completed ticket
    public bool HasResult => lastCompleted != null;
    public WeighingTicket? LastCompleted => lastCompleted;
    public string ResultNet => lastCompleted == null ? "" : TextUtil.Kg(lastCompleted.NetWeightKg);
    public string ResultTitle => lastCompleted == null ? "" : Localizer.Instance.Format("weigh.result_title", lastCompleted.TicketNr);
    public string ResultDetail => lastCompleted == null ? "" :
        Localizer.Instance.Format("weigh.result_detail", lastCompleted.LicensePlateSnapshot, TextUtil.Kg(lastCompleted.FirstWeightKg), TextUtil.Kg(lastCompleted.SecondWeightKg),
                                  TicketTypeText(lastCompleted));

    public RelayCommand UseScaleCommand { get; }
    public RelayCommand UseManualCommand { get; }
    public AsyncCommand CaptureCommand { get; }
    public AsyncCommand SaveManualCommand { get; }
    public RelayCommand ClearCommand { get; }
    public AsyncCommand VoidSelectedCommand { get; }
    public AsyncCommand PrintLastCommand { get; }
    public AsyncCommand SavePdfLastCommand { get; }
    public RelayCommand RefreshCommand { get; }

    // ---------------------------------------------------------------- loading
    /// <summary>Re-reads the open tickets and the drop-down lists. Called when the screen is shown.</summary>
    public void Reload()
    {
        WeighingScreenData data = session.Services.Weighing.GetScreenData();   // one read, not six
        ReplaceRows(data.OpenTickets);
        Fill(CustomerNames, data.Customers);
        Fill(MaterialNames, data.Materials);
        fees = data.Fees;
        OnPropertyChanged(nameof(TruckFeeText));
        Fill(LocationNames, data.Locations);
        Fill(PlateNames, data.Plates);
        MatchActive();
    }

    void ReplaceRows(IEnumerable<WeighingTicket> tickets)
    {
        string? keep = selectedOpen?.Plate;
        OpenTickets.ReplaceAll(tickets.Select(t => new TicketRow(t)));
        if (keep != null) { selectedOpen = OpenTickets.FirstOrDefault(r => r.Plate == keep); OnPropertyChanged(nameof(SelectedOpenTicket)); }
    }

    static void Fill<T>(BulkObservableCollection<T> target, IEnumerable<T> source)
    {
        var list = source.ToList();
        if (target.SequenceEqual(list)) return;   // nothing changed: do not redraw the list
        target.ReplaceAll(list);
    }

    // ---------------------------------------------------------------- plate -> 1st or 2nd weighing
    void OnPlateChanged()
    {
        if (loadingForm) return;
        Message.Clear();
        MatchActive();
    }

    void MatchActive()
    {
        string? key = TextUtil.Plate(plate);
        TicketRow? matchRow = key == null ? null : OpenTickets.FirstOrDefault(t => string.Equals(t.Plate, key, StringComparison.OrdinalIgnoreCase));
        WeighingTicket? match = matchRow?.Ticket;
        if (ReferenceEquals(match, active) || (match != null && active != null && match.Id == active.Id))
        {
            active = match ?? active;
            return;
        }

        active = match;
        if (match != null) LoadDetails(match);
        else if (key != null) PrefillFromVehicle(key);

        if (selectedOpen != null && (match == null || selectedOpen.Id != match.Id))
        {
            selectedOpen = matchRow;
            OnPropertyChanged(nameof(SelectedOpenTicket));
            VoidSelectedCommand.RaiseCanExecuteChanged();
        }
        RaiseStepChanged();
    }

    void LoadDetails(WeighingTicket t)
    {
        loadingForm = true;
        try
        {
            Trailer = t.TrailerPlateSnapshot ?? "";
            Customer = t.CustomerNameSnapshot ?? "";
            Material = t.MaterialNameSnapshot ?? "";
            ComeFrom = t.ComeFromText ?? "";
            GoTo = t.GoFromText ?? "";
            Explanation = t.Explanation ?? "";
            TruckType = TruckFeesLocked ? null : t.TruckType;
        }
        finally { loadingForm = false; }
    }

    void PrefillFromVehicle(string plateKey)
    {
        // a known truck brings back its usual customer (only when nothing has been typed yet)
        if (customer.Length > 0) return;
        try
        {
            Vehicle? v = session.Services.Master.FindVehicle(plateKey);
            if (v?.DefaultCustomerName != null) Customer = v.DefaultCustomerName;
        }
        catch { /* a convenience only */ }
    }

    void RaiseStepChanged()
    {
        OnPropertyChanged(nameof(IsSecondWeighing));
        OnPropertyChanged(nameof(ActiveTicket));
        OnPropertyChanged(nameof(StepKey));
        OnPropertyChanged(nameof(CaptureKey));
        OnPropertyChanged(nameof(StepText));
        OnPropertyChanged(nameof(CaptureText));
        OnPropertyChanged(nameof(ManualHint));
        OnPropertyChanged(nameof(FirstWeightText));
        OnPropertyChanged(nameof(FirstWeightSource));
        OnPropertyChanged(nameof(ActiveInfo));
        OnPropertyChanged(nameof(CustomerRequired));
        OnPropertyChanged(nameof(MaterialRequired));
        OnPropertyChanged(nameof(TruckRequired));
        OnPropertyChanged(nameof(CanTypeFirst));
    }

    // ---------------------------------------------------------------- capture from the scale
    void OnScalePrintKey()
    {
        if (!IsActivePage || isManual || !CaptureCommand.CanExecute(null)) return;
        CaptureCommand.Execute(null);
    }

    async Task CaptureAsync()
    {
        Message.Clear();
        try
        {
            ScaleReading r = live.Reading;
            string? problem = r.CaptureProblemKey;
            if (problem != null) { Message.Error(problem); return; }
            double kg = r.WeightKg!.Value;
            if (!CheckFormBeforeSecond()) return;

            if (active == null)
            {
                var t = session.Services.Weighing.StartTicket(new NewTicketRequest
                {
                    Plate = plate, Details = Details(), FirstWeightKg = kg, FirstAlibiNr = r.AlibiNr, FirstRaw = r.RawLine
                }, session.CurrentUser);
                live.AcknowledgeCapture();
                Message.Success("weigh.first_saved", t.TicketNr, TextUtil.Kg(kg));
                CelebrateFirst(t, kg);
                ClearForm(keepMessage: true);
                Reload();
            }
            else
            {
                var t = session.Services.Weighing.CompleteTicket(new CompleteTicketRequest
                {
                    TicketId = active.Id, Details = Details(), SecondWeightKg = kg, SecondAlibiNr = r.AlibiNr, SecondRaw = r.RawLine
                }, session.CurrentUser);
                live.AcknowledgeCapture();
                await AfterCompletedAsync(t);
            }
        }
        catch (Exception ex) { ShowError(ex); }
    }

    // ---------------------------------------------------------------- manual entry
    async Task SaveManualAsync()
    {
        Message.Clear();
        try
        {
            if (!CheckFormBeforeSecond(forceBoth: true)) return;

            if (active == null)
            {
                if (!TryWeight(manualFirst, out double first)) { Message.Error("err.first_weight_invalid"); return; }
                bool hasSecond = !string.IsNullOrWhiteSpace(manualSecond);
                double? second = null;
                if (hasSecond)
                {
                    if (!TryWeight(manualSecond, out double s2)) { Message.Error("err.second_weight_invalid"); return; }
                    second = s2;
                }

                var t = session.Services.Weighing.StartTicket(new NewTicketRequest
                {
                    Plate = plate, Details = Details(), FirstWeightKg = first, FirstIsManual = true,
                    SecondWeightKg = second, SecondIsManual = second.HasValue
                }, session.CurrentUser);

                if (t.Status == TicketStatus.Completed) await AfterCompletedAsync(t);
                else
                {
                    Message.Success("weigh.first_saved", t.TicketNr, TextUtil.Kg(first));
                    CelebrateFirst(t, first);
                    ClearForm(keepMessage: true);
                    Reload();
                }
            }
            else
            {
                if (!TryWeight(manualSecond, out double second)) { Message.Error("err.second_weight_invalid"); return; }
                var t = session.Services.Weighing.CompleteTicket(new CompleteTicketRequest
                {
                    TicketId = active.Id, Details = Details(), SecondWeightKg = second, SecondIsManual = true
                }, session.CurrentUser);
                await AfterCompletedAsync(t);
            }
        }
        catch (Exception ex) { ShowError(ex); }
    }

    /// <summary>Parses "38250" or "38250.5"; spaces and thousands commas are ignored.</summary>
    public static bool TryWeight(string? text, out double kg)
    {
        kg = 0;
        string s = (text ?? "").Trim().Replace(" ", "").Replace(",", "");
        if (s.Length == 0) return false;
        return double.TryParse(s, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out kg) && kg > 0 && kg < 10_000_000;
    }

    // ---------------------------------------------------------------- shared steps
    /// <summary>Customer, material and truck type may not be empty at the 2nd weighing or in manual mode: tell the operator which field.</summary>
    bool CheckFormBeforeSecond(bool forceBoth = false)
    {
        if (!(isManual || active != null || forceBoth)) return true;
        bool noCustomer = string.IsNullOrWhiteSpace(customer);
        bool noMaterial = string.IsNullOrWhiteSpace(material);
        bool noTruck = truckType == null && !TruckFeesLocked;
        CustomerInvalid = noCustomer;
        MaterialInvalid = noMaterial;
        TruckInvalid = noTruck;
        if (noCustomer) { Message.Error("err.customer_required"); return false; }
        if (noMaterial) { Message.Error("err.material_required"); return false; }
        if (noTruck) { Message.Error("err.truck_type_required"); return false; }
        return true;
    }

    TicketDetails Details() => new()
    {
        TrailerPlate = trailer, Customer = customer, Material = material, ComeFrom = comeFrom, GoFrom = goTo, Explanation = explanation, TruckType = TruckFeesLocked ? null : truckType
    };

    void ShowError(Exception ex)
    {
        Message.Error(ex);
        if (ex is BusinessRuleException b)
        {
            if (b.Code == "err.customer_required") CustomerInvalid = true;
            if (b.Code == "err.material_required") MaterialInvalid = true;
            if (b.Code == "err.truck_type_required") TruckInvalid = true;
        }
    }

    void CelebrateFirst(WeighingTicket t, double kg)
    {
        Celebrate("weigh.success_created", new object[] { t.TicketNr }, "weigh.success_created_detail", new object[] { t.LicensePlateSnapshot, TextUtil.Kg(kg) });
        session.License.Refresh();   // a ticket was created: the trial's ticket count may have changed
    }

    async Task AfterCompletedAsync(WeighingTicket t)
    {
        lastCompleted = t;
        RaiseResultChanged();
        Message.Success("weigh.completed", t.TicketNr, TextUtil.Kg(t.NetWeightKg));
        Celebrate("weigh.success_completed", new object[] { t.TicketNr }, "weigh.success_completed_detail", new object[] { t.LicensePlateSnapshot, TextUtil.Kg(t.NetWeightKg) });
        session.License.Refresh();   // a weighing was completed: it counts against a ticket-limited trial
        ClearForm(keepMessage: true);
        Reload();

        if (session.Settings.PrintAfterSave)
        {
            try { await receipts.PrintAsync(t.Id); }
            catch (Exception ex) { Message.Error("weigh.print_failed", ex.Message); }
        }
    }

    void RaiseResultChanged()
    {
        OnPropertyChanged(nameof(HasResult));
        OnPropertyChanged(nameof(LastCompleted));
        OnPropertyChanged(nameof(ResultNet));
        OnPropertyChanged(nameof(ResultTitle));
        OnPropertyChanged(nameof(ResultDetail));
        PrintLastCommand.RaiseCanExecuteChanged();
        SavePdfLastCommand.RaiseCanExecuteChanged();
    }

    public void ClearForm() => ClearForm(keepMessage: false);

    void ClearForm(bool keepMessage)
    {
        loadingForm = true;
        try
        {
            Plate = ""; Trailer = ""; Customer = ""; Material = ""; ComeFrom = ""; GoTo = ""; Explanation = "";
            ManualFirst = ""; ManualSecond = "";
        }
        finally { loadingForm = false; }
        CustomerInvalid = false;
        MaterialInvalid = false;
        TruckType = null;
        TruckInvalid = false;
        selectedOpen = null;
        OnPropertyChanged(nameof(SelectedOpenTicket));
        VoidSelectedCommand.RaiseCanExecuteChanged();
        active = null;
        RaiseStepChanged();
        if (!keepMessage) Message.Clear();
    }

    // ---------------------------------------------------------------- void / print
    async Task VoidSelectedAsync()
    {
        if (selectedOpen == null) return;
        var d = session.Services.Dialogs;
        var tr = Localizer.Instance;
        string? reason = await d.PromptTextAsync(tr.Get("void.title"), tr.Format("void.prompt", selectedOpen.TicketNr, selectedOpen.Plate),
                                                 tr.Get("common.ok"), tr.Get("common.cancel"));
        if (reason == null) return;
        try
        {
            session.Services.Weighing.VoidTicket(selectedOpen.Id, reason, session.CurrentUser);
            Message.Success("weigh.voided", selectedOpen.TicketNr);
            ClearForm(keepMessage: true);
            Reload();
        }
        catch (Exception ex) { ShowError(ex); }
    }

    async Task PrintLastAsync()
    {
        if (lastCompleted == null) return;
        try { await receipts.PrintAsync(lastCompleted.Id); Message.Success("weigh.printed", lastCompleted.TicketNr); }
        catch (Exception ex) { ShowError(ex); }
    }

    async Task SavePdfLastAsync()
    {
        if (lastCompleted == null) return;
        if (!session.License.Allow(PaidFeature.ReceiptPdf)) return;
        try { await receipts.SavePdfAsync(lastCompleted.Id, lastCompleted.TicketNr); }
        catch (Exception ex) { ShowError(ex); }
    }

    static string TicketLabels(bool manual) => Mizan.Core.Reports.TicketLabels.Source(Localizer.Instance, manual);
    static string TicketTypeText(WeighingTicket t) => Mizan.Core.Reports.TicketLabels.Type(Localizer.Instance, t.TransactionType);
}
