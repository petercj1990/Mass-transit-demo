using System;
using System.Collections.Generic;

namespace Kinforge.Sim
{
    /// <summary>
    /// The damage pipeline (gear, resistances, armour, high ground, weak points), healing and threat,
    /// and the injury / death / kin-core rules.
    /// </summary>
    public static class Combat
    {
        public static Unit OwnerUnit(World w, Entity src)
        {
            if (src is Unit u) return u;
            if (src is Structure s) return w.FindUnitAny(s.OwnerUnitId);
            return null;
        }

        public static float Deal(World w, Entity src, Entity target, float amount, DamageType type, HitFlags flags)
        {
            if (target == null || amount <= 0f) return 0f;
            var tu = target as Unit;
            if (tu != null && tu.Life != LifeState.Active) return 0f;
            if (!target.IsTargetable) return 0f;
            bool environment = (flags & HitFlags.Environment) != 0;
            if (src != null && !environment && src.Faction == target.Faction) return 0f; // no friendly fire on direct attacks

            var srcUnit = src as Unit;
            var srcStruct = src as Structure;
            var owner = OwnerUnit(w, src);

            float mult = 1f;
            if (owner != null && owner.IsPlayer && !environment)
            {
                mult *= owner.DamageMultiplier;
                mult *= BuildMultiplier(owner, tu, srcStruct != null, flags);
            }

            if (tu != null && tu.Faction == Faction.Enemy)
            {
                mult *= tu.Def.ResistTo(type);
                if (tu.Kind == UnitKind.Rustmaw && w.Boss != null) mult *= w.Boss.DamageTakenMultiplier(w, src, flags);
            }
            if (tu != null && tu.DrTime > 0f) mult *= 1f - tu.DrPct;
            if (owner != null && owner.Faction == Faction.Enemy)
            {
                mult *= owner.Might * (owner.Kind == UnitKind.Rustmaw ? 1f : Balance.EnemyDamageMul);
                if (tu != null && tu.Spec == PathId.Juggernaut && !IsSmall(owner)) mult *= 1f - Balance.JuggernautBrace; // braced against heavies
            }

            if (type == DamageType.Kinetic) mult *= Balance.ArmorConstant / (Balance.ArmorConstant + target.Armor);

            if ((flags & HitFlags.Ranged) != 0 && src != null)
            {
                if (w.HeightAt(src.Pos) - w.HeightAt(target.Pos) > Balance.HighGroundHeight) mult *= 1f + Balance.HighGroundBonus;
            }

            float dmg = amount * mult;
            if (dmg <= 0f) return 0f;

            if (target is Structure ts)
            {
                ts.Hp -= dmg;
                ts.DamageAbsorbed += dmg;
                var builder = w.FindUnitAny(ts.OwnerUnitId);
                if (builder?.Fight != null && ts.Faction == Faction.Player) builder.Fight.StructureAbsorbed += dmg;
                if (owner?.Fight != null && owner.IsPlayer) owner.Fight.DamageDealt += dmg * 0.5f;
                w.Emit(SimEventType.Hit, src?.Id ?? 0, ts.Id, ts.Pos, dmg, type);
                if (ts.Hp <= 0f) DestroyStructure(w, ts);
                return dmg;
            }

            // Shields and wards soak the hit first, and what they soak leaves no wound.
            if (tu.Shield > 0f)
            {
                float soak = Math.Min(tu.Shield, dmg);
                tu.Shield -= soak;
                dmg -= soak;
                if (tu.Fight != null) tu.Fight.ShieldSoaked += soak;
                w.Emit(SimEventType.Absorbed, src?.Id ?? 0, tu.Id, tu.Pos, soak, type);
                if (dmg <= 0f)
                {
                    tu.LastHurtTime = w.Time;
                    return 0f;
                }
            }

            tu.Hp -= dmg;
            tu.LastHurtTime = w.Time;
            if (tu.IsPlayer) AddWound(tu, dmg * Balance.WoundFraction * tu.Def.WoundMul / Math.Max(1f, tu.MaxHp));
            if (owner?.Fight != null && owner.IsPlayer) owner.Fight.DamageDealt += dmg;
            if (tu.Fight != null) tu.Fight.DamageTaken += dmg;

            if (tu.Faction == Faction.Enemy)
            {
                if (src != null && src.Faction == Faction.Player)
                {
                    float tm = srcUnit != null ? srcUnit.ThreatMul : 1f;
                    tu.Threat?.Add(src.Id, dmg * tm);
                    if (w.Bestiary.Discover(tu.Def.Family, type))
                    {
                        float r = tu.Def.ResistTo(type);
                        if (r >= 1.15f) w.Alert($"Bestiary: {tu.Def.Name} is weak to {type}.", 0);
                        else if (r <= 0.85f) w.Alert($"Bestiary: {tu.Def.Name} resists {type}.", 0);
                    }
                }
                EnemyBrain.OnAttacked(w, tu, src);
            }
            else if (tu.IsPlayer)
            {
                if (tu.Action == UnitAction.Resting || tu.Action == UnitAction.Gathering) tu.Action = UnitAction.None;
            }

            if ((flags & HitFlags.DoT) == 0)
            {
                ApplyTypeEffects(w, src, tu, dmg, type, flags);
                w.Emit(SimEventType.Hit, src?.Id ?? 0, tu.Id, tu.Pos, dmg, type);
            }
            if (tu.Hp <= 0f) OnZeroHp(w, tu, src);
            return dmg;
        }

