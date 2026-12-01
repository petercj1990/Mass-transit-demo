using System;
using System.Collections.Generic;

namespace Kinforge.Sim
{
    /// <summary>
    /// The roguelike half of the loop. Every enemy the kin-band kills leaves remains; once the fight
    /// is over the commander picks, per body, whether to loot its gear, scrap it for materials or take
    /// its essence. Everything taken rides in the pack until the kin-band gets home, and is lost if it
    /// is wiped on the way.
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

        public static Remains Create(World w, Unit enemy)
        {
            int tier = TierOf(enemy);
            float mul = TierMul(tier);
            var scrap = new LootEntry[enemy.Def.Loot.Length];
            for (int i = 0; i < scrap.Length; i++)
            {
                var l = enemy.Def.Loot[i];
                scrap[i] = new LootEntry(l.Kind, Math.Max(1, (int)MathF.Round(l.Amount * Balance.ScrapYield * mul)));
            }
            var r = new Remains
            {
                Id = w.NextId(),
                Pos = enemy.Pos,
                Kind = enemy.Kind,
                Tier = tier,
                Item = Items.RollDrop(w, enemy.Kind, tier),
                Scrap = scrap,
                Essence = Math.Max(1, (int)MathF.Round(enemy.Def.XpValue * Balance.EssencePerXp * mul)),
                CreatedAt = w.Time,
            };
            w.Remains.Add(r);
            return r;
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
                if (r.Item == null) return "it dropped nothing worth carrying";
                if (sq.Pack.Count >= Balance.PackSize) return $"the pack is full ({Balance.PackSize} items)";
            }
            return null;
        }

        public static bool Take(World w, Squad sq, Remains r, SpoilsChoice choice)
        {
            string block = Block(w, sq, r, choice);
            if (block != null)
            {
                w.Alert($"Can't {choice.ToString().ToLowerInvariant()} the {r?.Name ?? "remains"}: {block}.", 1);
                return false;
            }
            switch (choice)
            {
                case SpoilsChoice.Loot:
                    sq.Pack.Add(r.Item);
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
