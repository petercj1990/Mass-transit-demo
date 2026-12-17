using System.Collections.Generic;

namespace Kinforge.Sim
{
    /// <summary>One of a class's two specialisations: two abilities trained at the War Hall and a passive.</summary>
    public sealed class PathDef
    {
        public PathId Id;
        public Role Role;
        public string Name;
        /// <summary>One line on what the path is about.</summary>
        public string Focus;
        /// <summary>The passive every unit on the path gets; gear with this path's affix adds to it.</summary>
        public string Passive;
        /// <summary>What a gear affix of this path boosts, for item text ("+18% shield strength").</summary>
        public string AffixText;
        public float BasePower;
        public AbilityId Rank1;
        public AbilityId Rank2;
    }

    /// <summary>A pair of paths whose strengths feed each other, giving the whole kin-band a bonus.</summary>
    public sealed class BondDef
    {
        public int Bit;
        public string Name;
        public PathId A;
        public PathId B;
        public string Text;
    }

    /// <summary>A training option at the War Hall for one unit.</summary>
    public struct TrainOption
    {
        public AbilityId Ability;
        public PathId Path;   // None for the shared ability
        public int Rank;      // 0 shared, 1 and 2 path ranks
        public int Level;
        public int Essence;
        public float Seconds;
        public int HallLevel;
    }

    /// <summary>
    /// Class progression: the abilities every Vhorn starts with, the shared third ability, the two
    /// paths per class, the abilities tools grant, and the bonds between paths.
    /// </summary>
    public static class ClassDefs
    {
        private static readonly Dictionary<PathId, PathDef> PathById = new Dictionary<PathId, PathDef>();
        private static readonly Dictionary<Role, PathDef[]> PathsByRole = new Dictionary<Role, PathDef[]>();
        public static readonly List<BondDef> Bonds = new List<BondDef>();

        public static PathDef Path(PathId id) => PathById.TryGetValue(id, out var p) ? p : null;

        public static PathDef[] Paths(Role r) => PathsByRole.TryGetValue(r, out var p) ? p : new PathDef[0];

        /// <summary>The third ability each class learns at level 2 (what Doctrine tier 2 used to open).</summary>
        public static AbilityId Shared(Role r)
        {
            switch (r)
            {
                case Role.Tank: return AbilityId.ShockwaveSlam;
                case Role.Healer: return AbilityId.RegenField;
                case Role.Melee: return AbilityId.CorrodeEdge;
                case Role.Siege: return AbilityId.MortarPit;
                case Role.Warwright: return AbilityId.SnareCage;
            }
            return AbilityId.None;
        }

        public static AbilityId ToolAbility(ToolKind k)
        {
            switch (k)
            {
                case ToolKind.Hammer: return AbilityId.BoltTurret;
                case ToolKind.Shovel: return AbilityId.RaiseRampart;
                case ToolKind.FieldKit: return AbilityId.FieldDressing;
            }
            return AbilityId.None;
        }

        public static string ToolName(ToolKind k)
        {
            switch (k)
            {
                case ToolKind.Hammer: return "Hammer";
                case ToolKind.Shovel: return "Shovel";
                case ToolKind.FieldKit: return "Field Kit";
            }
            return "";
        }

        public static string ToolBlurb(ToolKind k)
        {
            switch (k)
            {
                case ToolKind.Hammer: return "builds Bolt Turrets";
                case ToolKind.Shovel: return "raises ramparts";
                case ToolKind.FieldKit: return "gets downed kin back up";
            }
            return "";
        }

        /// <summary>Path of a path ability, or None.</summary>
        public static PathId PathOf(AbilityId id)
        {
            foreach (var p in PathById.Values)
            {
                if (p.Rank1 == id || p.Rank2 == id) return p.Id;
            }
            return PathId.None;
        }

        /// <summary>Everything this unit could train at the War Hall right now or later, in order.</summary>
        public static List<TrainOption> Options(Unit u)
        {
            var list = new List<TrainOption>();
            var shared = Shared(u.Role);
            if (shared != AbilityId.None && !u.Knows(shared))
                list.Add(Option(shared, PathId.None, 0));
            foreach (var p in Paths(u.Role))
            {
                if (u.Spec != PathId.None && u.Spec != p.Id) continue;
                if (!u.Knows(p.Rank1)) list.Add(Option(p.Rank1, p.Id, 1));
                else if (!u.Knows(p.Rank2)) list.Add(Option(p.Rank2, p.Id, 2));
            }
            return list;
        }

