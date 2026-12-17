using System;
using System.Collections.Generic;
using System.Linq;
using Kinforge.Sim;

/// <summary>
/// Records example simulations for the web replay viewer: a camp fight and its spoils, a Rustmaw raid,
/// and a whole campaign played by the bot (as a timeline). Writes one JSON file.
/// </summary>
static class Replay
{
    static float R1(float v) => MathF.Round(v * 10f) / 10f;
    static float R2(float v) => MathF.Round(v * 100f) / 100f;

    /// <summary>Samples one world into compact frames and a readable event feed.</summary>
    sealed class Recorder
    {
        readonly World _w;
        public readonly Dictionary<int, Dictionary<string, object>> Units = new Dictionary<int, Dictionary<string, object>>();
        public readonly List<object> Frames = new List<object>();
        public readonly List<object> Events = new List<object>();
        public float T0;

        public Recorder(World w) { _w = w; T0 = w.Time; }

        float T => R1(_w.Time - T0);

        void Note(string kind, string text) => Events.Add(new { t = T, k = kind, s = text });

        public void Say(string kind, string text) => Note(kind, text);

        void Known(Unit u)
        {
            if (Units.ContainsKey(u.Id)) return;
            var info = new Dictionary<string, object>
            {
                ["name"] = u.IsPlayer ? u.Name : u.Def.Name,
                ["cls"] = u.Def.Name,
                ["role"] = u.Role.ToString(),
                ["side"] = u.IsPlayer ? 0 : 1,
                ["r"] = R2(u.Def.Radius),
                ["fly"] = u.Def.Flying ? 1 : 0,
            };
            if (u.IsPlayer)
            {
                info["lvl"] = u.Level;
                info["path"] = u.Spec == PathId.None ? "" : ClassDefs.Path(u.Spec).Name;
                info["gear"] = u.Gear.Where(g => g != null).Select(g => g.Name + (g.Tier > 1 ? $" (T{g.Tier})" : "")).ToArray();
                info["abil"] = u.Abilities.Select(a => a.Def.Name).ToArray();
            }
            else info["might"] = R2(u.Might);
            Units[u.Id] = info;
        }

        public void Frame(Squad sq)
        {
            var units = new List<float[]>();
            foreach (var u in _w.Units)
            {
                if (u.Removed || u.Garrisoned) continue;
                if (!u.IsPlayer && u.Life == LifeState.Dead && _w.Time - u.DiedAt > 1.5f) continue;
                Known(u);
                int life = u.Life == LifeState.Active ? 0 : u.Life == LifeState.Downed ? 1 : 2;
                int act = (u.Action == UnitAction.Casting || u.Action == UnitAction.Channel) ? (int)u.ActionAbility : 0;
                units.Add(new[]
                {
                    u.Id, R1(u.Pos.X), R1(u.Pos.Z), R2(u.Facing), MathF.Round(u.Hp), MathF.Round(u.MaxHp),
                    MathF.Round(u.IsPlayer ? u.HealCap : u.MaxHp), MathF.Round(u.Shield), R2(u.ManaFraction), R2(u.StaminaFraction),
                    life, R2(u.TitanT), act, u.Combo, u.Status.StunTime > 0f || u.Status.FrozenTime > 0f ? 1 : u.Status.RootTime > 0f ? 2 : u.Status.SlowTime > 0f ? 3 : 0,
                    u.Status.AcidTime > 0f || u.Status.BurnTime > 0f || u.Status.BleedTime > 0f ? 1 : 0,
                });
            }
            var structs = new List<float[]>();
            foreach (var s in _w.Structures)
            {
                if (s.Removed || s.Kind == StructureKind.Building || s.Kind == StructureKind.Hatch) continue;
                structs.Add(new[] { (float)(int)s.Kind, R1(s.Pos.X), R1(s.Pos.Z), R2(s.Dir.X), R2(s.Dir.Z), R1(s.HalfLen), R1(s.Kind == StructureKind.RegenField || s.Kind == StructureKind.SpikeField ? s.AreaRadius : s.Radius), R2(s.MaxHp > 0 ? s.Hp / s.MaxHp : 1f) });
            }
            var tgs = new List<object>();
            foreach (var t in _w.Telegraphs)
            {
                if (t.Removed || t.Remaining <= 0f) continue;
                tgs.Add(new { sh = (int)t.Shape, x = R1(t.Pos.X), z = R1(t.Pos.Z), dx = R2(t.Dir.X), dz = R2(t.Dir.Z), r = R1(t.Radius), len = R1(t.Length), wd = R1(t.Width), arc = MathF.Round(t.ArcDeg), p = R2(t.Progress), l = t.Label ?? "" });
            }
            var shots = new List<float[]>();
            foreach (var p in _w.Projectiles)
            {
                if (p.Removed) continue;
                shots.Add(new[] { R1(p.Pos.X), R1(p.Pos.Z), (float)(int)p.Visual, p.Faction == Faction.Player ? 0 : 1 });
            }
            var boss = _w.Boss;
            Frames.Add(new
            {
                t = T,
                u = units,
                s = structs,
                g = tgs,
                p = shots,
                st = sq != null ? CommandInfo.Get(sq.Stance).Name : "",
                fight = sq != null && sq.InCombat ? 1 : 0,
                b = boss == null ? null : new { ph = boss.Phase, hp = R2(boss.Body.HpFraction), name = boss.PhaseName, bur = boss.Burrowed ? 1 : 0, stag = boss.Staggered ? 1 : 0, vents = boss.VentsExposed ? 1 : 0, blast = boss.BlastPending ? 1 : 0 },
            });
        }

