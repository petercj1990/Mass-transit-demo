using System;
using System.Collections.Generic;

namespace Kinforge.Sim
{
    public static class PlayerUnits
    {
        private static readonly string[] VhornNames =
        {
            "Ghar", "Kesh", "Vorna", "Tusk", "Brakka", "Orsk", "Ulra", "Drogh", "Marr", "Skarn", "Hesk", "Vhal", "Rokka",
            "Zhor", "Narga", "Thrask", "Ivra", "Gorm", "Yska", "Bront", "Khel", "Asha", "Durn", "Vekka", "Morg", "Ruun",
            "Tova", "Grisk", "Ondra", "Halk", "Sorra", "Brem", "Ketta", "Wulgar", "Isk", "Rhona", "Dask", "Ugra",
        };

        public static readonly string[] SquadNames = { "Ember Kin", "Iron Tusk", "Ash Horn", "Rust Oath", "Cinder Band", "Stone Vow" };

        public static Squad CreateSquad(World w, Vec2 at, int doctrineTier = 0)
        {
            int index = w.Squads.Count;
            var sq = new Squad
            {
                Id = w.NextId(),
                Name = SquadNames[index % SquadNames.Length],
                ColorIndex = index,
                Anchor = at,
                CombatAnchor = at,
                MarchPoint = at,
                RallyPoint = w.BasePos,
                Forward = (at - w.BasePos).LengthSq > 1f ? (at - w.BasePos).Normalized : Vec2.Forward,
            };
            sq.MarchHeading = sq.Forward;
            for (int i = 0; i < UnitDefs.SquadRoles.Length; i++)
            {
                Vec2 offset = FormationOffset(UnitDefs.SquadRoles[i], sq.Forward, 1f);
                var u = CreateUnit(w, UnitDefs.SquadRoles[i], sq, w.Nav.NearestWalkable(at + offset));
                if (doctrineTier > 0) u.Doctrine.SeedTier(doctrineTier);
            }
            w.Squads.Add(sq);
            return sq;
        }

        public static Unit CreateUnit(World w, UnitKind kind, Squad sq, Vec2 pos)
        {
            var def = UnitDefs.Get(kind);
            var u = new Unit
            {
                Def = def,
                Faction = Faction.Player,
                Pos = pos,
                Radius = def.Radius,
                Name = PickName(w),
                Squad = sq,
                Facing = sq != null ? sq.Forward.ToAngle() : 0f,
                Doctrine = new Doctrine(),
                Instinct = new Instinct(def.Role),
                Carry = new Stockpile(),
                ThinkPhase = w.Rng.Range(0, Balance.ThinkInterval),
                SpawnedAt = w.Time,
            };
            Items.StarterKit(w, u);
            RebuildAbilities(u);
            u.Hp = u.MaxHp;
            u.Mana = u.MaxMana;
            u.Stamina = u.MaxStamina;
            w.Register(u);
            sq?.Members.Add(u);
            return u;
        }

        private static string PickName(World w)
        {
            var used = new HashSet<string>();
            foreach (var u in w.Units)
            {
                if (u.IsPlayer && u.Name != null) used.Add(u.Name);
            }
            for (int tries = 0; tries < 40; tries++)
            {
                string n = VhornNames[w.Rng.Range(0, VhornNames.Length)];
                if (!used.Contains(n)) return n;
            }
            return VhornNames[w.Rng.Range(0, VhornNames.Length)] + " " + (char)('A' + w.Rng.Range(0, 26));
        }

        // ---------------------------------------------------------------------------------------
        // Abilities: class kit + trained at the War Hall + the tool's
        // ---------------------------------------------------------------------------------------

        /// <summary>Rebuilds a Vhorn's ability list after training or a tool change, keeping cooldowns.</summary>
        public static void RebuildAbilities(Unit u)
        {
            var old = u.Abilities;
            var ids = new List<AbilityId>(8);
            foreach (var k in u.Def.Kit) ids.Add(k);
            foreach (var t in u.Trained)
            {
                if (!ids.Contains(t)) ids.Add(t);
            }
            var tool = ClassDefs.ToolAbility(u.Tool);
            if (tool != AbilityId.None && !ids.Contains(tool)) ids.Add(tool);
            var slots = new AbilitySlot[ids.Count];
            for (int i = 0; i < ids.Count; i++)
            {
                AbilitySlot keep = null;
                if (old != null)
                {
                    foreach (var s in old)
                    {
                        if (s.Def.Id == ids[i]) keep = s;
                    }
                }
                slots[i] = keep ?? new AbilitySlot { Def = AbilityDefs.Get(ids[i]), Unlocked = true };
            }
            u.Abilities = slots;
        }