        /// <summary>
        /// Path passives and bonds on the kin-band's damage: Barrage area hits, Blight damage over time,
        /// Artificer works, and the bonds that reward setting enemies up for each other.
        /// </summary>
        private static float BuildMultiplier(Unit owner, Unit target, bool fromStructure, HitFlags flags)
        {
            float m = 1f;
            if ((flags & HitFlags.Area) != 0) m *= 1f + owner.PathPower(PathId.Barrage);
            if ((flags & HitFlags.DoT) != 0) m *= 1f + owner.PathPower(PathId.Blight);
            if (fromStructure) m *= 1f + owner.PathPower(PathId.Artificer);
            var sq = owner.Squad;
            if (sq == null || sq.BondMask == 0) return m;
            if (fromStructure && sq.HasBond(ClassDefs.SiegeLineBit)) m *= 1f + Balance.BondSiegeLine;
            if (target == null || target.Faction != Faction.Enemy) return m;
            if (target.Status.Held && sq.HasBond(ClassDefs.AnvilBit)) m *= 1f + Balance.BondAnvil;
            if (target.Status.HasDot && sq.HasBond(ClassDefs.OpenWoundsBit)) m *= 1f + Balance.BondOpenWounds;
            if ((flags & HitFlags.Area) != 0 && (target.Status.SlowTime > 0f || target.Status.RootTime > 0f) && sq.HasBond(ClassDefs.KillingFieldBit))
                m *= 1f + Balance.BondKillingField;
            return m;
        }

        /// <summary>Puts a damage-soaking shield on a unit (Bulwark, Warden). Shieldwall makes them stronger.</summary>
        public static float ApplyShield(World w, Unit caster, Unit target, float amount, float duration)
        {
            if (target == null || target.Life != LifeState.Active || amount <= 0f) return 0f;
            if (caster?.Squad != null && caster.Squad.HasBond(ClassDefs.ShieldwallBit)) amount *= 1f + Balance.BondShieldwall;
            float before = target.Shield;
            target.Shield = Math.Min(target.MaxHp * 0.6f, target.Shield + amount);
            target.ShieldTime = Math.Max(target.ShieldTime, duration);
            float added = target.Shield - before;
            if (added > 0f) w.Emit(SimEventType.Shielded, caster?.Id ?? 0, target.Id, target.Pos, added);
            return added;
        }

        /// <summary>Corrosive damage over time (Blight). The impact strips armour; the acid just keeps eating.</summary>
        public static void ApplyAcid(World w, Unit source, Unit target, float dps, float duration)
        {
            if (target == null || target.Life != LifeState.Active) return;
            ref var st = ref target.Status;
            st.AcidDps = Math.Max(st.AcidTime > 0f ? st.AcidDps : 0f, dps);
            st.AcidTime = Math.Max(st.AcidTime, duration);
            st.AcidSource = source?.Id ?? 0;
        }

        /// <summary>Breaker crowd control lasts longer.</summary>
        public static float ControlTime(Unit by, float seconds) => seconds * (1f + (by != null ? by.PathPower(PathId.Breaker) : 0f));

