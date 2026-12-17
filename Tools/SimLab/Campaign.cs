using System;
using System.Collections.Generic;
using System.Linq;
using Kinforge.Sim;

/// <summary>
/// Command-line front end for the campaign bot (Sim/Lab/CampaignBot.cs): plays one generated world and
/// prints the milestones, spoils and build. KF_PATHS picks the bot's build, KF_READY_LEVEL its raid level.
/// </summary>
static class Campaign
{
    static readonly bool Verbose = Environment.GetEnvironmentVariable("KF_TRAINLOG") == "1";
    static readonly int ReadyLevel = int.TryParse(Environment.GetEnvironmentVariable("KF_READY_LEVEL"), out int rl) ? rl : 6;

    /// <summary>Replay hooks: every bot log line, and every tick (for timelines).</summary>
    public static Action<World, string> OnLog;
    public static Action<World, bool> OnStep;

    /// <summary>The bot's build (KF_PATHS, e.g. "Bulwark,Warden"); unnamed classes follow their default path.</summary>
    public static PathId[] Plan()
    {
        var s = Environment.GetEnvironmentVariable("KF_PATHS");
        if (string.IsNullOrEmpty(s)) return new PathId[0];
        return s.Split(',').Select(x => Enum.Parse<PathId>(x.Trim(), true)).ToArray();
    }

    public static CampaignBot Run(int seed, int maxMinutes, bool verbose)
    {
        var bot = new CampaignBot(seed, Program.TitanOn, Plan()) { ReadyLevel = ReadyLevel, Verbose = verbose };
        bot.OnLog = (w, s) =>
        {
            OnLog?.Invoke(w, s);
            if (verbose) Console.WriteLine($"[{(int)w.Time / 60:00}:{(int)w.Time % 60:00}] {s}");
        };
        bot.OnStep = OnStep;
        bot.Run(maxMinutes);

        var w = bot.W;
        Console.WriteLine($"Seed {seed}: {(w.Victory ? "VICTORY" : w.Defeat ? "DEFEAT (wiped)" : "no victory")} at {(int)w.Time / 60}:{(int)w.Time % 60:00}. Stock: " +
                          string.Join(", ", Enumerable.Range(0, 6).Select(i => $"{(ResourceKind)i}={w.Stock.Amounts[i]:0}")));
        foreach (var l in bot.Log.Where(l => (l.Contains("MILESTONE") && !l.Contains("First raid") && !l.Contains("MILESTONE Victory")) || l.Contains("TITAN") || l.Contains("RAID") || l.Contains("raid failed") || l.Contains("buy") || (Verbose && l.Contains("train "))))
            Console.WriteLine("  " + l);
        int deaths = w.Squads.Sum(s => s.Members.Count(m => m.Life == LifeState.Dead));
        Console.WriteLine($"  fights {w.Reports.Count}, wipes {w.Reports.Count(r => r.Result == "Squad wiped")}, dead now {deaths}, trips home to heal {bot.TripsHome}, retreats {bot.Retreats}");
        var band = w.Squads[0];
        Console.WriteLine($"  spoils: looted {bot.Looted}, scrapped {bot.Scrapped}, essence {bot.Absorbed}, equips {bot.Equipped}; essence banked {w.Base.Essence:0}, stash {w.Base.Stash.Count}");
        Console.WriteLine("  build: " + string.Join(", ", band.Members.Select(m => $"{m.Def.Name} L{m.Level} {m.Spec} [{string.Join(" ", m.Gear.Select(g => g == null ? "-" : g.Tier + (g.Path != PathId.None ? "*" : "")))}]")) + $"  bonds {band.BondMask}");
        Console.WriteLine($"  Titan Form: {bot.TitanRises} rises, {bot.TitanClashes} charge clashes, {bot.TitanShelters} sheltered hits, {bot.TitanViolations} invariant violations");
        if (!w.Victory)
            foreach (var s in w.Squads)
                Console.WriteLine($"  end state: raiding {bot.Raiding}, boss phase {w.Boss.Phase} active {w.Boss.Active} gate open {w.Boss.GateOpen}, {s.Name} task {s.Task} stance {s.Stance} " +
                                  $"{Vec2.Distance(s.Anchor, w.ArenaCenter):0} m from the arena (radius {w.ArenaRadius:0}), in combat {s.InCombat}, " +
                                  string.Join(" ", s.Members.Select(m => $"{m.Role}:{m.Life}@{Vec2.Distance(m.Pos, w.ArenaCenter):0}")));
        foreach (var s in w.Squads)
            Console.WriteLine($"  {s.Name}: DF tier {string.Join("", s.Members.Select(m => m.Doctrine.Tier(CommandType.DefensiveFormation)))}, max tiers {string.Join("", s.Members.Select(m => m.Doctrine.MaxTier))}");
        return bot;
    }
}