        string Name(int id)
        {
            var u = _w.FindUnitAny(id);
            return u == null ? "?" : u.IsPlayer ? u.Name : u.Def.Name;
        }

        public void Step()
        {
            foreach (var e in _w.Events)
            {
                switch (e.Type)
                {
                    case SimEventType.AbilityCast:
                    {
                        var u = _w.FindUnitAny(e.A);
                        if (u == null) break;
                        if (u.IsPlayer && e.Ability != AbilityId.MendBeam)
                        {
                            var tgt = _w.FindUnitAny(e.B);
                            string on = tgt != null && tgt != u ? $" on {(tgt.IsPlayer ? tgt.Name : tgt.Def.Name)}" : "";
                            Note("cast", $"{u.Name} ({u.Def.Name}): {AbilityDefs.Get(e.Ability).Name}{on}");
                        }
                        else if (!u.IsPlayer && (e.Ability == AbilityId.Pounce || e.Ability == AbilityId.TailSlam))
                            Note("enemy", $"{u.Def.Name}: {AbilityDefs.Get(e.Ability).Name}");
                        break;
                    }
                    case SimEventType.Combo: Note("big", $"{Name(e.A)} spends {e.Value:0} combo points: Eviscerate"); break;
                    case SimEventType.Shielded: if (e.Value >= 40f) Note("shield", $"{Name(e.A)} shields {Name(e.B)} (+{e.Value:0})"); break;
                    case SimEventType.Downed: Note("bad", $"{Name(e.A)} is down!"); break;
                    case SimEventType.Killed: Note("bad", $"{Name(e.A)} was killed"); break;
                    case SimEventType.Revived: if (e.Value < 0.5f) Note("good", $"{Name(e.A)} is back up{(e.B != 0 ? $" ({Name(e.B)})" : "")}"); break;
                    case SimEventType.EnemyDied: Note("kill", $"{Name(e.A)} falls{(e.B != 0 ? $" to {Name(e.B)}" : "")}"); break;
                    case SimEventType.LevelUp: Note("level", $"{Name(e.A)} reaches level {e.Value:0}"); break;
                    case SimEventType.Interrupt: Note("good", $"{Name(e.B)}'s cast is interrupted"); break;
                    case SimEventType.TitanRise: Note("big", $"{Name(e.A)} rises as a Titan"); break;
                    case SimEventType.TitanClash: Note("big", $"{Name(e.A)} stops Rustmaw's charge dead{(e.Value > 0.5f ? " against the rampart" : "")}"); break;
                    case SimEventType.TitanShelter: Note("shield", $"{Name(e.A)} shelters {Name(e.B)} from the fire wave"); break;
                    case SimEventType.BossPhase: Note("boss", e.Value > 0.5f ? _w.Boss.PhaseName : "Rustmaw resets"); break;
                    case SimEventType.BossCharge: Note("boss", "Rustmaw charges down a lane"); break;
                    case SimEventType.BossCrash: Note("big", "Rustmaw crashes into a rampart and staggers"); break;
                    case SimEventType.BossBurrow: Note("boss", "Rustmaw burrows; scrap hounds pour in"); break;
                    case SimEventType.BossSurface: Note("boss", "Rustmaw erupts from the ground"); break;
                    case SimEventType.BossBlast: Note("boss", "Fire wave!"); break;
                    case SimEventType.Victory: Note("big", "Rustmaw is dead"); break;
                }
            }
        }
    }