        public static void Slow(World w, Unit u, float pct, float seconds)
        {
            if (u == null || u.Life != LifeState.Active) return;
            if (u.Kind == UnitKind.Rustmaw) seconds *= 0.4f;
            seconds *= u.ControlTaken;
            u.Status.SlowPct = Math.Max(u.Status.SlowTime > 0f ? u.Status.SlowPct : 0f, pct);
            u.Status.SlowTime = Math.Max(u.Status.SlowTime, seconds);
        }

        private static void ApplyTypeEffects(World w, Entity src, Unit t, float dmg, DamageType type, HitFlags flags)
        {
            if (t.Life != LifeState.Active) return;
            switch (type)
            {
                case DamageType.Thermal:
                {
                    float dps = dmg * Balance.BurnFraction;
                    if (dps >= t.Status.BurnDps || t.Status.BurnTime < 1f)
                    {
                        t.Status.BurnDps = Math.Max(t.Status.BurnDps * 0.5f, dps);
                        t.Status.BurnSource = src?.Id ?? 0;
                    }
                    t.Status.BurnTime = Balance.BurnDuration;
                    break;
                }
                case DamageType.Cryo:
                    t.Status.CryoStacks++;
                    t.Status.CryoTime = 4f;
                    if (t.Status.CryoStacks >= Balance.CryoStacksToFreeze)
                    {
                        t.Status.CryoStacks = 0;
                        t.Status.FrozenTime = Balance.FreezeDuration;
                        Interrupt(w, t);
                    }
                    break;
                case DamageType.Arc:
                    if ((flags & HitFlags.NoChain) == 0)
                    {
                        var chain = w.ChainScratch;
                        w.QueryUnits(t.Pos, Balance.ArcChainRange, t.Faction, chain);
                        chain.Remove(t);
                        chain.Sort((a, b) => Vec2.DistanceSq(a.Pos, t.Pos).CompareTo(Vec2.DistanceSq(b.Pos, t.Pos)));
                        int n = Math.Min(Balance.ArcChainTargets, chain.Count);
                        var targets = chain.GetRange(0, n);
                        foreach (var o in targets)
                        {
                            w.Emit(SimEventType.ArcChain, t.Id, o.Id, o.Pos);
                            Deal(w, src, o, dmg * Balance.ArcChainFraction, DamageType.Arc, flags | HitFlags.NoChain);
                        }
                    }
                    break;
                case DamageType.Corrosive:
                    t.Status.ShredStacks = Math.Min(Balance.MaxShredStacks, t.Status.ShredStacks + 1);
                    t.Status.ShredTime = 6f;
                    break;
            }
        }

        public static float Heal(World w, Unit healer, Unit target, float amount, bool emit = true)
        {
            if (target == null || target.Life != LifeState.Active || target.Removed) return 0f;
            float amt = amount;
            if (healer != null && healer.IsPlayer)
            {
                amt *= healer.HealMultiplier;
                if (target.Role == Role.Tank && healer.Squad != null && healer.Squad.HasBond(ClassDefs.MendedSteelBit)) amt *= 1f + Balance.BondMendedSteel;
            }
            // Wounds cap healing: only rest at base brings the ceiling back up.
            float actual = Math.Min(amt, (target.IsPlayer ? target.HealCap : target.MaxHp) - target.Hp);
            if (actual <= 0f) return 0f;
            target.Hp += actual;
            target.LastHealedTime = w.Time;
            if (healer?.Fight != null) healer.Fight.HealingDone += actual;
            if (healer != null && healer.IsPlayer && healer.Squad != null)
            {
                foreach (var e in healer.Squad.Engaged)
                {
                    if (e.Threat != null && e.Life == LifeState.Active) e.Threat.Add(healer.Id, actual * Balance.HealThreatFactor);
                }
            }
            if (emit) w.Emit(SimEventType.Heal, healer?.Id ?? 0, target.Id, target.Pos, actual);
            return actual;
        }

        // ---------------------------------------------------------------------------------------
        // Crowd control helpers
        // ---------------------------------------------------------------------------------------

