namespace Kinforge.Sim
{
    /// <summary>
    /// Small hand-built worlds for tests, the balance lab and the in-game proving ground:
    /// flat ground, no camps, no director, so a single fight can be studied in isolation.
    /// </summary>
    public static class Scenarios
    {
        public static World Blank(int seed)
        {
            var w = new World(seed);
            w.GroundNoise = new Noise((uint)seed);
            w.BasePos = new Vec2(12f, 12f);
            w.Base = new PlayerBase { Pos = w.BasePos };
            w.ArenaCenter = new Vec2(-500f, -500f);
            w.ArenaRadius = 1f;
            w.RevealMap = true;
            return w;
        }

        /// <summary>
        /// A kin-band for tests and the lab. Veterans get what Doctrine used to open: the shared third
        /// ability from tier 2, and Titan Form (as a Juggernaut) from tier 3. Gear tier above 1 puts the
        /// whole band in plain gear of that tier.
        /// </summary>
        public static Squad AddSquad(World w, Vec2 at, int doctrineTier, CommandType stance, int gearTier = 1)
        {
            var sq = PlayerUnits.CreateSquad(w, at, doctrineTier);
            sq.Stance = stance;
            sq.PrevStance = stance;
            sq.Anchor = at;
            sq.CombatAnchor = at;
            sq.MarchPoint = at;
            foreach (var m in sq.Members)
            {
                if (doctrineTier >= 2) PlayerUnits.Learn(w, m, ClassDefs.Shared(m.Role), false);
                if (doctrineTier >= 3 && m.Role == Role.Tank) PlayerUnits.Learn(w, m, AbilityId.TitanForm, false);
                if (gearTier > 1) GearUp(w, m, gearTier);
                m.Hp = m.MaxHp;
            }
            return sq;
        }

        /// <summary>Puts a unit in plain gear of one tier (its tool, if any, too).</summary>
        public static void GearUp(World w, Unit m, int tier)
        {
            foreach (var s in Items.Slots)
            {
                if (s == GearSlot.Tool)
                {
                    if (m.Tool != ToolKind.None) PlayerUnits.Equip(m, Items.Make(w, s, tier, m.Role, PathId.None, m.Tool));
                    continue;
                }
                PlayerUnits.Equip(m, Items.Make(w, s, tier, m.Role));
            }
        }

        /// <summary>
        /// A built kin-band for the balance lab: each Vhorn at <paramref name="level"/> with the paths
        /// given (default paths where none), trained as far as that level allows.
        /// </summary>
        public static void Build(World w, Squad sq, int level, params PathId[] paths)
        {
            foreach (var m in sq.Members)
            {
                PlayerUnits.SetLevel(m, level);
                PathId p = PlayerUnits.DefaultPath(m.Role);
                foreach (var q in paths)
                {
                    if (ClassDefs.Path(q)?.Role == m.Role) p = q;
                }
                int ranks = level >= Balance.Rank2Level ? 2 : level >= Balance.Rank1Level ? 1 : 0;
                if (level >= Balance.SharedLevel) PlayerUnits.TrainPath(w, m, p, ranks);
                m.Hp = m.MaxHp;
                m.Mana = m.MaxMana;
                m.Stamina = m.MaxStamina;
            }
        }

        public static EnemyGroup AddPack(World w, Vec2 home, params UnitKind[] kinds) => AddPack(w, home, 1, kinds);

        public static EnemyGroup AddPack(World w, Vec2 home, int tier, params UnitKind[] kinds)
        {
            var g = Spawner.CreateGroup(w, "Test pack", home, tier, true);
            g.Spec.AddRange(kinds);
            g.LeashRadius = 60f;
            Spawner.Populate(w, g);
            return g;
        }

        /// <summary>A flat arena with Rustmaw in the middle and the hatch already open.</summary>
        public static World BossArena(int seed)
        {
            var w = Blank(seed);
            w.ArenaCenter = new Vec2(60f, 60f);
            w.ArenaRadius = 22f;
            var g = Spawner.CreateGroup(w, "Breach Hold", w.ArenaCenter, 4, false);
            g.IsBossGroup = true;
            var body = Spawner.SpawnEnemy(w, UnitKind.Rustmaw, w.ArenaCenter, g);
            w.Boss = new RustmawBoss { Body = body, Group = g, Center = w.ArenaCenter, ArenaRadius = w.ArenaRadius, GateOpen = true };
            return w;
        }
    }
}
