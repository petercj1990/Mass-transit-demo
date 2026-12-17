using System.Linq;
using Kinforge.Sim;
using Xunit;

namespace Kinforge.Sim.Tests
{
    /// <summary>The roguelike loop: spoils, field levels, War Hall training, gear, paths and bonds.</summary>
    public class BuildTests
    {
        private static Unit KillOne(World w, Squad sq, UnitKind kind, Vec2 at)
        {
            var e = Scenarios.AddPack(w, at, kind).Members[0];
            Combat.Deal(w, sq.Member(Role.Melee), e, 99999f, DamageType.Kinetic, HitFlags.Melee);
            Assert.Equal(LifeState.Dead, e.Life);
            return e;
        }

        [Fact]
        public void Every_kill_leaves_remains_to_loot_scrap_or_absorb()
        {
            var w = Scenarios.Blank(1);
            var sq = Scenarios.AddSquad(w, new Vec2(40f, 40f), 0, CommandType.DefensiveFormation);
            KillOne(w, sq, UnitKind.Rockback, new Vec2(40f, 46f));
            KillOne(w, sq, UnitKind.Rockback, new Vec2(42f, 46f));
            KillOne(w, sq, UnitKind.Rockback, new Vec2(44f, 46f));
            var near = Spoils.Near(w, sq);
            Assert.Equal(3, near.Count);
            Assert.Equal(0f, sq.CarryLoad); // nothing is taken automatically any more

            // Loot: the gear goes in the pack.
            var looted = near[0];
            if (looted.Items.Count == 0) looted.Items.Add(Items.Make(w, GearSlot.Head, 2, Role.Tank, PathId.Bulwark));
            var item = looted.Items[0];
            w.Issue(new PlayerOrder { Type = OrderType.TakeSpoils, TargetId = looted.Id, Arg = (int)SpoilsChoice.Loot });
            // Scrap: materials in the packs.
            w.Issue(new PlayerOrder { Type = OrderType.TakeSpoils, TargetId = near[1].Id, Arg = (int)SpoilsChoice.Scrap });
            // Essence: carried, and a sip of mana and stamina for everyone.
            var mender = sq.Member(Role.Healer);
            mender.Mana = 0f;
            int essence = near[2].Essence;
            w.Issue(new PlayerOrder { Type = OrderType.TakeSpoils, TargetId = near[2].Id, Arg = (int)SpoilsChoice.Essence });
            w.Step();

            Assert.Contains(item, sq.Pack);
            Assert.True(sq.CarryLoad > 10f);
            Assert.Equal(essence, sq.Essence, 2);
            Assert.True(mender.Mana >= mender.MaxMana * Balance.EssenceRestore * 0.99f);
            Assert.Empty(Spoils.Near(w, sq));
        }

        [Fact]
        public void Spoils_wait_for_the_fight_to_end_and_rot_when_left_behind()
        {
            var w = Scenarios.Blank(1);
            var sq = Scenarios.AddSquad(w, new Vec2(40f, 40f), 0, CommandType.DefensiveFormation);
            KillOne(w, sq, UnitKind.Cratermaw, new Vec2(40f, 46f));
            var r = w.Remains[0];
            sq.InCombat = true;
            Assert.Equal("still fighting", Spoils.Block(w, sq, r, SpoilsChoice.Essence));
            Assert.Empty(Spoils.Near(w, sq));
            sq.InCombat = false;
            r.Items.Clear();
            Assert.Equal("it dropped no gear", Spoils.Block(w, sq, r, SpoilsChoice.Loot));

            // Walk away: the remains rot.
            foreach (var m in sq.Members) m.Pos = new Vec2(200f, 200f);
            for (int i = 0; i < 20 * (int)(Balance.SpoilsLinger + 2f); i++)
            {
                foreach (var m in sq.Members) m.Pos = new Vec2(200f, 200f);
                w.Step();
            }
            Assert.Empty(w.Remains);
        }

