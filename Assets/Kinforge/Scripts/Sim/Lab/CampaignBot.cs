using System;
using System.Collections.Generic;
using System.Linq;

namespace Kinforge.Sim
{
    /// <summary>
    /// A scripted "player" that runs the intended progression on a real generated world, to check the game
    /// is completable and to measure pacing: hunt and gather, pick through the spoils (gear it can use, scrap
    /// for materials it is short of, essence for training), go home to close wounds, train path abilities at
    /// the War Hall, craft gear and the Sigil, then raid Rustmaw with phase-appropriate commands.
    /// Step it tick by tick (replays) or call <see cref="Run"/>.
    /// </summary>
    public sealed class CampaignBot
    {
        private sealed class BuyStep
        {
            public string Name;
            public Func<World, bool> Done;
            public Cost Cost;
            public Action<World> Buy;
        }

        public readonly World W;
        public readonly int Seed;
        /// <summary>The path each class trains (unnamed classes follow their default).</summary>
        public readonly PathId[] Paths;
        /// <summary>Lowest field level before it raids.</summary>
        public int ReadyLevel = 6;
        /// <summary>Log every hunt, gather, spoils pick and equip, not just the decisions.</summary>
        public bool Verbose;

        /// <summary>Every log line ("[mm:ss] text"), and a hook for each as it happens.</summary>
        public readonly List<string> Log = new List<string>();
        public Action<World, string> OnLog;
        /// <summary>Called after every tick, with whether the band is raiding.</summary>
        public Action<World, bool> OnStep;
        /// <summary>Milestone name → game time it was first reached.</summary>
        public readonly Dictionary<string, float> Milestones = new Dictionary<string, float>();

        public int Looted, Scrapped, Absorbed, Equipped;
        public int Raids, TripsHome, Retreats;
        /// <summary>The band falls back once this few are left standing (a wipe ends the run).</summary>
        public int RetreatAt = 2;
        /// <summary>While training still needs essence, a mob is looted only if its gear is worth this much per essence given up.</summary>
        public float LootPerEssence = 0.4f;
        public int TitanRises, TitanClashes, TitanShelters, TitanViolations;
        public bool Raiding => _raiding;
        public int Ticks => _t;

        private readonly List<BuyStep> _steps;
        private CommandType _lastCmd = CommandType.DefensiveFormation;
        private bool _raiding;
        private int _alertIdx;
        private int _t;

        public CampaignBot(int seed, bool titan = true, PathId[] paths = null)
        {
            Seed = seed;
            W = World.Create(seed);
            W.TitanEnabled = titan;
            Paths = paths ?? new PathId[0];
            _steps = new List<BuyStep>
            {
                new BuyStep { Name = "War Hall 2", Done = x => x.Base.WarHallLevel >= 2, Cost = PlayerBase.WarHallCost[1], Buy = x => x.Issue(new PlayerOrder { Type = OrderType.UpgradeWarHall }) },
                new BuyStep { Name = "Arms", Done = x => !PlayerBase.NeedsFerrite(Band, true) || x.Base.Bench == BenchJob.Weapons, Cost = PlayerBase.WeaponsCost, Buy = x => x.Issue(new PlayerOrder { Type = OrderType.CraftWeapons, TargetId = Band.Id }) },
                new BuyStep { Name = "Plate", Done = x => !PlayerBase.NeedsFerrite(Band, false) || x.Base.Bench == BenchJob.Armor, Cost = PlayerBase.ArmorCost, Buy = x => x.Issue(new PlayerOrder { Type = OrderType.CraftArmor, TargetId = Band.Id }) },
                new BuyStep { Name = "Sigil", Done = x => x.Base.SigilCrafted || x.Base.Bench == BenchJob.Sigil, Cost = PlayerBase.SigilCost, Buy = x => x.Issue(new PlayerOrder { Type = OrderType.CraftSigil }) },
            };
        }

        public Squad Band => W.Squads[0];

        /// <summary>Plays until Rustmaw falls, maxMinutes pass, or stop() says so (checked every game second).</summary>
        public bool Run(int maxMinutes, Func<bool> stop = null)
        {
            int maxTicks = maxMinutes * 60 * 20;
            while (_t < maxTicks && !W.Victory && !W.Defeat)
            {
                Step();
                if (stop != null && _t % 20 == 0 && stop()) break;
            }
            return W.Victory;
        }