    static Dictionary<string, object> Scene(string id, string title, string blurb, Recorder r, float x0, float z0, float x1, float z1, object arena, Squad sq)
    {
        return new Dictionary<string, object>
        {
            ["id"] = id,
            ["title"] = title,
            ["blurb"] = blurb,
            ["bounds"] = new[] { x0, z0, x1, z1 },
            ["arena"] = arena,
            ["units"] = r.Units.ToDictionary(kv => kv.Key.ToString(), kv => (object)kv.Value),
            ["party"] = sq.Members.Select(m => m.Id).ToArray(),
            ["frames"] = r.Frames,
            ["events"] = r.Events,
            ["bonds"] = ClassDefs.Bonds.Where(b => sq.HasBond(b.Bit)).Select(b => $"{b.Name}: {b.Text}").ToArray(),
        };
    }

    // ------------------------------------------------------------------------------------------

    static Dictionary<string, object> Camp(int seed)
    {
        var w = Scenarios.Blank(seed);
        var sq = Scenarios.AddSquad(w, new Vec2(40f, 34f), 2, CommandType.DefensiveFormation, 2);
        Scenarios.Build(w, sq, 6, PathId.Juggernaut, PathId.Lifebinder, PathId.Reaver, PathId.Barrage, PathId.Sapper);
        // An expedition already under way: a little worn from earlier fights.
        foreach (var m in sq.Members) { m.Wound = 0.08f; m.Hp = m.HealCap; }
        sq.Essence = 9f;
        Scenarios.AddPack(w, new Vec2(40f, 60f), 3, UnitKind.Rockback, UnitKind.Cratermaw, UnitKind.Cratermaw, UnitKind.Cratermaw, UnitKind.SalvageDrone, UnitKind.SalvageDrone);
        var rec = new Recorder(w);
        rec.Say("cmd", "Commander: march Ember Kin into the Rockback wallow (tier 3 camp: +60% health and damage) under Defensive Formation");
        w.Issue(new PlayerOrder { Type = OrderType.Move, Pos = new Vec2(40f, 50f), Squads = { sq.Id } });
        int t = 0;
        for (; t < 20 * 150 && w.Reports.Count == 0; t++)
        {
            w.Step();
            rec.Step();
            if (t % 2 == 0) rec.Frame(sq);
        }
        var rep = w.Reports.FirstOrDefault();
        if (rep != null)
        {
            rec.Say("report", rep.Headline);
            foreach (var l in rep.Lines.Where(l => l.Kind != 0)) rec.Say("report", $"{l.Who} {l.Text}");
        }

        // The spoils: what the mob offered, and what a careful commander took (the campaign bot's policy).
        var spoils = new List<object>();
        foreach (var r in Spoils.Near(w, sq).ToList())
        {
            var upgrade = r.Items.Select(it => (it, who: sq.Members.Where(m => it.Fits(m)).OrderByDescending(m => Items.Gain(m, it)).FirstOrDefault()))
                .FirstOrDefault(x => x.who != null && Items.Gain(x.who, x.it) > 2f);
            SpoilsChoice pick;
            string why;
            if (upgrade.who != null) { pick = SpoilsChoice.Loot; why = $"{upgrade.it.Name} is an upgrade for {upgrade.who.Name}"; }
            else if (r.Scrap.Any(l => l.Kind == ResourceKind.Hide) && spoils.Count % 2 == 0) { pick = SpoilsChoice.Scrap; why = "hide for the Salvage Bench"; }
            else { pick = SpoilsChoice.Essence; why = "essence to train rank II paths"; }
            spoils.Add(new
            {
                name = r.Name,
                tier = r.Tier,
                bodies = r.Bodies,
                items = r.Items.Select(it => new { name = it.Name, tier = it.Tier, exceptional = it.Exceptional, fits = it.AnyRole ? "any class" : Items.RoleTag(it), desc = Items.Describe(it) }).ToArray(),
                item = r.Items.Count == 0 ? null : new { name = r.Items[0].Name, tier = r.Items[0].Tier, fits = r.Items[0].AnyRole ? "any class" : Items.RoleTag(r.Items[0]), desc = Items.Describe(r.Items[0]) },
                scrap = string.Join(", ", r.Scrap.Select(l => $"{l.Amount} {Stockpile.Name(l.Kind).ToLowerInvariant()}")),
                essence = r.Essence,
                pick = pick.ToString(),
                why,
            });
            Spoils.Take(w, sq, r, pick);
        }
        var scene = Scene("camp", "Camp fight and spoils",
            "A level 6 kin-band (Juggernaut, Lifebinder, Reaver, Barrage, Sapper) in ferrite gear raids a tier 3 Rockback wallow, then makes one choice for the whole mob's spoils.",
            rec, 14f, 22f, 66f, 78f, null, sq);
        scene["spoils"] = spoils;
        scene["after"] = new { pack = sq.Pack.Select(i => i.Name).ToArray(), essence = sq.Essence, carry = Math.Round(sq.CarryLoad) };
        Console.WriteLine($"camp seed {seed}: {rep?.Headline}  frames {rec.Frames.Count}");
        return scene;
    }

