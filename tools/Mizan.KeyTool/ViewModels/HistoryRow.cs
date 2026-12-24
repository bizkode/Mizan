using System.Globalization;
using System.Windows.Input;
using Mizan.Core.Common;

namespace Mizan.KeyTool.ViewModels;

/// <summary>One key sold, as the "Keys sold" list shows it.</summary>
public sealed class HistoryRow
{
    public HistoryRow(IssuedRecord record, DateTime today, ICommand copyKey, ICommand renew)
    {
        Record = record;
        CopyKeyCommand = copyKey;
        RenewCommand = renew;
        Status = StatusOf(record, today);
        IsEnded = Status.StartsWith("ended", StringComparison.Ordinal);
    }

    public IssuedRecord Record { get; }
    public string Serial => "#" + Record.Serial;
    public string Date => Record.Date;
    public string Machine => Record.Machine;
    public string Plan => Record.Plan;
    public string Customer => Record.Customer.Length > 0 ? Record.Customer : "-";
    public string Key => Record.Key;
    public string Ends => Record.Ends == "never" ? "never" : Record.Ends;

    /// <summary>"never ends", "12 days left" or "ended 3 days ago": who needs a renewal is visible at a glance.</summary>
    public string Status { get; }
    public bool IsEnded { get; }

    public ICommand CopyKeyCommand { get; }
    public ICommand RenewCommand { get; }

    /// <summary>True when any column contains the text (ignoring case) - the list filter.</summary>
    public bool Matches(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return true;
        string t = text.Trim();
        return Contains(Record.Machine, t) || Contains(Record.Customer, t) || Contains(Record.Plan, t) || Contains(Record.Date, t)
            || Contains(Record.Ends, t) || Contains(Serial, t) || Contains(Record.Key, t) || Contains(Status, t);
    }

    static bool Contains(string value, string text) => value.Contains(text, StringComparison.OrdinalIgnoreCase);

    static string StatusOf(IssuedRecord r, DateTime today)
    {
        if (r.Ends == "never") return "never ends";
        if (!DateTime.TryParseExact(r.Ends, TimeFormat.DatePattern, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime end)) return "";
        int left = (int)(end.Date - today.Date).TotalDays;
        if (left > 0) return left + (left == 1 ? " day left" : " days left");
        if (left == 0) return "last day is today";
        return "ended " + -left + (left == -1 ? " day ago" : " days ago");
    }
}
