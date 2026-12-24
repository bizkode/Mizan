using System.Collections.ObjectModel;
using System.Globalization;
using Mizan.Core.Common;
using Mizan.Core.Domain;
using Mizan.Core.Licensing;
using Mizan.Core.Localization;
using Mizan.Core.Reports;
using Mizan.Core.Services;
using Mizan.ViewModels.Infrastructure;

namespace Mizan.ViewModels.Reports;

/// <summary>Which tickets an export contains.</summary>
public enum ExportScope { SearchResults, AllTickets }

/// <summary>
/// Ticket history + reports: search, totals, receipts, corrections, and export to CSV / PDF.
/// Exports can contain the current search results only, or every ticket.
/// </summary>
public sealed class HistoryViewModel : ObservableObject
{
    public const int DisplayLimit = 500;

    /// <summary>How many 100 ms timer ticks the search waits after the last key press in a text box (about 0.3 s).</summary>
    const int TypingPauseTicks = 3;

    readonly AppSession session;
    readonly ReceiptActions receipts;

    string ticketNr = "", plate = "", customer = "", material = "";
    bool showOpen = true, showCompleted = true, showVoided = true;
    DateTime? from, to;
    ExportScope scope = ExportScope.SearchResults;
    TicketFilter applied = new();
    int matchCount;
    TicketSummary summary = new();
    TicketRow? selected;

    // receipts ticked in the list (they stay ticked while the search changes): ticket id -> ticket number
    readonly Dictionary<int, int> checkedTickets = new();
    bool allChecked;

    // live search: text boxes search after a typing pause, everything else searches at once
    bool settingFilters;
    int pendingTicks;
    readonly LatestOnly latestSearch = new();

    // edit panel
    string editTrailer = "", editCustomer = "", editMaterial = "", editFrom = "", editTo = "", editExplanation = "";

