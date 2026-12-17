using System;
using System.Collections.Generic;

namespace Kinforge.Sim
{
    /// <summary>
    /// The roguelike half of the loop. Each mob the kin-band defeats leaves its spoils, rolled out of sight
    /// and revealed only when its last member falls; the commander then makes one choice for the whole mob:
    /// loot its gear, scrap it for materials or take its essence. The longer the kin-band stays out, the
    /// better the spoils quietly get. Everything taken rides in the pack until the kin-band gets home.
    /// </summary>
    public static class Spoils
    {
        /// <summary>Loot tier of a kill: camp tier, boss adds count as tier 2, Rustmaw as 4.</summary>
        public static int TierOf(Unit enemy)
        {
            if (enemy.Kind == UnitKind.Rustmaw) return 4;
            var g = enemy.Group;
            if (g == null) return 1;
            if (g.IsBossGroup) return 2;
            return Math.Max(1, Math.Min(3, g.Tier));
        }

        public static float TierMul(int tier) => 1f + Balance.TierYield * (Math.Min(tier, 4) - 1);

        /// <summary>Field XP a kill is worth to each Vhorn who saw the fight through.</summary>
        public static float KillXp(Unit enemy) => enemy.Def.XpValue * Balance.LevelXpPerKill * TierMul(TierOf(enemy));

        /// <summary>
        /// A kill: its gear, scrap and essence go into its mob's hidden pool. The pool is revealed (and can be
        /// claimed) only when the whole mob is down; a lone enemy with no mob is revealed at once.
        /// </summary>
        public static void AddBody(World w, Unit enemy, Squad squad)
        {
            int tier = TierOf(enemy);
            float mul = TierMul(tier);
            var g = enemy.Group;
            var pool = g?.PendingSpoils;
            if (pool == null)
            {
                pool = new Remains { Kind = enemy.Kind, Tier = tier, Title = g?.Name };
                if (g != null) g.PendingSpoils = pool;
            }
            pool.Bodies++;
            pool.PosSum += enemy.Pos;
            pool.SquadId = squad.Id;
            pool.Tier = Math.Max(pool.Tier, tier);
            if (enemy.Def.XpValue > UnitDefs.Get(pool.Kind).XpValue || enemy.Kind == UnitKind.Rustmaw) pool.Kind = enemy.Kind;
            var item = Items.RollDrop(w, enemy.Kind, tier);
            if (item != null) pool.Items.Add(item);
            var scrap = new LootEntry[enemy.Def.Loot.Length];
            for (int i = 0; i < scrap.Length; i++)
            {
                var l = enemy.Def.Loot[i];
                scrap[i] = new LootEntry(l.Kind, Math.Max(1, (int)MathF.Round(l.Amount * Balance.ScrapYield * mul)));
            }
            pool.Scrap = Merge(pool.Scrap, scrap);
            pool.Essence += Math.Max(1, (int)MathF.Round(enemy.Def.XpValue * Balance.EssencePerXp * mul));

            bool mobDown = g == null || g.AllDead || enemy.Kind == UnitKind.Rustmaw;
            if (mobDown) Reveal(w, g, pool, squad);
        }

        /// <summary>The kin-band's hidden deep-run luck: grows with time away from home, capped.</summary>
        public static float Luck(Squad sq) => sq == null ? 0f : Math.Min(Balance.DeepLuckCap, sq.AwayTime / 60f * Balance.DeepLuckPerMinute);

