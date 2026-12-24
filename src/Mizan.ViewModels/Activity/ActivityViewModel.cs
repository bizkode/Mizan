using System.Collections.ObjectModel;
using Mizan.Core.Common;
using Mizan.Core.Domain;
using Mizan.Core.Localization;
using Mizan.Core.Reports;
using Mizan.Core.Services;
using Mizan.ViewModels.Infrastructure;

namespace Mizan.ViewModels.Activity;

/// <summary>One line of the activity log as table text. The sentence is built once, and again only when the language changes.</summary>
public sealed class ActivityRow : ObservableObject
{
    string what;

    public ActivityRow(ActivityEntry entry)
    {
        Entry = entry;
        what = ActivityDescriber.Describe(entry, Localizer.Instance);
    }

    public ActivityEntry Entry { get; }
    public long Id => Entry.Id;
    /// <summary>"03/12/2026 02:13 AM" (GMT+3, 12-hour).</summary>
    public string WhenText => TimeFormat.DateTime(Entry.At);
    /// <summary>The person: "Abebe Kebede (abebe)".</summary>
    public string Who => Entry.FullName.Length > 0 && !string.Equals(Entry.FullName, Entry.Username, StringComparison.OrdinalIgnoreCase)
        ? Entry.FullName + " (" + Entry.Username + ")" : Entry.Username;
    public string RoleText => TicketLabels.Role(Localizer.Instance, Entry.Role);
    /// <summary>What was done, as a sentence in the current language.</summary>
    public string What => what;

    public void LanguageChanged()
    {
        what = ActivityDescriber.Describe(Entry, Localizer.Instance);
        OnPropertyChanged(nameof(What));
        OnPropertyChanged(nameof(RoleText));
    }
}

/// <summary>
/// The activity log screen (Super-Admin and Agent only): what the administrators did, newest first. Search and dates filter it;
/// "Show older entries" adds the next page. Pages are 100 lines, so even a log of many years opens at once.
/// </summary>
public sealed class ActivityViewModel : ObservableObject
{
    /// <summary>Lines per page.</summary>
    public const int PageSize = 100;
    /// <summary>100 ms timer ticks to wait after the last key press in the search box (about 0.3 s).</summary>
    const int TypingPauseTicks = 3;

    readonly AppSession session;

    string searchText = "";
    DateTime? from, to;
    bool settingFilters;
    int pendingTicks;
    int total;
    long? lastId;
    ActivityFilter applied = new();

    public ActivityViewModel(AppSession session)
    {
        this.session = session;
        ClearCommand = new RelayCommand(ClearFilters);
        RangeCommand = new RelayCommand(p => SetRange(p as string));
        MoreCommand = new RelayCommand(ShowMore, () => HasMore);
        RefreshCommand = new RelayCommand(Load);
        Localizer.Instance.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName != "Item[]") return;
            foreach (ActivityRow r in Rows) r.LanguageChanged();
            OnPropertyChanged(nameof(ResultText));
        };
    }

    public LocalizedMessage Message { get; } = new();
    public BulkObservableCollection<ActivityRow> Rows { get; } = new();

    // ---------------------------------------------------------------- filters (the list follows them; there is no Search button)
    public string SearchText { get => searchText; set { if (SetProperty(ref searchText, value) && !settingFilters) pendingTicks = TypingPauseTicks; } }
    public DateTime? DateFrom { get => from; set { if (SetProperty(ref from, value)) ChangedNow(); } }
    public DateTime? DateTo { get => to; set { if (SetProperty(ref to, value)) ChangedNow(); } }

    public RelayCommand ClearCommand { get; }
    public RelayCommand RangeCommand { get; }
    public RelayCommand MoreCommand { get; }
    public RelayCommand RefreshCommand { get; }

    // ---------------------------------------------------------------- results
    public bool HasMore => Rows.Count > 0 && Rows.Count < total;
    public bool IsEmpty => Rows.Count == 0;
    public string ResultText => total > Rows.Count
        ? Localizer.Instance.Format("activity.showing_of", Rows.Count, total)
        : Localizer.Instance.Format("activity.found", Rows.Count);

    // ---------------------------------------------------------------- actions
    /// <summary>Called when the screen is shown.</summary>
    public void Load() => Search();

    /// <summary>Called by the window's 100 ms timer: searches once the user stopped typing.</summary>
    public void Tick()
    {
        if (pendingTicks > 0 && --pendingTicks == 0) Search();
    }

    /// <summary>Runs a search that is still waiting for the typing pause.</summary>
    public void FlushPending()
    {
        if (pendingTicks > 0) Search();
    }

    void ChangedNow()
    {
        if (settingFilters) return;
        pendingTicks = 0;
        Search();
    }

    /// <summary>Reads the first page for the current filters.</summary>
    public void Search()
    {
        pendingTicks = 0;
        try
        {
            applied = new ActivityFilter { From = from, To = to, Text = TextUtilClean(searchText), Limit = PageSize };
            ActivityPage page = session.Services.Activity.Search(session.CurrentUser, applied);
            Show(page, replace: true);
            total = page.Total;
            Message.Clear();
        }
        catch (Exception ex) { Rows.Empty(); total = 0; Message.Error(ex); }
        RaiseResults();
    }

    /// <summary>Adds the next, older page below the lines already shown. The total is not counted again.</summary>
    public void ShowMore()
    {
        if (lastId == null) return;
        try
        {
            ActivityFilter next = new() { From = applied.From, To = applied.To, Text = applied.Text, Limit = PageSize, BeforeId = lastId, WithTotal = false };
            ActivityPage page = session.Services.Activity.Search(session.CurrentUser, next);
            Show(page, replace: false);
            Message.Clear();
        }
        catch (Exception ex) { Message.Error(ex); }
        RaiseResults();
    }

    /// <summary>A first page replaces the list in one go; an older page is added below, so the table keeps its scroll position.</summary>
    void Show(ActivityPage page, bool replace)
    {
        IEnumerable<ActivityRow> rows = page.Entries.Select(e => new ActivityRow(e));
        if (replace) Rows.ReplaceAll(rows);
        else foreach (ActivityRow r in rows) Rows.Add(r);
        lastId = Rows.Count == 0 ? null : Rows[Rows.Count - 1].Id;
    }

    void RaiseResults()
    {
        OnPropertyChanged(nameof(HasMore));
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(ResultText));
        MoreCommand.RaiseCanExecuteChanged();
    }

    public void ClearFilters()
    {
        settingFilters = true;
        try { SearchText = ""; DateFrom = null; DateTo = null; }
        finally { settingFilters = false; }
        Search();
    }

    /// <summary>"today", "week" (since Monday), "month", "all".</summary>
    public void SetRange(string? range)
    {
        DateTime today = session.Services.Clock.Now.Date;
        settingFilters = true;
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

    static string? TextUtilClean(string? s) => Core.Common.TextUtil.Clean(s);
}
