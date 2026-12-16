using System.Collections.Generic;

namespace Kinforge.Sim
{
    public sealed class AbilityDef
    {
        public AbilityId Id;
        public string Name;
        public float Cooldown;
        public float CastTime;
        public float ChannelTime;
        /// <summary>For melee abilities this is edge-to-edge reach, like basic attacks.</summary>
        public float Range;
        public bool MeleeReach;
        public AbilityTarget Target;
        public DamageType Type;
        public bool Multi;
        public float Power;
        public float Radius;
        public float ArcDeg;
        public float Duration;
        /// <summary>Vhorn only: paid when the cast starts (channels pay ManaPerSecond while they last).</summary>
        public float ManaCost;
        public float ManaPerSecond;
        public float StaminaCost;
        public string Blurb;

        public bool CostsMana => ManaCost > 0f || ManaPerSecond > 0f;
        public bool CostsStamina => StaminaCost > 0f;

        public bool IsChannel => ChannelTime > 0f;
    }

    public static class AbilityDefs
    {
        private static readonly Dictionary<AbilityId, AbilityDef> Defs = new Dictionary<AbilityId, AbilityDef>();

        public static AbilityDef Get(AbilityId id) => Defs[id];

        static AbilityDefs()
        {
            // --- Shieldbearer ---
            Add(new AbilityDef { Id = AbilityId.TauntRoar, StaminaCost = 25f, Name = "Taunt Roar", Cooldown = 14f, CastTime = 0.3f, Target = AbilityTarget.Self, Multi = true, Radius = 7.5f, Duration = Balance.TauntDuration,
                Blurb = "Forces nearby enemies to attack the Shieldbearer." });
            Add(new AbilityDef { Id = AbilityId.ShieldBash, StaminaCost = 20f, Name = "Shield Bash", Cooldown = 9f, CastTime = 0.25f, Range = 1.8f, MeleeReach = true, Target = AbilityTarget.Enemy, Type = DamageType.Kinetic, Power = 22f, Duration = 1.2f,
                Blurb = "Interrupts a cast; short stun." });
            Add(new AbilityDef { Id = AbilityId.ShockwaveSlam, StaminaCost = 30f, Name = "Shockwave Slam", Cooldown = 12f, CastTime = 0.45f, Range = 5f, Target = AbilityTarget.Self, Type = DamageType.Kinetic, Multi = true, Power = 26f, ArcDeg = 75f, Radius = 5f,
                Blurb = "Cone knockback; threat on everything hit." });
            Add(new AbilityDef { Id = AbilityId.TitanForm, ManaCost = 50f, Name = "Titan Form", Cooldown = 55f, CastTime = 0.6f, Target = AbilityTarget.Self, Multi = true, Radius = 8f, Duration = 15f,
                Blurb = "Grows to titan size for 15 s: a living wall that stops charges and shelters kin from fire." });
            // Bulwark (shields)
            Add(new AbilityDef { Id = AbilityId.BulwarkBarrier, StaminaCost = 20f, Name = "Bulwark Barrier", Cooldown = 16f, CastTime = 0.2f, Target = AbilityTarget.Self, Power = 0.18f, Duration = 8f,
                Blurb = "Shields itself for 18% of its health for 8 s. Shields soak hits before they can wound." });
            Add(new AbilityDef { Id = AbilityId.AegisLink, ManaCost = 25f, Name = "Aegis Link", Cooldown = 15f, CastTime = 0.3f, Range = 12f, Target = AbilityTarget.Ally, Multi = true, Power = 0.1f, Duration = 8f,
                Blurb = "Throws its shield's strength over the two most threatened kin (10% of its own health each)." });
            // Juggernaut (mitigation and health)
            Add(new AbilityDef { Id = AbilityId.IronHide, StaminaCost = 25f, Name = "Iron Hide", Cooldown = 18f, CastTime = 0.1f, Target = AbilityTarget.Self, Power = 0.4f, Duration = 6f,
                Blurb = "Takes 40% less damage for 6 s." });

            // --- Mender ---
            Add(new AbilityDef { Id = AbilityId.MendBeam, ManaPerSecond = 6f, Name = "Mend Beam", Cooldown = 0.6f, CastTime = 0.1f, ChannelTime = 2f, Range = 14f, Target = AbilityTarget.Ally, Power = 30f,
                Blurb = "Channelled heal on one ally; needs line of sight." });
            Add(new AbilityDef { Id = AbilityId.RegenField, ManaCost = 35f, Name = "Regen Field", Cooldown = 18f, CastTime = 0.4f, Range = 12f, Target = AbilityTarget.Ground, Multi = true, Power = 9f, Radius = 5f, Duration = 8f,
                Blurb = "Heals allies inside over time." });
            Add(new AbilityDef { Id = AbilityId.Stabilize, ManaCost = 30f, Name = "Stabilize", Cooldown = 14f, CastTime = 0.1f, ChannelTime = 1.5f, Range = 10f, Target = AbilityTarget.DownedAlly,
                Blurb = "Gets a downed ally back up mid-fight (as Injured)." });
            // Lifebinder (big direct heals)
            Add(new AbilityDef { Id = AbilityId.Surge, ManaCost = 30f, Name = "Surge", Cooldown = 7f, CastTime = 0.4f, Range = 14f, Target = AbilityTarget.Ally, Power = 95f,
                Blurb = "A big instant heal on one ally." });
            Add(new AbilityDef { Id = AbilityId.SanctuaryPulse, ManaCost = 45f, Name = "Sanctuary Pulse", Cooldown = 20f, CastTime = 0.6f, Target = AbilityTarget.Self, Multi = true, Radius = 9f, Power = 55f,
                Blurb = "Heals every ally within 9 m." });
            // Warden (wards and heals over time)
            Add(new AbilityDef { Id = AbilityId.Ward, ManaCost = 25f, Name = "Ward", Cooldown = 9f, CastTime = 0.2f, Range = 14f, Target = AbilityTarget.Ally, Power = 80f, Duration = 10f,
                Blurb = "Wraps an ally in a ward that soaks 80 damage (and the wounds it would leave)." });
            Add(new AbilityDef { Id = AbilityId.Renewal, ManaCost = 35f, Name = "Renewal", Cooldown = 16f, CastTime = 0.4f, Range = 14f, Target = AbilityTarget.Ally, Multi = true, Power = 10f, Duration = 10f,
                Blurb = "Heals up to three hurt allies over 10 s." });

            // --- Bruiser ---
            Add(new AbilityDef { Id = AbilityId.Cleave, StaminaCost = 30f, Name = "Cleave", Cooldown = 7f, CastTime = 0.3f, Range = 2.2f, MeleeReach = true, Target = AbilityTarget.Enemy, Type = DamageType.Kinetic, Multi = true, Power = 30f, ArcDeg = 140f,
                Blurb = "Hits everything in the swing arc." });
            Add(new AbilityDef { Id = AbilityId.GutHook, StaminaCost = 20f, Name = "Gut Hook", Cooldown = 11f, CastTime = 0.3f, Range = 9f, Target = AbilityTarget.Enemy, Type = DamageType.Kinetic, Power = 12f, Duration = 5f,
                Blurb = "Pulls the target in; causes bleeding." });
            Add(new AbilityDef { Id = AbilityId.CorrodeEdge, ManaCost = 15f, Name = "Corrode Edge", Cooldown = 10f, CastTime = 0.3f, Range = 1.9f, MeleeReach = true, Target = AbilityTarget.Enemy, Type = DamageType.Corrosive, Power = 18f,
                Blurb = "Corrosive strike that strips armour." });
            // Reaver (combo points and burst)
            Add(new AbilityDef { Id = AbilityId.Eviscerate, StaminaCost = 20f, Name = "Eviscerate", Cooldown = 3f, CastTime = 0.2f, Range = 1.9f, MeleeReach = true, Target = AbilityTarget.Enemy, Type = DamageType.Kinetic, Power = 15f,
                Blurb = "Finisher: spends every combo point (3+) for 15 + 22 damage per point." });
            Add(new AbilityDef { Id = AbilityId.BladeFlurry, StaminaCost = 30f, Name = "Blade Flurry", Cooldown = 24f, CastTime = 0.1f, Target = AbilityTarget.Self, Power = 0.4f, Duration = 8f,
                Blurb = "Attacks 40% faster for 8 s, and every hit builds an extra combo point." });
            // Breaker (crowd control)
            Add(new AbilityDef { Id = AbilityId.SkullCrack, StaminaCost = 20f, Name = "Skull Crack", Cooldown = 10f, CastTime = 0.25f, Range = 1.9f, MeleeReach = true, Target = AbilityTarget.Enemy, Type = DamageType.Kinetic, Power = 32f, Duration = 2f,
                Blurb = "Stuns the target for 2 s (interrupts casts)." });
            Add(new AbilityDef { Id = AbilityId.HamstringSweep, StaminaCost = 25f, Name = "Hamstring Sweep", Cooldown = 14f, CastTime = 0.3f, Range = 2.4f, MeleeReach = true, Target = AbilityTarget.Enemy, Type = DamageType.Kinetic, Multi = true, Power = 20f, ArcDeg = 140f, Duration = 5f,
                Blurb = "Sweeps the legs of everything in front: roots for 1 s, then slows by half for 5 s." });

            // --- Siegewright (Bolt Turret comes with a hammer) ---
            Add(new AbilityDef { Id = AbilityId.BurstVolley, StaminaCost = 25f, Name = "Burst Volley", Cooldown = 11f, CastTime = 0.2f, Range = 18f, Target = AbilityTarget.Enemy, Type = DamageType.Kinetic, Power = 26f,
                Blurb = "Three heavy rifle shots in quick succession." });
            Add(new AbilityDef { Id = AbilityId.BoltTurret, ManaCost = 30f, Name = "Bolt Turret", Cooldown = 18f, CastTime = 0.8f, Range = 7f, Target = AbilityTarget.Ground, Type = DamageType.Kinetic, Power = 10f, Radius = 16f, Duration = 30f,
                Blurb = "Auto-firing emplacement that hits one target at a time." });
            Add(new AbilityDef { Id = AbilityId.MortarPit, ManaCost = 45f, Name = "Mortar Pit", Cooldown = 24f, CastTime = 1f, Range = 7f, Target = AbilityTarget.Ground, Type = DamageType.Thermal, Multi = true, Power = 24f, Radius = 26f, Duration = 25f,
                Blurb = "Arcing artillery that lobs burning shells over walls." });
            // Blight (damage over time)
            Add(new AbilityDef { Id = AbilityId.CorrosiveRound, ManaCost = 20f, Name = "Corrosive Round", Cooldown = 8f, CastTime = 0.3f, Range = 18f, Target = AbilityTarget.Enemy, Type = DamageType.Corrosive, Power = 15f, Duration = 8f,
                Blurb = "A round that eats through plate: strips armour on impact, then 9 corrosive damage a second for 8 s." });
            Add(new AbilityDef { Id = AbilityId.Contagion, ManaCost = 35f, Name = "Contagion", Cooldown = 18f, CastTime = 0.5f, Range = 16f, Target = AbilityTarget.Ground, Type = DamageType.Corrosive, Multi = true, Power = 7f, Radius = 5f, Duration = 10f,
                Blurb = "A cloud of acid: every enemy inside corrodes for 7 a second for 10 s." });
            // Barrage (area damage)
            Add(new AbilityDef { Id = AbilityId.ScatterShot, StaminaCost = 20f, Name = "Scatter Shot", Cooldown = 7f, CastTime = 0.25f, Range = 10f, Target = AbilityTarget.Enemy, Type = DamageType.Kinetic, Multi = true, Power = 34f, ArcDeg = 45f,
                Blurb = "A cone of shot: hits everything within 10 m in front." });
            Add(new AbilityDef { Id = AbilityId.FragGrenade, StaminaCost = 25f, Name = "Frag Grenade", Cooldown = 14f, CastTime = 0.4f, Range = 14f, Target = AbilityTarget.Ground, Type = DamageType.Kinetic, Multi = true, Power = 62f, Radius = 4f,
                Blurb = "Thrown charge: 62 damage to everything within 4 m and knocks them back." });

            // --- Warwright (Raise Rampart comes with a shovel) ---
            Add(new AbilityDef { Id = AbilityId.RaiseRampart, ManaCost = 25f, Name = "Raise Rampart", Cooldown = 14f, CastTime = 0.6f, Range = 12f, Target = AbilityTarget.Ground, Power = 400f, Radius = 2.5f, Duration = 25f,
                Blurb = "Pushes up a wall that blocks movement and shots for both sides." });
            Add(new AbilityDef { Id = AbilityId.SpikeField, ManaCost = 20f, Name = "Spike Field", Cooldown = 16f, CastTime = 0.5f, Range = 12f, Target = AbilityTarget.Ground, Type = DamageType.Kinetic, Multi = true, Power = 7f, Radius = 4f, Duration = 12f,
                Blurb = "Barbs that slow and wound; funnels chargers into the tank." });
            Add(new AbilityDef { Id = AbilityId.SnareCage, ManaCost = 25f, Name = "Snare Cage", Cooldown = 14f, CastTime = 0.3f, Range = 12f, Target = AbilityTarget.Enemy, Duration = 3.5f,
                Blurb = "Locks one enemy in place." });
            // Sapper (traps and earthworks)
            Add(new AbilityDef { Id = AbilityId.TremorCharge, ManaCost = 25f, Name = "Tremor Charge", Cooldown = 14f, CastTime = 0.5f, Range = 12f, Target = AbilityTarget.Ground, Type = DamageType.Kinetic, Multi = true, Power = 42f, Radius = 4f, Duration = 1.5f,
                Blurb = "A buried charge: 42 damage within 4 m and roots everything hit for 1.5 s." });
            Add(new AbilityDef { Id = AbilityId.EarthenBastion, ManaCost = 40f, Name = "Earthen Bastion", Cooldown = 30f, CastTime = 0.8f, Range = 12f, Target = AbilityTarget.Ground, Power = 700f, Radius = 4f, Duration = 30f,
                Blurb = "Raises a long, thick earthwork (8 m, 700 health) that lasts 30 s." });
            // Artificer (constructs)
            Add(new AbilityDef { Id = AbilityId.Overcharge, ManaCost = 25f, Name = "Overcharge", Cooldown = 16f, CastTime = 0.3f, Target = AbilityTarget.Self, Multi = true, Radius = 14f, Power = 0.3f, Duration = 8f,
                Blurb = "Overcharges the kin-band's works within 14 m: they fire 50% faster for 8 s and are 30% repaired." });
            Add(new AbilityDef { Id = AbilityId.ArcPylon, ManaCost = 35f, Name = "Arc Pylon", Cooldown = 22f, CastTime = 0.8f, Range = 7f, Target = AbilityTarget.Ground, Type = DamageType.Arc, Power = 11f, Radius = 12f, Duration = 25f,
                Blurb = "A pylon that zaps the nearest enemy every 1.2 s; arc chains to two more." });

            // --- Tools (any class can carry one) ---
            Add(new AbilityDef { Id = AbilityId.FieldDressing, StaminaCost = 15f, Name = "Field Dressing", Cooldown = 30f, CastTime = 0.1f, ChannelTime = 2.5f, Range = 6f, Target = AbilityTarget.DownedAlly,
                Blurb = "Field kit: binds a downed ally's wounds and gets them up (as Injured, at a quarter health)." });

            // --- Enemies ---
            Add(new AbilityDef { Id = AbilityId.Pounce, Name = "Pounce", Cooldown = 10f, CastTime = 0.35f, Range = 10f, Target = AbilityTarget.Enemy, Type = DamageType.Kinetic, Power = 30f, Duration = 0.4f,
                Blurb = "Leaps onto a soft target." });
            Add(new AbilityDef { Id = AbilityId.TailSlam, Name = "Tail Slam", Cooldown = 9f, CastTime = 1f, Range = 4.5f, Target = AbilityTarget.Enemy, Type = DamageType.Kinetic, Multi = true, Power = 55f, ArcDeg = 110f, Radius = 4.5f,
                Blurb = "Telegraphed cone slam with knockback." });
            Add(new AbilityDef { Id = AbilityId.WeldBeam, Name = "Weld Beam", Cooldown = 0.5f, CastTime = 0.1f, ChannelTime = 2f, Range = 10f, Target = AbilityTarget.Ally, Power = 16f,
                Blurb = "Welds an ally's plating back on." });
            Add(new AbilityDef { Id = AbilityId.RustmawSwipe, Name = "Plated Swipe", Cooldown = 2.4f, CastTime = 0.7f, Range = 2.6f, MeleeReach = true, Target = AbilityTarget.Enemy, Type = DamageType.Kinetic, Multi = true, Power = Balance.RustmawSwipe, ArcDeg = 110f,
                Blurb = "Wide swipe in front." });
        }

        private static void Add(AbilityDef def) => Defs[def.Id] = def;

        /// <summary>Re-reads the ability numbers that are balance-lab knobs.</summary>
        public static void Refresh()
        {
            Defs[AbilityId.RustmawSwipe].Power = Balance.RustmawSwipe;
        }
    }
}