        public static void Interrupt(World w, Unit u)
        {
            if (u.Action == UnitAction.Casting || u.Action == UnitAction.Channel || u.Action == UnitAction.Windup)
            {
                if (u.Action != UnitAction.Windup) w.Emit(SimEventType.Interrupt, 0, u.Id, u.Pos, 0f, DamageType.Kinetic, u.ActionAbility);
                u.Action = UnitAction.None;
                u.ActionTimer = 0f;
                u.ActionShots = 0;
            }
        }

        public static void Stun(World w, Unit u, float seconds)
        {
            if (u == null || u.Life != LifeState.Active) return;
            if (u.Kind == UnitKind.Rustmaw) seconds *= 0.4f;
            if (u.TitanT > 0f) seconds *= 1f - (1f - Balance.TitanStunMul) * u.TitanT;
            seconds *= u.ControlTaken;
            u.Status.StunTime = Math.Max(u.Status.StunTime, seconds);
            Interrupt(w, u);
        }

        public static void Root(World w, Unit u, float seconds)
        {
            if (u == null || u.Life != LifeState.Active) return;
            if (u.Kind == UnitKind.Rustmaw) seconds *= 0.4f;
            seconds *= u.ControlTaken;
            u.Status.RootTime = Math.Max(u.Status.RootTime, seconds);
        }

        public static void Knockback(World w, Unit u, Vec2 dir, float dist, float time = 0.3f)
        {
            if (u == null || u.Life != LifeState.Active) return;
            float mass = u.Mass;
            float heavy = mass >= 4f ? mass / 2.5f : 1f;
            dist /= heavy;
            if (dist < 0.2f) return;
            u.ForcedVel = dir.Normalized * (dist / time);
            u.ForcedTime = time;
            if (u.Action == UnitAction.Windup || u.Action == UnitAction.Casting) Interrupt(w, u);
            w.Emit(SimEventType.Knockback, 0, u.Id, u.Pos, dist);
        }

        /// <summary>Bulwark aura: a weak pulse on every small enemy close around the tank (it also draws their threat).</summary>
        public static void BulwarkAura(World w, Unit u, float seconds)
        {
            var hits = w.AbilityScratch;
            w.QueryUnits(u.Pos, Balance.BulwarkAuraRadius, Faction.Enemy, hits);
            float dmg = Balance.BulwarkAuraDps * seconds * u.DamageMultiplier;
            foreach (var e in hits)
            {
                if (e.IsTargetable && IsSmall(e)) Deal(w, u, e, dmg, DamageType.Kinetic, HitFlags.Area | HitFlags.Ability);
            }
        }

        public static bool IsSmall(Unit enemy) => enemy.Def.Mass < Balance.SmallEnemyMass;

        public static void Taunt(World w, Unit enemy, Unit by, float duration)
        {
            if (enemy?.Threat == null || enemy.Life != LifeState.Active) return;
            float top = enemy.Threat.TopValue();
            float mine = enemy.Threat.Get(by.Id);
            enemy.Threat.Set(by.Id, Math.Max(mine + 10f, top * 1.1f + 10f));
            enemy.Status.TauntTime = duration;
            enemy.Status.TauntBy = by.Id;
            enemy.CurrentTargetId = by.Id;
        }

        // ---------------------------------------------------------------------------------------
        // Injury, death, rebirth
        // ---------------------------------------------------------------------------------------

        private static void OnZeroHp(World w, Unit u, Entity src)
        {
            if (u.IsPlayer)
            {
                if (u.Life != LifeState.Active) return;
                if (!u.Injured) Down(w, u);
                else Kill(w, u);
            }
            else
            {
                EnemyDeath(w, u, src);
            }
        }

        /// <summary>Lasting damage: lowers the health ceiling until the unit rests at base.</summary>
        public static void AddWound(Unit u, float fraction)
        {
            u.Wound = Math.Min(Balance.MaxWound, u.Wound + fraction);
        }

        public static void Down(World w, Unit u)
        {
            u.Life = LifeState.Downed;
            u.Hp = 0f;
            AddWound(u, Balance.DownWound * u.Def.WoundMul);
            u.DownedAt = w.Time;
            ResetForIncapacitated(w, u);
            if (u.Fight != null) u.Fight.Downs++;
            ForgetTarget(w, u.Id);
            w.Emit(SimEventType.Downed, u.Id, 0, u.Pos);
            CheckWipe(w, u.Squad);
        }

