using System;
using System.Collections.Generic;

namespace Kinforge.Sim
{
    public sealed class AbilitySlot
    {
        public AbilityDef Def;
        public float Cooldown;
        public bool Unlocked;

        public bool Ready => Unlocked && Cooldown <= 0f;
    }

    /// <summary>Damage-over-time, crowd control and damage-type side effects on one unit.</summary>
    public struct StatusState
    {
        public float BurnDps;
        public float BurnTime;
        public int BurnSource;
        public float BleedDps;
        public float BleedTime;
        public int BleedSource;
        public int CryoStacks;
        public float CryoTime;
        public float FrozenTime;
        public float SlowPct;
        public float SlowTime;
        public float StunTime;
        public float RootTime;
        public int ShredStacks;
        public float ShredTime;
        public float TauntTime;
        public int TauntBy;
        public float RegenHps;
        public float RegenTime;
        public int RegenSource;
        public float AcidDps;
        public float AcidTime;
        public int AcidSource;

        public bool HasDot => BurnTime > 0f || BleedTime > 0f || AcidTime > 0f;
        public bool Held => StunTime > 0f || FrozenTime > 0f || RootTime > 0f;

        public bool Disabled => StunTime > 0f || FrozenTime > 0f;
        public bool Immobile => Disabled || RootTime > 0f;
    }

    public enum IntentKind : byte
    {
        Idle,
        Move,
        Attack,
        Ability,
        Dodge,
        Gather,
        Rest,
    }

    /// <summary>The option a unit's utility AI picked on its last think.</summary>
    public struct Intent
    {
        public IntentKind Kind;
        public int TargetId;
        public Vec2 Point;
        public Vec2 Dir;
        public AbilityId Ability;
        public bool HasStand;
        public Vec2 Stand;
        public float StandTolerance;
        public bool FireOnMove;
        public float Score;
    }

    public enum CoreState : byte
    {
        WithBody,
        Carried,
        Cached,
        AtCradle,
    }

    public sealed class Unit : Entity
    {
        public UnitDef Def;
        public string Name;
        public Squad Squad;
        public EnemyGroup Group;
        public LifeState Life;
        public bool Injured;
        public float Facing;
        public Vec2 Velocity;
        public float ArmorOverride = -1f;
        /// <summary>Enemies from deeper camps are tougher: health and damage multiplier.</summary>
        public float Might = 1f;
        public bool Untargetable;
        public float HeightOffset;

        // Titan Form (Shieldbearer slot 4). TitanT is the 0..1 grow ramp that every size and stat
        // modifier scales with; only Titan.SetT writes it (and Radius while it is above zero).
        public float TitanTime;
        public float TitanT;
        public bool TitanClashed;
        public float TitanStuck;
        public byte TitanEndReason;
        /// <summary>Sim time until which a grown tank is braced to meet a charge (set by its AI while reading the tell).</summary>
        public float TitanBraceUntil = -999f;

        // Resources (Vhorn): mana for kin-powered abilities, stamina for physical ones, and wounds:
        // a share of damage taken that lowers the health ceiling until the squad rests at base.
        public float Mana;
        public float Stamina;
        public float Wound;
        public float LastExertTime = -999f;
        public float DodgeSince = -999f;

        // Progression (Vhorn): field levels from kills, a path chosen at the War Hall, the abilities
        // trained there, and five pieces of gear.
        public int Level = 1;
        public float Xp;
        /// <summary>The path chosen at the War Hall (its first path ability commits the unit).</summary>
        public PathId Spec;
        public readonly List<AbilityId> Trained = new List<AbilityId>();
        public readonly Item[] Gear = new Item[5];

        // Builds: shields soak damage (and the wounds it would leave), Iron Hide cuts it, Reavers bank
        // combo points, Blade Flurry hastes attacks.
        public float Shield;
        public float ShieldTime;
        public float DrPct;
        public float DrTime;
        public int Combo;
        public float HasteTime;

        // Action state
        public UnitAction Action;
        public float ActionTimer;
        public float ActionTotal;
        public int ActionTargetId;
        public Vec2 ActionPoint;
        public AbilityId ActionAbility;
        public int ActionShots;
        public Vec2 ActionDir;
        public float ActionSubTimer;
        public float ActionAccum;
        public int ActionTelegraphId;
        public float AttackCooldown;
        public AbilitySlot[] Abilities;
        public StatusState Status;
        public ThreatTable Threat;
        public int CurrentTargetId;
        public Intent Intent;
        public int ThinkPhase;

