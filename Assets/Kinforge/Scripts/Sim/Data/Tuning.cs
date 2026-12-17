using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;

namespace Kinforge.Sim
{
    public enum KnobFormat : byte { Percent, Multiplier, Number, Seconds }

    /// <summary>One balance number the lab may change: a `public static` field on <see cref="Balance"/>.</summary>
    public sealed class Knob
    {
        public string Id, Group, Name, Help;
        public float Default, Min, Max;
        public bool Integer;
        public KnobFormat Format;
        internal FieldInfo Field;

        public float Value
        {
            get => Integer ? (int)Field.GetValue(null) : (float)Field.GetValue(null);
            set
            {
                if (Integer) Field.SetValue(null, (int)Math.Round(value));
                else Field.SetValue(null, value);
            }
        }

        public bool Changed => Math.Abs(Value - Default) > 1e-5f * Math.Max(1f, Math.Abs(Default));

        public string Show(float v)
        {
            if (Integer) return ((int)Math.Round(v)).ToString(CultureInfo.InvariantCulture);
            switch (Format)
            {
                case KnobFormat.Percent: return (v * 100f).ToString("0.#", CultureInfo.InvariantCulture) + "%";
                case KnobFormat.Multiplier: return "x" + v.ToString("0.##", CultureInfo.InvariantCulture);
                case KnobFormat.Seconds: return v.ToString("0.#", CultureInfo.InvariantCulture) + " s";
                default: return v.ToString("0.###", CultureInfo.InvariantCulture);
            }
        }

        public override string ToString() => $"{Id} = {Show(Value)}" + (Changed ? $" (default {Show(Default)})" : "");
    }

    /// <summary>
    /// The balance-lab registry: every knob, grouped, with its default, a sensible range and a line of help.
    /// Change knobs through here (not by writing Balance directly) so values copied into the static defs
    /// (path passives, bond text, Rustmaw's swipe) follow. Changes are global: they apply to every world
    /// created or stepped afterwards, including Play mode in Unity, until reset.
    /// </summary>
    public static class Tuning
    {
        public static readonly List<Knob> All = new List<Knob>();
        public static readonly List<string> Groups = new List<string>();
        private static readonly Dictionary<string, Knob> ById = new Dictionary<string, Knob>(StringComparer.OrdinalIgnoreCase);
        private static string _group;