        private void Say(string s)
        {
            Log.Add($"[{(int)W.Time / 60:00}:{(int)W.Time % 60:00}] {s}");
            OnLog?.Invoke(W, s);
        }

        private void Mile(string name, bool cond)
        {
            if (cond && !Milestones.ContainsKey(name))
            {
                Milestones[name] = W.Time;
                Say("MILESTONE " + name);
            }
        }

        public float MilestoneAt(string name) => Milestones.TryGetValue(name, out float t) ? t : -1f;

        public PathId PlanFor(Role r)
        {
            foreach (var p in Paths)
                if (ClassDefs.Path(p)?.Role == r) return p;
            return PlayerUnits.DefaultPath(r);
        }

        /// <summary>One tick: step the world, then think (spoils every second, everything else every 5 s).</summary>
        public void Step()
        {
            var w = W;
            int t = _t++;
            w.Step();
            OnStep?.Invoke(w, _raiding);
            foreach (var ev in w.Events)
            {
                if (ev.Type == SimEventType.AbilityUnlocked && ev.Ability == AbilityId.TitanForm)
                {
                    if (!Milestones.ContainsKey("Titan Form")) Milestones["Titan Form"] = w.Time;
                    Say($"MILESTONE Titan Form unlocked ({w.FindUnitAny(ev.A)?.Name})");
                }
                else if (ev.Type == SimEventType.TitanRise) TitanRises++;
                else if (ev.Type == SimEventType.TitanClash) TitanClashes++;
                else if (ev.Type == SimEventType.TitanShelter) TitanShelters++;
            }
            if (t % 20 == 0 && Titan.CheckInvariants(w) is string bad)
            {
                if (TitanViolations++ == 0) Say("TITAN INVARIANT " + bad);
            }
            if (Verbose)
            {
                while (_alertIdx < w.Alerts.Count)
                {
                    var a = w.Alerts[_alertIdx++];
                    if (a.Severity >= 2) Say("  alert: " + a.Text);
                }
            }
            if (w.Victory)
            {
                Mile("Victory", true);
                return;
            }
            if (w.Defeat)
            {
                Mile("Defeat", true);
                return;
            }
            if (t % 10 == 0) Retreat(Band);

            var band = Band;
            Mile("War Hall 2", w.Base.WarHallLevel >= 2);
            Mile("First ferrite gear", band.Members.Any(m => m.WeaponTier > 1 || m.ArmorTier > 1));
            Mile("All ferrite gear", !PlayerBase.NeedsFerrite(band, true) && !PlayerBase.NeedsFerrite(band, false));
            Mile("Level 3", band.Members.Min(m => m.Level) >= 3);
            Mile("Level 6", band.Members.Min(m => m.Level) >= 6);
            Mile("All paths chosen", band.Members.All(m => m.Spec != PathId.None));
            Mile("All paths complete", band.Members.All(m => m.Spec != PathId.None && m.Knows(ClassDefs.Path(m.Spec).Rank2)));
            Mile("Sigil", w.Base.SigilCrafted);
            Mile("Boss phase 2", w.Boss.Phase >= 2);
            Mile("Boss phase 3", w.Boss.Phase >= 3);

            // Raid commander: read the boss every half second.
            if (_raiding && w.Boss.Active && t % 10 == 0)
            {
                var boss = w.Boss;
                CommandType want = CommandType.DefensiveFormation;
                if (boss.Phase == 1) want = boss.VentsExposed || boss.Staggered ? CommandType.Charge : CommandType.SpreadOut;
                else if (boss.Phase == 2) want = boss.MendersAlive > 0 ? CommandType.FocusFire : CommandType.DefensiveFormation;
                else if (boss.Phase == 3) want = boss.BlastPending || boss.NextBlastIn < 2.5f ? CommandType.Stack : CommandType.Charge;
                var ids = w.Squads.Where(s => !s.Wiped && !s.Garrisoned).Select(s => s.Id).ToList();
                if (want != _lastCmd)
                {
                    w.Issue(With(new PlayerOrder { Type = OrderType.SetCommand, Command = want }, ids));
                    _lastCmd = want;
                }
                if (boss.Phase == 2 && t % 40 == 0)
                {
                    var mender = boss.Group.Members.FirstOrDefault(m => m.Kind == UnitKind.ScrapMender && m.IsActive);
                    if (mender != null) w.Issue(With(new PlayerOrder { Type = OrderType.Attack, TargetId = mender.Id }, ids));
                }
            }

            // Spoils and gear: the "player" picks through bodies as soon as a fight is over.
            if (t % 20 == 0 && !_raiding) Loot(band);

            if (t % 100 != 0) return; // otherwise it thinks every 5 seconds

            // Training: whoever can learn something now does.
            Train(band);

            // Buy whatever the plan needs next.
            foreach (var s in _steps)
            {
                if (s.Done(w)) continue;
                bool benchStep = s.Name == "Arms" || s.Name == "Plate" || s.Name == "Sigil";
                if (benchStep && w.Base.Bench != BenchJob.None) break;
                if (w.Stock.Has(s.Cost))
                {
                    s.Buy(w);
                    Say($"buy {s.Name}");
                }
                break;
            }

            var remaining = _steps.Where(s => !s.Done(w)).ToList();
            // Raid-ready: veterans, levelled, and every path trained to rank II.
            bool trained = band.Members.Average(m => m.Doctrine.Tier(CommandType.DefensiveFormation)) >= 2f
                           && band.Members.Min(m => m.Level) >= ReadyLevel
                           && w.Base.Training.Count == 0 && !CanTrainSomething(band)
                           && band.Members.All(m => m.Spec != PathId.None && m.Knows(ClassDefs.Path(m.Spec).Rank2));
            bool ready = remaining.Count == 0 && w.Base.Bench == BenchJob.None && trained;

            // What do we still need, in raw materials (alloy counts as 2 ferrite)?
            var need = new float[6];
            foreach (var s in remaining)
                foreach (var it in s.Cost.Items) need[(int)it.Kind] += it.Amount;
            // Dead kin waiting at the Cradle need their rebirth materials too.
            foreach (int id in w.Base.CradleQueue)
            {
                var dead = w.FindUnitAny(id);
                if (dead != null) foreach (var it in w.Base.RegrowCostFor(dead).Items) need[(int)it.Kind] += it.Amount;
            }
            float alloyShort = Math.Max(0f, need[(int)ResourceKind.Alloy] - w.Stock[ResourceKind.Alloy]);
            need[(int)ResourceKind.Ferrite] += alloyShort * 2f;
            var shortfall = new float[6];
            for (int i = 0; i < 6; i++) shortfall[i] = Math.Max(0f, need[i] - w.Stock.Amounts[i]);

            // Not ready while dead kin wait at the Cradle for materials we lack: go and gather them first.
            if (shortfall.Sum() >= 1f) ready = false;

            bool canSmelt = alloyShort > 0f && w.Stock[ResourceKind.Ferrite] >= 2f;
            bool benchWaiting = w.Base.Bench != BenchJob.None;

            foreach (var sq in w.Squads)
            {
                if (sq.Wiped)
                {
                    // One kin-band: its cores come home through the recall (there is nobody to fetch them).
                    if (w.Caches.Count > 0) w.Issue(new PlayerOrder { Type = OrderType.RecallCores });
                    continue;
                }
                if (sq.InCombat) continue;
                if (_raiding) continue;

                // Push your luck, but not too far: deep wounds only close at home.
                float worstWound = sq.Members.Where(m => m.Life != LifeState.Dead).Select(m => m.Wound).DefaultIfEmpty(0f).Max();
                bool wounded = worstWound > 0.35f || sq.Members.Any(m => m.Life == LifeState.Downed);
                if (sq.Garrisoned && worstWound > 0.02f) continue;
                if (wounded && !sq.Garrisoned)
                {
                    if (sq.Task != SquadTask.Garrison)
                    {
                        w.Issue(new PlayerOrder { Type = OrderType.Garrison, Squads = { sq.Id } });
                        TripsHome++;
                        Say($"{sq.Name} heads home to close wounds (worst {worstWound:P0}), carrying {sq.CarryLoad:0}");
                    }
                    continue;
                }

                // Garrison duty when smelting or the bench is the bottleneck.
                // (Only alloy missing, and ferrite on hand to smelt it.)
                float otherShort = shortfall.Sum() - shortfall[(int)ResourceKind.Ferrite] - shortfall[(int)ResourceKind.Alloy];
                bool garrisonDuty = benchWaiting || (canSmelt && otherShort < 1f) || w.Base.Training.Count > 0;
                if (garrisonDuty)
                {
                    if (!sq.Garrisoned && sq.Task != SquadTask.Garrison)
                    {
                        w.Issue(new PlayerOrder { Type = OrderType.Garrison, Squads = { sq.Id } });
                        Say($"{sq.Name} garrisons (smelt {alloyShort:0} alloy, bench {w.Base.Bench})");
                    }
                    continue;
                }
                if (sq.CoresCarried > 0 && sq.Task != SquadTask.Return)
                {
                    w.Issue(new PlayerOrder { Type = OrderType.ReturnToBase, Squads = { sq.Id } });
                    continue;
                }

                bool hurt = sq.Members.Any(m => m.IsActive && (m.Injured || m.HpFraction < 0.55f));
                if (hurt && !sq.Garrisoned)
                {
                    if (sq.Stance != CommandType.Rest && sq.Task == SquadTask.Idle)
                        w.Issue(new PlayerOrder { Type = OrderType.SetCommand, Command = CommandType.Rest, Squads = { sq.Id } });
                    if (sq.Task == SquadTask.Idle) continue;
                }
                if (sq.Stance == CommandType.Rest && hurt) continue;

                if (ready) continue; // handled below
                if (sq.Task != SquadTask.Idle && !sq.Garrisoned) continue;

                // Pick the biggest raw shortfall; hide comes from hunting.
                int kind = -1;
                float best = 0f;
                foreach (int i in new[] { (int)ResourceKind.Hide, (int)ResourceKind.Ferrite, (int)ResourceKind.Stone, (int)ResourceKind.Fiber, (int)ResourceKind.Scrap })
                {
                    if (shortfall[i] > best)
                    {
                        best = shortfall[i];
                        kind = i;
                    }
                }
                if (kind < 0 || (remaining.Count == 0 && !trained && best < 1f)) kind = (int)ResourceKind.Hide; // nothing to buy or regrow: go train
                if (kind == (int)ResourceKind.Hide)
                {
                    int maxTier = sq.Members.Average(m => m.Doctrine.Tier(CommandType.DefensiveFormation)) >= 1.5 && sq.Members.Average(m => m.ArmorTier) >= 2 ? 2 : 1;
                    var target = w.Units.Where(u => u.Faction == Faction.Enemy && u.IsActive && u.Group != null && u.Group.IsCamp && u.Group.Tier <= maxTier && u.Kind != UnitKind.SalvageDrone)
                        .OrderBy(u => Vec2.Distance(u.Pos, w.BasePos)).FirstOrDefault();
                    if (target != null)
                    {
                        if (sq.Stance != CommandType.DefensiveFormation)
                            w.Issue(new PlayerOrder { Type = OrderType.SetCommand, Command = CommandType.DefensiveFormation, Squads = { sq.Id } });
                        w.Issue(new PlayerOrder { Type = OrderType.Move, Pos = target.Pos + (w.BasePos - target.Pos).Normalized * 9f, Squads = { sq.Id } });
                        if (Verbose) Say($"{sq.Name} hunts {target.Group.Name} (tier {target.Group.Tier}) for hide");
                        continue;
                    }
                    kind = (int)ResourceKind.Ferrite;
                }
                var rk = (ResourceKind)kind;
                var node = w.Nodes.Where(n => !n.Removed && n.Kind == rk).OrderBy(n => Vec2.Distance(n.Pos, w.BasePos)).FirstOrDefault();
                if (node != null)
                {
                    w.Issue(new PlayerOrder { Type = OrderType.Gather, TargetId = node.Id, Squads = { sq.Id } });
                    if (Verbose) Say($"{sq.Name} gathers {Stockpile.Name(rk)} ({best:0} short)");
                }
            }

            if (ready && !_raiding)
            {
                var ids = w.Squads.Select(s => s.Id).ToList();
                bool allHealthy = w.Squads.All(s => s.Members.All(m => m.Life == LifeState.Active && !m.Injured && m.Wound < 0.02f && m.ManaFraction > 0.9f));
                if (!allHealthy)
                {
                    foreach (var sq in w.Squads)
                        if (!sq.Garrisoned) w.Issue(new PlayerOrder { Type = OrderType.Garrison, Squads = { sq.Id } });
                    return;
                }
                _raiding = true;
                Raids++;
                Mile("First raid", true);
                Say("RAID: the kin-band heads for Breach Hold");
                w.Issue(With(new PlayerOrder { Type = OrderType.SetCommand, Command = CommandType.DefensiveFormation }, ids));
                w.Issue(With(new PlayerOrder { Type = OrderType.Move, Pos = w.ArenaCenter + (w.BasePos - w.ArenaCenter).Normalized * 10f }, ids));
            }
            if (_raiding && !w.Boss.Active && w.Boss.Phase == 0)
            {
                var ids = w.Squads.Where(s => !s.Wiped).Select(s => s.Id).ToList();
                if (ids.Count == 0 || w.Squads.Any(s => s.Members.Count(m => m.Life == LifeState.Active) < 3))
                {
                    _raiding = false;
                    Say("raid failed: regroup at base");
                    foreach (var sq in w.Squads) if (!sq.Wiped) w.Issue(new PlayerOrder { Type = OrderType.Garrison, Squads = { sq.Id } });
                }
                else if (w.Squads.All(s => s.Task == SquadTask.Idle))
                    w.Issue(With(new PlayerOrder { Type = OrderType.Move, Pos = w.ArenaCenter + (w.BasePos - w.ArenaCenter).Normalized * 10f }, ids));
            }
        }