    public HistoryViewModel(AppSession session)
    {
        this.session = session;
        receipts = new ReceiptActions(session);
        ExportScopes = new[]
        {
            new Choice<ExportScope>(ExportScope.SearchResults, "export.scope_search"),
            new Choice<ExportScope>(ExportScope.AllTickets, "export.scope_all")
        };
        SelectedScope = ExportScopes[0];

        ClearCommand = new RelayCommand(ClearFilters);
        RangeCommand = new RelayCommand(p => SetRange(p as string));
        ExportCsvCommand = new AsyncCommand(ExportCsvAsync);
        ExportPdfCommand = new AsyncCommand(ExportPdfAsync);
        PrintCommand = new AsyncCommand(PrintAsync, () => selected?.IsCompleted == true);
        SaveReceiptPdfCommand = new AsyncCommand(SaveReceiptPdfAsync, () => selected?.IsCompleted == true);
        ExportSelectedPdfCommand = new AsyncCommand(ExportSelectedPdfAsync, () => checkedTickets.Count > 0);
        PrintSelectedCommand = new AsyncCommand(PrintSelectedAsync, () => checkedTickets.Count > 0);
        ClearCheckedCommand = new RelayCommand(ClearChecked, () => checkedTickets.Count > 0);
        VoidCommand = new AsyncCommand(VoidAsync, () => CanVoid);
        SaveEditCommand = new RelayCommand(SaveEdit, () => CanEdit);
        Localizer.Instance.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName != "Item[]") return;
            foreach (var r in Tickets) r.LanguageChanged();
            OnPropertyChanged(nameof(DetailTitle));
            OnPropertyChanged(nameof(DetailLines));
            OnPropertyChanged(nameof(ResultText));
            OnPropertyChanged(nameof(CheckedText));
        };
        session.PropertyChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(IsDetailed));
            OnPropertyChanged(nameof(DetailLines));
        };
    }

    public LocalizedMessage Message { get; } = new();
    /// <summary>Lock state of the paid features on this screen (the screen shows a lock over them while locked).</summary>
    public Licensing.LicenseViewModel License => session.License;
    /// <summary>The very detailed reports: Super-Admin and Agent see who took the 1st and the 2nd weighing and more.</summary>
    public bool IsDetailed => session.IsSuperAdmin;
    public BulkObservableCollection<TicketRow> Tickets { get; } = new();

    // ---------------------------------------------------------------- filters
    // There is no Search button: the list follows the filters. Text boxes wait for a short typing pause (see Tick),
    // dates and the status boxes search the moment they change.
    public string TicketNrText { get => ticketNr; set { if (SetProperty(ref ticketNr, value)) Typed(); } }
    public string Plate { get => plate; set { if (SetProperty(ref plate, value)) Typed(); } }
    public string Customer { get => customer; set { if (SetProperty(ref customer, value)) Typed(); } }
    public string Material { get => material; set { if (SetProperty(ref material, value)) Typed(); } }
    public bool ShowOpen { get => showOpen; set { if (SetProperty(ref showOpen, value)) ChangedNow(); } }
    public bool ShowCompleted { get => showCompleted; set { if (SetProperty(ref showCompleted, value)) ChangedNow(); } }
    public bool ShowVoided { get => showVoided; set { if (SetProperty(ref showVoided, value)) ChangedNow(); } }
    public DateTime? DateFrom { get => from; set { if (SetProperty(ref from, value)) ChangedNow(); } }
    public DateTime? DateTo { get => to; set { if (SetProperty(ref to, value)) ChangedNow(); } }

    public RelayCommand ClearCommand { get; }
    public RelayCommand RangeCommand { get; }

    // ---------------------------------------------------------------- export
    public IReadOnlyList<Choice<ExportScope>> ExportScopes { get; }
    Choice<ExportScope> selectedScope = null!;
    public Choice<ExportScope> SelectedScope { get => selectedScope; set { if (SetProperty(ref selectedScope, value)) scope = value.Value; } }
    public AsyncCommand ExportCsvCommand { get; }
    public AsyncCommand ExportPdfCommand { get; }

    // ---------------------------------------------------------------- receipt selection (batch export / print)
    public AsyncCommand ExportSelectedPdfCommand { get; }
    public AsyncCommand PrintSelectedCommand { get; }
    public RelayCommand ClearCheckedCommand { get; }

    public int CheckedCount => checkedTickets.Count;
    public bool HasChecked => checkedTickets.Count > 0;
    public string CheckedText => Localizer.Instance.Format("history.selected_count", checkedTickets.Count);

    /// <summary>The "select all" box: ticks every completed ticket the current search found (up to <see cref="ReceiptActions.BatchLimit"/>).</summary>
    public bool AllChecked
    {
        get => allChecked;
        set
        {
            if (value) SelectAllMatching();
            else ClearChecked();
        }
    }

    void OnRowChecked(TicketRow row)
    {
        if (row.IsChecked) checkedTickets[row.Id] = row.Ticket.TicketNr;
        else { checkedTickets.Remove(row.Id); SetAllChecked(false); }
        RaiseCheckedChanged();
    }

    void SelectAllMatching()
    {
        try
        {
            // only completed tickets have a receipt
            bool completedIncluded = applied.Statuses == null || applied.Statuses.Count == 0 || applied.Statuses.Contains(TicketStatus.Completed);
            if (completedIncluded)
            {
                TicketFilter f = applied.Clone();
                f.Statuses = new List<string> { TicketStatus.Completed };
                f.Limit = ReceiptActions.BatchLimit;
                var rows = session.Services.Weighing.Search(f);
                foreach (WeighingTicket t in rows) checkedTickets[t.Id] = t.TicketNr;
                if (summary.CompletedCount > rows.Count) Message.Info("history.batch_limit", ReceiptActions.BatchLimit);
            }
            foreach (TicketRow r in Tickets) r.SetCheckedSilently(checkedTickets.ContainsKey(r.Id));
            SetAllChecked(true);
            RaiseCheckedChanged();
        }
        catch (Exception ex) { Message.Error(ex); }
    }

    /// <summary>Unticks everything.</summary>
    public void ClearChecked()
    {
        checkedTickets.Clear();
        foreach (TicketRow r in Tickets) r.SetCheckedSilently(false);
        SetAllChecked(false);
        RaiseCheckedChanged();
    }

    void SetAllChecked(bool value)
    {
        if (allChecked == value) return;
        allChecked = value;
        OnPropertyChanged(nameof(AllChecked));
    }

    void RaiseCheckedChanged()
    {
        OnPropertyChanged(nameof(CheckedCount));
        OnPropertyChanged(nameof(HasChecked));
        OnPropertyChanged(nameof(CheckedText));
        ExportSelectedPdfCommand.RaiseCanExecuteChanged();
        PrintSelectedCommand.RaiseCanExecuteChanged();
        ClearCheckedCommand.RaiseCanExecuteChanged();
    }

    /// <summary>The ticked receipts in ticket-number order.</summary>
    List<int> CheckedIds() => checkedTickets.OrderBy(p => p.Value).ThenBy(p => p.Key).Select(p => p.Key).ToList();

    async Task ExportSelectedPdfAsync()
    {
        if (!session.License.Allow(PaidFeature.BatchReceipts)) return;
        try
        {
            string? path = await receipts.SaveBatchPdfAsync(CheckedIds());
            if (path != null)
            {
                session.Services.Activity.Record(session.CurrentUser, ActivityActions.ReceiptsPdf, null, checkedTickets.Count.ToString(CultureInfo.InvariantCulture));
                Message.Success("history.batch_saved", checkedTickets.Count, path);
            }
        }
        catch (Exception ex) { Message.Error(ex); }
    }

    async Task PrintSelectedAsync()
    {
        if (!session.License.Allow(PaidFeature.BatchReceipts)) return;
        try
        {
            int count = await receipts.PrintBatchAsync(CheckedIds());
            session.Services.Activity.Record(session.CurrentUser, ActivityActions.ReceiptsPrinted, null, count.ToString(CultureInfo.InvariantCulture));
            Message.Success("history.batch_printed", count);
        }
        catch (Exception ex) { Message.Error(ex); }
    }

    // ---------------------------------------------------------------- results
    public int MatchCount { get => matchCount; private set { SetProperty(ref matchCount, value); OnPropertyChanged(nameof(ResultText)); } }
    public TicketSummary Summary { get => summary; private set { SetProperty(ref summary, value); RaiseKpis(); } }

    public string ResultText => matchCount > Tickets.Count
        ? Localizer.Instance.Format("history.showing_of", Tickets.Count, matchCount)
        : Localizer.Instance.Format("history.found", matchCount);

    public string KpiTickets => summary.TicketCount.ToString(CultureInfo.InvariantCulture);
    public string KpiCompleted => summary.CompletedCount.ToString(CultureInfo.InvariantCulture);
    public string KpiVoided => summary.VoidedCount.ToString(CultureInfo.InvariantCulture);
    public string KpiOpen => summary.OpenCount.ToString(CultureInfo.InvariantCulture);
    public string KpiNet => TextUtil.Kg(summary.TotalNetKg);
    public string KpiInbound => TextUtil.Kg(summary.InboundNetKg);
    public string KpiOutbound => TextUtil.Kg(summary.OutboundNetKg);
    public string KpiFees => TextUtil.Money(summary.TotalFeeEtb);

    // ---------------------------------------------------------------- selected ticket
    public AsyncCommand PrintCommand { get; }
    public AsyncCommand SaveReceiptPdfCommand { get; }
    public AsyncCommand VoidCommand { get; }
    public RelayCommand SaveEditCommand { get; }

    public TicketRow? Selected
    {
        get => selected;
        set
        {
            if (!SetProperty(ref selected, value)) return;
            LoadEdit(value);
            OnPropertyChanged(nameof(HasSelection));
            OnPropertyChanged(nameof(CanEdit));
            OnPropertyChanged(nameof(CanVoid));
            OnPropertyChanged(nameof(DetailTitle));
            OnPropertyChanged(nameof(DetailLines));
            PrintCommand.RaiseCanExecuteChanged();
            SaveReceiptPdfCommand.RaiseCanExecuteChanged();
            VoidCommand.RaiseCanExecuteChanged();
            SaveEditCommand.RaiseCanExecuteChanged();
        }
    }

    public bool HasSelection => selected != null;
    public string DetailTitle => selected == null ? "" : Localizer.Instance.Format("history.detail_title", selected.TicketNr);

    /// <summary>Label / value pairs of the selected ticket (read-only part).</summary>
    public IReadOnlyList<KeyValuePair<string, string>> DetailLines
    {
        get
        {
            if (selected == null) return Array.Empty<KeyValuePair<string, string>>();
            var tr = Localizer.Instance;
            WeighingTicket t = selected.Ticket;
            var list = new List<KeyValuePair<string, string>>
            {
                new(tr.Get("col.status"), TicketLabels.Status(tr, t.Status)),
                new(tr.Get("col.plate"), t.LicensePlateSnapshot),
                new(tr.Get("col.truck"), selected.TruckText.Length > 0 ? selected.TruckText : "-"),
                new(tr.Get("col.enter"), TimeFormat.DateTime(t.EnterDateTime)),
                new(tr.Get("col.exit"), TimeFormat.DateTime(t.ExitDateTime)),
                new(tr.Get("col.weight1"), TextUtil.Kg(t.FirstWeightKg) + "  (" + TicketLabels.Source(tr, t.FirstIsManual) + ")"),
                new(tr.Get("col.weight2"), t.SecondWeightKg.HasValue ? TextUtil.Kg(t.SecondWeightKg) + "  (" + TicketLabels.Source(tr, t.SecondIsManual) + ")" : "-"),
                new(tr.Get("col.net"), t.NetWeightKg.HasValue ? TextUtil.Kg(t.NetWeightKg) : "-"),
                new(tr.Get("col.type"), TicketLabels.Type(tr, t.TransactionType)),
                new(tr.Get("col.fee"), TextUtil.Money(t.WeighingFeeEtb)),
                new(tr.Get("col.operator"), t.OperatorName ?? "")
            };
            if (IsDetailed)
            {
                // who took each weighing, and the scale's own numbers (Super-Admin and Agent only)
                list.Add(new(tr.Get("col.operator1"), selected.FirstOperator));
                list.Add(new(tr.Get("col.operator2"), selected.SecondOperator.Length > 0 ? selected.SecondOperator : "-"));
                list.Add(new(tr.Get("col.alibi1"), selected.Alibi1.Length > 0 ? selected.Alibi1 : "-"));
                list.Add(new(tr.Get("col.alibi2"), selected.Alibi2.Length > 0 ? selected.Alibi2 : "-"));
                list.Add(new(tr.Get("col.customer"), t.CustomerNameSnapshot ?? "-"));
                list.Add(new(tr.Get("col.material"), t.MaterialNameSnapshot ?? "-"));
                if (!string.IsNullOrWhiteSpace(t.Explanation)) list.Add(new(tr.Get("col.explanation"), t.Explanation!));
            }
            return list;
        }
    }

    // ---- correction panel (open tickets: anyone; completed tickets: administrator; voided: never)
    public bool CanEdit => selected != null && !selected.IsVoided && (selected.IsOpen || session.IsAdmin);
    public bool CanVoid => selected != null && !selected.IsVoided && (selected.IsOpen || session.IsAdmin);
    public string EditTrailer { get => editTrailer; set => SetProperty(ref editTrailer, value); }
    public string EditCustomer { get => editCustomer; set => SetProperty(ref editCustomer, value); }
    public string EditMaterial { get => editMaterial; set => SetProperty(ref editMaterial, value); }
    public string EditFrom { get => editFrom; set => SetProperty(ref editFrom, value); }
    public string EditTo { get => editTo; set => SetProperty(ref editTo, value); }
    public string EditExplanation { get => editExplanation; set => SetProperty(ref editExplanation, value); }

    public BulkObservableCollection<string> CustomerNames { get; } = new();
    public BulkObservableCollection<string> MaterialNames { get; } = new();
    public BulkObservableCollection<string> LocationNames { get; } = new();

    // ---------------------------------------------------------------- actions
    /// <summary>Called when the screen is shown.</summary>
    public void Load()
    {
        var m = session.Services.Master;
        CustomerNames.ReplaceAll(m.GetCustomers(false).Select(c => c.Name));
        MaterialNames.ReplaceAll(m.GetMaterials(false).Select(x => x.Name));
        LocationNames.ReplaceAll(m.GetLocations().Select(l => l.Name));
        OnPropertyChanged(nameof(CanEdit));
        OnPropertyChanged(nameof(CanVoid));
        Search();
    }

    TicketFilter BuildFilter()
    {
        var f = new TicketFilter
        {
            TicketNrText = TextUtil.Clean(ticketNr),
            LicensePlate = TextUtil.Clean(plate),
            Customer = TextUtil.Clean(customer),
            Material = TextUtil.Clean(material),
            AnyDateFrom = null,
            ExitFrom = null
        };
        // "from / to" means the day the truck entered the yard (whole days, inclusive)
        f.EnterFrom = from;
        f.EnterTo = to;
        var statuses = new List<string>();
        if (showOpen) statuses.Add(TicketStatus.Open);
        if (showCompleted) statuses.Add(TicketStatus.Completed);
        if (showVoided) statuses.Add(TicketStatus.Voided);
        if (statuses.Count > 0 && statuses.Count < 3) f.Statuses = statuses;
        if (statuses.Count == 0) f.Statuses = new List<string> { "NONE" };   // nothing ticked = nothing shown
        return f;
    }

    /// <summary>A date or status box changed: search now (and drop a typing pause that was still running).</summary>
    void ChangedNow()
    {
        if (settingFilters) return;
        pendingTicks = 0;
        Search();
    }

    /// <summary>A text box changed: search after the typing pause, not on every key.</summary>
    void Typed()
    {
        if (!settingFilters) pendingTicks = TypingPauseTicks;
    }

    /// <summary>Called by the window's 100 ms timer. Searches once the user stopped typing.</summary>
    public void Tick()
    {
        if (pendingTicks > 0 && --pendingTicks == 0) Search();
    }

    /// <summary>Runs a search that is still waiting for the typing pause (leaving a box, exporting).</summary>
    public void FlushPending()
    {
        if (pendingTicks > 0) Search();
    }

    /// <summary>Starts a search with the boxes as they are now. The list follows a moment later: the database is read on a background thread.</summary>
    public void Search() => _ = SearchAsync();

    /// <summary>
    /// The search itself. The list and the totals come out of one read (so they always agree) and are read away from the screen's
    /// thread, so typing never stalls even on years of tickets. When a newer search is started meanwhile, the older answer is dropped.
    /// </summary>
    public async Task SearchAsync()
    {
        pendingTicks = 0;
        int mine = latestSearch.Begin();
        Message.Clear();
        try
        {
            TicketFilter filter = BuildFilter();
            applied = filter;
            AppServices svc = session.Services;
            var (rows, sum) = await svc.Background.RunAsync(() => svc.Weighing.SearchWithSummary(filter, DisplayLimit));
            if (latestSearch.IsCurrent(mine)) ShowResults(rows, sum);
        }
        catch (Exception ex) { if (latestSearch.IsCurrent(mine)) Message.Error(ex); }
    }

    void ShowResults(List<WeighingTicket> rows, TicketSummary sum)
    {
        int? keep = selected?.Id;
        Summary = sum;
        var list = new List<TicketRow>(rows.Count);
        foreach (WeighingTicket t in rows)
        {
            var row = new TicketRow(t);
            row.SetCheckedSilently(checkedTickets.ContainsKey(row.Id));
            row.CheckedChanged += OnRowChecked;
            list.Add(row);
        }
        Tickets.ReplaceAll(list);   // one change notice: the table redraws once, not once per row
        SetAllChecked(false);   // "select all" meant the previous search; the ticks themselves stay until cleared
        MatchCount = sum.TicketCount;
        OnPropertyChanged(nameof(ResultText));
        Selected = keep == null ? null : Tickets.FirstOrDefault(t => t.Id == keep);
    }

    public void ClearFilters()
    {
        settingFilters = true;   // many boxes change here: one search at the end, not one per box
        try
        {
            TicketNrText = ""; Plate = ""; Customer = ""; Material = "";
            ShowOpen = ShowCompleted = ShowVoided = true;
            DateFrom = null; DateTo = null;
        }
        finally { settingFilters = false; }
        Search();
    }

    /// <summary>"today", "week" (since Monday), "month", "all".</summary>
    public void SetRange(string? range)
    {
        DateTime today = session.Services.Clock.Now.Date;
        settingFilters = true;   // both dates change: one search at the end
        try
        {
            switch (range)
            {
                case "today": DateFrom = today; DateTo = today; break;
                case "week": DateFrom = today.AddDays(-(((int)today.DayOfWeek + 6) % 7)); DateTo = today; break;
                case "month": DateFrom = new DateTime(today.Year, today.Month, 1); DateTo = today; break;
                default: DateFrom = null; DateTo = null; break;
            }
        }
        finally { settingFilters = false; }
        Search();
    }

    // ---- correction -------------------------------------------------------------
    void LoadEdit(TicketRow? row)
    {
        WeighingTicket? t = row?.Ticket;
        EditTrailer = t?.TrailerPlateSnapshot ?? "";
        EditCustomer = t?.CustomerNameSnapshot ?? "";
        EditMaterial = t?.MaterialNameSnapshot ?? "";
        EditFrom = t?.ComeFromText ?? "";
        EditTo = t?.GoFromText ?? "";
        EditExplanation = t?.Explanation ?? "";
    }

    void SaveEdit()
    {
        if (selected == null) return;
        try
        {
            var d = new TicketDetails { TrailerPlate = editTrailer, Customer = editCustomer, Material = editMaterial, ComeFrom = editFrom, GoFrom = editTo, Explanation = editExplanation };
            session.Services.Weighing.UpdateDetails(selected.Id, d, session.CurrentUser);
            Search();   // the corrected ticket stays selected: the search puts the selection back on it
            Message.Success("history.saved");
        }
        catch (Exception ex) { Message.Error(ex); }
    }

    async Task VoidAsync()
    {
        if (selected == null) return;
        var tr = Localizer.Instance;
        string? reason = await session.Services.Dialogs.PromptTextAsync(tr.Get("void.title"),
            tr.Format("void.prompt", selected.TicketNr, selected.Plate), tr.Get("common.ok"), tr.Get("common.cancel"));
        if (reason == null) return;
        try
        {
            session.Services.Weighing.VoidTicket(selected.Id, reason, session.CurrentUser);
            int nr = selected.Ticket.TicketNr;
            Search();
            Message.Success("weigh.voided", nr);
        }
        catch (Exception ex) { Message.Error(ex); }
    }

    async Task PrintAsync()
    {
        if (selected == null) return;
        try { await receipts.PrintAsync(selected.Id); Message.Success("weigh.printed", selected.TicketNr); }
        catch (Exception ex) { Message.Error(ex); }
    }

    async Task SaveReceiptPdfAsync()
    {
        if (selected == null) return;
        if (!session.License.Allow(PaidFeature.ReceiptPdf)) return;
        try { await receipts.SavePdfAsync(selected.Id, selected.Ticket.TicketNr); }
        catch (Exception ex) { Message.Error(ex); }
    }

    // ---------------------------------------------------------------- export
    /// <summary>The tickets an export contains: every ticket, or exactly what the current search found (not just the first 500 rows).</summary>
    public List<WeighingTicket> TicketsForExport(out TicketSummary exportSummary, out bool searchOnly)
    {
        TicketFilter f = ExportFilter(out searchOnly);
        var svc = session.Services.Weighing;
        exportSummary = svc.Summarize(f);
        return svc.Search(f);
    }

    /// <summary>Which tickets an export contains, without a row limit.</summary>
    TicketFilter ExportFilter(out bool searchOnly)
    {
        searchOnly = scope == ExportScope.SearchResults;
        FlushPending();   // the export must match what the list shows, even right after typing
        TicketFilter f = searchOnly ? applied.Clone() : new TicketFilter();
        f.Limit = 0;
        return f;
    }

    async Task ExportCsvAsync()
    {
        if (!session.License.Allow(PaidFeature.ExportCsv)) return;
        try
        {
            var svc = session.Services;
            var tr = Localizer.Instance;
            string stamp = TimeFormat.FileStamp(svc.Clock.Now);
            string? path = await svc.Dialogs.PickSaveFileAsync(tr.Get("export.csv_title"), "tickets_" + stamp, "csv", "CSV");
            if (path == null) return;

            TicketFilter filter = ExportFilter(out _);
            bool detailed = IsDetailed;
            // written straight from the database to the file, row by row: years of tickets never sit in memory at once
            int count = await svc.Background.RunAsync(() => svc.Weighing.ExportCsv(path, filter, tr, detailed));
            svc.Activity.Record(session.CurrentUser, ActivityActions.ExportCsv, null, count.ToString(CultureInfo.InvariantCulture));
            Message.Success("export.done", count, path);
            svc.Files.RevealFile(path);
        }
        catch (Exception ex) { Message.Error(ex); }
    }

    async Task ExportPdfAsync()
    {
        if (!session.License.Allow(PaidFeature.ExportPdf)) return;
        try
        {
            var svc = session.Services;
            var tr = Localizer.Instance;
            string stamp = TimeFormat.FileStamp(svc.Clock.Now);
            string? path = await svc.Dialogs.PickSaveFileAsync(tr.Get("export.pdf_title"), "report_" + stamp, "pdf", "PDF");
            if (path == null) return;

            var rows = TicketsForExport(out TicketSummary sum, out bool searchOnly);
            var info = new ReportInfo
            {
                CompanyName = svc.Master.GetCompanySettings().CompanyName,
                ScopeText = tr.Get(searchOnly ? "report.scope_search" : "report.scope_all"),
                GeneratedAt = svc.Clock.Now,
                Detailed = IsDetailed
            };
            if (searchOnly) AddCriteria(info, tr);

            byte[] bytes = await Task.Run(() => TicketReportPdf.Build(rows, sum, info, tr, svc.Pdf.Fonts, svc.Pdf.LogoJpeg));
            await File.WriteAllBytesAsync(path, bytes);
            svc.Activity.Record(session.CurrentUser, ActivityActions.ExportPdf, null, rows.Count.ToString(CultureInfo.InvariantCulture));
            Message.Success("export.done", rows.Count, path);
            svc.Files.OpenFile(path);
        }
        catch (Exception ex) { Message.Error(ex); }
    }

    void AddCriteria(ReportInfo info, ITranslator tr)
    {
        TicketFilter f = applied;
        if (!string.IsNullOrEmpty(f.TicketNrText)) info.Criteria.Add(tr.Format("report.criteria.ticket", f.TicketNrText));
        if (!string.IsNullOrEmpty(f.LicensePlate)) info.Criteria.Add(tr.Format("report.criteria.plate", f.LicensePlate));
        if (!string.IsNullOrEmpty(f.Customer)) info.Criteria.Add(tr.Format("report.criteria.customer", f.Customer));
        if (!string.IsNullOrEmpty(f.Material)) info.Criteria.Add(tr.Format("report.criteria.material", f.Material));
        if (f.Statuses is { Count: > 0 } st && !st.Contains("NONE"))
            info.Criteria.Add(tr.Format("report.criteria.status", string.Join(", ", st.Select(s => TicketLabels.Status(tr, s)))));
        if (f.EnterFrom.HasValue && f.EnterTo.HasValue)
            info.Criteria.Add(tr.Format("report.criteria.period", TimeFormat.Date(f.EnterFrom.Value), TimeFormat.Date(f.EnterTo.Value)));
        else if (f.EnterFrom.HasValue) info.Criteria.Add(tr.Format("report.criteria.from", TimeFormat.Date(f.EnterFrom.Value)));
        else if (f.EnterTo.HasValue) info.Criteria.Add(tr.Format("report.criteria.to", TimeFormat.Date(f.EnterTo.Value)));
    }

    void RaiseKpis()
    {
        foreach (string n in new[] { nameof(KpiTickets), nameof(KpiCompleted), nameof(KpiVoided), nameof(KpiOpen), nameof(KpiNet), nameof(KpiInbound), nameof(KpiOutbound), nameof(KpiFees) })
            OnPropertyChanged(n);
    }
}