        [Fact]
        public void The_haul_is_banked_at_home_and_lost_in_a_wipe()
        {
            var w = Scenarios.Blank(1);
            var sq = Scenarios.AddSquad(w, new Vec2(40f, 40f), 0, CommandType.DefensiveFormation);
            sq.Pack.Add(Items.Make(w, GearSlot.Chest, 2, Role.Healer, PathId.Warden));
            sq.Essence = 17f;
            SquadSystem.Garrison(w, sq);
            Assert.Empty(sq.Pack);
            Assert.Single(w.Base.Stash);
            Assert.Equal(17f, w.Base.Essence, 2);

            var w2 = Scenarios.Blank(2);
            var sq2 = Scenarios.AddSquad(w2, new Vec2(60f, 60f), 0, CommandType.DefensiveFormation);
            sq2.Pack.Add(Items.Make(w2, GearSlot.Chest, 2, Role.Healer));
            sq2.Essence = 30f;
            foreach (var m in sq2.Members.ToList()) Combat.Deal(w2, null, m, 99999f, DamageType.Thermal, HitFlags.Environment);
            Assert.True(sq2.Wiped);
            Assert.Empty(sq2.Pack);
            Assert.Equal(0f, sq2.Essence);
        }

        [Fact]
        public void Kills_level_the_kin_band_up_in_the_field()
        {
            var w = Scenarios.Blank(3);
            var sq = Scenarios.AddSquad(w, new Vec2(40f, 40f), 1, CommandType.DefensiveFormation, 2);
            var tank = sq.Member(Role.Tank);
            float hp = tank.MaxHp, mana = tank.MaxMana;
            Scenarios.AddPack(w, new Vec2(40f, 50f), UnitKind.Cratermaw, UnitKind.Cratermaw, UnitKind.Cratermaw);
            for (int i = 0; i < 20 * 90 && w.Reports.Count == 0; i++) w.Step();
            Assert.Single(w.Reports);
            Assert.Equal("Victory", w.Reports[0].Result);
            float xp = 3 * UnitDefs.Get(UnitKind.Cratermaw).XpValue * Balance.LevelXpPerKill;
            Assert.All(sq.Members.Where(m => m.Life != LifeState.Dead), m => Assert.Equal(xp, m.Xp, 2));
            Assert.Equal(2, tank.Level);
            Assert.Equal(hp * (1f + Balance.LevelHealth), tank.MaxHp, 2);
            Assert.Equal(mana * (1f + Balance.LevelResource), tank.MaxMana, 2);
            Assert.Contains(w.Reports[0].Lines, l => l.Text == "reached level 2");
            var spoils = Assert.Single(w.Remains); // one mob, one cache of spoils
            Assert.Equal(3, spoils.Bodies);
        }

        [Fact]
        public void Abilities_are_trained_at_home_with_essence_and_a_path_is_a_commitment()
        {
            var w = Scenarios.Blank(1);
            var sq = Scenarios.AddSquad(w, new Vec2(40f, 40f), 0, CommandType.DefensiveFormation);
            var bruiser = sq.Member(Role.Melee);
            Assert.Null(bruiser.Slot(AbilityId.CorrodeEdge));
            Assert.Equal("needs level 2", w.Base.TrainBlock(w, bruiser, AbilityId.CorrodeEdge));
            PlayerUnits.SetLevel(bruiser, 3);
            Assert.Equal($"needs {Balance.SharedEssence} essence", w.Base.TrainBlock(w, bruiser, AbilityId.CorrodeEdge));
            w.Base.Essence = 100f;

            w.Issue(new PlayerOrder { Type = OrderType.TrainAbility, TargetId = bruiser.Id, Arg = (int)AbilityId.SkullCrack });
            w.Step();
            Assert.Equal(100f - Balance.Rank1Essence, w.Base.Essence, 2);
            for (int i = 0; i < 20 * 20; i++) w.Step();
            Assert.False(bruiser.Knows(AbilityId.SkullCrack)); // only at home, garrisoned

            SquadSystem.Garrison(w, sq);
            for (int i = 0; i < 20 * (int)(Balance.Rank1TrainSeconds + 1f); i++) w.Step();
            Assert.True(bruiser.Knows(AbilityId.SkullCrack));
            Assert.Equal(PathId.Breaker, bruiser.Spec);
            Assert.Equal("follows the Breaker path", w.Base.TrainBlock(w, bruiser, AbilityId.Eviscerate));

            // Unlearning the path costs essence and frees both path abilities.
            w.Issue(new PlayerOrder { Type = OrderType.ForgetPath, TargetId = bruiser.Id });
            w.Step();
            Assert.Equal(PathId.None, bruiser.Spec);
            Assert.False(bruiser.Knows(AbilityId.SkullCrack));
            Assert.Null(w.Base.TrainBlock(w, bruiser, AbilityId.Eviscerate));
        }