        // Movement
        public readonly List<Vec2> Path = new List<Vec2>();
        public int PathIndex;
        public Vec2 PathGoal;
        public int PathNavVersion = -1;
        public float PathTime = -999f;
        public bool PathFailed;
        public Vec2 ForcedVel;
        public float ForcedTime;
        public bool Moving;
        public bool HasMoveGoal;
        public Vec2 MoveGoal;
        public float MoveSpeedMul = 1f;
        public float MoveArriveDist = 0.35f;

        // Player-side
        public Doctrine Doctrine;
        public Instinct Instinct;
        public FightStats Fight;
        public Stockpile Carry;
        public readonly List<int> CarriedCores = new List<int>();
        public CoreState Core;
        public int CoreHolder;
        public float RestProgress;
        public bool Garrisoned;
        public int GatherNodeId;
        public int Kills;
        public int Fights;

        // Timeline markers (sim time) used by AI and the view
        public float LastHurtTime = -999f;
        public float LastAttackTime = -999f;
        public float LastCastTime = -999f;
        public float LastHealedTime = -999f;
        public float DownedAt;
        public float DiedAt;
        public float SpawnedAt;

        // Utility AI debug (only filled for the inspected unit)
        public readonly string[] DebugLabel = new string[5];
        public readonly float[] DebugScore = new float[5];
        public int DebugCount;

        public UnitKind Kind => Def.Kind;
        public Role Role => Def.Role;
        public bool IsPlayer => Faction == Faction.Player;
        public bool IsActive => Life == LifeState.Active && !Removed && !Garrisoned;
        public override bool IsTargetable => IsActive && !Untargetable;

        public override float MaxHp
        {
            get
            {
                float hp = (Def.Kind == UnitKind.Rustmaw ? Balance.RustmawHp : Def.MaxHp) * Might * (1f + GearHealth);
                if (Faction == Faction.Enemy && Def.Kind != UnitKind.Rustmaw) hp *= Balance.EnemyHealthMul;
                if (Level > 1) hp *= 1f + Balance.LevelHealth * (Level - 1);
                if (Spec == PathId.Juggernaut) hp *= 1f + PathPower(PathId.Juggernaut);
                if (Injured) hp *= Balance.InjuredMaxHpMul;
                if (TitanT > 0f) hp *= 1f + (Balance.TitanHpMul - 1f) * TitanT;
                return hp;
            }
        }

        public override float Armor
        {
            get
            {
                float a = ArmorOverride >= 0f ? ArmorOverride : Def.Armor + GearArmor;
                if (Spec == PathId.Juggernaut) a += Balance.JuggernautArmor;
                if (TitanT > 0f) a += Balance.TitanArmor * TitanT;
                a -= Status.ShredStacks * Balance.ShredPerStack;
                return a < 0f ? 0f : a;
            }
        }

        public bool TitanActive => TitanTime > 0f;

        public float MaxMana => Def.MaxMana * (1f + Balance.LevelResource * (Level - 1));
        public float MaxStamina => Def.MaxStamina * (1f + Balance.LevelResource * (Level - 1));
        public float ManaFraction => MaxMana > 0f ? Mana / MaxMana : 0f;
        public float StaminaFraction => MaxStamina > 0f ? Stamina / MaxStamina : 0f;
        public bool Exhausted => Def.MaxStamina > 0f && Stamina < MaxStamina * Balance.ExhaustedFraction;
        /// <summary>How high healing can bring this unit until it rests at base.</summary>
        public float HealCap => MaxHp * (1f - Wound);

        public bool CanAfford(AbilityDef def)
        {
            if (!IsPlayer) return true;
            if (def.ManaCost > 0f && Mana < def.ManaCost) return false;
            if (def.ManaPerSecond > 0f && Mana < def.ManaPerSecond * 0.5f) return false;
            if (def.StaminaCost > 0f && Stamina < def.StaminaCost) return false;
            return true;
        }

        public void Spend(AbilityDef def, float now)
        {
            if (!IsPlayer) return;
            Mana = Math.Max(0f, Mana - def.ManaCost);
            if (def.StaminaCost > 0f)
            {
                Stamina = Math.Max(0f, Stamina - def.StaminaCost);
                LastExertTime = now;
            }
        }

        public void SpendStamina(float amount, float now)
        {
            if (!IsPlayer || amount <= 0f) return;
            Stamina = Math.Max(0f, Stamina - amount);
            LastExertTime = now;
        }
        public float Mass
        {
            get
            {
                float m = Spec == PathId.Juggernaut ? Def.Mass * Balance.JuggernautMass : Def.Mass;
                return TitanT > 0f ? m + (Balance.TitanMass - m) * TitanT : m;
            }
        }

