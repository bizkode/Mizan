namespace Mizan.Core.Domain;

/// <summary>
/// The four kinds of account and who may create whom:
///   AGENT       installs and supports the program, sets the free trial, and creates SUPERADMIN accounts (nobody else can);
///   SUPERADMIN  the owner's top account: sees the very detailed reports, creates ADMIN (and OPERATOR) accounts;
///   ADMIN       master data, settings, operator accounts;
///   OPERATOR    runs the scale.
/// An Agent can do everything an administrator can (operate, report, monitor, configure).
/// </summary>
public static class Roles
{
    public const string Agent = "AGENT";
    public const string SuperAdmin = "SUPERADMIN";
    public const string Admin = "ADMIN";
    public const string Operator = "OPERATOR";

    public static bool IsKnown(string? role) => role is Agent or SuperAdmin or Admin or Operator;

    /// <summary>Roles with administrator rights (master data, settings, users): Agent, Super-Admin and Admin.</summary>
    public static bool HasAdminRights(string? role) => role is Agent or SuperAdmin or Admin;

    /// <summary>The kinds of account this role may create, edit, disable and reset passwords for.</summary>
    public static IReadOnlyList<string> CreatableBy(string? role) => role switch
    {
        Agent => new[] { SuperAdmin },
        SuperAdmin => new[] { Admin, Operator },
        Admin => new[] { Operator },
        _ => Array.Empty<string>()
    };

    public static bool CanCreate(string? actorRole, string? targetRole) => CreatableBy(actorRole).Contains(targetRole ?? "");
}

public static class TicketStatus
{
    public const string Open = "OPEN";
    public const string Completed = "COMPLETED";
    public const string Voided = "VOIDED";
}

public static class TransactionTypes
{
    /// <summary>Truck arrives loaded and leaves lighter (2nd weight below 1st).</summary>
    public const string Inbound = "INBOUND";
    /// <summary>Truck arrives lighter and leaves loaded (2nd weight above 1st).</summary>
    public const string Outbound = "OUTBOUND";
}

public sealed class CompanySettings
{
    public int Id { get; set; } = 1;
    public string CompanyName { get; set; } = "";
    public string Location { get; set; } = "";
    public string PhoneNumbers { get; set; } = "";
    /// <summary>The fee (ETB) of a truck of type "other" (no icon). The four icon types have their own fees, see <see cref="FeeSchedule"/>. Never printed on receipts.</summary>
    public decimal WeighingFeeEtb { get; set; }
    /// <summary>Ticket number given to the very first ticket of an empty database.</summary>
    public int FirstTicketNumber { get; set; } = 1;
    public string? UpdatedAt { get; set; }
}

public sealed class UserAccount
{
    public int Id { get; set; }
    public string Username { get; set; } = "";
    public string FullName { get; set; } = "";
    public string Role { get; set; } = Roles.Operator;
    public bool IsActive { get; set; } = true;
    public string? CreatedAt { get; set; }

    /// <summary>Administrator rights: true for Admin, Super-Admin and Agent.</summary>
    public bool IsAdmin => Roles.HasAdminRights(Role);
    /// <summary>Sees the very detailed reports (who took the 1st and the 2nd weighing, ...): Super-Admin and Agent.</summary>
    public bool IsSuperAdmin => Role is Roles.SuperAdmin or Roles.Agent;
    public bool IsAgent => Role == Roles.Agent;
    /// <summary>Can create at least one kind of account (shows the Users tab).</summary>
    public bool CanManageUsers => Roles.CreatableBy(Role).Count > 0;
    public override string ToString() => FullName + " (" + Role + ")";
}

public sealed class Customer
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string? Phone { get; set; }
    public string? TinNumber { get; set; }
    public string? Address { get; set; }
    public bool IsActive { get; set; } = true;
    public string? CreatedAt { get; set; }
    public override string ToString() => Name;
}

public sealed class Material
{
    public int Id { get; set; }
    public string? Code { get; set; }
    public string Name { get; set; } = "";
    public string Unit { get; set; } = "kg";
    public bool IsActive { get; set; } = true;
    public string? CreatedAt { get; set; }
    public override string ToString() => Name;
}

public sealed class Vehicle
{
    public int Id { get; set; }
    public string LicensePlate { get; set; } = "";
    public int? DefaultCustomerId { get; set; }
    public string? DefaultCustomerName { get; set; }   // joined, read-only
    public double? LastKnownTareKg { get; set; }
    public string? Notes { get; set; }
    public string? CreatedAt { get; set; }
    public override string ToString() => LicensePlate;
}

public sealed class Location
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public override string ToString() => Name;
}