        /// <summary>
        /// Cut your losses: with the fight going badly, run for home. A wipe ends the run, so a commander
        /// would rather leave the fallen behind (their kin-cores ride home with the survivors).
        /// </summary>
        private void Retreat(Squad sq)
        {
            if (sq == null || !sq.InCombat || sq.Wiped || sq.Task == SquadTask.Garrison) return;
            int standing = 0;
            float hp = 0f, max = 0f;
            foreach (var m in sq.Members)
            {
                max += m.MaxHp;
                if (m.Life != LifeState.Active) continue;
                standing++;
                hp += m.Hp;
            }
            if (standing > RetreatAt && hp > 0.2f * max) return;
            W.Issue(new PlayerOrder { Type = OrderType.Garrison, Squads = { sq.Id } });
            Retreats++;
            if (_raiding)
            {
                _raiding = false;
                _lastCmd = CommandType.DefensiveFormation;
                W.Issue(new PlayerOrder { Type = OrderType.SetCommand, Command = CommandType.DefensiveFormation, Squads = { sq.Id } });
            }
            Say($"{sq.Name} retreats ({standing} standing, {hp / max:P0} health)");
        }

        private bool CanTrainSomething(Squad sq)
        {
            foreach (var m in sq.Members)
            {
                foreach (var o in ClassDefs.Options(m))
                {
                    if (o.Path != PathId.None && o.Path != PlanFor(m.Role)) continue;
                    if (W.Base.TrainBlock(W, m, o.Ability) == null) return true;
                }
            }
            return false;
        }

