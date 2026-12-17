using System;
using System.Collections.Generic;

namespace Kinforge.Sim
{
    /// <summary>What each ability does when its cast completes.</summary>
    public static class AbilitySystem
    {
        public static void Resolve(World w, Unit u, AbilityId id, int targetId, Vec2 point, Vec2 dir)
        {
            var hits = w.AbilityScratch;
            var def = AbilityDefs.Get(id);
            Faction hostile = u.Faction == Faction.Player ? Faction.Enemy : Faction.Player;
            var target = w.FindUnit(targetId);
            float power = def.Power * (u.IsPlayer ? u.DamageMultiplier : 1f);

            switch (id)
            {
                case AbilityId.TauntRoar:
                {
                    float reach = Titan.TauntRadius(u, def);
                    // A Bulwark's roar carries further for small enemies and holds them longer.
                    bool bulwark = u.Spec == PathId.Bulwark;
                    float smallReach = bulwark ? reach + Balance.BulwarkTauntReach : reach;
                    w.QueryUnits(u.Pos, smallReach, hostile, hits);
                    foreach (var e in hits)
                    {
                        bool small = Combat.IsSmall(e);
                        if (!small && Vec2.Distance(e.Pos, u.Pos) > reach + e.Radius) continue;
                        Combat.Taunt(w, e, u, bulwark && small ? def.Duration * (1f + Balance.BulwarkTauntHold) : def.Duration);
                    }
                    w.Emit(SimEventType.AbilityImpact, u.Id, 0, u.Pos, smallReach, def.Type, id);
                    break;
                }
                case AbilityId.ShieldBash:
                    if (target != null && target.IsTargetable)
                    {
                        bool wasCasting = target.Action == UnitAction.Casting || target.Action == UnitAction.Channel;
                        Combat.Deal(w, u, target, power, def.Type, HitFlags.Melee | HitFlags.Ability);
                        if (target.IsActive) Combat.Stun(w, target, def.Duration);
                        if (wasCasting && u.Fight != null) u.Fight.Interrupts++;
                        w.Emit(SimEventType.AbilityImpact, u.Id, target.Id, target.Pos, 0f, def.Type, id);
                    }
                    break;
                case AbilityId.ShockwaveSlam:
                {
                    Vec2 face = dir.LengthSq > 0.001f ? dir.Normalized : Vec2.FromAngle(u.Facing);
                    ConeHits(w, u.Pos, face, def.Radius + u.Radius, def.ArcDeg, hostile, hits);
                    foreach (var e in hits.ToArray())
                    {
                        Combat.Deal(w, u, e, power, def.Type, HitFlags.Melee | HitFlags.Ability);
                        Combat.Knockback(w, e, e.Pos - u.Pos, 3f);
                    }
                    w.Emit(SimEventType.AbilityImpact, u.Id, 0, u.Pos + face * 2.5f, def.Radius, def.Type, id);
                    break;
                }
                case AbilityId.TitanForm:
                    Titan.Begin(w, u);
                    break;
                case AbilityId.RegenField:
                    StructureSystem.SpawnField(w, u, StructureKind.RegenField, point);
                    w.Emit(SimEventType.AbilityImpact, u.Id, 0, point, def.Radius, def.Type, id);
                    break;
                case AbilityId.Cleave:
                {
                    Vec2 face = Vec2.FromAngle(u.Facing);
                    ConeHits(w, u.Pos, face, u.Radius + def.Range + 0.9f, def.ArcDeg, hostile, hits);
                    int n = hits.Count;
                    foreach (var e in hits.ToArray()) Combat.Deal(w, u, e, power, def.Type, HitFlags.Melee | HitFlags.Ability | HitFlags.Area);
                    if (u.Spec == PathId.Reaver && n > 0) ActionSystem.AddCombo(u, n >= 3 ? 2 : 1);
                    w.Emit(SimEventType.AbilityImpact, u.Id, n, u.Pos + face * 1.5f, def.Range, def.Type, id);
                    break;
                }
                case AbilityId.GutHook:
                    if (target != null && target.IsTargetable)
                    {
                        Combat.Deal(w, u, target, power, def.Type, HitFlags.Ability | HitFlags.Ranged);
                        if (target.IsActive)
                        {
                            target.Status.BleedDps = Math.Max(target.Status.BleedDps, 6f * u.DamageMultiplier);
                            target.Status.BleedTime = def.Duration;
                            target.Status.BleedSource = u.Id;
                            if (target.Def.Mass < 4f)
                            {
                                Vec2 to = u.Pos - target.Pos;
                                float pull = Math.Max(0f, to.Length - (u.Radius + target.Radius + 0.5f));
                                Combat.Knockback(w, target, to, pull, 0.35f);
                            }
                            if (u.Fight != null) u.Fight.CcSeconds += 0.5f;
                        }
                        w.Emit(SimEventType.AbilityImpact, u.Id, target.Id, target.Pos, 0f, def.Type, id);
                    }
                    break;
                case AbilityId.CorrodeEdge:
                    if (target != null && target.IsTargetable)
                    {
                        Combat.Deal(w, u, target, power, def.Type, HitFlags.Melee | HitFlags.Ability);
                        if (target.IsActive)
                        {
                            target.Status.ShredStacks = Math.Min(Balance.MaxShredStacks, target.Status.ShredStacks + 2);
                            target.Status.ShredTime = 8f;
                        }
                        w.Emit(SimEventType.AbilityImpact, u.Id, target.Id, target.Pos, 0f, def.Type, id);
                    }
                    break;
                case AbilityId.BoltTurret:
                    StructureSystem.SpawnTurret(w, u, point);
                    break;
                case AbilityId.MortarPit:
                    StructureSystem.SpawnMortar(w, u, point);
                    break;
                case AbilityId.RaiseRampart:
                {
                    Vec2 along = dir.LengthSq > 0.001f ? dir.Normalized : Vec2.FromAngle(u.Facing).Right;
                    StructureSystem.SpawnRampart(w, u, point, along);
                    w.Emit(SimEventType.AbilityImpact, u.Id, 0, point, 2.5f, def.Type, id);
                    break;
                }

                // --- Shieldbearer paths ---
                case AbilityId.BulwarkBarrier:
                    Combat.ApplyShield(w, u, u, u.MaxHp * def.Power * (1f + u.PathPower(PathId.Bulwark)), def.Duration);
                    w.Emit(SimEventType.AbilityImpact, u.Id, u.Id, u.Pos, 1.5f, def.Type, id);
                    break;
                case AbilityId.AegisLink:
                {
                    float amount = u.MaxHp * def.Power * (1f + u.PathPower(PathId.Bulwark));
                    foreach (var a in MostThreatened(w, u, def.Range, 2)) Combat.ApplyShield(w, u, a, amount, def.Duration);
                    w.Emit(SimEventType.AbilityImpact, u.Id, 0, u.Pos, def.Range, def.Type, id);
                    break;
                }
                case AbilityId.IronHide:
                    u.DrPct = def.Power;
                    u.DrTime = def.Duration;
                    w.Emit(SimEventType.AbilityImpact, u.Id, u.Id, u.Pos, 1.5f, def.Type, id);
                    break;

                // --- Mender paths ---
                case AbilityId.Surge:
                    if (target != null && target.Life == LifeState.Active)
                    {
                        Combat.Heal(w, u, target, def.Power * (1f + u.PathPower(PathId.Lifebinder)));
                        w.Emit(SimEventType.AbilityImpact, u.Id, target.Id, target.Pos, 1.5f, def.Type, id);
                    }
                    break;
                case AbilityId.SanctuaryPulse:
                {
                    w.QueryUnits(u.Pos, def.Radius, u.Faction, hits);
                    float amount = def.Power * (1f + u.PathPower(PathId.Lifebinder));
                    foreach (var a in hits.ToArray()) Combat.Heal(w, u, a, amount);
                    w.Emit(SimEventType.AbilityImpact, u.Id, 0, u.Pos, def.Radius, def.Type, id);
                    break;
                }
                case AbilityId.Ward:
                    if (target != null && target.Life == LifeState.Active)
                    {
                        Combat.ApplyShield(w, u, target, def.Power * (1f + u.PathPower(PathId.Warden)) * u.HealMultiplier, def.Duration);
                        w.Emit(SimEventType.AbilityImpact, u.Id, target.Id, target.Pos, 1.5f, def.Type, id);
                    }
                    break;
                case AbilityId.Renewal:
                {
                    float hps = def.Power * (1f + u.PathPower(PathId.Warden));
                    int given = 0;
                    if (target != null && target.Life == LifeState.Active)
                    {
                        GiveRenewal(u, target, hps, def.Duration);
                        given++;
                    }
                    foreach (var a in MostHurt(w, u, def.Range, 3))
                    {
                        if (given >= 3) break;
                        if (a == target) continue;
                        GiveRenewal(u, a, hps, def.Duration);
                        given++;
                    }
                    w.Emit(SimEventType.AbilityImpact, u.Id, 0, u.Pos, def.Range, def.Type, id);
                    break;
                }

                // --- Bruiser paths ---
                case AbilityId.Eviscerate:
                    if (target != null && target.IsTargetable)
                    {
                        int cp = u.Combo;
                        float dmg = (def.Power + 22f * cp) * u.DamageMultiplier * (1f + u.PathPower(PathId.Reaver));
                        Combat.Deal(w, u, target, dmg, def.Type, HitFlags.Melee | HitFlags.Ability);
                        u.Combo = 0;
                        w.Emit(SimEventType.Combo, u.Id, target.Id, target.Pos, cp);
                        w.Emit(SimEventType.AbilityImpact, u.Id, target.Id, target.Pos, cp, def.Type, id);
                    }
                    break;
                case AbilityId.BladeFlurry:
                    u.HasteTime = def.Duration;
                    w.Emit(SimEventType.AbilityImpact, u.Id, u.Id, u.Pos, 1.5f, def.Type, id);
                    break;
                case AbilityId.SkullCrack:
                    if (target != null && target.IsTargetable)
                    {
                        Combat.Deal(w, u, target, power, def.Type, HitFlags.Melee | HitFlags.Ability);
                        if (target.IsActive)
                        {
                            float t = Combat.ControlTime(u, def.Duration);
                            Combat.Stun(w, target, t);
                            if (u.Fight != null) u.Fight.CcSeconds += t;
                        }
                        w.Emit(SimEventType.AbilityImpact, u.Id, target.Id, target.Pos, 0f, def.Type, id);
                    }
                    break;
                case AbilityId.HamstringSweep:
                {
                    Vec2 face = dir.LengthSq > 0.001f ? dir.Normalized : Vec2.FromAngle(u.Facing);
                    ConeHits(w, u.Pos, face, u.Radius + def.Range + 0.9f, def.ArcDeg, hostile, hits);
                    float root = Combat.ControlTime(u, 1f), slow = Combat.ControlTime(u, def.Duration);
                    foreach (var e in hits.ToArray())
                    {
                        Combat.Deal(w, u, e, power, def.Type, HitFlags.Melee | HitFlags.Ability | HitFlags.Area);
                        if (!e.IsActive) continue;
                        Combat.Root(w, e, root);
                        Combat.Slow(w, e, 0.5f, slow);
                        if (u.Fight != null) u.Fight.CcSeconds += root + slow * 0.3f;
                    }
                    w.Emit(SimEventType.AbilityImpact, u.Id, hits.Count, u.Pos + face * 1.5f, def.Range, def.Type, id);
                    break;
                }

                // --- Siegewright paths ---
                case AbilityId.CorrosiveRound:
                    if (target != null && target.IsTargetable)
                    {
                        Combat.Deal(w, u, target, power, def.Type, HitFlags.Ranged | HitFlags.Ability);
                        if (target.IsActive) Combat.ApplyAcid(w, u, target, 9f, def.Duration);
                        w.Emit(SimEventType.AbilityImpact, u.Id, target.Id, target.Pos, 0f, def.Type, id);
                    }
                    break;
                case AbilityId.Contagion:
                    w.QueryUnits(point, def.Radius, hostile, hits);
                    foreach (var e in hits.ToArray())
                    {
                        Combat.ApplyAcid(w, u, e, def.Power, def.Duration);
                        e.Threat?.Add(u.Id, 6f);
                    }
                    w.Emit(SimEventType.AbilityImpact, u.Id, 0, point, def.Radius, def.Type, id);
                    break;
                case AbilityId.ScatterShot:
                {
                    Vec2 face = dir.LengthSq > 0.001f ? dir.Normalized : Vec2.FromAngle(u.Facing);
                    ConeHits(w, u.Pos, face, def.Range + u.Radius, def.ArcDeg, hostile, hits);
                    foreach (var e in hits.ToArray()) Combat.Deal(w, u, e, power, def.Type, HitFlags.Ranged | HitFlags.Ability | HitFlags.Area);
                    w.Emit(SimEventType.AbilityImpact, u.Id, hits.Count, u.Pos + face * 3f, def.Range, def.Type, id);
                    break;
                }
                case AbilityId.FragGrenade:
                case AbilityId.TremorCharge:
                {
                    w.QueryUnits(point, def.Radius, hostile, hits);
                    float root = Combat.ControlTime(u, def.Duration);
                    foreach (var e in hits.ToArray())
                    {
                        Combat.Deal(w, u, e, power, def.Type, HitFlags.Ability | HitFlags.Area);
                        if (!e.IsActive) continue;
                        if (id == AbilityId.FragGrenade) Combat.Knockback(w, e, e.Pos - point, 2f);
                        else
                        {
                            Combat.Root(w, e, root);
                            if (u.Fight != null) u.Fight.CcSeconds += root;
                        }
                    }
                    w.Emit(SimEventType.Explosion, u.Id, 0, point, def.Radius);
                    w.Emit(SimEventType.AbilityImpact, u.Id, hits.Count, point, def.Radius, def.Type, id);
                    break;
                }

                // --- Warwright paths ---
                case AbilityId.EarthenBastion:
                {
                    Vec2 along = dir.LengthSq > 0.001f ? dir.Normalized : Vec2.FromAngle(u.Facing).Right;
                    StructureSystem.SpawnRampart(w, u, point, along, def.Radius * 2f, def.Power, def.Duration, 0.8f);
                    w.Emit(SimEventType.AbilityImpact, u.Id, 0, point, def.Radius, def.Type, id);
                    break;
                }
                case AbilityId.Overcharge:
                    foreach (var s in w.Structures)
                    {
                        if (s.Removed || s.OwnerSquad != u.Squad || Vec2.Distance(s.Pos, u.Pos) > def.Radius) continue;
                        if (s.Kind != StructureKind.BoltTurret && s.Kind != StructureKind.MortarPit && s.Kind != StructureKind.ArcPylon && s.Kind != StructureKind.Rampart) continue;
                        s.Hp = Math.Min(s.MaxHp, s.Hp + s.MaxHp * def.Power);
                        if (s.Kind != StructureKind.Rampart) s.OverchargeUntil = w.Time + def.Duration;
                    }
                    w.Emit(SimEventType.AbilityImpact, u.Id, 0, u.Pos, def.Radius, def.Type, id);
                    break;
                case AbilityId.ArcPylon:
                    StructureSystem.SpawnPylon(w, u, point);
                    break;
                case AbilityId.SpikeField:
                    StructureSystem.SpawnField(w, u, StructureKind.SpikeField, point);
                    w.Emit(SimEventType.AbilityImpact, u.Id, 0, point, def.Radius, def.Type, id);
                    break;
                case AbilityId.SnareCage:
                    if (target != null && target.IsTargetable)
                    {
                        Combat.Root(w, target, def.Duration);
                        if (u.Fight != null) u.Fight.CcSeconds += def.Duration;
                        w.Emit(SimEventType.AbilityImpact, u.Id, target.Id, target.Pos, def.Duration, def.Type, id);
                    }
                    break;

                // --- Enemy abilities ---
                case AbilityId.TailSlam:
                case AbilityId.RustmawSwipe:
                {
                    RemoveTelegraph(w, u.ActionTelegraphId);
                    float radius = id == AbilityId.TailSlam ? def.Radius : u.Radius + def.Range + 0.6f;
                    float dmg = def.Power * (u.Kind == UnitKind.Rustmaw && w.Boss != null ? w.Boss.DamageDealtMultiplier : 1f);
                    ConeHits(w, u.Pos, dir, radius, def.ArcDeg, hostile, hits);
                    foreach (var e in hits.ToArray())
                    {
                        Combat.Deal(w, u, e, dmg, def.Type, HitFlags.Melee | HitFlags.Ability);
                        if (id == AbilityId.TailSlam) Combat.Knockback(w, e, e.Pos - u.Pos, 2.5f);
                    }
                    // Swipes also smash structures in the arc.
                    foreach (var s in w.Structures.ToArray())
                    {
                        if (s.Faction != hostile || !s.IsTargetable) continue;
                        if (InCone(u.Pos, dir, radius + s.Radius, def.ArcDeg, s.Pos)) Combat.Deal(w, u, s, dmg, def.Type, HitFlags.Melee);
                    }
                    w.Emit(SimEventType.AbilityImpact, u.Id, 0, u.Pos + dir.Normalized * (radius * 0.6f), radius, def.Type, id);
                    break;
                }
            }
        }

