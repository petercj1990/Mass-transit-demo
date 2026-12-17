using System;
using System.Text;

namespace Kinforge.Sim
{
    /// <summary>
    /// One piece of gear. Base stats come from the slot and tier (scrap 1, ferrite 2, rustforged 3);
    /// looted gear may also carry a path affix that strengthens that path's passive for a unit on it.
    /// </summary>
    public sealed class Item
    {
        public int Id;
        public string Name;
        public GearSlot Slot;
        public int Tier = 1;
        /// <summary>The class that can wear it; null-role items (tools) fit anyone.</summary>
        public Role Role;
        public bool AnyRole;
        public ToolKind Tool;
        public PathId Path;
        /// <summary>A rare find from deep in the field: every number on it is stronger.</summary>
        public bool Exceptional;

        private float Mul => Exceptional ? Balance.ExceptionalMul : 1f;

        public bool IsArmor => Slot == GearSlot.Head || Slot == GearSlot.Chest || Slot == GearSlot.Legs;

        public bool Fits(Unit u) => u != null && u.IsPlayer && (AnyRole || Role == u.Role);

        /// <summary>Max-health bonus (fraction) this piece gives.</summary>
        public float Health => IsArmor ? Balance.ArmorTierHealth * Share * StatTier : 0f;

        public float Armor => IsArmor ? Balance.ArmorTierArmor * Share * StatTier : 0f;

        /// <summary>Damage bonus (fraction) from a weapon.</summary>
        public float Power => Slot == GearSlot.Weapon ? Balance.WeaponTierDamage * StatTier : 0f;

        /// <summary>Healing bonus (fraction) from a weapon.</summary>
        public float HealPower => Slot == GearSlot.Weapon ? Balance.MenderTierHeal * StatTier : 0f;

        /// <summary>Tool strength bonus (fraction) over a scrap tool.</summary>
        public float ToolBonus => Slot == GearSlot.Tool ? Balance.ToolPowerPerTier * StatTier : 0f;

        public float Affix => Path != PathId.None ? Balance.AffixPower[Math.Min(Tier, 3)] * Mul : 0f;

        /// <summary>Tiers above scrap that the stats count, an exceptional piece counting as half a tier or more higher.</summary>
        private float StatTier => Exceptional ? Math.Max(0.5f, (Tier - 1) * Mul) : Tier - 1;

        private float Share => Slot == GearSlot.Head ? Balance.HeadShare : Slot == GearSlot.Chest ? Balance.ChestShare : Balance.LegsShare;

        public override string ToString() => Name;
    }

    /// <summary>Making, naming, rolling and judging gear.</summary>
    public static class Items
    {
        public static readonly GearSlot[] Slots = { GearSlot.Head, GearSlot.Chest, GearSlot.Legs, GearSlot.Weapon, GearSlot.Tool };

        public static string Material(int tier) => tier >= 3 ? "Rustforged" : tier == 2 ? "Ferrite" : "Scrap";

        public static string SlotName(GearSlot s)
        {
            switch (s)
            {
                case GearSlot.Head: return "Head";
                case GearSlot.Chest: return "Chest";
                case GearSlot.Legs: return "Legs";
                case GearSlot.Weapon: return "Weapon";
                default: return "Tool";
            }
        }

        private static string BaseName(Role role, GearSlot slot)
        {
            int r = PlayerUnits.RoleIndex(role);
            switch (slot)
            {
                case GearSlot.Head: return new[] { "Helm", "Hood", "Mask", "Visor", "Cap" }[r];
                case GearSlot.Chest: return new[] { "Breastplate", "Robe", "Harness", "Coat", "Apron" }[r];
                case GearSlot.Legs: return new[] { "Greaves", "Wraps", "Leggings", "Breeches", "Boots" }[r];
                case GearSlot.Weapon: return new[] { "Shield Mace", "Mending Staff", "Twin Blades", "Long Rifle", "War Pick" }[r];
            }
            return "Gear";
        }

