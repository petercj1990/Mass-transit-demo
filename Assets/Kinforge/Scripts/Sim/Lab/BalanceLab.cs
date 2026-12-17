using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Kinforge.Sim
{
    public enum LabTest : byte { Raid, Camp, Campaign }

    /// <summary>What the balance lab runs. The knobs themselves live in <see cref="Tuning"/>.</summary>
    [Serializable]
    public sealed class LabSetup
    {
        public LabTest Test = LabTest.Raid;
        public int Runs = 40;
        /// <summary>Run i uses seed FirstSeed + i, so A/B comparisons replay the same worlds.</summary>
        public int FirstSeed = 1000;

        // The kin-band for raid and camp tests (the campaign bot grows its own).
        public int Level = 6;
        /// <summary>One path per class at most; classes not named use their default path.</summary>
        public PathId[] Paths = new PathId[0];
        /// <summary>1 scrap, 2 ferrite, 3 alloy: plain gear of that tier in every slot.</summary>
        public int Gear = 2;
        /// <summary>Doctrine tier (0-3) of every strategy: behaviour gets smarter with tiers.</summary>
        public int Doctrine = 3;
        public bool Titan = true;

        // Raid
        /// <summary>A scripted commander switches strategy with Rustmaw's phases; off holds Defensive Formation.</summary>
        public bool PhaseCommander = true;
        public int RaidSeconds = 600;

        // Camp
        public int Camp = 4;
        public int CampTier = 1;
        public CommandType Stance = CommandType.DefensiveFormation;

        // Campaign
        public int CampaignMinutes = 90;
        /// <summary>Lowest field level before the bot raids.</summary>
        public int ReadyLevel = 6;
        /// <summary>Campaign: a wipe ends the run (the game's rule). Off: the old Cradle recovery, for comparison.</summary>
        public bool WipeEndsRun = true;

        public LabSetup Clone()
        {
            var c = (LabSetup)MemberwiseClone();
            c.Paths = (PathId[])Paths.Clone();
            return c;
        }

        public PathId PathFor(Role r)
        {
            foreach (var p in Paths)
                if (ClassDefs.Path(p)?.Role == r) return p;
            return PlayerUnits.DefaultPath(r);
        }

        public static readonly Role[] Classes = { Role.Tank, Role.Healer, Role.Melee, Role.Siege, Role.Warwright };

        public string Build => string.Join(", ", Classes.Select(r => PathFor(r).ToString()));

        public string Describe()
        {
            switch (Test)
            {
                case LabTest.Raid:
                    return $"Rustmaw raid, {Runs} seeds: level {Level}, gear tier {Gear}, Doctrine {Doctrine}, Titan {(Titan ? "on" : "off")}, " +
                           $"{(PhaseCommander ? "phase commander" : "holds Defensive Formation")}; {Build}";
                case LabTest.Camp:
                    return $"Camp fight vs {BalanceLab.CampNames[Camp]} (tier {CampTier}), {Runs} seeds: level {Level}, gear tier {Gear}, Doctrine {Doctrine}, " +
                           $"{Stance}, Titan {(Titan ? "on" : "off")}; {Build}";
                default:
                    return $"Whole campaign, {Runs} worlds, up to {CampaignMinutes} min: raids at level {ReadyLevel}, Titan {(Titan ? "on" : "off")}" +
                           $"{(WipeEndsRun ? "" : ", wipes recover at the Cradle")}; {Build}";
            }
        }
    }

    /// <summary>One seed's outcome.</summary>
    public sealed class LabRun
    {
        public int Seed;
        public bool Win, Wipe;
        /// <summary>Raid and camp: fight length in seconds. Campaign: game time at victory (or when it gave up).</summary>
        public float Time;
        public int Deaths, Downs;
        /// <summary>Mean health fraction of the band at the end (dead or downed count as 0).</summary>
        public float HpLeft;
        /// <summary>Damage taken and healing done, as shares of the band's total max health.</summary>
        public float Taken, Healed;
        /// <summary>Wounds each class carries out (share of max health), indexed by PlayerUnits.RoleIndex.</summary>
        public readonly float[] Wounds = new float[5];
        public float BossHpLeft = -1f;
        public int EndPhase;

        // Campaign
        public int Raids, Fights, Wipes, TripsHome, Retreats, Looted, Scrapped, Absorbed;
        public bool Defeat;
        public float Level6At = -1f, TitanAt = -1f, PathsAt = -1f, FirstRaidAt = -1f;
        public string Error;
    }

    /// <summary>A row of the results table: how to read one number off a result, and how to show it.</summary>
    public sealed class LabMetric
    {
        public string Name;
        public Func<LabResult, float> Get;
        public Func<float, string> Show;
        /// <summary>+1 if higher is better for the player, -1 if lower is, 0 if neither (shown neutral).</summary>
        public int Better;
    }

    public sealed class LabResult
    {
        public LabSetup Setup;
        /// <summary>Tuning.Describe() when it ran: which knobs were changed.</summary>
        public string Tuning;
        public readonly List<LabRun> Runs = new List<LabRun>();
        public double WallSeconds;
        public bool Stopped;

        public int Count => Runs.Count;
        public float WinRate => Count == 0 ? 0f : Runs.Count(r => r.Win) / (float)Count;
        /// <summary>Half-width of the 95% (Wilson) interval on the win rate: how far it could be off by chance.</summary>
        public float WinMargin
        {
            get
            {
                if (Count == 0) return 1f;
                double p = WinRate, n = Count, z = 1.96, z2 = z * z;
                return (float)(z * Math.Sqrt(p * (1 - p) / n + z2 / (4 * n * n)) / (1 + z2 / n));
            }
        }

        public float Mean(Func<LabRun, float> f) => Count == 0 ? 0f : Runs.Average(f);

        /// <summary>Mean over runs where the value is known (not negative), or -1 if none.</summary>
        public float MeanKnown(Func<LabRun, float> f, Func<LabRun, bool> where = null)
        {
            var xs = Runs.Where(r => (where == null || where(r)) && f(r) >= 0f).Select(f).ToList();
            return xs.Count == 0 ? -1f : xs.Average();
        }

        public List<LabMetric> Metrics => BalanceLab.MetricsFor(Setup.Test);

        public string Summary()
        {
            var sb = new StringBuilder();
            sb.Append(Setup.Describe()).Append('\n');
            sb.Append("Tuning: ").Append(Tuning).Append('\n');
            foreach (var m in Metrics) sb.Append($"  {m.Name,-26} {m.Show(m.Get(this))}\n");
            return sb.ToString();
        }
    }

    /// <summary>
    /// The balance lab: runs raids, camp fights or whole bot campaigns over many seeds with the current
    /// <see cref="Tuning"/>, and compares against the defaults on the same seeds. Engine-agnostic, so the
    /// command-line SimLab and the Unity editor window share it.
    /// </summary>
    public static class BalanceLab
    {
        public static readonly string[] CampNames =
        {
            "3 Cratermaws", "4 Cratermaws", "3 Drones", "2 Drones + Scrap Mender", "2 Rockbacks + Cratermaw", "5 Cratermaws",
        };

        public static readonly UnitKind[][] CampKinds =
        {
            new[] { UnitKind.Cratermaw, UnitKind.Cratermaw, UnitKind.Cratermaw },
            new[] { UnitKind.Cratermaw, UnitKind.Cratermaw, UnitKind.Cratermaw, UnitKind.Cratermaw },
            new[] { UnitKind.SalvageDrone, UnitKind.SalvageDrone, UnitKind.SalvageDrone },
            new[] { UnitKind.SalvageDrone, UnitKind.SalvageDrone, UnitKind.ScrapMender },
            new[] { UnitKind.Rockback, UnitKind.Rockback, UnitKind.Cratermaw },
            new[] { UnitKind.Cratermaw, UnitKind.Cratermaw, UnitKind.Cratermaw, UnitKind.Cratermaw, UnitKind.Cratermaw },
        };

        /// <summary>Runs every seed of the setup (in parallel unless told otherwise) with the current tuning.</summary>
        public static LabResult Run(LabSetup setup, Action<int, int> progress = null, Func<bool> stop = null, bool parallel = true)
        {
            var s = setup.Clone();
            Tuning.Sync();
            var res = new LabResult { Setup = s, Tuning = Sim.Tuning.Describe() };
            var runs = new LabRun[Math.Max(0, s.Runs)];
            int done = 0;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            void One(int i)
            {
                if (stop != null && stop()) return;
                runs[i] = RunOne(s, s.FirstSeed + i, stop);
                progress?.Invoke(Interlocked.Increment(ref done), runs.Length);
            }
            if (parallel) Parallel.For(0, runs.Length, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 1) }, One);
            else for (int i = 0; i < runs.Length; i++) One(i);
            res.WallSeconds = clock.Elapsed.TotalSeconds;
            res.Stopped = stop != null && stop();
            foreach (var r in runs) if (r != null && r.Error == null) res.Runs.Add(r);
            return res;
        }

        /// <summary>
        /// A/B: the setup with every knob at its default (A), then with the current tuning (B), on the same seeds.
        /// The current tuning is restored afterwards even if a run throws.
        /// </summary>
        public static (LabResult defaults, LabResult tuned) Compare(LabSetup setup, Action<int, int> progress = null, Func<bool> stop = null, bool parallel = true)
        {
            var snap = Sim.Tuning.Snapshot();
            int n = Math.Max(0, setup.Runs);
            LabResult a;
            try
            {
                Sim.Tuning.ResetAll();
                a = Run(setup, (d, t) => progress?.Invoke(d, n * 2), stop, parallel);
            }
            finally
            {
                Sim.Tuning.Restore(snap);
            }
            var b = Run(setup, (d, t) => progress?.Invoke(n + d, n * 2), stop, parallel);
            return (a, b);
        }

        /// <summary>
        /// Sweep: the setup once per value of one knob (the same seeds each time). The knob is put back afterwards.
        /// </summary>
        public static List<LabResult> Sweep(LabSetup setup, Knob knob, IList<float> values, Action<int, int> progress = null, Func<bool> stop = null, bool parallel = true)
        {
            var list = new List<LabResult>();
            float keep = knob.Value;
            int n = Math.Max(0, setup.Runs);
            try
            {
                for (int i = 0; i < values.Count; i++)
                {
                    if (stop != null && stop()) break;
                    knob.Value = values[i];
                    int offset = i * n;
                    list.Add(Run(setup, (d, t) => progress?.Invoke(offset + d, n * values.Count), stop, parallel));
                }
            }
            finally
            {
                knob.Value = keep;
                Sim.Tuning.Sync();
            }
            return list;
        }

        public static LabRun RunOne(LabSetup s, int seed, Func<bool> stop = null)
        {
            try
            {
                switch (s.Test)
                {
                    case LabTest.Raid: return Raid(s, seed, stop);
                    case LabTest.Camp: return Camp(s, seed, stop);
                    default: return CampaignRun(s, seed, stop);
                }
            }
            catch (Exception e)
            {
                return new LabRun { Seed = seed, Error = e.GetType().Name + ": " + e.Message };
            }
        }

        private static Squad Band(World w, LabSetup s, Vec2 at)
        {
            w.TitanEnabled = s.Titan;
            var sq = Scenarios.AddSquad(w, at, s.Doctrine, CommandType.DefensiveFormation, s.Gear);
            if (s.Level > 1) Scenarios.Build(w, sq, s.Level, s.Paths);
            return sq;
        }

        private static void Tally(World w, Squad sq, LabRun r, float bandHp)
        {
            foreach (var ev in w.Events)
            {
                if (ev.Type == SimEventType.Hit && w.FindUnitAny(ev.B) is Unit hu && hu.IsPlayer) r.Taken += ev.Value / bandHp;
                else if (ev.Type == SimEventType.Heal && w.FindUnitAny(ev.B) is Unit hh && hh.IsPlayer) r.Healed += ev.Value / bandHp;
            }
        }

        private static void Finish(Squad sq, LabRun r)
        {
            foreach (var m in sq.Members)
            {
                if (m.Life == LifeState.Dead) r.Deaths++;
                if (m.Injured || m.Life != LifeState.Active) r.Downs++;
                r.HpLeft += m.Life == LifeState.Active ? m.HpFraction / sq.Members.Count : 0f;
                r.Wounds[PlayerUnits.RoleIndex(m.Role)] = m.Wound;
            }
        }

        /// <summary>One kin-band against Rustmaw on the flat test arena (the hatch already open).</summary>
        private static LabRun Raid(LabSetup s, int seed, Func<bool> stop)
        {
            var r = new LabRun { Seed = seed };
            var w = Scenarios.BossArena(seed);
            var sq = Band(w, s, w.ArenaCenter + new Vec2(-6f, -30f));
            var ids = new List<int> { sq.Id };
            float bandHp = sq.Members.Sum(m => m.MaxHp);
            var go = new PlayerOrder { Type = OrderType.Move, Pos = w.ArenaCenter + new Vec2(0f, -12f) };
            go.Squads.AddRange(ids);
            w.Issue(go);
            CommandType last = CommandType.DefensiveFormation;
            int t = 0;
            for (; t < 20 * s.RaidSeconds && !w.Victory; t++)
            {
                if (s.PhaseCommander && t % 10 == 0)
                {
                    var boss = w.Boss;
                    CommandType want = CommandType.DefensiveFormation;
                    if (boss.Phase == 1) want = boss.VentsExposed || boss.Staggered ? CommandType.Charge : CommandType.SpreadOut;
                    else if (boss.Phase == 2) want = boss.MendersAlive > 0 ? CommandType.FocusFire : CommandType.DefensiveFormation;
                    else if (boss.Phase == 3) want = boss.BlastPending || boss.NextBlastIn < 2.5f ? CommandType.Stack : CommandType.Charge;
                    if (want != last)
                    {
                        var o = new PlayerOrder { Type = OrderType.SetCommand, Command = want };
                        o.Squads.AddRange(ids);
                        w.Issue(o);
                        last = want;
                    }
                    if (boss.Phase == 2 && t % 40 == 0)
                    {
                        var mender = boss.Group.Members.FirstOrDefault(m => m.Kind == UnitKind.ScrapMender && m.IsActive);
                        if (mender != null && sq.FocusTargetId != mender.Id)
                        {
                            var o = new PlayerOrder { Type = OrderType.Attack, TargetId = mender.Id };
                            o.Squads.AddRange(ids);
                            w.Issue(o);
                        }
                    }
                }
                w.Step();
                Tally(w, sq, r, bandHp);
                if (sq.Wiped) break;
                if (stop != null && t % 200 == 0 && stop()) break;
            }
            r.Win = w.Victory;
            r.Wipe = sq.Wiped;
            r.Time = t / 20f;
            r.BossHpLeft = w.Boss.Body.HpFraction;
            r.EndPhase = w.Boss.Phase;
            Finish(sq, r);
            return r;
        }

        /// <summary>One kin-band walks into a camp on flat ground; the fight ends when its report is filed.</summary>
        private static LabRun Camp(LabSetup s, int seed, Func<bool> stop)
        {
            var r = new LabRun { Seed = seed };
            var w = Scenarios.Blank(seed);
            var sq = Band(w, s, new Vec2(40f, 40f));
            sq.Stance = s.Stance;
            sq.PrevStance = s.Stance;
            Scenarios.AddPack(w, new Vec2(40f, 62f), Math.Max(1, s.CampTier), CampKinds[Math.Max(0, Math.Min(CampKinds.Length - 1, s.Camp))]);
            float bandHp = sq.Members.Sum(m => m.MaxHp);
            var go = new PlayerOrder { Type = OrderType.Move, Pos = new Vec2(40f, 54f) };
            go.Squads.Add(sq.Id);
            w.Issue(go);
            int t = 0;
            for (; t < 20 * 240; t++)
            {
                w.Step();
                Tally(w, sq, r, bandHp);
                if (w.Reports.Count > 0) break;
                if (stop != null && t % 200 == 0 && stop()) break;
            }
            var rep = w.Reports.FirstOrDefault();
            r.Win = rep != null && rep.Result == "Victory";
            r.Wipe = rep != null && rep.Result == "Squad wiped";
            r.Time = rep != null ? rep.Duration : t / 20f;
            Finish(sq, r);
            return r;
        }

        /// <summary>The campaign bot plays a whole generated world.</summary>
        private static LabRun CampaignRun(LabSetup s, int seed, Func<bool> stop)
        {
            var bot = new CampaignBot(seed, s.Titan, s.Paths) { ReadyLevel = s.ReadyLevel };
            bot.W.WipeEndsRun = s.WipeEndsRun;
            bot.Run(s.CampaignMinutes, stop);
            var w = bot.W;
            var r = new LabRun
            {
                Seed = seed,
                Win = w.Victory,
                Time = w.Time,
                Raids = bot.Raids,
                Fights = w.Reports.Count,
                Wipes = w.Reports.Count(x => x.Result == "Squad wiped"),
                TripsHome = bot.TripsHome,
                Retreats = bot.Retreats,
                Defeat = w.Defeat,
                Looted = bot.Looted,
                Scrapped = bot.Scrapped,
                Absorbed = bot.Absorbed,
                Level6At = bot.MilestoneAt("Level 6"),
                TitanAt = bot.MilestoneAt("Titan Form"),
                PathsAt = bot.MilestoneAt("All paths complete"),
                FirstRaidAt = bot.MilestoneAt("First raid"),
            };
            r.Deaths = w.Squads.Sum(q => q.Members.Count(m => m.Life == LifeState.Dead));
            return r;
        }

        // --- Results tables ------------------------------------------------------------------------

        public static string Pct(float v) => v < 0f ? "-" : $"{v * 100f:0}%";
        public static string Secs(float v) => v < 0f ? "-" : $"{v:0} s";
        public static string Clock(float v) => v < 0f ? "-" : $"{(int)v / 60}:{(int)v % 60:00}";
        public static string Num(float v) => v < 0f ? "-" : $"{v:0.0}";

        private static readonly string[] ClassShort = { "Shieldbearer", "Mender", "Bruiser", "Siegewright", "Warwright" };

        public static List<LabMetric> MetricsFor(LabTest test)
        {
            var list = new List<LabMetric>();
            void M(string name, Func<LabResult, float> get, Func<float, string> show, int better) =>
                list.Add(new LabMetric { Name = name, Get = get, Show = show, Better = better });

            if (test == LabTest.Campaign)
            {
                M("Victory within the limit", r => r.WinRate, Pct, +1);
                M("Victory time", r => r.MeanKnown(x => x.Time, x => x.Win), Clock, 0);
                M("Raids per victory", r => r.MeanKnown(x => x.Raids, x => x.Win), Num, -1);
                M("Level 6 at", r => r.MeanKnown(x => x.Level6At), Clock, 0);
                M("Titan Form at", r => r.MeanKnown(x => x.TitanAt), Clock, 0);
                M("All paths at rank II at", r => r.MeanKnown(x => x.PathsAt), Clock, 0);
                M("First raid at", r => r.MeanKnown(x => x.FirstRaidAt), Clock, 0);
                M("Fights", r => r.Mean(x => x.Fights), Num, 0);
                M("Runs lost to a wipe", r => r.Runs.Count == 0 ? -1f : r.Runs.Count(x => x.Defeat) / (float)r.Runs.Count, Pct, -1);
                M("Wipes", r => r.Mean(x => x.Wipes), Num, -1);
                M("Retreats", r => r.Mean(x => x.Retreats), Num, 0);
                M("Trips home for wounds", r => r.Mean(x => x.TripsHome), Num, 0);
                M("Mobs looted", r => r.Mean(x => x.Looted), Num, 0);
                M("Mobs scrapped", r => r.Mean(x => x.Scrapped), Num, 0);
                M("Mobs absorbed", r => r.Mean(x => x.Absorbed), Num, 0);
                return list;
            }

            M("Win rate", r => r.WinRate, Pct, +1);
            if (test == LabTest.Raid)
            {
                M("Fight time (wins)", r => r.MeanKnown(x => x.Time, x => x.Win), Secs, 0);
                M("Rustmaw health left (losses)", r => r.MeanKnown(x => x.BossHpLeft, x => !x.Win), Pct, -1);
                M("Reached phase 3", r => r.Mean(x => x.EndPhase >= 3 ? 1f : 0f), Pct, +1);
            }
            else
            {
                M("Wipe rate", r => r.Mean(x => x.Wipe ? 1f : 0f), Pct, -1);
                M("Fight time", r => r.Mean(x => x.Time), Secs, 0);
                M("Damage taken", r => r.Mean(x => x.Taken), Pct, -1);
                M("Healing done", r => r.Mean(x => x.Healed), Pct, 0);
            }
            M("Deaths", r => r.Mean(x => x.Deaths), Num, -1);
            M("Downed or injured", r => r.Mean(x => x.Downs), Num, -1);
            M("Band health left", r => r.Mean(x => x.HpLeft), Pct, +1);
            for (int i = 0; i < 5; i++)
            {
                int k = i;
                M($"Wounds: {ClassShort[k]}", r => r.Mean(x => x.Wounds[k]), Pct, -1);
            }
            return list;
        }

        /// <summary>A plain-text A/B table: metric, defaults, tuned, change.</summary>
        public static string CompareTable(LabResult a, LabResult b)
        {
            var sb = new StringBuilder();
            sb.Append(b.Setup.Describe()).Append('\n');
            sb.Append("Tuned: ").Append(b.Tuning).Append('\n');
            sb.Append($"  {"",-30} {"defaults",10} {"tuned",10}   change\n");
            foreach (var m in b.Metrics)
            {
                float va = m.Get(a), vb = m.Get(b);
                sb.Append($"  {m.Name,-30} {m.Show(va),10} {m.Show(vb),10}   {Delta(m, va, vb)}\n");
            }
            sb.Append($"  (win rate ±{b.WinMargin * 100f:0} points at 95% over {b.Count} seeds; both columns use the same seeds)\n");
            return sb.ToString();
        }

        /// <summary>"+12 pts", "-0:45", "+0.3" etc., or "" when unchanged or unknown.</summary>
        public static string Delta(LabMetric m, float a, float b)
        {
            if (a < 0f || b < 0f) return "";
            float d = b - a;
            if (m.Show == (Func<float, string>)Pct) return Math.Abs(d) < 0.005f ? "" : $"{d * 100f:+0;-0} pts";
            if (m.Show == (Func<float, string>)Clock) return Math.Abs(d) < 1f ? "" : (d < 0 ? "-" : "+") + Clock(Math.Abs(d));
            if (m.Show == (Func<float, string>)Secs) return Math.Abs(d) < 0.5f ? "" : $"{d:+0;-0} s";
            return Math.Abs(d) < 0.05f ? "" : $"{d:+0.0;-0.0}";
        }

        /// <summary>+1 if the change is good for the player, -1 if bad, 0 if neutral or unchanged.</summary>
        public static int Verdict(LabMetric m, float a, float b)
        {
            if (m.Better == 0 || Delta(m, a, b) == "") return 0;
            return Math.Sign(b - a) * m.Better;
        }
    }
}