        /// <summary>The mob is down: apply deep-run luck, keep the best gear, and lay the spoils out to claim.</summary>
        private static Remains Reveal(World w, EnemyGroup g, Remains pool, Squad squad)
        {
            if (g != null) g.PendingSpoils = null;
            var rng = w.Rng;
            float luck = Luck(squad);
            if (luck > 0f)
            {
                pool.Essence = (int)MathF.Round(pool.Essence * (1f + luck));
                if (rng.Float() < luck * Balance.SurgePerLuck)
                {
                    pool.Essence *= 2;
                    pool.Surge = true;
                }
                // Now and then the mob had one more thing on it.
                if (rng.Float() < luck * 0.5f)
                {
                    var extra = Items.RollDrop(w, pool.Kind, pool.Tier, force: true);
                    if (extra != null) pool.Items.Add(extra);
                }
            }
            foreach (var it in pool.Items)
            {
                bool changed = false;
                if (luck > 0f && it.Tier < 3 && rng.Float() < luck)
                {
                    it.Tier++;
                    changed = true;
                }
                if (rng.Float() < Balance.ExceptionalBase + luck * Balance.ExceptionalPerLuck)
                {
                    it.Exceptional = true;
                    changed = true;
                }
                if (changed) Items.Rename(it);
            }
            pool.Items.Sort((a, b) => Rank(b).CompareTo(Rank(a)));
            if (pool.Items.Count > Balance.ItemsPerMob) pool.Items.RemoveRange(Balance.ItemsPerMob, pool.Items.Count - Balance.ItemsPerMob);

            pool.Id = w.NextId();
            pool.Pos = pool.Bodies > 0 ? pool.PosSum * (1f / pool.Bodies) : squad.Centroid;
            pool.CreatedAt = w.Time;
            if (pool.Title == null || pool.Bodies == 1) pool.Title = UnitDefs.Get(pool.Kind).Name;
            w.Remains.Add(pool);
            bool special = pool.HasExceptional;
            w.Emit(SimEventType.SpoilsRevealed, pool.Id, squad.Id, pool.Pos, special ? 1f : 0f);
            if (special) w.Alert($"An exceptional find on the {pool.Name}!", pool.Pos, 1);
            else if (pool.Surge) w.Alert($"The {pool.Name} held a surge of essence!", pool.Pos, 0);
            return pool;
        }

        private static float Rank(Item it) => it.Tier + (it.Exceptional ? 1.5f : 0f) + (it.Path != PathId.None ? 0.3f : 0f);

        private static LootEntry[] Merge(LootEntry[] a, LootEntry[] b)
        {
            var list = new List<LootEntry>(a);
            foreach (var l in b)
            {
                int i = list.FindIndex(x => x.Kind == l.Kind);
                if (i >= 0) list[i] = new LootEntry(l.Kind, list[i].Amount + l.Amount);
                else list.Add(l);
            }
            return list.ToArray();
        }

        /// <summary>A mob that resets (respawns) before it is cleared loses its hidden pool.</summary>
        public static void Forget(EnemyGroup g)
        {
            if (g != null) g.PendingSpoils = null;
        }

        /// <summary>Quietly counts how long each kin-band has been away from home.</summary>
        public static void TrackAway(World w)
        {
            foreach (var sq in w.Squads)
            {
                if (Orders.AtHome(w, sq)) sq.AwayTime = 0f;
                else if (!sq.Wiped) sq.AwayTime += Balance.Dt;
            }
        }

        /// <summary>Remains rot when left behind, or after a few minutes.</summary>
        public static void Update(World w)
        {
            if (w.Remains.Count == 0) return;
            float dt = Balance.Dt;
            foreach (var r in w.Remains)
            {
                if (r.Removed) continue;
                if (w.Time - r.CreatedAt > Balance.SpoilsExpire)
                {
                    r.Removed = true;
                    continue;
                }
                bool near = w.NearestUnit(r.Pos, Faction.Player, Balance.SpoilsAbandon) != null;
                r.AwayTime = near ? 0f : r.AwayTime + dt;
                if (r.AwayTime > Balance.SpoilsLinger) r.Removed = true;
            }
        }