        /// <summary>
        /// Teaches an ability (the War Hall calls this when training finishes). A first path ability
        /// commits the unit to that path.
        /// </summary>
        public static void Learn(World w, Unit u, AbilityId id, bool announce = true)
        {
            if (u.Trained.Contains(id)) return;
            var path = ClassDefs.PathOf(id);
            if (path != PathId.None && u.Spec == PathId.None)
            {
                float hp = u.HpFraction;
                u.Spec = path;
                if (u.TitanT <= 0f) u.Radius = u.BodyRadius;
                if (u.Life == LifeState.Active) u.Hp = u.MaxHp * hp;
            }
            u.Trained.Add(id);
            RebuildAbilities(u);
            u.Squad?.RefreshBonds();
            if (!announce) return;
            if (id == AbilityId.TitanForm && !w.TitanEnabled) return; // switched off: learn it silently
            w.Emit(SimEventType.AbilityUnlocked, u.Id, 0, u.Pos, 0f, DamageType.Kinetic, id);
        }

        /// <summary>Forgets a unit's path and both its path abilities, so it can pick the other path.</summary>
        public static void ForgetPath(World w, Unit u)
        {
            if (u.Spec == PathId.None) return;
            var p = ClassDefs.Path(u.Spec);
            Titan.EndInstant(w, u, Titan.FadeLeftFight);
            float hp = u.HpFraction;
            u.Trained.Remove(p.Rank1);
            u.Trained.Remove(p.Rank2);
            u.Spec = PathId.None;
            u.Radius = u.BodyRadius;
            u.Combo = 0;
            if (u.Life == LifeState.Active) u.Hp = u.MaxHp * hp;
            RebuildAbilities(u);
            u.Squad?.RefreshBonds();
        }

        /// <summary>Puts an item on and returns what it replaced (health, mana and stamina keep their fractions).</summary>
        public static Item Equip(Unit u, Item it)
        {
            int slot = (int)it.Slot;
            var old = u.Gear[slot];
            float hp = u.HpFraction;
            u.Gear[slot] = it;
            if (u.Life == LifeState.Active) u.Hp = Math.Min(u.MaxHp * hp, u.HealCap);
            if (it.Slot == GearSlot.Tool || old?.Slot == GearSlot.Tool) RebuildAbilities(u);
            return old;
        }

        public static Item Unequip(Unit u, GearSlot slot)
        {
            var old = u.Gear[(int)slot];
            if (old == null) return null;
            float hp = u.HpFraction;
            u.Gear[(int)slot] = null;
            if (u.Life == LifeState.Active) u.Hp = Math.Min(u.MaxHp * hp, u.HealCap);
            if (slot == GearSlot.Tool) RebuildAbilities(u);
            return old;
        }

        // ---------------------------------------------------------------------------------------
        // Levels (earned in the field)
        // ---------------------------------------------------------------------------------------

        public static int LevelForXp(float xp)
        {
            var t = Balance.LevelXp;
            for (int i = t.Length - 1; i >= 1; i--)
            {
                if (xp >= t[i]) return i + 1;
            }
            return 1;
        }

        /// <summary>
        /// Adds XP and returns how many levels the unit gained. Health keeps its fraction; each level gained also
        /// closes some wounds and gives back some mana and stamina.
        /// </summary>
        public static int AddXp(World w, Unit u, float xp)
        {
            if (xp <= 0f) return 0;
            int before = u.Level;
            u.Xp += xp;
            int after = Math.Min(Balance.MaxLevel, LevelForXp(u.Xp));
            if (after <= before) return 0;
            SetLevel(u, after);
            if (u.Life != LifeState.Dead)
            {
                for (int i = before; i < after; i++)
                {
                    u.Wound *= 1f - Balance.LevelUpWoundHeal;
                    u.Mana = Math.Min(u.MaxMana, u.Mana + u.MaxMana * Balance.LevelUpRestore);
                    u.Stamina = Math.Min(u.MaxStamina, u.Stamina + u.MaxStamina * Balance.LevelUpRestore);
                }
            }
            w.Emit(SimEventType.LevelUp, u.Id, 0, u.Pos, after);
            return after - before;
        }