        private static void GiveRenewal(Unit by, Unit a, float hps, float duration)
        {
            a.Status.RegenHps = Math.Max(a.Status.RegenTime > 0f ? a.Status.RegenHps : 0f, hps);
            a.Status.RegenTime = Math.Max(a.Status.RegenTime, duration);
            a.Status.RegenSource = by.Id;
        }

        /// <summary>Squadmates (not the caster) most in need of a shield: hunted by the most enemies, then the most hurt.</summary>
        public static List<Unit> MostThreatened(World w, Unit u, float range, int n)
        {
            var list = new List<Unit>();
            if (u.Squad == null) return list;
            foreach (var m in u.Squad.Members)
            {
                if (m == u || !m.IsActive || Vec2.Distance(m.Pos, u.Pos) > range) continue;
                list.Add(m);
            }
            int Hunters(Unit m)
            {
                int k = 0;
                foreach (var e in u.Squad.Engaged)
                {
                    if (e.CurrentTargetId == m.Id) k++;
                }
                return k;
            }
            list.Sort((a, b) =>
            {
                int c = Hunters(b).CompareTo(Hunters(a));
                return c != 0 ? c : a.HpFraction.CompareTo(b.HpFraction);
            });
            if (list.Count > n) list.RemoveRange(n, list.Count - n);
            return list;
        }