        /// <summary>Remains the kin-band can pick through right now (out of combat, close by), nearest first.</summary>
        public static List<Remains> Near(World w, Squad sq, List<Remains> into = null)
        {
            into ??= new List<Remains>();
            into.Clear();
            if (sq == null || sq.InCombat || sq.Garrisoned || sq.ActiveCount == 0) return into;
            Vec2 c = sq.Centroid;
            foreach (var r in w.Remains)
            {
                if (!r.Removed && Vec2.Distance(r.Pos, c) <= Balance.SpoilsRange) into.Add(r);
            }
            into.Sort((a, b) => Vec2.DistanceSq(a.Pos, c).CompareTo(Vec2.DistanceSq(b.Pos, c)));
            return into;
        }

        /// <summary>Why the kin-band can't take this choice right now, or null.</summary>
        public static string Block(World w, Squad sq, Remains r, SpoilsChoice choice)
        {
            if (sq == null || r == null || r.Removed) return "nothing there";
            if (sq.InCombat) return "still fighting";
            if (sq.ActiveCount == 0) return "nobody standing";
            if (Vec2.Distance(r.Pos, sq.Centroid) > Balance.SpoilsRange + 2f) return "too far away";
            if (choice == SpoilsChoice.Loot)
            {
                if (r.Items.Count == 0) return "it dropped no gear";
                int free = Balance.PackSize - sq.Pack.Count;
                if (free < r.Items.Count) return free <= 0 ? $"the pack is full ({Balance.PackSize} items)" : $"the pack has room for {free} of its {r.Items.Count} pieces";
            }
            return null;
        }

        /// <summary>One choice for the whole mob: all its gear, all its scrap, or all its essence.</summary>
        public static bool Take(World w, Squad sq, Remains r, SpoilsChoice choice)
        {
            string block = Block(w, sq, r, choice);
            if (block != null)
            {
                w.Alert($"Can't {choice.ToString().ToLowerInvariant()} the {r?.Name ?? "spoils"}: {block}.", 1);
                return false;
            }
            switch (choice)
            {
                case SpoilsChoice.Loot:
                    sq.Pack.AddRange(r.Items);
                    break;
                case SpoilsChoice.Scrap:
                {
                    float before = sq.CarryLoad, want = 0f;
                    foreach (var l in r.Scrap) want += l.Amount;
                    Combat.GiveLoot(sq, r.Scrap);
                    if (sq.CarryLoad - before < want - 0.5f) w.Alert($"{sq.Name}'s packs are full: some of the {r.Name}'s scrap is left behind. Haul it home.", 1);
                    break;
                }
                case SpoilsChoice.Essence:
                    sq.Essence += r.Essence;
                    foreach (var m in sq.Members)
                    {
                        if (!m.IsActive) continue;
                        m.Mana = Math.Min(m.MaxMana, m.Mana + m.MaxMana * Balance.EssenceRestore);
                        m.Stamina = Math.Min(m.MaxStamina, m.Stamina + m.MaxStamina * Balance.EssenceRestore);
                    }
                    break;
            }
            r.Removed = true;
            w.Emit(SimEventType.SpoilsTaken, r.Id, sq.Id, r.Pos, (int)choice);
            return true;
        }

        /// <summary>Home: the pack empties into the stash and carried essence is banked.</summary>
        public static void Bank(World w, Squad sq)
        {
            var b = w.Base;
            if (b == null) return;
            if (sq.Essence > 0f)
            {
                b.Essence += sq.Essence;
                w.Emit(SimEventType.Deposit, 0, sq.Id, w.BasePos, sq.Essence);
                sq.Essence = 0f;
            }
            if (sq.Pack.Count > 0)
            {
                b.Stash.AddRange(sq.Pack);
                sq.Pack.Clear();
            }
        }

        /// <summary>A wipe loses whatever the kin-band was carrying beyond its own gear.</summary>
        public static void LoseHaul(World w, Squad sq)
        {
            int items = sq.Pack.Count;
            float essence = sq.Essence;
            sq.Pack.Clear();
            sq.Essence = 0f;
            foreach (var m in sq.Members) m.Carry?.Clear();
            if (items > 0 || essence >= 1f)
                w.Alert($"{sq.Name} lost what it carried: {items} item(s) and {essence:0} essence.", 2);
        }
    }
}