        [Fact]
        public void Gear_fits_its_class_and_tools_give_any_class_their_ability()
        {
            var w = Scenarios.Blank(1);
            var sq = Scenarios.AddSquad(w, new Vec2(40f, 40f), 0, CommandType.DefensiveFormation);
            var tank = sq.Member(Role.Tank);
            var mender = sq.Member(Role.Healer);
            Assert.Null(tank.Slot(AbilityId.RaiseRampart));
            Assert.NotNull(sq.Member(Role.Warwright).Slot(AbilityId.RaiseRampart)); // starts with a shovel
            Assert.NotNull(sq.Member(Role.Siege).Slot(AbilityId.BoltTurret));        // and a hammer

            var shovel = Items.Make(w, GearSlot.Tool, 1, Role.Tank, PathId.None, ToolKind.Shovel);
            var robe = Items.Make(w, GearSlot.Chest, 2, Role.Healer, PathId.Warden);
            sq.Pack.Add(shovel);
            sq.Pack.Add(robe);
            w.Issue(new PlayerOrder { Type = OrderType.EquipItem, TargetId = robe.Id, Arg = tank.Id });
            w.Issue(new PlayerOrder { Type = OrderType.EquipItem, TargetId = shovel.Id, Arg = tank.Id });
            w.Issue(new PlayerOrder { Type = OrderType.EquipItem, TargetId = robe.Id, Arg = mender.Id });
            w.Step();
            Assert.Same(shovel, tank.Gear[(int)GearSlot.Tool]);
            Assert.NotNull(tank.Slot(AbilityId.RaiseRampart));
            Assert.Same(robe, mender.Gear[(int)GearSlot.Chest]);
            Assert.Single(sq.Pack); // the mender's old robe went in the pack
            Assert.NotSame(robe, tank.Gear[(int)GearSlot.Chest]);
        }

        [Fact]
        public void A_full_ferrite_kit_matches_the_old_gear_tiers()
        {
            var w = Scenarios.Blank(1);
            var sq = Scenarios.AddSquad(w, new Vec2(40f, 40f), 0, CommandType.DefensiveFormation);
            var tank = sq.Member(Role.Tank);
            float hp = tank.MaxHp, armor = tank.Armor;
            Scenarios.GearUp(w, tank, 2);
            Assert.Equal(hp * (1f + Balance.ArmorTierHealth), tank.MaxHp, 1);
            Assert.Equal(armor + Balance.ArmorTierArmor, tank.Armor, 2);
            Assert.Equal(1f + Balance.WeaponTierDamage, tank.DamageMultiplier, 3);
            Assert.Equal(2, tank.ArmorTier);
        }

        [Fact]
        public void Crafting_forges_ferrite_for_the_band_but_keeps_better_loot_on()
        {
            var w = World.Create(4);
            var sq = w.Squads[0];
            var mender = sq.Member(Role.Healer);
            var loot = Items.Make(w, GearSlot.Weapon, 3, Role.Healer, PathId.Lifebinder);
            PlayerUnits.Equip(mender, loot);
            w.Stock.Add(ResourceKind.Alloy, 100f);
            w.Stock.Add(ResourceKind.Hide, 100f);
            w.Issue(new PlayerOrder { Type = OrderType.CraftWeapons, TargetId = sq.Id });
            w.Step();
            SquadSystem.Garrison(w, sq);
            for (int i = 0; i < 20 * (int)(PlayerBase.WeaponsSeconds + 1f); i++) w.Step();
            Assert.All(sq.Members, m => Assert.True(m.WeaponTier >= 2));
            Assert.Same(loot, mender.Weapon); // the rustforged staff stays on; nobody forges a worse one
            Assert.Equal(4, w.Base.Stash.Count(it => it.Slot == GearSlot.Weapon && it.Tier == 1)); // the old scrap weapons
            Assert.DoesNotContain(w.Base.Stash, it => it.Role == Role.Healer && it.Slot == GearSlot.Weapon);
        }