        /// <summary>Queues training for anyone who can learn their planned next ability.</summary>
        private void Train(Squad sq)
        {
            // Orders apply next tick, so budget the essence across this think's orders.
            float budget = W.Base.Essence;
            foreach (var m in sq.Members)
            {
                if (m.Life == LifeState.Dead || W.Base.IsTraining(m.Id, AbilityId.None)) continue;
                foreach (var o in ClassDefs.Options(m))
                {
                    if (o.Path != PathId.None && o.Path != PlanFor(m.Role)) continue;
                    if (W.Base.TrainBlock(W, m, o.Ability) != null || o.Essence > budget) continue;
                    budget -= o.Essence;
                    W.Issue(new PlayerOrder { Type = OrderType.TrainAbility, TargetId = m.Id, Arg = (int)o.Ability });
                    Say($"train {m.Name} ({m.Def.Name}, level {m.Level}): {AbilityDefs.Get(o.Ability).Name}");
                    break;
                }
            }
        }

        /// <summary>Essence still needed for everything the plan will train.</summary>
        private float EssenceWanted(Squad sq)
        {
            float need = 0f;
            foreach (var m in sq.Members)
            {
                foreach (var o in ClassDefs.Options(m))
                {
                    if (o.Path != PathId.None && o.Path != PlanFor(m.Role)) continue;
                    need += o.Essence;
                    if (o.Rank == 1)
                    {
                        var p = ClassDefs.Path(o.Path);
                        need += ClassDefs.Option(p.Rank2, p.Id, 2).Essence;
                    }
                }
            }
            return Math.Max(0f, need - W.Base.Essence - sq.Essence);
        }

