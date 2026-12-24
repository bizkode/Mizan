using System.Security.Cryptography;
using Mizan.Core.Domain;
using Mizan.Core.Licensing;

namespace Mizan.SelfCheck;

/// <summary>The trial and the activation key: format, signature, expiry, tampering.</summary>
static class LicenseChecks
{
    sealed class Rig
    {
        public readonly byte[] Private, Public;
        public readonly FixedClock Clock = new();
        public readonly MemoryLicenseStorage Storage = new();
        public readonly FakeMachine Machine = new();
        public int Weighed;
        public LicenseKeyCodec Codec => new(Public);
        public LicenseService Service;
        public string Code => MachineCode.From(Machine);

        public Rig(int weighedAtStart = 0)
        {
            Weighed = weighedAtStart;
            using var ec = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            Private = ec.ExportPkcs8PrivateKey();
            Public = ec.ExportSubjectPublicKeyInfo();
            Service = Open();
        }

        /// <summary>Starts the program again over the same stored state.</summary>
        public LicenseService Open() => Service = new LicenseService(Storage, Machine, Codec, Clock, () => Weighed);

        public string Key(LicensePlan plan, int? days, string? machine = null, uint serial = 1) =>
            LicenseKeyCodec.Issue(Private, new LicenseKeyData(plan, machine ?? Code, Clock.Now.Date,
                days.HasValue ? Clock.Now.Date.AddDays(days.Value) : null, serial));
    }

    static readonly UserAccount Agent = new() { Id = 1, Username = "agent", FullName = "Agent", Role = Roles.Agent, IsActive = true };
    static readonly UserAccount Admin = new() { Id = 2, Username = "adm", FullName = "Admin", Role = Roles.Admin, IsActive = true };

