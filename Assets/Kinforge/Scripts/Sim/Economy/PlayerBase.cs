using System;
using System.Collections.Generic;

namespace Kinforge.Sim
{
    public enum BenchJob : byte
    {
        None,
        Weapons,
        Armor,
        Sigil,
        Tool,
    }

    /// <summary>One ability being taught at the War Hall.</summary>
    public sealed class TrainJob
    {
        public int UnitId;
        public AbilityId Ability;
        public float Total;
        public float Left;
    }

    /// <summary>
    /// The clan base: Kin Cradle (rebirth), War Hall (where Vhorn train new abilities with essence),
    /// Smelter and Salvage Bench, and the stash of gear. Training and the workshops only run while the
    /// kin-band is garrisoned, so coming home to close wounds is also when loot turns into power.
    /// </summary>
    public sealed class PlayerBase
    {
        // Rebirth only uses renewable materials (hide from respawning camps, plentiful crater stone), so a
        // run of deaths can never soft-lock the clan.
        public static readonly Cost RegrowCost = Cost.Of(ResourceKind.Hide, 6, ResourceKind.Stone, 8);
        public static readonly Cost RegrowCostTier2 = Cost.Of(ResourceKind.Hide, 12, ResourceKind.Stone, 12);
        public static readonly Cost RecruitCost = Cost.Of(ResourceKind.Scrap, 60, ResourceKind.Stone, 50, ResourceKind.Fiber, 40, ResourceKind.Hide, 20);
        public static readonly Cost[] WarHallCost =
        {
            null,
            Cost.Of(ResourceKind.Stone, 60, ResourceKind.Fiber, 35, ResourceKind.Ferrite, 25),
        };
        public static readonly Cost WeaponsCost = Cost.Of(ResourceKind.Alloy, 30, ResourceKind.Hide, 16);
        public static readonly Cost ArmorCost = Cost.Of(ResourceKind.Alloy, 35, ResourceKind.Hide, 20, ResourceKind.Fiber, 15);
        public static readonly Cost SigilCost = Cost.Of(ResourceKind.Alloy, 30, ResourceKind.Hide, 30, ResourceKind.Stone, 50);
        public static readonly Cost ToolCost = Cost.Of(ResourceKind.Scrap, 12, ResourceKind.Stone, 10, ResourceKind.Fiber, 6);

        public const float RecruitSeconds = 30f;
        public const float WeaponsSeconds = 15f;
        public const float ArmorSeconds = 15f;
        public const float SigilSeconds = 20f;
        public const float ToolSeconds = 8f;

        public Vec2 Pos;
        public int WarHallLevel = 1;
        public readonly List<int> CradleQueue = new List<int>();
        public int Regrowing;
        public float RegrowTimer;
        public bool RegrowStarved;
        public float WipeRecallTimer;
        public bool Recruiting;
        public float RecruitTimer;
        public BenchJob Bench;
        public int BenchSquadId;
        public ToolKind BenchTool;
        public float BenchTimer;
        public float BenchTotal;
        public float SmeltTimer;
        public bool SigilCrafted;
        public readonly Dictionary<BuildingKind, Structure> Buildings = new Dictionary<BuildingKind, Structure>();

        /// <summary>Banked essence: spent at the War Hall to train abilities.</summary>
        public float Essence;
        /// <summary>Earned by beating a biome boss: the next wipe brings the whole kin-band home instead of ending the run.</summary>
        public int TeamRevives;
        /// <summary>Gear at home. The kin-band's pack empties into it whenever they come back.</summary>
        public readonly List<Item> Stash = new List<Item>();
        public readonly List<TrainJob> Training = new List<TrainJob>();

        public string CradleStatus = "Idle";
        public string BenchStatus = "Idle";
        public string SmelterStatus = "Idle";
        public string HallStatus = "Idle";

        /// <summary>This slice plays one kin-band.</summary>
        public int SquadCap => 1;

        public bool HasGarrison(World w)
        {
            foreach (var s in w.Squads)
            {
                if (s.Garrisoned) return true;
            }
            return false;
        }

        public int GarrisonCount(World w)
        {
            int n = 0;
            foreach (var s in w.Squads)
            {
                if (s.Garrisoned) n++;
            }
            return n;
        }