        public static void Kill(World w, Unit u)
        {
            u.Life = LifeState.Dead;
            u.Hp = 0f;
            u.DiedAt = w.Time;
            ResetForIncapacitated(w, u);
            if (u.Fight != null) u.Fight.Died = true;
            ForgetTarget(w, u.Id);
            LoseUnbanked(w, u);

            // "A squadmate picks up its kin-core automatically." With nobody left standing, the
            // squad-wipe check below gathers every core into one cache instead.
            var carrier = NearestActiveSquadmate(u);
            if (carrier != null || u.Squad == null)
            {
                var cores = new List<int> { u.Id };
                cores.AddRange(u.CarriedCores);
                u.CarriedCores.Clear();
                if (carrier != null) GiveCores(w, carrier, cores);
                else DropCache(w, u.Pos, cores);
            }
            else
            {
                u.Core = CoreState.WithBody;
            }
            w.Emit(SimEventType.Killed, u.Id, carrier?.Id ?? 0, u.Pos);
            w.Alert(carrier != null
                ? $"{u.Name} ({u.Def.Name}) was killed. {carrier.Name} carries the kin-core."
                : $"{u.Name} ({u.Def.Name}) was killed.", u.Pos, 2);
            CheckWipe(w, u.Squad);
        }

        private static void LoseUnbanked(World w, Unit u)
        {
            if (!Balance.DeathLosesUnbankedDoctrine || u.Doctrine == null) return;
            float lost = u.Doctrine.LoseUnbanked();
            if (lost >= 1f) w.Alert($"{u.Name} lost {lost:0} unbanked Doctrine XP.", 1);
        }

        private static void ResetForIncapacitated(World w, Unit u)
        {
            Titan.EndInstant(w, u, Titan.FadeFelled);
            u.Shield = 0f;
            u.ShieldTime = 0f;
            u.DrTime = 0f;
            u.HasteTime = 0f;
            u.Combo = 0;
            u.Action = UnitAction.None;
            u.ActionTimer = 0f;
            u.Path.Clear();
            u.HasMoveGoal = false;
            u.ForcedTime = 0f;
            u.Velocity = Vec2.Zero;
            u.Status = default;
            u.Intent = default;
        }

        private static Unit NearestActiveSquadmate(Unit u)
        {
            if (u.Squad == null) return null;
            Unit best = null;
            float bestD = float.MaxValue;
            foreach (var m in u.Squad.Members)
            {
                if (m == u || !m.IsActive) continue;
                float d = Vec2.DistanceSq(m.Pos, u.Pos);
                if (d < bestD)
                {
                    bestD = d;
                    best = m;
                }
            }
            return best;
        }

        public static void GiveCores(World w, Unit carrier, List<int> cores)
        {
            foreach (int id in cores)
            {
                var dead = w.FindUnitAny(id);
                if (dead == null) continue;
                dead.Core = CoreState.Carried;
                dead.CoreHolder = carrier.Id;
                if (!carrier.CarriedCores.Contains(id)) carrier.CarriedCores.Add(id);
                w.Emit(SimEventType.CorePickup, carrier.Id, id, carrier.Pos);
            }
        }

        public static CoreCache DropCache(World w, Vec2 pos, List<int> cores)
        {
            if (cores.Count == 0) return null;
            var cache = new CoreCache { Id = w.NextId(), Pos = w.Nav.NearestWalkable(pos), CreatedAt = w.Time };
            foreach (int id in cores)
            {
                var dead = w.FindUnitAny(id);
                if (dead == null) continue;
                dead.Core = CoreState.Cached;
                dead.CoreHolder = cache.Id;
                cache.UnitIds.Add(id);
            }
            w.Caches.Add(cache);
            w.Emit(SimEventType.CacheDropped, cache.Id, 0, cache.Pos, cache.UnitIds.Count);
            return cache;
        }