        /// <summary>Body size before Titan Form: a Juggernaut takes up more of the field.</summary>
        public float BodyRadius => Spec == PathId.Juggernaut ? Def.Radius * Balance.JuggernautSize : Def.Radius;

        /// <summary>Multiplier on stuns, roots and slows this unit suffers (a Juggernaut shrugs them off).</summary>
        public float ControlTaken => Spec == PathId.Juggernaut ? 1f - Balance.JuggernautSteadfast : 1f;

        /// <summary>Bulwark aura pulse timer.</summary>
        public float AuraTimer;
        public float ThreatMul => TitanT > 0f ? Def.ThreatMul * (1f + (Balance.TitanThreatMul - 1f) * TitanT) : Def.ThreatMul;
        /// <summary>Visual height multiplier, for the view and HUD anchors.</summary>
        public float HeightMul => 1f + (Balance.TitanHeightMul - 1f) * TitanT;

        public float CarryCapacity => Def.Carry;
        public float CarryLoad => Carry == null ? 0f : Carry.Total;
        public float LoadFraction => CarryCapacity > 0f ? KMath.Clamp01(CarryLoad / CarryCapacity) : 0f;

        // ---- Gear and path -------------------------------------------------------------------

        public Item Weapon => Gear[(int)GearSlot.Weapon];
        public int WeaponTier => Weapon?.Tier ?? 1;
        /// <summary>Average armour tier (rounded down), for the Cradle's rebirth price.</summary>
        public int ArmorTier => (int)((Tier(GearSlot.Head) + Tier(GearSlot.Chest) + Tier(GearSlot.Legs)) / 3f + 0.01f);
        private int Tier(GearSlot s) => Gear[(int)s]?.Tier ?? 1;

        public float GearHealth
        {
            get
            {
                float h = 0f;
                foreach (var it in Gear) h += it?.Health ?? 0f;
                return h;
            }
        }

        public float GearArmor
        {
            get
            {
                float a = 0f;
                foreach (var it in Gear) a += it?.Armor ?? 0f;
                return a;
            }
        }

        private float LevelMul => Level > 1 ? 1f + Balance.LevelPower * (Level - 1) : 1f;
        public float DamageMultiplier => (1f + (Weapon?.Power ?? 0f)) * LevelMul;
        public float HealMultiplier => (1f + (Weapon?.HealPower ?? 0f)) * LevelMul;

        /// <summary>The path passive plus matching gear affixes, as a bonus fraction; 0 for any other path.</summary>
        public float PathPower(PathId p)
        {
            if (p == PathId.None || Spec != p) return 0f;
            float v = ClassDefs.Path(p)?.BasePower ?? 0f;
            foreach (var it in Gear)
            {
                if (it != null && it.Path == p) v += it.Affix;
            }
            return v;
        }

        public ToolKind Tool => Gear[(int)GearSlot.Tool]?.Tool ?? ToolKind.None;
        public float ToolPower => 1f + (Gear[(int)GearSlot.Tool]?.ToolBonus ?? 0f);

        /// <summary>Knows an ability: from its class kit, training or its tool.</summary>
        public bool Knows(AbilityId id)
        {
            if (Trained.Contains(id)) return true;
            if (ClassDefs.ToolAbility(Tool) == id) return true;
            foreach (var k in Def.Kit)
            {
                if (k == id) return true;
            }
            return false;
        }

        public int XpToNext => Level >= Balance.MaxLevel ? 0 : Balance.LevelXp[Level];
        public float LevelProgress => Level >= Balance.MaxLevel ? 1f : KMath.InverseLerp(Balance.LevelXp[Level - 1], Balance.LevelXp[Level], Xp);

        /// <summary>Edge-to-edge reach turned into a centre-to-centre distance for this target.</summary>
        public float ReachTo(Entity target, float edgeRange) => edgeRange + Radius + (target != null ? target.Radius : 0f);

        public AbilitySlot Slot(AbilityId id)
        {
            if (Abilities == null) return null;
            foreach (var s in Abilities)
            {
                if (s.Def.Id == id) return s;
            }
            return null;
        }

        public bool AbilityReady(AbilityId id)
        {
            var s = Slot(id);
            return s != null && s.Ready && CanAfford(s.Def);
        }

        public bool IsBusy => Action == UnitAction.Windup || Action == UnitAction.Casting || Action == UnitAction.Channel;

        public override string ToString() => $"{Name}#{Id}";
    }
}