        static Tuning()
        {
            const KnobFormat P = KnobFormat.Percent, X = KnobFormat.Multiplier, N = KnobFormat.Number, S = KnobFormat.Seconds;

            G("Wounds");
            K(nameof(Balance.WoundFraction), "Wound share of damage", "Share of damage taken (of max health) that becomes lasting wounds.", 0f, 0.4f, P);
            K(nameof(Balance.DownWound), "Wound when downed", "Extra wounds for being downed, before the class rate.", 0f, 0.5f, P);
            K(nameof(Balance.MaxWound), "Wound cap", "Wounds never take more than this share of max health.", 0.2f, 0.95f, P);
            K(nameof(Balance.TankWounds), "Tank wound rate", "Shieldbearer: how fast it takes wounds (both sources above).", 0f, 3f, X);
            K(nameof(Balance.WarwrightWounds), "Warwright wound rate", "Warwright: how fast it takes wounds.", 0f, 3f, X);
            K(nameof(Balance.DpsWounds), "Damage-dealer wound rate", "Bruiser and Siegewright: how fast they take wounds.", 0f, 3f, X);
            K(nameof(Balance.HealerWounds), "Healer wound rate", "Mender: how fast it takes wounds.", 0f, 3f, X);
            K(nameof(Balance.WoundHealGarrison), "Wound heal (garrisoned)", "Share of wounds healed per second inside the War Hall.", 0f, 0.3f, P);
            K(nameof(Balance.WoundHealAtBase), "Wound heal (at base)", "Share of wounds healed per second while resting at base.", 0f, 0.15f, P);

            G("Enemies");
            K(nameof(Balance.EnemyHealthMul), "Enemy health", "Health of every enemy except Rustmaw (its hounds and menders included).", 0.25f, 3f, X);
            K(nameof(Balance.EnemyDamageMul), "Enemy damage", "Damage of every enemy except Rustmaw.", 0.25f, 3f, X);
            K(nameof(Balance.CampTierMight), "Deep camp might", "Extra health and damage per camp tier above 1.", 0f, 1f, P);
            K(nameof(Balance.MeteorDamage), "Meteor damage", "Damage of a meteor strike in the open world.", 0f, 300f, N);

            G("Rustmaw");
            K(nameof(Balance.RustmawHp), "Health", "Rustmaw's health.", 4000f, 40000f, N);
            K(nameof(Balance.RustmawSwipe), "Swipe", "Plated Swipe damage (hits everything in its arc).", 20f, 200f, N);
            K(nameof(Balance.RustmawChargeHit), "Charge hit", "Damage to whoever the charge runs over.", 20f, 250f, N);
            K(nameof(Balance.RustmawEruption), "Eruption", "Phase 2 ground-eruption damage.", 20f, 200f, N);
            K(nameof(Balance.RustmawBlast), "Fire wave", "Phase 3 fire-wave damage (a Titan's shadow cuts it).", 30f, 300f, N);
            K(nameof(Balance.RustmawHoundsPerWave), "Hounds per wave", "Scrap Hounds per summon.", 0f, 8f, N, integer: true);
            K(nameof(Balance.RustmawEnrageAfter), "Enrage after", "Seconds into a phase before its damage starts to ramp (+10% per 10 s).", 20f, 300f, S);

            G("Field levels");
            K(nameof(Balance.LevelXpPerKill), "XP per kill", "Field XP per kill, times the enemy's XP value.", 1f, 40f, N);
            K(nameof(Balance.LevelHealth), "Health per level", "Max health per field level above 1.", 0f, 0.1f, P);
            K(nameof(Balance.LevelResource), "Mana/stamina per level", "Max mana and stamina per field level above 1.", 0f, 0.15f, P);
            K(nameof(Balance.LevelPower), "Power per level", "Damage and healing per field level above 1.", 0f, 0.08f, P);
            K(nameof(Balance.LevelUpWoundHeal), "Level-up wound heal", "Each level gained closes this share of a Vhorn's wounds.", 0f, 1f, P);
            K(nameof(Balance.LevelUpRestore), "Level-up mana/stamina", "Each level gained gives back this share of max mana and stamina.", 0f, 1f, P);

            G("Essence and spoils");
            K(nameof(Balance.EssencePerXp), "Essence per body", "Essence from absorbing a body, times its XP value.", 1f, 20f, N);
            K(nameof(Balance.EssenceRestore), "Essence restores", "Absorbing essence restores this share of mana and stamina.", 0f, 0.5f, P);
            K(nameof(Balance.ScrapYield), "Scrap yield", "Scrapping yields this much more than the old automatic loot.", 0.5f, 4f, X);
            K(nameof(Balance.TierYield), "Deep camp yield", "More essence, scrap and XP per camp tier above 1.", 0f, 1.5f, P);
            K(nameof(Balance.DropChanceMul), "Gear drop chance", "Chance a body dropped gear (capped at 100%).", 0f, 3f, X);
            K(nameof(Balance.SharedEssence), "Shared ability cost", "Essence for a class's shared ability.", 0f, 60f, N, integer: true);
            K(nameof(Balance.Rank1Essence), "Path rank I cost", "Essence for a path's first ability.", 0f, 100f, N, integer: true);
            K(nameof(Balance.Rank2Essence), "Path rank II cost", "Essence for a path's second ability.", 0f, 160f, N, integer: true);
            K(nameof(Balance.RespecEssence), "Respec cost", "Essence to forget a path and pick the other.", 0f, 80f, N, integer: true);

            G("Deep runs (hidden)");
            K(nameof(Balance.DeepLuckPerMinute), "Luck per minute away", "Hidden luck the kin-band gains per minute away from home (resets at home).", 0f, 0.15f, P);
            K(nameof(Balance.DeepLuckCap), "Luck cap", "Most hidden luck it can build up. Luck adds essence, upgrades gear tiers and sometimes an extra piece.", 0f, 1.5f, P);
            K(nameof(Balance.ExceptionalBase), "Exceptional chance", "Chance any piece of gear is exceptional, before luck.", 0f, 0.2f, P);
            K(nameof(Balance.ExceptionalPerLuck), "Exceptional per luck", "Extra exceptional chance per point of luck.", 0f, 1.5f, P);
            K(nameof(Balance.ExceptionalMul), "Exceptional strength", "Stats and affix of an exceptional piece.", 1f, 3f, X);
            K(nameof(Balance.SurgePerLuck), "Essence surge chance", "Chance per point of luck that a mob's essence doubles.", 0f, 2f, P);

            G("Gear");
            K(nameof(Balance.WeaponTierDamage), "Weapon damage per tier", "Damage per gear tier above scrap.", 0f, 1f, P);
            K(nameof(Balance.ArmorTierHealth), "Armour health per tier", "Max health per armour tier above scrap.", 0f, 1f, P);
            K(nameof(Balance.ArmorTierArmor), "Armour per tier", "Armour per armour tier above scrap.", 0f, 40f, N);
            K(nameof(Balance.MenderTierHeal), "Mender healing per tier", "Mender weapon healing per tier above scrap.", 0f, 1f, P);
            K(nameof(Balance.ToolPowerPerTier), "Tool power per tier", "Turret, rampart and revive strength per tool tier.", 0f, 1f, P);

            G("Paths");
            K(nameof(Balance.BulwarkShield), "Bulwark shields", "Shields a Bulwark casts are this much stronger.", 0f, 1f, P);
            K(nameof(Balance.JuggernautHealth), "Juggernaut health", "Juggernaut max health.", 0f, 0.5f, P);
            K(nameof(Balance.JuggernautArmor), "Juggernaut armour", "Juggernaut armour.", 0f, 40f, N);
            K(nameof(Balance.JuggernautSize), "Juggernaut size", "How much wider a Juggernaut's body is (it blocks more of the field).", 1f, 1.6f, X);
            K(nameof(Balance.JuggernautMass), "Juggernaut weight", "How much heavier a Juggernaut is: knockbacks move it less.", 1f, 4f, X);
            K(nameof(Balance.JuggernautSteadfast), "Juggernaut steadfast", "How much shorter stuns, roots and slows on a Juggernaut are.", 0f, 1f, P);
            K(nameof(Balance.JuggernautBrace), "Juggernaut brace", "How much weaker hits from large enemies (Rockbacks, Rustmaw) are on a Juggernaut.", 0f, 0.8f, P);
            K(nameof(Balance.BulwarkTauntReach), "Bulwark taunt reach", "Extra Taunt Roar reach against small enemies (metres).", 0f, 8f, N);
            K(nameof(Balance.BulwarkTauntHold), "Bulwark taunt hold", "How much longer Taunt Roar holds small enemies.", 0f, 2f, P);
            K(nameof(Balance.BulwarkAuraDps), "Bulwark aura damage", "Damage per second to every small enemy (not Rockbacks or Rustmaw) close around a Bulwark in combat.", 0f, 40f, N);
            K(nameof(Balance.BulwarkAuraRadius), "Bulwark aura radius", "Reach of the Bulwark aura (metres).", 1f, 8f, N);
            K(nameof(Balance.LifebinderHeal), "Lifebinder heals", "Direct heals.", 0f, 0.8f, P);
            K(nameof(Balance.WardenWard), "Warden wards", "Wards, heals over time and Regen Field.", 0f, 0.8f, P);
            K(nameof(Balance.ReaverFinisher), "Reaver finishers", "Finisher damage.", 0f, 0.8f, P);
            K(nameof(Balance.BreakerControl), "Breaker control", "Stun, root and slow durations.", 0f, 1f, P);
            K(nameof(Balance.BlightDot), "Blight damage over time", "Damage over time.", 0f, 1f, P);
            K(nameof(Balance.BarrageArea), "Barrage area damage", "Area ability damage.", 0f, 0.8f, P);
            K(nameof(Balance.SapperWorks), "Sapper earthworks", "Rampart and spike field health and duration.", 0f, 1.5f, P);
            K(nameof(Balance.ArtificerWorks), "Artificer constructs", "Turret, mortar and pylon damage and health.", 0f, 1.5f, P);

            G("Bonds");
            K(nameof(Balance.BondAnvil), "Anvil and Hammer", "Juggernaut + Breaker: damage to stunned or rooted enemies.", 0f, 1f, P);
            K(nameof(Balance.BondShieldwall), "Shieldwall", "Bulwark + Warden: all shields and wards.", 0f, 1f, P);
            K(nameof(Balance.BondOpenWounds), "Open Wounds", "Reaver + Blight: damage to enemies with damage over time on them.", 0f, 1f, P);
            K(nameof(Balance.BondKillingField), "Killing Field", "Barrage + Sapper: area damage to slowed or rooted enemies.", 0f, 1f, P);
            K(nameof(Balance.BondMendedSteel), "Mended Steel", "Lifebinder + Juggernaut: healing on the Shieldbearer.", 0f, 1f, P);
            K(nameof(Balance.BondSiegeLine), "Siege Line", "Artificer + Barrage: construct damage.", 0f, 1f, P);

            G("Mana, stamina and healing");
            K(nameof(Balance.ManaRegenCombat), "Mana regen (combat)", "Share of max mana per second in combat.", 0f, 0.1f, P);
            K(nameof(Balance.ManaRegenOutOfCombat), "Mana regen (out of combat)", "Share of max mana per second out of combat.", 0f, 0.2f, P);
            K(nameof(Balance.ManaRegenResting), "Mana regen (resting)", "Share of max mana per second while resting.", 0f, 0.4f, P);
            K(nameof(Balance.StaminaRegenCombat), "Stamina regen (combat)", "Share of max stamina per second in combat.", 0f, 0.3f, P);
            K(nameof(Balance.StaminaRegenOutOfCombat), "Stamina regen (out of combat)", "Share of max stamina per second out of combat.", 0f, 0.5f, P);
            K(nameof(Balance.ExhaustedFraction), "Exhausted below", "Below this share of stamina a Vhorn is exhausted.", 0f, 0.4f, P);
            K(nameof(Balance.RestHealPerSecond), "Rest heal", "Share of max health healed per second while resting.", 0f, 0.15f, P);
            K(nameof(Balance.HealThreatFactor), "Healing threat", "Healing adds this much threat on every engaged enemy.", 0f, 2f, X);

            G("Titan Form");
            K(nameof(Balance.TitanHpMul), "Titan health", "Max health while grown.", 1f, 3f, X);
            K(nameof(Balance.TitanArmor), "Titan armour", "Extra armour while grown.", 0f, 60f, N);
            K(nameof(Balance.TitanShelterMul), "Titan shadow", "Fire-wave damage taken by kin in a Titan's shadow.", 0f, 1f, X);
            K(nameof(Balance.TitanClashStagger), "Charge clash stagger", "Seconds Rustmaw is staggered when a Titan stops its charge.", 0f, 6f, S);

            foreach (var k in All) k.Default = k.Value;
        }