        [Fact]
        public void Shields_soak_hits_and_the_wounds_they_would_leave()
        {
            var w = Scenarios.Blank(1);
            var sq = Scenarios.AddSquad(w, new Vec2(40f, 40f), 0, CommandType.DefensiveFormation);
            var tank = sq.Member(Role.Tank);
            var maw = Scenarios.AddPack(w, new Vec2(40f, 70f), UnitKind.Cratermaw).Members[0];
            float hp = tank.Hp;
            Combat.ApplyShield(w, null, tank, 50f, 8f);
            Combat.Deal(w, maw, tank, 40f, DamageType.Thermal, HitFlags.Melee);
            Assert.Equal(hp, tank.Hp, 2);
            Assert.Equal(0f, tank.Wound);
            Assert.Equal(10f, tank.Shield, 2);
            Combat.Deal(w, maw, tank, 40f, DamageType.Thermal, HitFlags.Melee);
            Assert.Equal(hp - 30f, tank.Hp, 2);
            Assert.True(tank.Wound > 0f);
        }

        [Fact]
        public void Iron_Hide_cuts_damage_taken()
        {
            var w = Scenarios.Blank(1);
            var sq = Scenarios.AddSquad(w, new Vec2(40f, 40f), 0, CommandType.DefensiveFormation);
            var tank = sq.Member(Role.Tank);
            PlayerUnits.SetLevel(tank, 3);
            PlayerUnits.Learn(w, tank, AbilityId.IronHide, false);
            var maw = Scenarios.AddPack(w, new Vec2(40f, 70f), UnitKind.Cratermaw).Members[0];
            float plain = Combat.Deal(w, maw, tank, 50f, DamageType.Thermal, HitFlags.Melee);
            Assert.True(ActionSystem.StartAbility(w, tank, AbilityId.IronHide, 0, tank.Pos, Vec2.Forward));
            AbilitySystem.Resolve(w, tank, AbilityId.IronHide, 0, tank.Pos, Vec2.Forward);
            float hidden = Combat.Deal(w, maw, tank, 50f, DamageType.Thermal, HitFlags.Melee);
            Assert.Equal(plain * (1f - AbilityDefs.Get(AbilityId.IronHide).Power), hidden, 2);
        }

        [Fact]
        public void Reavers_build_combo_points_and_spend_them_on_Eviscerate()
        {
            var w = Scenarios.Blank(1);
            var sq = Scenarios.AddSquad(w, new Vec2(40f, 40f), 0, CommandType.DefensiveFormation);
            var bruiser = sq.Member(Role.Melee);
            PlayerUnits.SetLevel(bruiser, 3);
            PlayerUnits.Learn(w, bruiser, AbilityId.Eviscerate, false);
            Assert.Equal(PathId.Reaver, bruiser.Spec);
            var rock = Scenarios.AddPack(w, bruiser.Pos + new Vec2(0f, 2.2f), UnitKind.Rockback).Members[0];
            for (int i = 0; i < 4; i++)
            {
                ActionSystem.StartAttack(w, bruiser, rock);
                for (int t = 0; t < 10; t++) w.Step();
                bruiser.Pos = rock.Pos - new Vec2(0f, 2f);
            }
            Assert.True(bruiser.Combo >= 3, $"combo {bruiser.Combo}");
            int cp = bruiser.Combo;
            float hp = rock.Hp;
            AbilitySystem.Resolve(w, bruiser, AbilityId.Eviscerate, rock.Id, rock.Pos, Vec2.Forward);
            Assert.Equal(0, bruiser.Combo);
            Assert.True(hp - rock.Hp > 0f);
            Assert.Contains(w.Events, e => e.Type == SimEventType.Combo && (int)e.Value == cp);
        }