        /// <summary>A carrier that goes down keeps its cores; a carrier that dies hands them on.</summary>
        private static void CheckWipe(World w, Squad sq)
        {
            if (sq == null || sq.Wiped || sq.Garrisoned) return;
            foreach (var m in sq.Members)
            {
                if (m.Life == LifeState.Active && !m.Garrisoned) return;
            }

            bool anyInField = false;
            Vec2 sum = Vec2.Zero;
            int n = 0;
            foreach (var m in sq.Members)
            {
                if (m.Life == LifeState.Downed || (m.Life == LifeState.Dead && w.Time - m.DiedAt < 1f))
                {
                    anyInField = true;
                    sum += m.Pos;
                    n++;
                }
            }
            if (!anyInField) return;

            // A team revive (from beating a boss) carries everyone home whole; only the haul is lost.
            if (w.WipeEndsRun && w.Base != null && w.Base.TeamRevives > 0)
            {
                w.Base.TeamRevives--;
                foreach (var m in sq.Members)
                {
                    if (m.Life == LifeState.Downed && m.Fight != null) m.Fight.Died = true;
                }
                Spoils.LoseHaul(w, sq);
                sq.Task = SquadTask.Idle;
                SquadSystem.EndFight(w, sq, true);
                Vec2 door = w.Base.CradleDoor();
                foreach (var m in sq.Members)
                {
                    m.CarriedCores.Clear();
                    if (m.Life != LifeState.Active) Regrow(w, m, w.Nav != null ? w.Nav.NearestWalkable(door + PlayerUnits.FormationOffset(m.Kind, Vec2.Forward, 1.6f)) : door);
                }
                w.Base.CradleQueue.RemoveAll(id => sq.Members.Exists(m => m.Id == id));
                if (w.Base.Regrowing != 0 && sq.Members.Exists(m => m.Id == w.Base.Regrowing)) w.Base.Regrowing = 0;
                foreach (var c in w.Caches)
                {
                    c.UnitIds.RemoveAll(id => sq.Members.Exists(m => m.Id == id));
                    if (c.UnitIds.Count == 0) c.Removed = true;
                }
                w.Emit(SimEventType.TeamRevive, sq.Id, 0, door, w.Base.TeamRevives);
                w.Alert($"{sq.Name} was wiped out, but the boss's ember carried them home: everyone is regrown at the Kin Cradle. The pack and its essence are lost.", door, 3);
                return;
            }

            sq.Wiped = true;
            var cores = new List<int>();
            foreach (var m in sq.Members)
            {
                if (m.Life == LifeState.Downed)
                {
                    m.Life = LifeState.Dead;
                    m.DiedAt = w.Time;
                    if (m.Fight != null) m.Fight.Died = true;
                    LoseUnbanked(w, m);
                    cores.Add(m.Id);
                }
                else if (m.Life == LifeState.Dead && (m.Core == CoreState.WithBody || m.Core == CoreState.Carried))
                {
                    if (!cores.Contains(m.Id)) cores.Add(m.Id);
                }
                foreach (int c in m.CarriedCores)
                {
                    if (!cores.Contains(c)) cores.Add(c);
                }
                m.CarriedCores.Clear();
            }
            var cache = DropCache(w, n > 0 ? sum / n : sq.Centroid, cores);
            Spoils.LoseHaul(w, sq);
            sq.Task = SquadTask.Idle;
            SquadSystem.EndFight(w, sq, true);
            bool allDown = true;
            foreach (var s in w.Squads) allDown &= s.Wiped;
            if (w.WipeEndsRun && allDown)
            {
                w.Defeat = true;
                w.DefeatAt = w.Time;
                w.Emit(SimEventType.Defeat, sq.Id, 0, cache?.Pos ?? sq.Anchor);
                w.Alert($"{sq.Name} was wiped out. The run is lost.", cache?.Pos ?? sq.Anchor, 3);
                return;
            }
            w.Alert($"{sq.Name} was wiped out! The clan will carry their kin-cores home to the Kin Cradle.", cache?.Pos ?? sq.Anchor, 2);
        }

        public static void Revive(World w, Unit u, float hpFraction, Unit by)
        {
            if (u.Life != LifeState.Downed) return;
            u.Life = LifeState.Active;
            u.Injured = true;
            u.Hp = Math.Max(1f, Math.Min(u.HealCap, u.MaxHp * hpFraction));
            u.RestProgress = 0f;
            if (by?.Fight != null && by != u) by.Fight.Stabilizes++;
            w.Emit(SimEventType.Revived, u.Id, by?.Id ?? 0, u.Pos);
        }