        private static void G(string name) { _group = name; Groups.Add(name); }

        private static void K(string id, string name, string help, float min, float max, KnobFormat format, bool integer = false)
        {
            var f = typeof(Balance).GetField(id, BindingFlags.Public | BindingFlags.Static);
            if (f == null || f.IsLiteral || f.IsInitOnly) throw new InvalidOperationException($"Balance.{id} is not a tunable static field");
            if (integer != (f.FieldType == typeof(int))) throw new InvalidOperationException($"Balance.{id}: integer flag does not match the field type");
            var k = new Knob { Id = id, Group = _group, Name = name, Help = help, Min = min, Max = max, Format = format, Integer = integer, Field = f };
            All.Add(k);
            ById[id] = k;
        }

        public static Knob Find(string id) => id != null && ById.TryGetValue(id.Trim(), out var k) ? k : null;

        /// <summary>Sets one knob (by Balance field name, case-insensitive). False if there is no such knob.</summary>
        public static bool Set(string id, float value)
        {
            var k = Find(id);
            if (k == null) return false;
            k.Value = value;
            Sync();
            return true;
        }

        public static void ResetAll()
        {
            foreach (var k in All) k.Value = k.Default;
            Sync();
        }

        public static int ChangedCount
        {
            get { int n = 0; foreach (var k in All) if (k.Changed) n++; return n; }
        }