        private static string PathPrefix(PathId p)
        {
            switch (p)
            {
                case PathId.Bulwark: return "Bulwark";
                case PathId.Juggernaut: return "Juggernaut";
                case PathId.Lifebinder: return "Lifebinder's";
                case PathId.Warden: return "Warden's";
                case PathId.Reaver: return "Reaver's";
                case PathId.Breaker: return "Breaker's";
                case PathId.Blight: return "Blighted";
                case PathId.Barrage: return "Barrage";
                case PathId.Sapper: return "Sapper's";
                case PathId.Artificer: return "Artificer's";
            }
            return null;
        }

        public static Item Make(World w, GearSlot slot, int tier, Role role, PathId path = PathId.None, ToolKind tool = ToolKind.None)
        {
            var it = new Item { Id = w.NextId(), Slot = slot, Tier = Math.Max(1, Math.Min(3, tier)), Role = role, Path = path, Tool = tool };
            if (slot == GearSlot.Tool)
            {
                it.AnyRole = true;
                it.Path = PathId.None;
                if (it.Tool == ToolKind.None) it.Tool = ToolKind.Hammer;
            }
            Rename(it);
            return it;
        }

        /// <summary>Names a piece from its tier, path and rarity (call again after changing any of them).</summary>
        public static void Rename(Item it)
        {
            string name;
            if (it.Slot == GearSlot.Tool) name = $"{Material(it.Tier)} {ClassDefs.ToolName(it.Tool)}";
            else
            {
                string prefix = PathPrefix(it.Path);
                name = prefix != null ? $"{prefix} {BaseName(it.Role, it.Slot)}" : $"{Material(it.Tier)} {BaseName(it.Role, it.Slot)}";
            }
            it.Name = it.Exceptional ? "Masterwork " + name : name;
        }

        /// <summary>The gear a fresh Vhorn walks out with: scrap everything, and the engineers' tools.</summary>
        public static void StarterKit(World w, Unit u)
        {
            foreach (var s in Slots)
            {
                if (s == GearSlot.Tool) continue;
                u.Gear[(int)s] = Make(w, s, 1, u.Role);
            }
            if (u.Role == Role.Siege) u.Gear[(int)GearSlot.Tool] = Make(w, GearSlot.Tool, 1, u.Role, PathId.None, ToolKind.Hammer);
            else if (u.Role == Role.Warwright) u.Gear[(int)GearSlot.Tool] = Make(w, GearSlot.Tool, 1, u.Role, PathId.None, ToolKind.Shovel);
        }

        private static readonly Role[] RollRoles = { Role.Tank, Role.Healer, Role.Melee, Role.Siege, Role.Warwright };

        /// <summary>Chance (0..1) that a fallen enemy dropped gear worth taking.</summary>
        public static float DropChance(UnitKind kind, int groupTier)
        {
            float c;
            switch (kind)
            {
                case UnitKind.Cratermaw: c = 0.3f; break;
                case UnitKind.Rockback: c = 0.55f; break;
                case UnitKind.SalvageDrone: c = 0.35f; break;
                case UnitKind.ScrapMender: c = 0.45f; break;
                case UnitKind.ScrapHound: c = 0.08f; break;
                case UnitKind.Rustmaw: return 1f;
                default: c = 0.2f; break;
            }
            return Math.Min(1f, Math.Min(0.9f, c + 0.12f * Math.Max(0, groupTier - 1)) * Balance.DropChanceMul);
        }