    static Dictionary<string, object> Raid(int seed)
    {
        var w = Scenarios.BossArena(seed);
        var sq = Scenarios.AddSquad(w, w.ArenaCenter + new Vec2(0f, -30f), 3, CommandType.DefensiveFormation, 2);
        Scenarios.Build(w, sq, 7, PathId.Juggernaut, PathId.Lifebinder, PathId.Reaver, PathId.Blight, PathId.Artificer);
        var rec = new Recorder(w);
        rec.Say("cmd", "Commander: into Breach Hold. Spread Out against charges, Focus Fire the menders, Stack for fire waves, Charge when it staggers");
        w.Issue(new PlayerOrder { Type = OrderType.Move, Pos = w.ArenaCenter + new Vec2(0f, -12f), Squads = { sq.Id } });
        CommandType last = CommandType.DefensiveFormation;
        for (int t = 0; t < 20 * 420 && !w.Victory && !sq.Wiped; t++)
        {
            if (t % 10 == 0 && w.Boss.Active)
            {
                var boss = w.Boss;
                CommandType want = CommandType.DefensiveFormation;
                if (boss.Phase == 1) want = boss.VentsExposed || boss.Staggered ? CommandType.Charge : CommandType.SpreadOut;
                else if (boss.Phase == 2) want = boss.MendersAlive > 0 ? CommandType.FocusFire : CommandType.DefensiveFormation;
                else if (boss.Phase == 3) want = boss.BlastPending || boss.NextBlastIn < 2.5f ? CommandType.Stack : CommandType.Charge;
                if (want != last)
                {
                    w.Issue(new PlayerOrder { Type = OrderType.SetCommand, Command = want, Squads = { sq.Id } });
                    rec.Say("cmd", "Commander: " + CommandInfo.Get(want).Name);
                    last = want;
                }
                if (boss.Phase == 2 && t % 40 == 0)
                {
                    var mender = boss.Group.Members.FirstOrDefault(m => m.Kind == UnitKind.ScrapMender && m.IsActive);
                    if (mender != null && sq.FocusTargetId != mender.Id) w.Issue(new PlayerOrder { Type = OrderType.Attack, TargetId = mender.Id, Squads = { sq.Id } });
                }
            }
            w.Step();
            rec.Step();
            if (t % 4 == 0) rec.Frame(sq);
        }
        rec.Frame(sq);
        var hoard = Spoils.Near(w, sq).FirstOrDefault(r => r.Kind == UnitKind.Rustmaw);
        var scene = Scene("raid", "Rustmaw raid",
            "A level 7 kin-band in ferrite gear (Juggernaut with Titan Form, Lifebinder, Reaver, Blight, Artificer) takes on Rustmaw's three phases with a commander reading the fight.",
            rec, w.ArenaCenter.X - 26f, w.ArenaCenter.Z - 34f, w.ArenaCenter.X + 26f, w.ArenaCenter.Z + 26f,
            new[] { w.ArenaCenter.X, w.ArenaCenter.Z, w.ArenaRadius }, sq);
        if (hoard != null) scene["hoard"] = new { item = string.Join(", ", hoard.Items.Select(i => i.Name)), desc = string.Join("; ", hoard.Items.Select(Items.Describe)), essence = hoard.Essence, scrap = string.Join(", ", hoard.Scrap.Select(l => $"{l.Amount} {Stockpile.Name(l.Kind).ToLowerInvariant()}")) };
        Console.WriteLine($"raid seed {seed}: {(w.Victory ? "victory" : "no victory")} at {w.Time:0}s  frames {rec.Frames.Count}");
        return scene;
    }