        public static void SetLevel(Unit u, int level)
        {
            float hp = u.HpFraction, mana = u.ManaFraction, stamina = u.StaminaFraction;
            u.Level = Math.Max(1, Math.Min(Balance.MaxLevel, level));
            if (u.Xp < Balance.LevelXp[u.Level - 1]) u.Xp = Balance.LevelXp[u.Level - 1];
            if (u.Life == LifeState.Active) u.Hp = Math.Min(u.MaxHp * hp, u.HealCap);
            u.Mana = u.MaxMana * mana;
            u.Stamina = u.MaxStamina * stamina;
        }

        /// <summary>The path a Vhorn follows by default (playtest drill and lab squads).</summary>
        public static PathId DefaultPath(Role r)
        {
            switch (r)
            {
                case Role.Tank: return PathId.Juggernaut;
                case Role.Healer: return PathId.Lifebinder;
                case Role.Melee: return PathId.Reaver;
                case Role.Siege: return PathId.Barrage;
                case Role.Warwright: return PathId.Sapper;
            }
            return PathId.None;
        }

        /// <summary>Learns the shared ability and the first <paramref name="ranks"/> abilities of a path at once.</summary>
        public static void TrainPath(World w, Unit u, PathId path, int ranks, bool announce = false)
        {
            var shared = ClassDefs.Shared(u.Role);
            if (shared != AbilityId.None) Learn(w, u, shared, announce);
            var p = ClassDefs.Path(path);
            if (p == null || p.Role != u.Role || ranks <= 0) return;
            if (u.Spec != PathId.None && u.Spec != path) ForgetPath(w, u);
            Learn(w, u, p.Rank1, announce);
            if (ranks >= 2) Learn(w, u, p.Rank2, announce);
        }

        /// <summary>
        /// Playtest drill (F7): Doctrine tier <paramref name="tier"/> in every command, level 6, and each
        /// Vhorn's default path fully trained (the Shieldbearer becomes a Juggernaut with Titan Form).
        /// </summary>
        public static void DebugDrill(World w, Squad sq, int tier)
        {
            foreach (var m in sq.Members)
            {
                if (m.Doctrine == null) continue;
                m.Doctrine.SeedTier(tier);
                if (m.Level < Balance.Rank2Level) SetLevel(m, Balance.Rank2Level);
                TrainPath(w, m, m.Spec != PathId.None ? m.Spec : DefaultPath(m.Role), 2, true);
            }
            w.Alert($"{sq.Name} drilled: Doctrine tier {tier}, level {Balance.Rank2Level}, default paths trained (playtest key F7).", sq.Centroid, 1);
        }

        /// <summary>Marching / idle formation: tank leads, healer and Siegewright behind.</summary>
        public static Vec2 FormationOffset(UnitKind kind, Vec2 forward, float spacing)
        {
            Vec2 f = forward.LengthSq > 0.001f ? forward.Normalized : Vec2.Forward;
            Vec2 r = f.Right;
            switch (kind)
            {
                case UnitKind.Shieldbearer: return f * (2f * spacing);
                case UnitKind.Bruiser: return (f * 0.9f + r * 1.7f) * spacing;
                case UnitKind.Warwright: return (f * 0.9f - r * 1.7f) * spacing;
                case UnitKind.Siegewright: return (-f * 1.5f + r * 1.3f) * spacing;
                case UnitKind.Mender: return (-f * 1.7f - r * 1.2f) * spacing;
            }
            return Vec2.Zero;
        }

        public static int RoleIndex(Role r)
        {
            switch (r)
            {
                case Role.Tank: return 0;
                case Role.Healer: return 1;
                case Role.Melee: return 2;
                case Role.Siege: return 3;
                case Role.Warwright: return 4;
            }
            return 0;
        }
    }
}
