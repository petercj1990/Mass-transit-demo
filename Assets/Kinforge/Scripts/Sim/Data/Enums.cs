namespace Kinforge.Sim
{
    public enum Faction : byte
    {
        Player,
        Enemy,
        Neutral,
    }

    public enum DamageType : byte
    {
        Kinetic,
        Thermal,
        Cryo,
        Arc,
        Corrosive,
        Psionic,
    }

    public enum EnemyFamily : byte
    {
        None,
        Cratermaw,
        Rockback,
        Drone,
        Scrap,
        Rustmaw,
    }

    public enum UnitKind : byte
    {
        // Vhorn kin-band roles
        Shieldbearer,
        Mender,
        Bruiser,
        Siegewright,
        Warwright,

        // Craters fauna and salvage
        Cratermaw,
        Rockback,
        SalvageDrone,
        ScrapMender,
        ScrapHound,
        Rustmaw,
    }

    public enum Role : byte
    {
        Tank,
        Healer,
        Melee,
        Siege,
        Warwright,
        Enemy,
    }

    public enum LifeState : byte
    {
        Active,
        Downed,
        Dead,
    }

    public enum UnitAction : byte
    {
        None,
        Windup,
        Casting,
        Channel,
        Gathering,
        Resting,
    }

    /// <summary>The twelve combat commands from the design doc; the MVP implements the first nine plus Fortify.</summary>
    public enum CommandType : byte
    {
        Charge,
        DefensiveFormation,
        HoldPosition,
        Kite,
        FocusFire,
        SpreadOut,
        Stack,
        FallBack,
        Rest,
        Fortify,
    }

    public enum AbilityId : byte
    {
        None,

        // Shieldbearer
        TauntRoar,
        ShieldBash,
        ShockwaveSlam,

        // Mender
        MendBeam,
        RegenField,
        Stabilize,

        // Bruiser
        Cleave,
        GutHook,
        CorrodeEdge,

        // Siegewright
        BurstVolley,
        BoltTurret,
        MortarPit,

        // Warwright
        RaiseRampart,
        SpikeField,
        SnareCage,

        // Enemies
        Pounce,
        TailSlam,
        WeldBeam,
        RustmawSwipe,

        // Shieldbearer: Juggernaut path rank II
        TitanForm,

        // Shieldbearer paths
        BulwarkBarrier,
        AegisLink,
        IronHide,

        // Mender paths
        Surge,
        SanctuaryPulse,
        Ward,
        Renewal,

        // Bruiser paths
        Eviscerate,
        BladeFlurry,
        SkullCrack,
        HamstringSweep,

        // Siegewright paths
        CorrosiveRound,
        Contagion,
        ScatterShot,
        FragGrenade,

        // Warwright paths
        TremorCharge,
        EarthenBastion,
        Overcharge,
        ArcPylon,

        // Tools
        FieldDressing,
    }

    /// <summary>The five gear slots every Vhorn has: three armour pieces, a weapon and a tool.</summary>
    public enum GearSlot : byte
    {
        Head,
        Chest,
        Legs,
        Weapon,
        Tool,
    }

    /// <summary>What a tool lets its bearer do, whatever their class.</summary>
    public enum ToolKind : byte
    {
        None,
        Hammer,   // builds siege works (Bolt Turret)
        Shovel,   // moves earth (Raise Rampart)
        FieldKit, // field dressings: gets downed kin back up
    }

    /// <summary>Each class picks one of two paths when it trains its first path ability at the War Hall.</summary>
    public enum PathId : byte
    {
        None,
        Bulwark,    // Shieldbearer: shields
        Juggernaut, // Shieldbearer: mitigation and health
        Lifebinder, // Mender: big direct heals
        Warden,     // Mender: wards and heals over time
        Reaver,     // Bruiser: combo points and burst
        Breaker,    // Bruiser: crowd control
        Blight,     // Siegewright: damage over time
        Barrage,    // Siegewright: area damage
        Sapper,     // Warwright: traps and earthworks
        Artificer,  // Warwright: constructs
    }

    /// <summary>What to do with a fallen enemy's remains.</summary>
    public enum SpoilsChoice : byte
    {
        Loot,    // take the gear it dropped
        Scrap,   // break it down for materials
        Essence, // absorb its essence (training currency; restores some mana and stamina)
    }

    public enum AbilityTarget : byte
    {
        Enemy,
        Ally,
        DownedAlly,
        Ground,
        Self,
    }

    public enum ResourceKind : byte
    {
        Scrap,
        Ferrite,
        Stone,
        Fiber,
        Hide,
        Alloy,
    }

    public enum StructureKind : byte
    {
        Rampart,
        BoltTurret,
        MortarPit,
        SpikeField,
        RegenField,
        Building,
        Hatch,
        ArcPylon,
    }

    public enum BuildingKind : byte
    {
        None,
        Stockhouse,
        KinCradle,
        WarHall,
        Smelter,
        SalvageBench,
        SiegeYard,
        PowerHub,
    }

    public enum SquadTask : byte
    {
        Idle,
        Move,
        Attack,
        Gather,
        Return,
        Garrison,
        Recover,
        FallBack,
    }

    public enum GroundType : byte
    {
        Grass,
        Stone,
        CraterBed,
        CraterRim,
        Base,
        Arena,
        Wreckage,
    }

    [System.Flags]
    public enum HitFlags : ushort
    {
        None = 0,
        Melee = 1,
        Ranged = 2,
        Ability = 4,
        DoT = 8,
        NoChain = 16,
        Splash = 32,
        FromStructure = 64,
        Environment = 128,
        Execute = 256,
        Area = 512,      // an area ability (Barrage passive, Killing Field bond)
    }
}
