using System.Text.Json;
using Mizan.Core.Abstractions;
using Mizan.Core.Common;
using Mizan.Core.Domain;

namespace Mizan.Core.Services;

/// <summary>
/// Writes one line of the activity log. The services call it inside the transaction of the action it describes, so the action and
/// its log line are saved together or not at all. Only administrators' actions are logged (Admin, Super-Admin, Agent):
/// the log answers "what did the administrators do", not "what did every operator weigh" (the tickets already say that).
/// </summary>
public static class ActivityLog
{
    public static void Write(IStoreSession s, DateTime now, UserAccount? actor, string action, string? subject = null, params string?[] args)
    {
        if (actor == null || !actor.IsAdmin) return;
        s.Activity.Insert(new ActivityEntry
        {
            At = now, UserId = actor.Id, Username = actor.Username, FullName = actor.FullName, Role = actor.Role,
            Action = action, Subject = TextUtil.Clean(subject), Args = args.Select(a => a ?? "").ToArray()
        });
    }

    /// <summary>The extra values of a line as the one text the database stores.</summary>
    public static string? EncodeArgs(string[] args) => args.Length == 0 ? null : JsonSerializer.Serialize(args);

    /// <summary>The extra values back from the stored text (an empty or damaged text gives none).</summary>
    public static string[] DecodeArgs(string? text)
    {
        if (string.IsNullOrEmpty(text)) return Array.Empty<string>();
        try { return JsonSerializer.Deserialize<string[]>(text) ?? Array.Empty<string>(); }
        catch (JsonException) { return Array.Empty<string>(); }
    }
}

/// <summary>
/// The activity log for the screens: other parts of the program add lines (backups, exports, setting changes) and the Super-Admin
/// (or the Agent) reads it. Nobody can change or delete a line.
/// </summary>
public sealed class ActivityService
{
    readonly IStore store;
    readonly IClock clock;

    public ActivityService(IStore store, IClock clock)
    {
        this.store = store;
        this.clock = clock;
    }

    /// <summary>Adds a line (for actions that are not saved through a service: backups, exports, setting changes).</summary>
    public void Record(UserAccount? actor, string action, string? subject = null, params string?[] args)
    {
        if (actor == null || !actor.IsAdmin) return;
        store.Run(s => ActivityLog.Write(s, clock.Now, actor, action, subject, args));
    }

    /// <summary>One page of the log, newest first. Only a Super-Admin or the Agent may read it.</summary>
    public ActivityPage Search(UserAccount? viewer, ActivityFilter filter)
    {
        RequireViewer(viewer);
        return store.Read(s => new ActivityPage { Entries = s.Activity.Search(filter), Total = filter.WithTotal ? s.Activity.Count(filter) : -1 });
    }

    public static void RequireViewer(UserAccount? viewer)
    {
        if (viewer == null || !viewer.IsActive || !viewer.IsSuperAdmin) throw new BusinessRuleException("err.superadmin_required");
    }
}