    // ------------------------------------------------------------------------------------------

    static object Campaign_(int seed)
    {
        var samples = new List<object>();
        var events = new List<object>();
        int reports = 0, minLevel = 1;
        int[] spoils = new int[3];
        Campaign.OnLog = (w, s) =>
        {
            float t = MathF.Round(w.Time);
            if (s.StartsWith("MILESTONE ")) events.Add(new { t, k = "milestone", s = s.Substring(10) });
            else if (s.StartsWith("buy ")) events.Add(new { t, k = "craft", s = "Bought " + s.Substring(4) });
            else if (s.StartsWith("RAID")) events.Add(new { t, k = "raid", s = "Raid: the kin-band heads into Breach Hold" });
            else if (s.Contains("close wounds")) events.Add(new { t, k = "home", s = "Heads home to close wounds" });
            else if (s.StartsWith("raid failed")) events.Add(new { t, k = "bad", s = "Raid failed; regroup at home" });
        };
        Campaign.OnStep = (w, raiding) =>
        {
            var sq = w.Squads[0];
            foreach (var e in w.Events)
            {
                if (e.Type == SimEventType.SpoilsTaken) spoils[(int)e.Value]++;
                else if (e.Type == SimEventType.AbilityUnlocked)
                {
                    var u = w.FindUnitAny(e.A);
                    events.Add(new { t = MathF.Round(w.Time), k = "train", s = $"{u?.Name} ({u?.Def.Name}) learned {AbilityDefs.Get(e.Ability).Name}" });
                }
            }
            int ml = sq.Members.Min(m => m.Level);
            if (ml > minLevel)
            {
                minLevel = ml;
                events.Add(new { t = MathF.Round(w.Time), k = "level", s = $"Whole kin-band at level {ml}" });
            }
            while (reports < w.Reports.Count)
            {
                var r = w.Reports[reports++];
                events.Add(new { t = MathF.Round(r.Time), k = r.Result == "Victory" ? "fight" : "bad", s = $"{r.Result} vs {r.Enemies} ({r.Duration:0}s)" });
            }
            if (w.Tick % 200 == 0)
            {
                var b = w.Base;
                samples.Add(new
                {
                    t = MathF.Round(w.Time),
                    lvl = R1((float)sq.Members.Average(m => m.Level)),
                    ess = MathF.Round(b.Essence),
                    carried = MathF.Round(sq.Essence),
                    gear = R2((float)sq.Members.Average(m => m.Gear.Where(g => g != null && g.Slot != GearSlot.Tool).Average(g => g.Tier))),
                    affix = sq.Members.Sum(m => m.Gear.Count(g => g != null && g.Path != PathId.None && g.Path == m.Spec)),
                    wound = R2(sq.Members.Where(m => m.Life != LifeState.Dead).Select(m => m.Wound).DefaultIfEmpty(0f).Max()),
                    trained = sq.Members.Sum(m => m.Trained.Count),
                    home = sq.Garrisoned || w.InBase(sq.Centroid) ? 1 : 0,
                    raid = raiding ? 1 : 0,
                    pack = sq.Pack.Count,
                    loot = spoils[0], scrap = spoils[1], absorb = spoils[2],
                });
            }
        };
        var sw = new System.IO.StringWriter();
        var old = Console.Out;
        Console.SetOut(sw);
        Campaign.Run(seed, 90, false);
        Console.SetOut(old);
        Campaign.OnLog = null;
        Campaign.OnStep = null;
        var summary = sw.ToString().Split('\n').Where(l => l.Contains("build:") || l.StartsWith("Seed") || l.Contains("spoils:")).Select(l => l.Trim()).ToArray();
        Console.WriteLine($"campaign seed {seed}: {summary.FirstOrDefault()}");
        return new { seed, samples, events, summary };
    }