        public static IEnumerable<Knob> Changed()
        {
            foreach (var k in All) if (k.Changed) yield return k;
        }

        /// <summary>Pushes knob values into the static defs that copy them (passive text, bonds, Rustmaw's swipe).</summary>
        public static void Sync()
        {
            ClassDefs.Refresh();
            AbilityDefs.Refresh();
        }

        public static Dictionary<string, float> Snapshot()
        {
            var d = new Dictionary<string, float>();
            foreach (var k in All) d[k.Id] = k.Value;
            return d;
        }

        public static void Restore(Dictionary<string, float> snapshot)
        {
            foreach (var k in All) k.Value = snapshot != null && snapshot.TryGetValue(k.Id, out float v) ? v : k.Default;
            Sync();
        }

        /// <summary>Changed knobs as "Id = value" lines (a preset file), grouped with comments.</summary>
        public static string Save(bool changedOnly = true)
        {
            var sb = new StringBuilder("# Kinforge balance preset: Balance field = value\n");
            string group = null;
            foreach (var k in All)
            {
                if (changedOnly && !k.Changed) continue;
                if (k.Group != group) { group = k.Group; sb.Append("\n# ").Append(group).Append('\n'); }
                sb.Append(k.Id).Append(" = ").Append(k.Value.ToString("0.#####", CultureInfo.InvariantCulture));
                sb.Append("    # ").Append(k.Name).Append(", default ").Append(k.Show(k.Default)).Append('\n');
            }
            return sb.ToString();
        }