        public static TrainOption Option(AbilityId id, PathId path, int rank)
        {
            switch (rank)
            {
                case 0: return new TrainOption { Ability = id, Path = path, Rank = 0, Level = Balance.SharedLevel, Essence = Balance.SharedEssence, Seconds = Balance.SharedTrainSeconds, HallLevel = 1 };
                case 1: return new TrainOption { Ability = id, Path = path, Rank = 1, Level = Balance.Rank1Level, Essence = Balance.Rank1Essence, Seconds = Balance.Rank1TrainSeconds, HallLevel = 1 };
                default: return new TrainOption { Ability = id, Path = path, Rank = 2, Level = Balance.Rank2Level, Essence = Balance.Rank2Essence, Seconds = Balance.Rank2TrainSeconds, HallLevel = 2 };
            }
        }

        /// <summary>The training option for one ability, if this unit's class has it.</summary>
        public static bool TryOption(Role role, AbilityId id, out TrainOption o)
        {
            o = default;
            if (Shared(role) == id)
            {
                o = Option(id, PathId.None, 0);
                return true;
            }
            foreach (var p in Paths(role))
            {
                if (p.Rank1 == id) { o = Option(id, p.Id, 1); return true; }
                if (p.Rank2 == id) { o = Option(id, p.Id, 2); return true; }
            }
            return false;
        }

        /// <summary>Bit mask of the bonds a kin-band's paths make.</summary>
        public static int BondMask(Squad sq)
        {
            int mask = 0;
            foreach (var b in Bonds)
            {
                bool a = false, c = false;
                foreach (var m in sq.Members)
                {
                    if (m.Spec == b.A) a = true;
                    if (m.Spec == b.B) c = true;
                }
                if (a && c) mask |= 1 << b.Bit;
            }
            return mask;
        }

        public const int AnvilBit = 0, ShieldwallBit = 1, OpenWoundsBit = 2, KillingFieldBit = 3, MendedSteelBit = 4, SiegeLineBit = 5;

        static ClassDefs()
        {
            AddPath(new PathDef
            {
                Id = PathId.Bulwark, Role = Role.Tank, Name = "Bulwark", Focus = "shields and crowd-keeping: soaks hits for the kin and holds packs of small enemies",
                AffixText = "shield strength",
                Rank1 = AbilityId.BulwarkBarrier, Rank2 = AbilityId.AegisLink,
            });
            AddPath(new PathDef
            {
                Id = PathId.Juggernaut, Role = Role.Tank, Name = "Juggernaut", Focus = "an immovable wall: big, heavy, hard to control, and grows into a Titan",
                AffixText = "health",
                Rank1 = AbilityId.IronHide, Rank2 = AbilityId.TitanForm,
            });
            AddPath(new PathDef
            {
                Id = PathId.Lifebinder, Role = Role.Healer, Name = "Lifebinder", Focus = "big direct heals when someone is about to drop",
                AffixText = "direct healing",
                Rank1 = AbilityId.Surge, Rank2 = AbilityId.SanctuaryPulse,
            });
            AddPath(new PathDef
            {
                Id = PathId.Warden, Role = Role.Healer, Name = "Warden", Focus = "wards and heals over time: damage (and wounds) that never land",
                AffixText = "wards and heals over time",
                Rank1 = AbilityId.Ward, Rank2 = AbilityId.Renewal,
            });
            AddPath(new PathDef
            {
                Id = PathId.Reaver, Role = Role.Melee, Name = "Reaver", Focus = "builds combo points with every hit, then spends them in one burst",
                AffixText = "finisher damage",
                Rank1 = AbilityId.Eviscerate, Rank2 = AbilityId.BladeFlurry,
            });
            AddPath(new PathDef
            {
                Id = PathId.Breaker, Role = Role.Melee, Name = "Breaker", Focus = "stuns, roots and slows: keeps enemies where the kin want them",
                AffixText = "crowd-control duration",
                Rank1 = AbilityId.SkullCrack, Rank2 = AbilityId.HamstringSweep,
            });
            AddPath(new PathDef
            {
                Id = PathId.Blight, Role = Role.Siege, Name = "Blight", Focus = "acid and fire that keep eating long after the shot",
                AffixText = "damage over time",
                Rank1 = AbilityId.CorrosiveRound, Rank2 = AbilityId.Contagion,
            });
            AddPath(new PathDef
            {
                Id = PathId.Barrage, Role = Role.Siege, Name = "Barrage", Focus = "cones and blasts that hit whole packs",
                AffixText = "area damage",
                Rank1 = AbilityId.ScatterShot, Rank2 = AbilityId.FragGrenade,
            });
            AddPath(new PathDef
            {
                Id = PathId.Sapper, Role = Role.Warwright, Name = "Sapper", Focus = "traps and earthworks: roots packs and walls off the field",
                AffixText = "earthworks",
                Rank1 = AbilityId.TremorCharge, Rank2 = AbilityId.EarthenBastion,
            });
            AddPath(new PathDef
            {
                Id = PathId.Artificer, Role = Role.Warwright, Name = "Artificer", Focus = "constructs: turrets, mortars and pylons that fight beside the kin",
                AffixText = "constructs",
                Rank1 = AbilityId.Overcharge, Rank2 = AbilityId.ArcPylon,
            });

            Bonds.Add(new BondDef { Bit = AnvilBit, Name = "Anvil and Hammer", A = PathId.Juggernaut, B = PathId.Breaker, });
            Bonds.Add(new BondDef { Bit = ShieldwallBit, Name = "Shieldwall", A = PathId.Bulwark, B = PathId.Warden, });
            Bonds.Add(new BondDef { Bit = OpenWoundsBit, Name = "Open Wounds", A = PathId.Reaver, B = PathId.Blight, });
            Bonds.Add(new BondDef { Bit = KillingFieldBit, Name = "Killing Field", A = PathId.Barrage, B = PathId.Sapper, });
            Bonds.Add(new BondDef { Bit = MendedSteelBit, Name = "Mended Steel", A = PathId.Lifebinder, B = PathId.Juggernaut, });
            Bonds.Add(new BondDef { Bit = SiegeLineBit, Name = "Siege Line", A = PathId.Artificer, B = PathId.Barrage, });
            Refresh();
        }