    /// <summary>Finds seeds worth showing: fights with downs, shields, finishers, clashes and crashes.</summary>
    public static void Scan()
    {
        string Count(List<object> evs)
        {
            var kinds = evs.Select(e => (string)e.GetType().GetProperty("k").GetValue(e)).GroupBy(k => k).Select(g => $"{g.Key}={g.Count()}");
            return string.Join(" ", kinds);
        }
        for (int s = 1; s <= 16; s++)
        {
            var sc = Camp(s);
            Console.WriteLine($"  camp {s}: {((List<object>)sc["frames"]).Count / 10f:0}s  {Count((List<object>)sc["events"])}");
        }
        for (int s = 500; s <= 516; s++)
        {
            var sc = Raid(s);
            var evs = (List<object>)sc["events"];
            var texts = evs.Select(e => (string)e.GetType().GetProperty("s").GetValue(e)).ToList();
            Console.WriteLine($"  raid {s}: {((List<object>)sc["frames"]).Count / 5f:0}s  clash {texts.Count(x => x.Contains("charge dead"))} crash {texts.Count(x => x.Contains("crashes"))} down {texts.Count(x => x.EndsWith("is down!"))} titan {texts.Count(x => x.Contains("Titan"))} shelter {texts.Count(x => x.Contains("shelters"))}");
        }
    }

    public static void Run(string path, int campSeed, int raidSeed, int campaignSeed)
    {
        var data = new Dictionary<string, object>
        {
            ["abilities"] = Enum.GetValues(typeof(AbilityId)).Cast<AbilityId>().Select(a => a == AbilityId.None ? "" : AbilityDefs.Get(a).Name).ToArray(),
            ["scenes"] = new[] { Camp(campSeed), Raid(raidSeed) },
            ["campaign"] = Campaign_(campaignSeed),
        };
        var json = System.Text.Json.JsonSerializer.Serialize(data);
        System.IO.File.WriteAllText(path, json);
        Console.WriteLine($"wrote {path} ({json.Length / 1024} KB)");
    }
}