        /// <summary>Kin Cradle rebirth: gear, Doctrine and Instinct survive in the kin-core.</summary>
        public static void Regrow(World w, Unit u, Vec2 at)
        {
            u.Life = LifeState.Active;
            u.Injured = false;
            u.Core = CoreState.WithBody;
            u.CoreHolder = 0;
            u.Pos = at;
            u.PrevPos = at;
            Titan.EndInstant(null, u, Titan.FadeFelled);
            u.Wound = 0f;
            u.Hp = u.MaxHp;
            u.Mana = u.MaxMana;
            u.Stamina = u.MaxStamina;
            u.Status = default;
            u.Action = UnitAction.None;
            u.Garrisoned = false;
            if (u.Squad != null)
            {
                u.Squad.Wiped = false;
                if (u.Squad.Garrisoned) u.Garrisoned = true;
            }
            w.Emit(SimEventType.Regrown, u.Id, 0, at);
        }

        private static void ForgetTarget(World w, int id)
        {
            foreach (var e in w.Units)
            {
                if (e.Faction != Faction.Enemy) continue;
                e.Threat?.Remove(id);
                if (e.CurrentTargetId == id) e.CurrentTargetId = 0;
                if (e.Intent.TargetId == id) e.Intent = default;
            }
        }

        public static void EnemyDeath(World w, Unit u, Entity killer)
        {
            if (u.Life != LifeState.Active) return;
            u.Life = LifeState.Dead;
            u.DiedAt = w.Time;
            u.Hp = 0f;
            u.Action = UnitAction.None;
            u.Velocity = Vec2.Zero;
            u.Status = default;

            var killerUnit = OwnerUnit(w, killer);
            if (killerUnit != null && killerUnit.IsPlayer)
            {
                killerUnit.Kills++;
                if (killerUnit.Fight != null) killerUnit.Fight.Kills++;
            }
            w.Bestiary.AddKill(u.Def.Family);

            var squad = killerUnit?.Squad;
            if (squad == null)
            {
                Unit near = w.NearestUnit(u.Pos, Faction.Player, 25f);
                squad = near?.Squad;
            }
            // What it leaves joins its mob's hidden spoils (the commander's call once the whole mob is down),
            // and the kill is worth field XP to everyone who sees the fight through.
            if (squad != null)
            {
                Spoils.AddBody(w, u, squad);
                if (squad.Fight != null) squad.Fight.FieldXp += Spoils.KillXp(u);
                else
                {
                    foreach (var m in squad.Members)
                    {
                        if (m.Life == LifeState.Active) PlayerUnits.AddXp(w, m, Spoils.KillXp(u));
                    }
                }
            }

            w.Emit(SimEventType.EnemyDied, u.Id, killerUnit?.Id ?? 0, u.Pos);
            if (u.Group != null && u.Group.AllDead && u.Group.ClearedAt < 0f)
            {
                u.Group.ClearedAt = w.Time;
                if (u.Group.IsCamp && !u.Group.IsBossGroup) w.Alert($"{u.Group.Name} cleared.", u.Group.Home, 0);
            }
            if (u.Kind == UnitKind.Rustmaw) w.Boss?.OnDeath(w);
        }

        public static void GiveLoot(Squad squad, LootEntry[] loot)
        {
            foreach (var l in loot)
            {
                float left = l.Amount;
                foreach (var m in squad.Members)
                {
                    if (!m.IsActive || m.Carry == null) continue;
                    float space = m.CarryCapacity - m.CarryLoad;
                    if (space <= 0f) continue;
                    float take = Math.Min(space, left);
                    m.Carry.Add(l.Kind, take);
                    left -= take;
                    if (left <= 0f) break;
                }
            }
        }

        public static void DestroyStructure(World w, Structure s)
        {
            if (s.Removed) return;
            s.Removed = true;
            s.Hp = 0f;
            if (s.Cells != null && (s.BlocksMove || s.BlocksSight)) w.Nav.Stamp(s.Cells, s.BlocksMove, s.BlocksSight, s.Id, -1);
            ForgetTarget(w, s.Id);
            w.Emit(SimEventType.StructureDestroyed, s.Id, 0, s.Pos, 0f);
        }
    }
}