        [Fact]
        public void Bonds_reward_paths_that_work_together()
        {
            var w = Scenarios.Blank(1);
            var sq = Scenarios.AddSquad(w, new Vec2(40f, 40f), 0, CommandType.DefensiveFormation);
            var tank = sq.Member(Role.Tank);
            var bruiser = sq.Member(Role.Melee);
            var siege = sq.Member(Role.Siege);
            var rock = Scenarios.AddPack(w, new Vec2(40f, 60f), UnitKind.Rockback).Members[0];
            rock.Status.StunTime = 5f;
            float before = Combat.Deal(w, siege, rock, 40f, DamageType.Thermal, HitFlags.Ranged);
            Assert.Equal(0, sq.BondMask);

            PlayerUnits.Learn(w, tank, AbilityId.IronHide, false);
            PlayerUnits.Learn(w, bruiser, AbilityId.SkullCrack, false);
            Assert.True(sq.HasBond(ClassDefs.AnvilBit));
            float after = Combat.Deal(w, siege, rock, 40f, DamageType.Thermal, HitFlags.Ranged);
            Assert.Equal(before * (1f + Balance.BondAnvil), after, 2);
        }

        [Theory]
        [InlineData(PathId.Bulwark, PathId.Lifebinder, PathId.Reaver, PathId.Blight, PathId.Sapper)]
        [InlineData(PathId.Juggernaut, PathId.Warden, PathId.Breaker, PathId.Barrage, PathId.Artificer)]
        public void The_AI_uses_every_path_ability_in_real_fights(PathId tank, PathId healer, PathId melee, PathId siege, PathId ww)
        {
            var cast = new System.Collections.Generic.HashSet<AbilityId>();
            for (int seed = 1; seed <= 8; seed++)
            {
                var w = Scenarios.Blank(seed);
                var sq = Scenarios.AddSquad(w, new Vec2(40f, 40f), 2, CommandType.DefensiveFormation);
                Scenarios.Build(w, sq, 7, tank, healer, melee, siege, ww);
                Scenarios.AddPack(w, new Vec2(40f, 56f), 3, UnitKind.Rockback, UnitKind.Cratermaw, UnitKind.Cratermaw, UnitKind.Cratermaw, UnitKind.Cratermaw, UnitKind.SalvageDrone);
                w.Issue(new PlayerOrder { Type = OrderType.Move, Pos = new Vec2(40f, 50f), Squads = { sq.Id } });
                for (int i = 0; i < 20 * 150 && w.Reports.Count == 0; i++)
                {
                    w.Step();
                    foreach (var e in w.Events)
                    {
                        if (e.Type == SimEventType.AbilityCast && w.FindUnitAny(e.A)?.IsPlayer == true) cast.Add(e.Ability);
                    }
                }
            }
            var missing = new[] { tank, healer, melee, siege, ww }
                .SelectMany(p => new[] { ClassDefs.Path(p).Rank1, ClassDefs.Path(p).Rank2 })
                .Where(a => !cast.Contains(a)).ToList();
            Assert.True(missing.Count == 0, "never cast: " + string.Join(", ", missing));
        }

        [Fact]
        public void The_playtest_drill_trains_default_paths_including_Titan_Form()
        {
            var w = Scenarios.Blank(1);
            var sq = Scenarios.AddSquad(w, new Vec2(40f, 40f), 0, CommandType.DefensiveFormation);
            PlayerUnits.DebugDrill(w, sq, 3);
            var tank = sq.Member(Role.Tank);
            Assert.NotNull(tank.Slot(AbilityId.TitanForm));
            Assert.All(sq.Members, m =>
            {
                Assert.Equal(Balance.Rank2Level, m.Level);
                Assert.Equal(PlayerUnits.DefaultPath(m.Role), m.Spec);
                var p = ClassDefs.Path(m.Spec);
                Assert.True(m.Knows(p.Rank1) && m.Knows(p.Rank2) && m.Knows(ClassDefs.Shared(m.Role)));
            });
            Assert.Contains(w.Events, e => e.Type == SimEventType.AbilityUnlocked && e.Ability == AbilityId.TitanForm);
        }
    }
}
