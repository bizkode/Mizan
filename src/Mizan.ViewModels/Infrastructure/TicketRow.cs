using System.Globalization;
using Mizan.Core.Common;
using Mizan.Core.Domain;
using Mizan.Core.Localization;
using Mizan.Core.Reports;

namespace Mizan.ViewModels.Infrastructure;

/// <summary>
/// One ticket as a table row: every column is ready-to-show text (12-hour GMT+3 times, weights, words in the current language).
/// The owner of the list calls <see cref="LanguageChanged"/> when the language is switched so the row re-translates itself.
/// </summary>
public sealed class TicketRow : ObservableObject
{
    public WeighingTicket Ticket { get; }
    public TicketRow(WeighingTicket ticket) { Ticket = ticket; }

    public int Id => Ticket.Id;
    public string TicketNr => Ticket.TicketNr.ToString(CultureInfo.InvariantCulture);
    public string Plate => Ticket.LicensePlateSnapshot;
    public string Trailer => Ticket.TrailerPlateSnapshot ?? "";
    public string Customer => Ticket.CustomerNameSnapshot ?? "";
    public string Material => Ticket.MaterialNameSnapshot ?? "";
    /// <summary>The truck type (full name in the current language), empty while none was chosen.</summary>
    public string TruckText => Ticket.TruckType == null ? "" : Localizer.Instance.Get(TruckTypes.NameKey(Ticket.TruckType));
    /// <summary>The operator who took the 2nd weighing (the 1st while the ticket is still open).</summary>
    public string Operator => Ticket.OperatorName ?? "";
    // -- the detailed reports (Super-Admin and Agent)
    public string FirstOperator => Ticket.FirstOperatorName ?? Ticket.OperatorName ?? "";
    public string SecondOperator => Ticket.SecondOperatorName ?? "";
    public string Alibi1 => Ticket.FirstAlibiNr?.ToString(CultureInfo.InvariantCulture) ?? "";
    public string Alibi2 => Ticket.SecondAlibiNr?.ToString(CultureInfo.InvariantCulture) ?? "";
    public string EnterText => TimeFormat.DateTime(Ticket.EnterDateTime);
    public string SinceText => TimeFormat.Time(Ticket.EnterDateTime);
    public string ExitText => TimeFormat.DateTime(Ticket.ExitDateTime);
    public string Weight1Text => TextUtil.Kg(Ticket.FirstWeightKg);
    public string Weight2Text => TextUtil.Kg(Ticket.SecondWeightKg);
    public string NetText => Ticket.Status == TicketStatus.Voided ? "-" : TextUtil.Kg(Ticket.NetWeightKg);

    public bool IsOpen => Ticket.Status == TicketStatus.Open;
    public bool IsCompleted => Ticket.Status == TicketStatus.Completed;
    public bool IsVoided => Ticket.Status == TicketStatus.Voided;
    public bool IsManual => Ticket.IsManual;

    // -- the check box of the receipt selection (only completed tickets have a receipt)
    bool isChecked;
    /// <summary>Ticked in the list: the receipt goes into the next batch export or print.</summary>
    public bool IsChecked
    {
        get => isChecked;
        set { if (SetProperty(ref isChecked, value && IsCompleted)) CheckedChanged?.Invoke(this); }
    }
    /// <summary>The check box can be used (completed tickets only).</summary>
    public bool CanCheck => IsCompleted;
    /// <summary>Raised when the user (not the program) ticks or unticks the row.</summary>
    public event Action<TicketRow>? CheckedChanged;
    /// <summary>The program shows the tick without announcing a user action (list rebuilt, "select all").</summary>
    public void SetCheckedSilently(bool value)
    {
        SetProperty(ref isChecked, value && IsCompleted, nameof(IsChecked));
    }

    // -- words (follow the language)
    public string StatusText => TicketLabels.Status(Localizer.Instance, Ticket.Status);
    public string TypeText => TicketLabels.Type(Localizer.Instance, Ticket.TransactionType);
    public string ModeText => TicketLabels.Source(Localizer.Instance, Ticket.IsManual);

    public void LanguageChanged()
    {
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(TypeText));
        OnPropertyChanged(nameof(ModeText));
        OnPropertyChanged(nameof(TruckText));
    }
}
