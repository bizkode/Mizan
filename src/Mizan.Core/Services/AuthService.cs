using Mizan.Core.Abstractions;
using Mizan.Core.Common;
using Mizan.Core.Domain;

namespace Mizan.Core.Services;

/// <summary>Sign-in with name + password, first-run Agent creation and password changes.</summary>
public sealed class AuthService
{
    public const int MinPasswordLength = 4;
    const int MaxFailures = 5;
    static readonly TimeSpan LockTime = TimeSpan.FromSeconds(30);

    readonly IStore store;
    readonly IClock clock;
    readonly Dictionary<string, (int Failures, DateTime LockedUntil)> attempts = new(StringComparer.OrdinalIgnoreCase);

    public AuthService(IStore store, IClock clock)
    {
        this.store = store;
        this.clock = clock;
    }

    /// <summary>True on a brand-new installation: nobody can sign in yet, so the first account (the Agent) must be created.</summary>
    public bool NeedsFirstRunSetup() => store.Run(s => s.Users.Count() == 0);

    /// <summary>
    /// True when an older installation was updated: it has users and tickets but no Agent yet. The first start after the update then
    /// asks for the Agent account (the seller / owner of the system) before anybody signs in.
    /// </summary>
    public bool NeedsAgentSetup() => store.Run(s => s.Users.Count() > 0 && s.Users.CountByRole(Roles.Agent) == 0);

    /// <summary>
    /// Creates the Agent on an updated installation. Nothing else changes: the users, tickets and numbering stay as they were.
    /// Only possible while there is no Agent.
    /// </summary>
    public UserAccount CreateAgentForExistingInstallation(string fullName, string username, string password, string confirm)
    {
        string? name = TextUtil.Clean(fullName);
        string? user = TextUtil.Clean(username);
        if (name == null) throw new BusinessRuleException("err.fullname_required");
        ValidateUsername(user);
        ValidatePassword(password, confirm);

        return store.Run(s =>
        {
            if (s.Users.CountByRole(Roles.Agent) > 0) throw new BusinessRuleException("err.setup_already_done");
            if (s.Users.FindByUsername(user!) != null) throw new BusinessRuleException("err.username_exists", user!);
            DateTime now = clock.Now;
            int id = s.Users.Insert(new UserAccount { Username = user!, FullName = name, Role = Roles.Agent, IsActive = true },
                                    PasswordHasher.Hash(password), now);
            UserAccount agent = s.Users.GetById(id)!;
            ActivityLog.Write(s, now, agent, ActivityActions.AgentCreated, agent.Username);
            return agent;
        });
    }

    /// <summary>
    /// Creates the first account, an AGENT (only possible while there are no users), and sets the ticket numbering start.
    /// The Agent then creates the Super-Admin, who creates the Admins, who create the operators.
    /// </summary>
    public UserAccount CreateFirstAgent(string fullName, string username, string password, string confirm, int firstTicketNumber)
    {
        string? name = TextUtil.Clean(fullName);
        string? user = TextUtil.Clean(username);
        if (name == null) throw new BusinessRuleException("err.fullname_required");
        ValidateUsername(user);
        ValidatePassword(password, confirm);
        if (firstTicketNumber < 1) throw new BusinessRuleException("err.first_ticket_invalid");

        return store.Run(s =>
        {
            if (s.Users.Count() > 0) throw new BusinessRuleException("err.setup_already_done");
            DateTime now = clock.Now;
            int id = s.Users.Insert(new UserAccount { Username = user!, FullName = name, Role = Roles.Agent, IsActive = true },
                                    PasswordHasher.Hash(password), now);
            CompanySettings cs = s.Company.Get();
            cs.FirstTicketNumber = firstTicketNumber;
            s.Company.Update(cs, now);
            UserAccount agent = s.Users.GetById(id)!;
            ActivityLog.Write(s, now, agent, ActivityActions.AgentCreated, agent.Username);
            return agent;
        });
    }

    /// <summary>Checks name + password. The same message is used for "unknown user" and "wrong password".</summary>
    public UserAccount SignIn(string username, string password)
    {
        string? name = TextUtil.Clean(username);
        if (name == null || string.IsNullOrEmpty(password)) throw new BusinessRuleException("err.login_failed");

        DateTime now = clock.Now;
        if (attempts.TryGetValue(name, out var a) && a.LockedUntil > now)
            throw new BusinessRuleException("err.login_locked", (int)Math.Ceiling((a.LockedUntil - now).TotalSeconds));

        var cred = store.Run(s => s.Users.GetCredentials(name));
        bool ok = cred.HasValue && PasswordHasher.Verify(password, cred.Value.PasswordHash);
        if (!ok)
        {
            // a wrong password for an administrator's account is worth a line in the log (nobody else's is)
            if (cred.HasValue && cred.Value.User.IsAdmin)
                store.Run(s => ActivityLog.Write(s, now, cred.Value.User, ActivityActions.SignInFailed, cred.Value.User.Username));
            int failures = attempts.TryGetValue(name, out var prev) ? prev.Failures + 1 : 1;
            attempts[name] = failures >= MaxFailures ? (0, now + LockTime) : (failures, DateTime.MinValue);
            throw new BusinessRuleException("err.login_failed");
        }

        attempts.Remove(name);
        UserAccount user = cred!.Value.User;
        if (!user.IsActive) throw new BusinessRuleException("err.account_disabled");
        if (user.IsAdmin) store.Run(s => ActivityLog.Write(s, now, user, ActivityActions.SignIn, user.Username));
        return user;
    }

    /// <summary>A signed-in user changes their own password (must know the current one).</summary>
    public void ChangeOwnPassword(UserAccount user, string currentPassword, string newPassword, string confirm)
    {
        var cred = store.Run(s => s.Users.GetCredentials(user.Username));
        if (!cred.HasValue || !PasswordHasher.Verify(currentPassword ?? "", cred.Value.PasswordHash))
            throw new BusinessRuleException("err.password_wrong");
        ValidatePassword(newPassword, confirm);
        store.Run(s =>
        {
            s.Users.SetPasswordHash(user.Id, PasswordHasher.Hash(newPassword));
            ActivityLog.Write(s, clock.Now, user, ActivityActions.PasswordChanged, user.Username);
        });
    }

    /// <summary>Sets a new password for an account the actor is allowed to manage (see <see cref="Roles.CreatableBy"/>).</summary>
    public void ResetPassword(UserAccount actor, int userId, string newPassword, string confirm)
    {
        MasterDataService.RequireUserManager(actor);
        ValidatePassword(newPassword, confirm);
        store.Run(s =>
        {
            UserAccount target = s.Users.GetById(userId) ?? throw new BusinessRuleException("err.user_not_found");
            if (!Roles.CanCreate(actor.Role, target.Role)) throw new BusinessRuleException("err.user_not_allowed");
            s.Users.SetPasswordHash(userId, PasswordHasher.Hash(newPassword));
            ActivityLog.Write(s, clock.Now, actor, ActivityActions.PasswordReset, target.Username);
        });
    }

    public static void ValidateUsername(string? username)
    {
        if (username == null) throw new BusinessRuleException("err.username_required");
        if (username.IndexOf(' ') >= 0) throw new BusinessRuleException("err.username_spaces");
    }

    public static void ValidatePassword(string? password, string? confirm)
    {
        if (string.IsNullOrEmpty(password) || password.Length < MinPasswordLength)
            throw new BusinessRuleException("err.password_short", MinPasswordLength);
        if (password != confirm) throw new BusinessRuleException("err.password_mismatch");
    }
}