        public void ReceiveCore(World w, int unitId)
        {
            var u = w.FindUnitAny(unitId);
            if (u == null || u.Life != LifeState.Dead) return;
            u.Core = CoreState.AtCradle;
            u.CoreHolder = 0;
            if (!CradleQueue.Contains(unitId) && Regrowing != unitId) CradleQueue.Add(unitId);
            w.Alert($"{u.Name}'s kin-core is home. The Kin Cradle will regrow them.", Pos, 0);
        }

        public Cost RegrowCostFor(Unit u) => u.ArmorTier >= 2 ? RegrowCostTier2 : RegrowCost;

        public bool IsTraining(int unitId, AbilityId id)
        {
            foreach (var j in Training)
            {
                if (j.UnitId == unitId && (id == AbilityId.None || j.Ability == id)) return true;
            }
            return false;
        }

        /// <summary>Why a unit can't train an ability right now, or null if it can.</summary>
        public string TrainBlock(World w, Unit u, AbilityId id)
        {
            if (u == null || !u.IsPlayer) return "no such Vhorn";
            if (!ClassDefs.TryOption(u.Role, id, out var o)) return "not a " + u.Def.Name + " ability";
            if (u.Knows(id)) return "already known";
            if (IsTraining(u.Id, AbilityId.None)) return "already training";
            if (o.Path != PathId.None && u.Spec != PathId.None && u.Spec != o.Path) return $"follows the {ClassDefs.Path(u.Spec).Name} path";
            if (u.Level < o.Level) return $"needs level {o.Level}";
            if (o.Rank == 2 && !u.Knows(ClassDefs.Path(o.Path).Rank1)) return "learn the first path ability first";
            if (WarHallLevel < o.HallLevel) return $"needs War Hall level {o.HallLevel}";
            if (Essence + 0.001f < o.Essence) return $"needs {o.Essence} essence";
            return null;
        }