        /// <summary>Rolls what a fallen enemy dropped (null for nothing). Tougher camps drop better tiers.</summary>
        public static Item RollDrop(World w, UnitKind kind, int groupTier, bool force = false)
        {
            var rng = w.Rng;
            if (!force && rng.Float() >= DropChance(kind, groupTier)) return null;
            int tier;
            if (kind == UnitKind.Rustmaw || groupTier >= 4) tier = 3;
            else
            {
                float r = rng.Float();
                tier = groupTier <= 1 ? (r < 0.2f ? 2 : 1) : groupTier == 2 ? (r < 0.5f ? 2 : 1) : (r < 0.2f ? 3 : 2);
            }
            float s = rng.Float();
            GearSlot slot = s < 0.25f ? GearSlot.Head : s < 0.5f ? GearSlot.Chest : s < 0.75f ? GearSlot.Legs : s < 0.9f ? GearSlot.Weapon : GearSlot.Tool;
            if (slot == GearSlot.Tool)
            {
                float t = rng.Float();
                var tool = t < 0.4f ? ToolKind.Shovel : t < 0.75f ? ToolKind.Hammer : ToolKind.FieldKit;
                return Make(w, slot, tier, Role.Tank, PathId.None, tool);
            }
            var role = RollRoles[rng.Range(0, RollRoles.Length)];
            var paths = ClassDefs.Paths(role);
            PathId path = PathId.None;
            if (paths.Length > 0 && (rng.Float() < 0.85f || kind == UnitKind.Rustmaw)) path = paths[rng.Range(0, paths.Length)].Id;
            return Make(w, slot, tier, role, path);
        }

        /// <summary>What scrapping an item at home gives back.</summary>
        public static Cost SalvageValue(Item it)
        {
            if (it.Tier >= 3) return Cost.Of(ResourceKind.Alloy, 8, ResourceKind.Ferrite, 6);
            if (it.Tier == 2) return Cost.Of(ResourceKind.Alloy, 3, ResourceKind.Hide, 2);
            return Cost.Of(ResourceKind.Scrap, 3, ResourceKind.Hide, 1);
        }

        /// <summary>
        /// How much a unit would gain from wearing this instead of what is in the slot now (positive is
        /// better). Stats count fully; an affix counts only for a unit on (or still choosing) its path.
        /// </summary>
        public static float Gain(Unit u, Item it)
        {
            if (it == null || !it.Fits(u)) return float.MinValue;
            return Value(u, it) - Value(u, u.Gear[(int)it.Slot]);
        }

        public static float Value(Unit u, Item it)
        {
            if (it == null) return 0f;
            float v = it.Health * 100f + it.Armor * 1.2f + it.Power * 60f + it.HealPower * (u.Role == Role.Healer ? 60f : 0f);
            if (it.Path != PathId.None)
            {
                if (u.Spec == it.Path) v += it.Affix * 80f;
                else if (u.Spec == PathId.None && ClassDefs.Path(it.Path)?.Role == u.Role) v += it.Affix * 40f;
            }
            if (it.Slot == GearSlot.Tool) v += 6f + 6f * it.Tier;
            return v;
        }

        public static string Describe(Item it)
        {
            var sb = new StringBuilder();
            if (it.IsArmor && it.Tier > 1) sb.Append($"+{it.Health:P0} health, +{it.Armor:0} armour");
            if (it.Slot == GearSlot.Weapon && it.Tier > 1) sb.Append($"+{it.Power:P0} damage, +{it.HealPower:P0} healing");
            if (it.Slot == GearSlot.Tool)
            {
                sb.Append(ClassDefs.ToolBlurb(it.Tool));
                if (it.ToolBonus > 0f) sb.Append($", +{it.ToolBonus:P0} power");
            }
            if (it.Path != PathId.None)
            {
                var p = ClassDefs.Path(it.Path);
                if (sb.Length > 0) sb.Append("; ");
                sb.Append($"{p.Name}: +{it.Affix:P0} {p.AffixText}");
            }
            if (sb.Length == 0) sb.Append("basic");
            return sb.ToString();
        }

        public static string RoleTag(Item it)
        {
            if (it.AnyRole) return "any class";
            return UnitDefs.Get(UnitDefs.SquadRoles[PlayerUnits.RoleIndex(it.Role)]).Name;
        }
    }
}