    public static void Run()
    {
        Check.Section("Licence: free trial and activation keys");

        Check.Run("base32 keys survive typing mistakes: lower case, dashes, spaces, O for 0, I or L for 1", () =>
        {
            byte[] data = Enumerable.Range(0, 80).Select(i => (byte)(i * 37 + 11)).ToArray();
            string text = Base32.Encode(data);
            Assert.Equal(128, text.Length);
            Assert.Same(data, Base32.Decode(Base32.Group(text, 8))!);
            Assert.Same(data, Base32.Decode(Base32.Group(text, 5).ToLowerInvariant().Replace("-", "  "))!);
            Assert.True(Base32.Decode("ABC!DEF") == null, "a character outside the alphabet is refused");
            Assert.Equal("0011", Base32.Normalize("OoIl"));
        });

        Check.Run("machine code: stable, XXXXX-XXXXX, different for another PC, forgiving when typed", () =>
        {
            string a = MachineCode.From("PC-A");
            Assert.Equal(a, MachineCode.From("pc-a "));
            Assert.True(a != MachineCode.From("PC-B"));
            Assert.Equal(11, a.Length);
            Assert.Equal('-', a[5]);
            Assert.Equal(a, MachineCode.Normalize(a.ToLowerInvariant().Replace("-", " ")));
            Assert.True(MachineCode.Normalize("nope!") == null);
            Assert.True(MachineCode.Normalize("ABC") == null, "too short");
        });

        Check.Run("a key says plan, machine and last day; it is signed so it cannot be changed or forged", () =>
        {
            var r = new Rig();
            foreach (var (plan, days) in new[] { (LicensePlan.Monthly, (int?)31), (LicensePlan.Annual, 366), (LicensePlan.Lifetime, null) })
            {
                string key = r.Key(plan, days, serial: 77);
                var data = r.Codec.TryRead(key)!;
                Assert.Equal(plan, data.Plan);
                Assert.Equal(r.Code, data.MachineCode);
                Assert.Equal(r.Clock.Now.Date, data.IssuedOn);
                Assert.Equal(77u, data.Serial);
                if (days.HasValue) Assert.Equal(r.Clock.Now.Date.AddDays(days.Value), data.ExpiresOn!.Value);
                else Assert.True(data.ExpiresOn == null, "lifetime has no end");
            }

            string good = r.Key(LicensePlan.Monthly, 31);
            Assert.True(r.Codec.TryRead(good + "0") == null, "longer");
            Assert.True(r.Codec.TryRead(good.Substring(0, good.Length - 3)) == null, "shorter");
            char[] chars = good.ToCharArray();
            int at = 5;   // flip one character inside the signed facts
            chars[at] = chars[at] == '1' ? '2' : '1';
            Assert.True(r.Codec.TryRead(new string(chars)) == null, "edited key");
            Assert.True(r.Codec.TryRead("not a key") == null);
            Assert.True(r.Codec.TryRead(null) == null);

            // made with somebody else's private key
            var other = new Rig();
            Assert.True(r.Codec.TryRead(other.Key(LicensePlan.Lifetime, null, r.Code)) == null, "key signed by another seller");
        });

        Check.Run("the public key shipped inside the program is a valid key", () =>
        {
            using var ec = ECDsa.Create();
            ec.ImportSubjectPublicKeyInfo(LicenseKeys.PublicKey, out _);
            Assert.Equal(256, ec.KeySize);
            Assert.True(new LicenseKeyCodec(LicenseKeys.PublicKey).TryRead("0000") == null);
        });

        Check.Run("first run starts the trial: every paid feature works, the default limits apply", () =>
        {
            var r = new Rig();
            var s = r.Service.Status;
            Assert.Equal(LicenseMode.Trial, s.Mode);
            Assert.True(s.IsUnlocked);
            Assert.Equal(LicenseDefaults.TrialHours, (int)Math.Round(s.TrialTimeLeft!.Value.TotalHours));
            Assert.Equal(LicenseDefaults.TrialTickets, s.TrialTicketsLeft!.Value);
            foreach (PaidFeature f in Enum.GetValues<PaidFeature>()) Assert.True(r.Service.IsUnlocked(f), f.ToString());
            r.Service.Require(PaidFeature.Backup);   // does not throw
        });

        Check.Run("the trial ends after its hours; the paid features lock and Require refuses", () =>
        {
            var r = new Rig();
            r.Service.ConfigureTrial(Agent, 24, 0);
            r.Clock.Advance(TimeSpan.FromHours(23));
            Assert.Equal(LicenseMode.Trial, r.Service.Refresh().Mode);
            Assert.True(r.Service.Status.TrialTicketsLeft == null, "no ticket limit");
            r.Clock.Advance(TimeSpan.FromHours(2));
            var s = r.Service.Refresh();
            Assert.Equal(LicenseMode.Locked, s.Mode);
            Assert.Equal(LockReason.TrialEnded, s.Reason);
            Assert.False(r.Service.IsUnlocked(PaidFeature.ExportCsv));
            Assert.Rule("err.feature_locked", () => r.Service.Require(PaidFeature.ExportCsv));
        });

        Check.Run("the trial also ends when its tickets are used up (only tickets after the start count)", () =>
        {
            var r = new Rig(weighedAtStart: 40);         // tickets that existed before the trial
            r.Service.ConfigureTrial(Agent, 0, 3);
            Assert.Equal(3, r.Service.Refresh().TrialTicketsLeft!.Value);
            r.Weighed += 2;
            Assert.Equal(1, r.Service.Refresh().TrialTicketsLeft!.Value);
            Assert.True(r.Service.Status.TrialTimeLeft == null, "no time limit");
            r.Weighed += 1;
            Assert.Equal(LockReason.TrialEnded, r.Service.Refresh().Reason);
        });

        Check.Run("whichever limit comes first ends the trial; 0 hours and 0 tickets means no trial at all", () =>
        {
            var r = new Rig();
            r.Service.ConfigureTrial(Agent, 100, 2);
            r.Weighed = 2;
            Assert.Equal(LicenseMode.Locked, r.Service.Refresh().Mode);
            r.Service.ConfigureTrial(Agent, 0, 0);
            Assert.Equal(LockReason.TrialOff, r.Service.Refresh().Reason);
            r.Service.ConfigureTrial(Agent, 100, 0);
            Assert.Equal(LicenseMode.Trial, r.Service.Refresh().Mode);
        });

        Check.Run("only the Agent sets or restarts the trial; the numbers must be in range", () =>
        {
            var r = new Rig();
            Assert.Rule("err.agent_required", () => r.Service.ConfigureTrial(Admin, 5, 5));
            Assert.Rule("err.agent_required", () => r.Service.RestartTrial(Admin));
            Assert.Rule("err.agent_required", () => r.Service.ConfigureTrial(null!, 5, 5));
            Assert.Rule("err.trial_range", () => r.Service.ConfigureTrial(Agent, -1, 5));
            Assert.Rule("err.trial_range", () => r.Service.ConfigureTrial(Agent, 5, LicenseDefaults.MaxTrialTickets + 1));
            r.Service.ConfigureTrial(Agent, 10, 20);
            Assert.Equal((10, 20), r.Service.TrialLimits);

            r.Clock.Advance(TimeSpan.FromHours(11));
            Assert.Equal(LicenseMode.Locked, r.Service.Refresh().Mode);
            r.Service.RestartTrial(Agent);
            Assert.Equal(LicenseMode.Trial, r.Service.Status.Mode);
            Assert.Equal(10, (int)Math.Round(r.Service.Status.TrialTimeLeft!.Value.TotalHours));
        });

        Check.Run("a valid key unlocks everything; a monthly key locks again the day after its last day", () =>
        {
            var r = new Rig();
            r.Service.ConfigureTrial(Agent, 1, 0);
            r.Clock.Advance(TimeSpan.FromHours(2));
            Assert.Equal(LicenseMode.Locked, r.Service.Refresh().Mode);

            var s = r.Service.Activate(r.Key(LicensePlan.Monthly, 31));
            Assert.Equal(LicenseMode.Licensed, s.Mode);
            Assert.Equal(LicensePlan.Monthly, s.Plan!.Value);
            Assert.True(r.Service.IsUnlocked(PaidFeature.MasterData));

            DateTime lastDay = r.Clock.Now.Date.AddDays(31);
            r.Clock.Now = lastDay.AddHours(23);
            Assert.Equal(LicenseMode.Licensed, r.Service.Refresh().Mode);   // still the last valid day
            r.Clock.Now = lastDay.AddDays(1).AddMinutes(1);
            var expired = r.Service.Refresh();
            Assert.Equal(LicenseMode.Locked, expired.Mode);
            Assert.Equal(LockReason.LicenseExpired, expired.Reason);
            Assert.Equal(LicensePlan.Monthly, expired.Plan!.Value);
        });

        Check.Run("a lifetime key never expires; renewing with a later key is accepted, an older one is refused", () =>
        {
            var r = new Rig();
            r.Service.Activate(r.Key(LicensePlan.Annual, 366, serial: 2));
            Assert.Rule("err.key_not_newer", () => r.Service.Activate(r.Key(LicensePlan.Monthly, 31, serial: 3)));
            r.Service.Activate(r.Key(LicensePlan.Lifetime, null, serial: 4));
            Assert.True(r.Service.Status.IsLifetime);
            Assert.Rule("err.key_not_newer", () => r.Service.Activate(r.Key(LicensePlan.Annual, 366, serial: 5)));
            r.Clock.Advance(TimeSpan.FromDays(365 * 30));
            Assert.Equal(LicenseMode.Licensed, r.Service.Refresh().Mode);
        });

        Check.Run("a key that is for another PC, expired, or not a key is refused with the right message", () =>
        {
            var r = new Rig();
            Assert.Rule("err.key_invalid", () => r.Service.Activate("hello"));
            Assert.Rule("err.key_invalid", () => r.Service.Activate(""));
            Assert.Rule("err.key_invalid", () => r.Service.Activate(null));
            Assert.Rule("err.key_wrong_machine", () => r.Service.Activate(r.Key(LicensePlan.Lifetime, null, MachineCode.From("PC-OTHER"))));
            string old = LicenseKeyCodec.Issue(r.Private, new LicenseKeyData(LicensePlan.Monthly, r.Code, r.Clock.Now.Date.AddDays(-40), r.Clock.Now.Date.AddDays(-9), 9));
            Assert.Rule("err.key_expired", () => r.Service.Activate(old));
            Assert.Equal(LicenseMode.Trial, r.Service.Status.Mode);   // nothing changed
        });

        Check.Run("the state survives a restart; a deleted copy is restored from another", () =>
        {
            var r = new Rig();
            r.Service.ConfigureTrial(Agent, 48, 0);
            r.Clock.Advance(TimeSpan.FromHours(10));
            r.Service.Refresh();
            r.Service.Activate(r.Key(LicensePlan.Annual, 366));

            r.Storage.Copies[0] = null;                  // somebody deletes one copy
            var again = r.Open();
            Assert.Equal(LicenseMode.Licensed, again.Status.Mode);
            Assert.Equal((48, 0), again.TrialLimits);
            Assert.True(r.Storage.Copies[0] != null, "the deleted copy is written again");
            Assert.Equal(r.Storage.Copies[1], r.Storage.Copies[0]);
        });

        Check.Run("deleting the files does not give a new trial while a copy remains; deleting all of them does (first run)", () =>
        {
            var r = new Rig();
            r.Clock.Advance(TimeSpan.FromHours(LicenseDefaults.TrialHours + 5));
            Assert.Equal(LicenseMode.Locked, r.Service.Refresh().Mode);

            r.Storage.Copies[0] = null; r.Storage.Copies[1] = null;
            Assert.Equal(LicenseMode.Locked, r.Open().Status.Mode);   // one copy is enough to remember

            for (int i = 0; i < r.Storage.Copies.Length; i++) r.Storage.Copies[i] = null;
            Assert.Equal(LicenseMode.Trial, r.Open().Status.Mode);    // nothing left: looks like a new installation
        });

        Check.Run("hand-edited state is noticed: the checksum fails, the program does not trust it", () =>
        {
            var r = new Rig();
            r.Service.ConfigureTrial(Agent, 10, 0);
            string good = r.Storage.Copies[0]!;

            // one edited copy: the others still hold the truth
            r.Storage.Copies[0] = good.Replace(good.Substring(0, 12), "AAAAAAAAAAAA");
            Assert.Equal((10, 0), r.Open().TrialLimits);

            // every copy edited: nothing can be trusted, features are locked until the Agent or a key repairs it
            for (int i = 0; i < r.Storage.Copies.Length; i++) r.Storage.Copies[i] = "garbage";
            var s = r.Open().Status;
            Assert.Equal(LicenseMode.Locked, s.Mode);
            Assert.Equal(LockReason.StateDamaged, s.Reason);

            // a valid key repairs it
            Assert.Equal(LicenseMode.Licensed, r.Service.Activate(r.Key(LicensePlan.Lifetime, null)).Mode);
            Assert.Equal(LicenseMode.Licensed, r.Open().Status.Mode);
        });

        Check.Run("putting the PC clock back does not bring the trial or the key back", () =>
        {
            var r = new Rig();
            r.Service.ConfigureTrial(Agent, 24, 0);
            r.Clock.Advance(TimeSpan.FromHours(30));
            Assert.Equal(LicenseMode.Locked, r.Service.Refresh().Mode);
            r.Clock.Advance(TimeSpan.FromHours(-29));   // clock set back to inside the trial
            Assert.Equal(LicenseMode.Locked, r.Service.Refresh().Mode);
            Assert.Equal(LicenseMode.Locked, r.Open().Status.Mode);   // also after a restart
        });

        Check.Run("a key made for this PC does not work after the stored state is copied to another PC", () =>
        {
            var r = new Rig();
            r.Service.Activate(r.Key(LicensePlan.Lifetime, null));
            string codeOfPcA = r.Code;
            r.Machine.RawId = "PC-B";       // the same files on a different computer
            var s = r.Open().Status;
            Assert.False(s.IsLifetime);
            Assert.True(r.Service.MachineCode != codeOfPcA);
        });

        Check.Run("the status changes are announced, the counting-down numbers alone are not", () =>
        {
            var r = new Rig();
            r.Service.ConfigureTrial(Agent, 24, 0);
            int changes = 0;
            r.Service.Changed += () => changes++;
            r.Clock.Advance(TimeSpan.FromMinutes(3));
            r.Service.Refresh();
            Assert.Equal(0, changes);
            r.Clock.Advance(TimeSpan.FromHours(25));
            r.Service.Refresh();
            Assert.Equal(1, changes);
            r.Service.Activate(r.Key(LicensePlan.Lifetime, null));
            Assert.Equal(2, changes);
        });

        Check.Run("state files are written to every path and read back (real files)", () =>
        {
            string folder = Path.Combine(Path.GetTempPath(), "awb_lic_" + Guid.NewGuid().ToString("N"));
            try
            {
                string a = Path.Combine(folder, "one", "a.dat"), b = Path.Combine(folder, "two", "b.dat");
                var storage = new FileLicenseStorage(a, b);
                Assert.True(storage.ReadAll().All(x => x == null));
                Assert.Equal(2, storage.WriteAll("hello"));
                Assert.Same(new[] { "hello", "hello" }, storage.ReadAll().Select(x => x!));
                File.Delete(a);
                Assert.True(storage.ReadAll()[0] == null && storage.ReadAll()[1] == "hello");
            }
            finally { try { Directory.Delete(folder, true); } catch { } }
        });
    }
}