        public void HandleOrder(World w, PlayerOrder o)
        {
            switch (o.Type)
            {
                case OrderType.Recruit:
                    w.Alert("You lead a single kin-band. Train it at the War Hall and gear it from your spoils.", 1);
                    return;

                case OrderType.UpgradeWarHall:
                {
                    if (WarHallLevel >= Balance.MaxWarHallLevel)
                    {
                        w.Alert("The War Hall is fully upgraded for this milestone.", 1);
                        return;
                    }
                    var cost = WarHallCost[WarHallLevel];
                    if (!w.Stock.TrySpend(cost))
                    {
                        w.Alert("Not enough materials to upgrade the War Hall: " + cost, 1);
                        return;
                    }
                    WarHallLevel++;
                    w.Alert($"War Hall level {WarHallLevel}: veterans (level {Balance.Rank2Level}+) can now train their second path ability.", Pos, 3);
                    return;
                }

                case OrderType.CraftWeapons:
                case OrderType.CraftArmor:
                case OrderType.CraftSigil:
                case OrderType.CraftTool:
                {
                    if (Bench != BenchJob.None)
                    {
                        w.Alert("The Salvage Bench is busy.", 1);
                        return;
                    }
                    BenchJob job = o.Type == OrderType.CraftWeapons ? BenchJob.Weapons : o.Type == OrderType.CraftArmor ? BenchJob.Armor
                        : o.Type == OrderType.CraftTool ? BenchJob.Tool : BenchJob.Sigil;
                    var sq = w.FindSquad(o.TargetId) ?? (w.Squads.Count > 0 ? w.Squads[0] : null);
                    if ((job == BenchJob.Weapons || job == BenchJob.Armor) && sq == null) return;
                    if (job == BenchJob.Weapons && !NeedsFerrite(sq, true)) { w.Alert($"{sq.Name} already carries ferrite arms or better.", 1); return; }
                    if (job == BenchJob.Armor && !NeedsFerrite(sq, false)) { w.Alert($"{sq.Name} already wears ferrite plate or better.", 1); return; }
                    if (job == BenchJob.Sigil && SigilCrafted) { w.Alert("The Breach Sigil is already made.", 1); return; }
                    if (job == BenchJob.Tool && (o.Arg <= 0 || o.Arg > (int)ToolKind.FieldKit)) return;
                    var cost = CostOf(job);
                    if (!w.Stock.TrySpend(cost))
                    {
                        w.Alert("Not enough materials: " + cost, 1);
                        return;
                    }
                    Bench = job;
                    BenchSquadId = sq?.Id ?? 0;
                    BenchTool = (ToolKind)o.Arg;
                    BenchTotal = job == BenchJob.Weapons ? WeaponsSeconds : job == BenchJob.Armor ? ArmorSeconds : job == BenchJob.Tool ? ToolSeconds : SigilSeconds;
                    BenchTimer = BenchTotal;
                    if (!HasGarrison(w)) w.Alert("Salvage Bench queued. It only runs while the kin-band is garrisoned at base.", Pos, 1);
                    return;
                }

                case OrderType.TrainAbility:
                {
                    var u = w.FindUnitAny(o.TargetId);
                    var id = (AbilityId)o.Arg;
                    string block = TrainBlock(w, u, id);
                    if (block != null)
                    {
                        w.Alert($"Can't train {AbilityDefs.Get(id).Name}: {block}.", 1);
                        return;
                    }
                    ClassDefs.TryOption(u.Role, id, out var opt);
                    Essence -= opt.Essence;
                    Training.Add(new TrainJob { UnitId = u.Id, Ability = id, Total = opt.Seconds, Left = opt.Seconds });
                    if (!HasGarrison(w)) w.Alert($"{u.Name} will train {AbilityDefs.Get(id).Name} once the kin-band is garrisoned at home.", Pos, 1);
                    return;
                }

                case OrderType.ForgetPath:
                {
                    var u = w.FindUnitAny(o.TargetId);
                    if (u == null || u.Spec == PathId.None) return;
                    if (u.Squad == null || !u.Squad.Garrisoned)
                    {
                        w.Alert("A Vhorn can only unlearn its path at home (garrison first).", 1);
                        return;
                    }
                    if (Essence + 0.001f < Balance.RespecEssence)
                    {
                        w.Alert($"Unlearning a path costs {Balance.RespecEssence} essence.", 1);
                        return;
                    }
                    Essence -= Balance.RespecEssence;
                    string was = ClassDefs.Path(u.Spec).Name;
                    Training.RemoveAll(j => j.UnitId == u.Id);
                    PlayerUnits.ForgetPath(w, u);
                    w.Alert($"{u.Name} put the {was} path aside and can train either path again.", Pos, 1);
                    return;
                }

                case OrderType.SalvageItem:
                {
                    var it = Stash.Find(i => i.Id == o.TargetId);
                    if (it == null) return;
                    Stash.Remove(it);
                    var value = Items.SalvageValue(it);
                    foreach (var l in value.Items) w.Stock.Add(l.Kind, l.Amount);
                    w.Alert($"Salvaged {it.Name}: {value}.", 0);
                    return;
                }

                case OrderType.RecallCores:
                {
                    bool anyActive = false;
                    foreach (var s in w.Squads)
                    {
                        foreach (var m in s.Members)
                        {
                            if (m.Life == LifeState.Active) anyActive = true;
                        }
                    }
                    if (anyActive)
                    {
                        w.Alert("Kin-cores can only be recalled when no Vhorn is left standing. Send the kin-band to recover the cache.", 1);
                        return;
                    }
                    RecallAll(w);
                    return;
                }
            }
        }

        public static Cost CostOf(BenchJob job)
        {
            switch (job)
            {
                case BenchJob.Weapons: return WeaponsCost;
                case BenchJob.Armor: return ArmorCost;
                case BenchJob.Tool: return ToolCost;
                default: return SigilCost;
            }
        }

        /// <summary>Whether anyone in the kin-band is still below ferrite in the weapon (or any armour) slot.</summary>
        /// <summary>
        /// A slot below ferrite whose wearer would rather have plain ferrite (not a looted piece with a bonus
        /// they'd keep anyway), so the bench never makes gear nobody will wear.
        /// </summary>
        public static bool WantsFerrite(Unit m, GearSlot slot)
        {
            if ((m.Gear[(int)slot]?.Tier ?? 1) >= 2) return false;
            return Items.Gain(m, new Item { Slot = slot, Tier = 2, Role = m.Role }) > 0f;
        }

        public static bool NeedsFerrite(Squad sq, bool weapons)
        {
            foreach (var m in sq.Members)
            {
                if (weapons)
                {
                    if (WantsFerrite(m, GearSlot.Weapon)) return true;
                }
                else
                {
                    if (WantsFerrite(m, GearSlot.Head) || WantsFerrite(m, GearSlot.Chest) || WantsFerrite(m, GearSlot.Legs)) return true;
                }
            }
            return false;
        }