        /// <summary>Re-reads path passives and bond strengths from Balance (they are balance-lab knobs).</summary>
        public static void Refresh()
        {
            string Pct(float v) => (v * 100f).ToString("0", System.Globalization.CultureInfo.InvariantCulture) + "%";
            void P(PathId id, float power, string passive) { PathById[id].BasePower = power; PathById[id].Passive = passive; }
            P(PathId.Bulwark, Balance.BulwarkShield, $"shields it casts are {Pct(Balance.BulwarkShield)} stronger; Taunt Roar reaches small enemies {Balance.BulwarkTauntReach:0.#} m further " +
                $"and holds them {Pct(Balance.BulwarkTauntHold)} longer; a weak aura hits small enemies within {Balance.BulwarkAuraRadius:0.#} m ({Balance.BulwarkAuraDps:0} per second)");
            P(PathId.Juggernaut, Balance.JuggernautHealth, $"+{Pct(Balance.JuggernautHealth)} health and +{Balance.JuggernautArmor:0} armour; {Pct(Balance.JuggernautSize - 1f)} bigger and " +
                $"{Balance.JuggernautMass:0.#}x heavier (hard to knock around); stuns, roots and slows on it {Pct(Balance.JuggernautSteadfast)} shorter; " +
                $"hits from large enemies (Rockbacks, Rustmaw) {Pct(Balance.JuggernautBrace)} weaker");
            P(PathId.Lifebinder, Balance.LifebinderHeal, $"direct heals {Pct(Balance.LifebinderHeal)} stronger");
            P(PathId.Warden, Balance.WardenWard, $"wards, heals over time and Regen Field {Pct(Balance.WardenWard)} stronger");
            P(PathId.Reaver, Balance.ReaverFinisher, $"gains combo points; finishers {Pct(Balance.ReaverFinisher)} stronger");
            P(PathId.Breaker, Balance.BreakerControl, $"stuns, roots and slows last {Pct(Balance.BreakerControl)} longer");
            P(PathId.Blight, Balance.BlightDot, $"damage over time {Pct(Balance.BlightDot)} stronger");
            P(PathId.Barrage, Balance.BarrageArea, $"area abilities {Pct(Balance.BarrageArea)} stronger");
            P(PathId.Sapper, Balance.SapperWorks, $"ramparts and spike fields {Pct(Balance.SapperWorks)} tougher and longer-lasting");
            P(PathId.Artificer, Balance.ArtificerWorks, $"turrets, mortars and pylons {Pct(Balance.ArtificerWorks)} stronger and tougher");
            foreach (var b in Bonds)
            {
                switch (b.Bit)
                {
                    case AnvilBit: b.Text = $"+{Pct(Balance.BondAnvil)} damage to stunned or rooted enemies"; break;
                    case ShieldwallBit: b.Text = $"all shields and wards {Pct(Balance.BondShieldwall)} stronger"; break;
                    case OpenWoundsBit: b.Text = $"+{Pct(Balance.BondOpenWounds)} damage to enemies that are bleeding, burning or corroding"; break;
                    case KillingFieldBit: b.Text = $"area damage +{Pct(Balance.BondKillingField)} against slowed or rooted enemies"; break;
                    case MendedSteelBit: b.Text = $"healing on the Shieldbearer +{Pct(Balance.BondMendedSteel)}"; break;
                    case SiegeLineBit: b.Text = $"turrets, mortars and pylons deal +{Pct(Balance.BondSiegeLine)} damage"; break;
                }
            }
        }

        private static void AddPath(PathDef p)
        {
            PathById[p.Id] = p;
            PathsByRole.TryGetValue(p.Role, out var arr);
            var list = new List<PathDef>(arr ?? new PathDef[0]) { p };
            PathsByRole[p.Role] = list.ToArray();
        }
    }
}