        /// <summary>
        /// Makes the one choice for each defeated mob's spoils (gear worth wearing > scrap the kin-band is short
        /// of > essence training still needs > scrap) and puts on any upgrade in the pack or, at home, the stash.
        /// </summary>
        private void Loot(Squad sq)
        {
            var w = W;
            if (sq.InCombat || sq.Wiped) return;
            float essenceWanted = EssenceWanted(sq);
            foreach (var r in Spoils.Near(w, sq))
            {
                SpoilsChoice pick;
                // What the gear is worth: each piece's best upgrade for someone who could wear it.
                float gearValue = 0f;
                foreach (var it in r.Items)
                {
                    float best = sq.Members.Where(m => it.Fits(m)).Select(m => Items.Gain(m, it)).DefaultIfEmpty(0f).Max();
                    if (best > 1f) gearValue += best;
                }
                bool hideShort = r.Scrap.Any(l => l.Kind == ResourceKind.Hide) && w.Stock[ResourceKind.Hide] + sq.CarryLoad < 40f;
                // A whole mob's essence is a lot to give up: the gear has to be worth it while training still needs essence.
                float bar = essenceWanted > 0f ? Math.Max(2f, r.Essence * LootPerEssence) : 2f;
                if (gearValue > bar && Spoils.Block(w, sq, r, SpoilsChoice.Loot) == null) pick = SpoilsChoice.Loot;
                else if (hideShort && (essenceWanted <= 0f || w.Stock[ResourceKind.Hide] < 15f)) pick = SpoilsChoice.Scrap;
                else if (essenceWanted > 0f) pick = SpoilsChoice.Essence;
                else pick = SpoilsChoice.Scrap;
                if (pick == SpoilsChoice.Essence) essenceWanted -= r.Essence;
                if (pick == SpoilsChoice.Loot) Looted++;
                else if (pick == SpoilsChoice.Scrap) Scrapped++;
                else Absorbed++;
                w.Issue(new PlayerOrder { Type = OrderType.TakeSpoils, TargetId = r.Id, Arg = (int)pick, Squads = { sq.Id } });
                if (Verbose) Say($"spoils: {pick} the {r.Name} ({r.Bodies} bodies){(pick == SpoilsChoice.Loot ? ": " + string.Join(", ", r.Items.Select(i => i.Name)) : pick == SpoilsChoice.Essence ? $": {r.Essence} essence" : "")}");
            }
            bool home = Orders.AtHome(w, sq);
            var pool = home ? sq.Pack.Concat(w.Base.Stash).ToList() : sq.Pack.ToList();
            foreach (var it in pool)
            {
                var best = sq.Members.Where(m => m.Life != LifeState.Dead && it.Fits(m)).OrderByDescending(m => Items.Gain(m, it)).FirstOrDefault();
                if (best == null || Items.Gain(best, it) <= 0.5f) continue;
                w.Issue(new PlayerOrder { Type = OrderType.EquipItem, TargetId = it.Id, Arg = best.Id });
                Equipped++;
                if (Verbose) Say($"equip {it.Name} on {best.Name}");
                break; // one swap per think, so the next think sees the new gear
            }
            if (home)
            {
                // Keep the stash tidy: break down anything nobody would wear.
                foreach (var it in w.Base.Stash.ToList())
                {
                    if (sq.Members.Any(m => it.Fits(m) && Items.Gain(m, it) > 0f)) continue;
                    w.Issue(new PlayerOrder { Type = OrderType.SalvageItem, TargetId = it.Id });
                }
            }
        }

        private static PlayerOrder With(PlayerOrder o, IEnumerable<int> ids)
        {
            o.Squads.AddRange(ids);
            return o;
        }
    }
}