        private void RecallAll(World w)
        {
            foreach (var c in w.Caches)
            {
                if (c.Removed) continue;
                foreach (int id in c.UnitIds) ReceiveCore(w, id);
                c.Removed = true;
            }
            WipeRecallTimer = 0f;
        }

        private static bool AnyoneStanding(World w)
        {
            foreach (var s in w.Squads)
            foreach (var m in s.Members)
            {
                if (m.Life == LifeState.Active) return true;
            }
            return false;
        }

        private static bool AnyCache(World w)
        {
            foreach (var c in w.Caches)
            {
                if (!c.Removed) return true;
            }
            return false;
        }

        public void Update(World w)
        {
            float dt = Balance.Dt;
            int garrisons = GarrisonCount(w);
            bool raid = w.Boss != null && w.Boss.Active;

            // One kin-band, so nobody can fetch a wiped band's cores: the clan carries them home itself.
            if (!raid && AnyCache(w) && !AnyoneStanding(w))
            {
                WipeRecallTimer += dt;
                if (WipeRecallTimer >= Balance.WipeRecallSeconds)
                {
                    RecallAll(w);
                    w.Alert("The clan has carried the fallen kin-cores home to the Kin Cradle.", Pos, 2);
                }
            }
            else WipeRecallTimer = 0f;

            // Kin Cradle: rebirth the stockpile can't pay for still happens, slowly, so a wiped kin-band is never stuck.
            if (Regrowing == 0 && CradleQueue.Count > 0)
            {
                var u = w.FindUnitAny(CradleQueue[0]);
                if (u == null)
                {
                    CradleQueue.RemoveAt(0);
                }
                else
                {
                    RegrowStarved = !w.Stock.TrySpend(RegrowCostFor(u));
                    Regrowing = u.Id;
                    RegrowTimer = Balance.RegrowSeconds * (RegrowStarved ? Balance.StarvedRegrowMul : 1f);
                    CradleQueue.RemoveAt(0);
                }
            }
            if (Regrowing != 0)
            {
                var u = w.FindUnitAny(Regrowing);
                if (raid) CradleStatus = "Paused: the Cradle can't reach inside the raid";
                else
                {
                    RegrowTimer -= dt;
                    CradleStatus = RegrowStarved
                        ? $"Regrowing {u?.Name} slowly, no materials ({RegrowTimer:0}s)"
                        : $"Regrowing {u?.Name} ({RegrowTimer:0}s)";
                    if (RegrowTimer <= 0f)
                    {
                        Regrowing = 0;
                        if (u != null)
                        {
                            Combat.Regrow(w, u, CradleDoor());
                            w.Alert($"{u.Name} ({u.Def.Name}) has been regrown with gear, training and Doctrine intact.", Pos, 3);
                        }
                    }
                }
            }
            else if (CradleQueue.Count == 0) CradleStatus = "Idle";

            // War Hall: one Vhorn trains at a time, only while the kin-band is home.
            if (Training.Count == 0) HallStatus = "Idle";
            else
            {
                var job = Training[0];
                var u = w.FindUnitAny(job.UnitId);
                string name = $"{u?.Name}: {AbilityDefs.Get(job.Ability).Name}";
                if (u == null)
                {
                    Training.RemoveAt(0);
                }
                else if (garrisons == 0 || !u.Garrisoned)
                {
                    HallStatus = $"{name} (waiting for {u.Name} to be home and garrisoned)";
                }
                else
                {
                    job.Left -= dt;
                    HallStatus = $"Training {name} ({job.Left:0}s)";
                    if (job.Left <= 0f)
                    {
                        Training.RemoveAt(0);
                        PlayerUnits.Learn(w, u, job.Ability);
                        var p = ClassDefs.Path(ClassDefs.PathOf(job.Ability));
                        if (job.Ability == AbilityId.TitanForm)
                            w.Alert($"{u.Name}'s kin-core remembers the war-form! Titan Form learned: in hard fights {u.Name} grows into a living wall.", Pos, 3);
                        else
                            w.Alert($"{u.Name} learned {AbilityDefs.Get(job.Ability).Name}{(p != null ? $" ({p.Name})" : "")}.", Pos, 3);
                    }
                }
            }

            // Smelter: 2 ferrite -> 1 alloy, only with a garrison working it.
            if (garrisons == 0) SmelterStatus = w.Stock[ResourceKind.Ferrite] >= 2f ? "Idle: needs the kin-band garrisoned" : "Idle";
            else if (w.Stock[ResourceKind.Ferrite] < 2f)
            {
                SmelterStatus = "Idle: no ferrite";
                SmeltTimer = 0f;
            }
            else
            {
                SmeltTimer += dt * (1f + 0.5f * (garrisons - 1));
                SmelterStatus = $"Smelting ({SmeltTimer / Balance.SmeltSeconds:P0})";
                if (SmeltTimer >= Balance.SmeltSeconds)
                {
                    SmeltTimer = 0f;
                    w.Stock.Add(ResourceKind.Ferrite, -2f);
                    w.Stock.Add(ResourceKind.Alloy, 1f);
                }
            }

            // Salvage Bench
            if (Bench == BenchJob.None) BenchStatus = "Idle";
            else if (garrisons == 0) BenchStatus = $"{BenchName(w)}: waiting for the kin-band to garrison";
            else
            {
                BenchTimer -= dt;
                BenchStatus = $"{BenchName(w)} ({BenchTimer:0}s)";
                if (BenchTimer <= 0f) FinishBench(w);
            }
        }

