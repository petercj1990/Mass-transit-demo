namespace Kinforge.Sim
{
    /// <summary>
    /// Every tunable number that is not a per-unit stat lives here, so playtest feedback can be
    /// turned into edits in one place. "Starting value" in the design doc maps to these defaults.
    /// The `static` (not `const`) ones are balance-lab knobs (see Tuning): they can be changed at runtime.
    /// </summary>
    public static class Balance
    {
        // --- Simulation -------------------------------------------------------------------------
        public const float TickRate = 20f;
        public const float Dt = 1f / TickRate;
        public const int ThinkInterval = 5; // AI re-scores options 4x per second
        public const int MapSize = 240;

        // --- Squads -----------------------------------------------------------------------------
        public const float EngageRadius = 18f;      // enemies this close pull a squad into combat
        public const float CombatEndDelay = 4f;     // seconds with no engaged enemies before a fight ends
        public const float SquadSight = 18f;
        public const float BaseSight = 30f;
        public const float TurretSight = 12f;
        public const float BaseRadius = 16f;        // inside this: deposit, bank Doctrine XP, rest bonus
        public const int StartingSquads = 1;
        public const int MaxWarHallLevel = 2;       // level 2 teaches the rank II path abilities

        // --- Levels: earned in the field, from kills ---------------------------------------------
        // Cumulative XP to reach levels 1..10.
        public static readonly int[] LevelXp = { 0, 30, 75, 140, 225, 330, 460, 620, 810, 1030 };
        public const int MaxLevel = 10;
        public static float LevelXpPerKill = 10f;    // times the enemy's XP value, more for tougher camps
        public static float LevelHealth = 0.03f;     // max health per level above 1
        public static float LevelResource = 0.05f;   // max mana and stamina per level above 1
        public static float LevelPower = 0.02f;      // damage and healing per level above 1
        public static float LevelUpWoundHeal = 0.25f; // each level gained closes this share of a Vhorn's wounds...
        public static float LevelUpRestore = 0.25f;   // ...and gives back this share of its max mana and stamina

        // --- Training: new abilities are learned at the War Hall, while garrisoned ---------------
        public const int SharedLevel = 2;           // each class's third ability
        public const int Rank1Level = 3;            // first ability of a path (choosing it commits the unit)
        public const int Rank2Level = 6;            // second path ability (needs War Hall level 2)
        public static int SharedEssence = 8;
        public static int Rank1Essence = 20;
        public static int Rank2Essence = 40;
        public static int RespecEssence = 15;        // forget a path to pick the other one
        public const float SharedTrainSeconds = 8f;
        public const float Rank1TrainSeconds = 12f;
        public const float Rank2TrainSeconds = 18f;

        // --- Spoils: what to do with what you kill ------------------------------------------------
        public const float SpoilsRange = 30f;       // remains this close to the kin-band can be looted out of combat
        public const float SpoilsAbandon = 50f;     // remains rot once the kin-band walks this far away...
        public const float SpoilsLinger = 12f;      // ...for this long
        public const float SpoilsExpire = 180f;
        public const int PackSize = 8;              // items the kin-band can carry; the stash at home is unlimited
        public const int ItemsPerMob = 3;           // a mob's spoils keep at most this many pieces of gear (the best)

        // --- Deep runs: a hidden luck that grows the longer the kin-band stays out ----------------
        public static float DeepLuckPerMinute = 0.03f;  // luck gained per minute away from home...
        public static float DeepLuckCap = 0.6f;         // ...up to this (20 minutes out)
        public static float ExceptionalBase = 0.02f;    // chance a piece of gear is exceptional, plus...
        public static float ExceptionalPerLuck = 0.4f;  // ...this much per point of luck
        public static float ExceptionalMul = 1.5f;      // an exceptional piece's stats and affix
        public static float SurgePerLuck = 0.5f;        // chance per point of luck that a mob's essence doubles
        public static float EssencePerXp = 5f;       // essence per enemy XP value
        public static float EssenceRestore = 0.12f;  // absorbing essence restores this share of mana and stamina
        public static float ScrapYield = 1.5f;       // scrapping yields this much more than the old automatic loot
        public static float TierYield = 0.5f;        // per camp tier above 1: more essence, scrap and XP

        // --- Gear ---------------------------------------------------------------------------------
        public static readonly float[] AffixPower = { 0f, 0.10f, 0.18f, 0.28f };   // path affix by item tier
        public static float ToolPowerPerTier = 0.3f;
        public const float HeadShare = 0.2f, ChestShare = 0.47f, LegsShare = 0.33f; // armour piece split of a full set

        // --- Path passives (only for units on that path; gear affixes add to them) ----------------
        public static float BulwarkShield = 0.2f;     // shields cast
        public static float JuggernautHealth = 0.1f;  // max health (and +10 armour)
        public static float JuggernautArmor = 10f;
        public static float JuggernautSize = 1.2f;      // a Juggernaut's body: wider (blocks more of the field)...
        public static float JuggernautMass = 2f;        // ...heavier (knockbacks move it less)...
        public static float JuggernautSteadfast = 0.6f; // ...and stuns, roots and slows on it are this much shorter
        public static float JuggernautBrace = 0.35f;    // hits from large enemies (Rockbacks, Rustmaw) on a Juggernaut are this much weaker
        public static float BulwarkTauntReach = 2f;     // Taunt Roar reaches this much further for small enemies...
        public static float BulwarkTauntHold = 0.5f;    // ...and holds them this much longer
        public static float BulwarkAuraDps = 5f;       // a weak aura around a Bulwark in combat (before level and weapon)
        public static float BulwarkAuraRadius = 3.5f;
        public const float SmallEnemyMass = 2f;         // enemies lighter than this count as small (not Rockbacks or Rustmaw)
        public static float LifebinderHeal = 0.15f;   // direct heals
        public static float WardenWard = 0.2f;        // wards, heals over time and Regen Field
        public static float ReaverFinisher = 0.15f;   // finisher damage
        public static float BreakerControl = 0.25f;   // stun, root and slow durations
        public static float BlightDot = 0.25f;        // damage over time
        public static float BarrageArea = 0.15f;      // area ability damage
        public static float SapperWorks = 0.4f;       // rampart and spike field health and duration
        public static float ArtificerWorks = 0.4f;    // turret, mortar and pylon damage and health
        public const int MaxCombo = 5;

        // --- Bonds: two paths that work together give the whole kin-band a bonus ------------------
        public static float BondAnvil = 0.2f;         // Juggernaut + Breaker: damage to stunned or rooted enemies
        public static float BondShieldwall = 0.3f;    // Bulwark + Warden: all shields
        public static float BondOpenWounds = 0.15f;   // Reaver + Blight: damage to enemies with a DoT
        public static float BondKillingField = 0.25f; // Barrage + Sapper: area damage to slowed or rooted enemies
        public static float BondMendedSteel = 0.25f;  // Lifebinder + Juggernaut: healing on the Shieldbearer
        public static float BondSiegeLine = 0.25f;    // Artificer + Barrage: construct damage

        // --- Direct control (WASD / gamepad steering) ----------------------------------------------
        public const float SteerTimeout = 0.3f;     // steering input older than this is treated as released
        public const float SteerLeash = 5f;         // the banner slows when it gets this far ahead of the squad

        // --- Mana and stamina ----------------------------------------------------------------------
        // Regeneration as a fraction of the maximum per second.
        public static float ManaRegenCombat = 0.025f;
        public static float ManaRegenOutOfCombat = 0.05f;
        public static float ManaRegenResting = 0.12f;
        public const float ManaRegenGarrison = 0.3f;
        public static float StaminaRegenCombat = 0.08f;
        public static float StaminaRegenOutOfCombat = 0.2f;
        public const float StaminaRegenResting = 0.3f;
        public const float StaminaRegenDelay = 1f;      // seconds after exertion before stamina comes back in a fight
        public static float ExhaustedFraction = 0.12f;   // below this much stamina a Vhorn is exhausted
        public const float ExhaustedSpeedMul = 0.8f;
        public const float ExhaustedAttackMul = 1.3f;   // attack cooldown
        public const float DodgeStamina = 12f;
        public const float ReservePenalty = 60f;        // utility lost per unit of reserve an ability would dig into

        // --- Wounds: damage that only resting at base heals --------------------------------------
        public static float WoundFraction = 0.1f;        // share of damage taken that becomes lasting wounds
        public static float MaxWound = 0.75f;            // wounds never take more than this share of max health
        public static float DownWound = 0.15f;           // extra wounds for being downed
        // Wounds by class (times the two above): the tank soaks them, damage dealers wound a little faster,
        // and the Mender worst of all, so keeping the healer out of harm's way is its own decision.
        public static float TankWounds = 0.5f;
        public static float DpsWounds = 1.25f;           // Bruiser and Siegewright
        public static float HealerWounds = 1.75f;
        public static float WarwrightWounds = 1f;
        public static float WoundHealGarrison = 0.08f;   // wound fraction healed per second while garrisoned
        public static float WoundHealAtBase = 0.03f;     // ...while resting or idle inside the base

        // --- Injury, death and rebirth -----------------------------------------------------------
        public const float InjuredMaxHpMul = 0.8f;  // design doc starting value: 20% less
        public const float InjuredSpeedMul = 0.8f;
        public const float RiseHpFraction = 0.3f;   // downed units rise with this much health when a fight ends
        public const float StabilizeHpFraction = 0.4f;
        public const float RestSecondsToClearInjury = 18f;
        public static float RestHealPerSecond = 0.035f; // fraction of max health
        public const float RestBaseMultiplier = 3f;    // resting while garrisoned
        public const float RestMenderBonus = 0.5f;
        public const float OutOfCombatRegen = 0.006f;
        public const bool DeathLosesUnbankedDoctrine = true; // design doc "proposed extra cost"
        public const float RegrowSeconds = 20f;
        public const float StarvedRegrowMul = 2f;      // regrowth the stockpile can't pay for still happens, this much slower
        public const float WipeRecallSeconds = 6f;     // with nobody left standing, the clan carries the kin-cores home

        // --- Combat ------------------------------------------------------------------------------
        public const float ArmorConstant = 100f;       // kinetic damage * 100 / (100 + armor)
        public const float ShredPerStack = 12f;
        public const int MaxShredStacks = 5;
        public const float BurnFraction = 0.12f;       // of the hit, per second, for 3 s
        public const float BurnDuration = 3f;
        public const int CryoStacksToFreeze = 4;
        public const float CryoSlowPerStack = 0.12f;
        public const float FreezeDuration = 1.6f;
        public const float ArcChainFraction = 0.5f;
        public const float ArcChainRange = 4.5f;
        public const int ArcChainTargets = 2;
        public const float HighGroundBonus = 0.15f;
        public const float HighGroundHeight = 1.2f;
        public static float HealThreatFactor = 0.45f;  // healing adds this much threat on every engaged enemy
        public const float TauntDuration = 4f;
        public static float WeaponTierDamage = 0.35f;  // per gear tier above scrap
        public static float ArmorTierHealth = 0.30f;
        public static float ArmorTierArmor = 15f;
        public static float MenderTierHeal = 0.25f;
        public const float LoadSpeedPenalty = 0.35f;  // fully loaded squads move this much slower
        public const float LoadAttackPenalty = 0.3f;  // and attack this much slower ("fights badly")

        // --- Titan Form (Shieldbearer slot 4) ---------------------------------------------------
        // Every modifier scales with the 0..1 grow ramp, so a unit that never grows is unchanged.
        public const float TitanScale = 1.6f;          // body radius multiplier (0.75 m -> 1.2 m)
        public const float TitanHeightMul = 1.7f;      // visual height (2.3 m -> 3.9 m, taller than Rustmaw)
        public const float TitanRampSeconds = 0.5f;
        public static float TitanHpMul = 1.35f;         // max health; the health fraction is kept when growing or shrinking
        public static float TitanArmor = 20f;
        public const float TitanMass = 9f;             // body-block and knockback weight (normally 3.5)
        public const float TitanThreatMul = 1.5f;
        public const float TitanSpeedMul = 0.8f;
        public const float TitanAttackMul = 1.3f;      // basic attacks only
        public const float TitanStunMul = 0.5f;
        public const float TitanTauntBonus = 2f;       // Taunt Roar reach while grown
        public const float TitanChallengeSeconds = 2f; // growing taunts nearby enemies this long
        public const float TitanShieldReach = 0.5f;    // enemy shots passing this close to a Titan hit it instead
        public const float TitanLoomReach = 1.5f;      // ground enemies this close to a Titan move slower
        public const float TitanLoomSlow = 0.3f;
        public static float TitanShelterMul = 0.3f;     // fire-wave damage to kin in a Titan's shadow
        public const float TitanShelterDepth = 3f;
        public const float TitanShelterPad = 0.3f;
        public const int TitanShelterCap = 3;          // kin each Titan can shelter per blast
        public static float TitanClashStagger = 2f;     // a rampart crash staggers Rustmaw 4 s
        public const float TitanClashVents = 2.5f;
        public const float TitanClashImmunity = 20f;   // Rustmaw can be clashed at most once per 20 s
        public const float TitanOutOfCombat = 2f;      // the form ends this soon after a fight
        public const float TitanMarching = 0.5f;       // or when the squad marches off
        public const float TitanStuckSeconds = 2f;     // wedged against a wall this long: shrink so the tank can get through
        public const float TitanRoom = 1.4f;           // clear ground needed around the tank to grow
        public const float TitanFizzleCooldown = 3f;
        public const float TitanCastCooldown = 1f;     // cooldown while casting; the full cooldown starts when it grows

        // --- Rustmaw, tuned for one kin-band ------------------------------------------------------
        public static float RustmawHp = 18000f;
        public static float RustmawSwipe = 80f;
        public static float RustmawChargeHit = 105f;
        public static float RustmawEruption = 75f;
        public static float RustmawBlast = 120f;
        public static int RustmawHoundsPerWave = 3;
        public static float RustmawEnrageAfter = 90f;    // seconds into a phase before its damage ramps

        // --- Engineers ---------------------------------------------------------------------------
        public const int MaxTurretsPerSquad = 2;
        public const int MaxMortarsPerSquad = 1;
        public const int MaxRampartsPerSquad = 4;
        public const int MaxSpikeFieldsPerSquad = 2;
        public const int MaxPylonsPerSquad = 1;

        // --- Doctrine -----------------------------------------------------------------------------
        // Cumulative XP needed for tiers 1..5. Recruits start at tier 0 ("no Doctrine").
        public static readonly float[] DoctrineTierXp = { 0f, 15f, 60f, 150f, 320f, 600f };
        public const float DoctrineXpPerSecond = 1f;
        public const float DoctrineKillXp = 3f;
        public const float DoctrineWinMul = 1.25f;
        public const float DoctrineLossMul = 0.6f;
        public const float DoctrineSuitMul = 1.3f;
        public const float BossXpBurst = 120f;

        // --- Instinct (bounded evolution strategy) ----------------------------------------------
        public const float InstinctSigma = 0.3f;       // perturbation, as a fraction of the half-width allowed by Doctrine
        public const float InstinctLearningRate = 0.8f;
        public const float InstinctBaselineRate = 0.3f;

        // --- Economy ------------------------------------------------------------------------------
        public const float GatherRate = 1f;            // units per second per Vhorn
        public const float WarwrightQuarryBonus = 1.5f; // Warwrights quarry stone and ferrite faster
        public const float SmeltSeconds = 4f;          // 2 ferrite -> 1 alloy
        public const float GatherReturnFraction = 0.9f;

        // --- World director -----------------------------------------------------------------------
        public const float MeteorMinInterval = 75f;
        public const float MeteorMaxInterval = 115f;
        public const float MeteorWarning = 3.5f;
        public const float MeteorRadius = 5f;
        public static float MeteorDamage = 90f;
        public const float CampRespawnSeconds = 240f;
        public static float EnemyHealthMul = 1f;      // balance-lab knobs: every enemy but Rustmaw
        public static float EnemyDamageMul = 1f;
        public static float DropChanceMul = 1f;       // chance a body dropped gear
        public static float CampTierMight = 0.3f;      // enemies in tier 2 and 3 camps (and later war parties) have this much more health and damage per tier
        public const float WarPartyFirstAt = 540f;
        public const float WarPartyInterval = 300f;
    }
}