        /// <summary>The most hurt allies in range (below their healing ceiling), most hurt first.</summary>
        public static List<Unit> MostHurt(World w, Unit u, float range, int n)
        {
            var list = new List<Unit>();
            if (u.Squad == null) return list;
            foreach (var m in u.Squad.Members)
            {
                if (!m.IsActive || Vec2.Distance(m.Pos, u.Pos) > range || m.Hp >= m.HealCap - 1f) continue;
                list.Add(m);
            }
            list.Sort((a, b) => a.HpFraction.CompareTo(b.HpFraction));
            if (list.Count > n) list.RemoveRange(n, list.Count - n);
            return list;
        }

        public static void RemoveTelegraph(World w, int id)
        {
            if (id == 0) return;
            foreach (var t in w.Telegraphs)
            {
                if (t.Id == id) t.Remaining = Math.Min(t.Remaining, 0f);
            }
        }

        public static bool InCone(Vec2 origin, Vec2 dir, float radius, float arcDeg, Vec2 p)
        {
            Vec2 d = p - origin;
            float dist = d.Length;
            if (dist > radius) return false;
            if (dist < 0.8f) return true;
            float ang = MathF.Abs(KMath.AngleDelta(dir.ToAngle(), d.ToAngle()));
            return ang <= arcDeg * 0.5f * KMath.Deg2Rad;
        }

        public static void ConeHits(World w, Vec2 origin, Vec2 dir, float radius, float arcDeg, Faction faction, List<Unit> results)
        {
            results.Clear();
            if (dir.LengthSq < 0.0001f) dir = Vec2.Forward;
            foreach (var e in w.Units)
            {
                if (e.Faction != faction || !e.IsTargetable) continue;
                Vec2 d = e.Pos - origin;
                float dist = d.Length;
                if (dist > radius + e.Radius) continue;
                if (dist < 0.8f + e.Radius)
                {
                    results.Add(e);
                    continue;
                }
                float ang = MathF.Abs(KMath.AngleDelta(dir.ToAngle(), d.ToAngle()));
                if (ang <= arcDeg * 0.5f * KMath.Deg2Rad + e.Radius / dist) results.Add(e);
            }
        }
    }
}