        private string BenchName(World w)
        {
            var sq = w.FindSquad(BenchSquadId);
            switch (Bench)
            {
                case BenchJob.Weapons: return $"Ferrite arms for {sq?.Name}";
                case BenchJob.Armor: return $"Ferrite plate for {sq?.Name}";
                case BenchJob.Tool: return $"Scrap {ClassDefs.ToolName(BenchTool)}";
                case BenchJob.Sigil: return "Breach Sigil";
            }
            return "";
        }

        private void FinishBench(World w)
        {
            var sq = w.FindSquad(BenchSquadId);
            switch (Bench)
            {
                case BenchJob.Weapons:
                case BenchJob.Armor:
                    if (sq != null)
                    {
                        // Plain ferrite for every slot below it whose wearer would rather have it (a looted piece
                        // with a bonus they'd keep is left alone).
                        int made = 0, worn = 0;
                        foreach (var m in sq.Members)
                        {
                            foreach (var slot in Items.Slots)
                            {
                                bool want = Bench == BenchJob.Weapons ? slot == GearSlot.Weapon : (slot == GearSlot.Head || slot == GearSlot.Chest || slot == GearSlot.Legs);
                                if (!want || !WantsFerrite(m, slot)) continue;
                                var it = Items.Make(w, slot, 2, m.Role);
                                made++;
                                if (Items.Gain(m, it) > 0f)
                                {
                                    var old = PlayerUnits.Equip(m, it);
                                    if (old != null) Stash.Add(old);
                                    worn++;
                                }
                                else Stash.Add(it);
                            }
                        }
                        w.Alert(Bench == BenchJob.Weapons
                            ? $"{sq.Name}: {made} ferrite weapon(s) forged, {worn} put straight to use (+{Balance.WeaponTierDamage:P0} damage, +{Balance.MenderTierHeal:P0} healing)."
                            : $"{sq.Name}: {made} ferrite plate piece(s) forged, {worn} worn (a full set is +{Balance.ArmorTierHealth:P0} health, +{Balance.ArmorTierArmor:0} armour).", Pos, 3);
                    }
                    break;
                case BenchJob.Tool:
                {
                    var it = Items.Make(w, GearSlot.Tool, 1, Role.Tank, PathId.None, BenchTool);
                    Stash.Add(it);
                    w.Alert($"{it.Name} forged: it's in the stash. Any Vhorn can carry it ({ClassDefs.ToolBlurb(BenchTool)}).", Pos, 3);
                    break;
                }
                case BenchJob.Sigil:
                    SigilCrafted = true;
                    w.Boss?.OpenGate(w);
                    break;
            }
            Bench = BenchJob.None;
        }

        public Vec2 CradleDoor()
        {
            if (Buildings.TryGetValue(BuildingKind.KinCradle, out var s))
            {
                Vec2 toPlaza = (Pos - s.Pos).Normalized;
                return s.Pos + toPlaza * (s.HalfWidth + 2f);
            }
            return Pos;
        }
    }
}