        /// <summary>
        /// Applies a preset ("Id = value" per line; '#' starts a comment). Knobs it does not name keep their value,
        /// unless resetFirst. Returns how many were set; problems go to errors.
        /// </summary>
        public static int Load(string text, List<string> errors = null, bool resetFirst = false)
        {
            if (resetFirst) foreach (var k in All) k.Value = k.Default;
            int n = 0, line = 0;
            foreach (var raw in (text ?? "").Split('\n'))
            {
                line++;
                string l = raw;
                int hash = l.IndexOf('#');
                if (hash >= 0) l = l.Substring(0, hash);
                l = l.Trim();
                if (l.Length == 0) continue;
                int eq = l.IndexOf('=');
                if (eq < 0) { errors?.Add($"line {line}: expected Id = value"); continue; }
                string id = l.Substring(0, eq).Trim();
                var knob = Find(id);
                if (knob == null) { errors?.Add($"line {line}: no knob called '{id}'"); continue; }
                if (!float.TryParse(l.Substring(eq + 1).Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float v))
                {
                    errors?.Add($"line {line}: '{l.Substring(eq + 1).Trim()}' is not a number");
                    continue;
                }
                knob.Value = v;
                n++;
            }
            Sync();
            return n;
        }

        /// <summary>One line naming every changed knob, e.g. "HealerWounds x1.75→x2, RustmawHp 18000→15000".</summary>
        public static string Describe()
        {
            var sb = new StringBuilder();
            foreach (var k in All)
            {
                if (!k.Changed) continue;
                if (sb.Length > 0) sb.Append(", ");
                sb.Append(k.Id).Append(' ').Append(k.Show(k.Default)).Append("→").Append(k.Show(k.Value));
            }
            return sb.Length > 0 ? sb.ToString() : "defaults";
        }
    }
}