/// <summary>
/// One truck visit. 1st weighing creates it (OPEN); the 2nd weighing completes it (COMPLETED).
/// The *Snapshot / *Text fields are what the receipt shows - they never change when master data is edited.
/// </summary>
public sealed class WeighingTicket
{
    public int Id { get; set; }
    public int TicketNr { get; set; }

    public int VehicleId { get; set; }
    public int? CustomerId { get; set; }
    public int? MaterialId { get; set; }
    /// <summary>The operator of the 1st weighing (never changes).</summary>
    public int OperatorId { get; set; }
    /// <summary>The operator of the 2nd weighing; empty while the ticket is open.</summary>
    public int? SecondOperatorId { get; set; }
    public int? ComeFromId { get; set; }
    public int? GoFromId { get; set; }

    public string LicensePlateSnapshot { get; set; } = "";
    public string? TrailerPlateSnapshot { get; set; }
    public string? CustomerNameSnapshot { get; set; }
    public string? MaterialNameSnapshot { get; set; }
    public string? ComeFromText { get; set; }
    public string? GoFromText { get; set; }
    public string? Explanation { get; set; }
    /// <summary>One of <see cref="TruckTypes"/>; decides the weighing fee. Empty until the operator picks it (required at the 2nd weighing).</summary>
    public string? TruckType { get; set; }

    public double FirstWeightKg { get; set; }
    public long? FirstAlibiNr { get; set; }
    public bool FirstIsManual { get; set; }
    public DateTime EnterDateTime { get; set; }

    public double? SecondWeightKg { get; set; }
    public long? SecondAlibiNr { get; set; }
    public bool SecondIsManual { get; set; }
    public DateTime? ExitDateTime { get; set; }

    public double? NetWeightKg { get; set; }
    public decimal WeighingFeeEtb { get; set; }
    public string? TransactionType { get; set; }
    public string Status { get; set; } = TicketStatus.Open;
    public string? RawSerialPayload { get; set; }
    public string? CreatedAt { get; set; }
    public string? UpdatedAt { get; set; }

    /// <summary>Joined, read-only: the operator shown in lists and on the receipt = the one who took the 2nd weighing (the 1st while the ticket is open).</summary>
    public string? OperatorName { get; set; }
    public string? FirstOperatorName { get; set; }    // joined, read-only
    public string? SecondOperatorName { get; set; }   // joined, read-only

    public bool IsManual => FirstIsManual || SecondIsManual;
}

/// <summary>Search criteria for ticket history and reports. Null / empty members are ignored.</summary>
public sealed class TicketFilter
{
    public string? TicketNrText { get; set; }
    public string? LicensePlate { get; set; }       // matches truck plate or trailer plate
    public string? Customer { get; set; }
    public string? Material { get; set; }
    public DateTime? EnterFrom { get; set; }        // inclusive, whole days
    public DateTime? EnterTo { get; set; }
    public DateTime? ExitFrom { get; set; }
    public DateTime? ExitTo { get; set; }
    public DateTime? CreatedFrom { get; set; }
    public DateTime? CreatedTo { get; set; }
    public DateTime? UpdatedFrom { get; set; }
    public DateTime? UpdatedTo { get; set; }
    public DateTime? AnyDateFrom { get; set; }      // matches ANY date column (enter, exit, created, updated)
    public DateTime? AnyDateTo { get; set; }
    public List<string>? Statuses { get; set; }     // null / empty = every status
    public int Limit { get; set; }                  // 0 = no limit

    public TicketFilter Clone()
    {
        var c = (TicketFilter)MemberwiseClone();
        c.Statuses = Statuses == null ? null : new List<string>(Statuses);
        return c;
    }
}

public sealed class TicketSummary
{
    public int TicketCount { get; set; }
    public int CompletedCount { get; set; }
    public int VoidedCount { get; set; }
    public int OpenCount => Math.Max(0, TicketCount - CompletedCount - VoidedCount);
    public double TotalNetKg { get; set; }      // COMPLETED tickets only (voided never count)
    public double InboundNetKg { get; set; }
    public double OutboundNetKg { get; set; }
    public decimal TotalFeeEtb { get; set; }
}

/// <summary>Everything the 2nd weighing writes to a ticket (passed to the repository as one unit).</summary>
public sealed class TicketCompletion
{
    public double SecondWeightKg { get; set; }
    public long? SecondAlibiNr { get; set; }
    public bool SecondIsManual { get; set; }
    public DateTime ExitDateTime { get; set; }
    public double NetWeightKg { get; set; }
    public decimal WeighingFeeEtb { get; set; }
    public string TransactionType { get; set; } = TransactionTypes.Inbound;
    public string? RawPayload { get; set; }
    public int SecondOperatorId { get; set; }
    public DateTime Now { get; set; }
}
