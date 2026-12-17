using System;
using System.Linq;
using Kinforge.Sim;
using Xunit;

namespace Kinforge.Sim.Tests
{
    /// <summary>Per-mob spoils, level-up recovery and the two tank paths (defaults only).</summary>
    public class SpoilsAndTankTests
    {
        private static void Kill(World w, Unit by, Unit e) => Combat.Deal(w, by, e, 99999f, DamageType.Kinetic, HitFlags.Melee);

        [Fact]
        public void A_mob_s_spoils_stay_hidden_until_its_last_member_falls()
        {
            var w = Scenarios.Blank(4);
            var sq = Scenarios.AddSquad(w, new Vec2(40f, 40f), 0, CommandType.DefensiveFormation);
            var g = Scenarios.AddPack(w, new Vec2(40f, 46f), UnitKind.Cratermaw, UnitKind.Cratermaw, UnitKind.Rockback);
            var bruiser = sq.Member(Role.Melee);
            int essence = g.Members.Sum(e => Math.Max(1, (int)MathF.Round(e.Def.XpValue * Balance.EssencePerXp * Spoils.TierMul(Spoils.TierOf(e)))));

            Kill(w, bruiser, g.Members[0]);
            Kill(w, bruiser, g.Members[1]);
            Assert.Empty(w.Remains); // nothing to see until the mob is beaten
            Assert.Equal(2, g.PendingSpoils.Bodies);

            Kill(w, bruiser, g.Members[2]);
            var r = Assert.Single(w.Remains);
            Assert.Null(g.PendingSpoils);
            Assert.Equal(3, r.Bodies);
            Assert.Equal(UnitKind.Rockback, r.Kind); // shown as its toughest member
            Assert.Equal(essence, r.Essence);        // no time away yet, so no deep-run luck
            Assert.True(r.Items.Count <= Balance.ItemsPerMob);

            // One choice for the whole mob.
            w.Issue(new PlayerOrder { Type = OrderType.TakeSpoils, TargetId = r.Id, Arg = (int)SpoilsChoice.Essence });
            w.Step();
            Assert.Equal(essence, sq.Essence, 2);
            Assert.True(r.Removed);
            Assert.Empty(Spoils.Near(w, sq));
        }

        [Fact]
        public void Looting_a_mob_takes_all_its_gear_and_needs_room_for_it()
        {
            var w = Scenarios.Blank(5);
            var sq = Scenarios.AddSquad(w, new Vec2(40f, 40f), 0, CommandType.DefensiveFormation);
            var e = Scenarios.AddPack(w, new Vec2(40f, 46f), UnitKind.Cratermaw).Members[0];
            Kill(w, sq.Member(Role.Melee), e);
            var r = Assert.Single(w.Remains);
            r.Items.Clear();
            r.Items.Add(Items.Make(w, GearSlot.Head, 2, Role.Tank, PathId.Bulwark));
            r.Items.Add(Items.Make(w, GearSlot.Weapon, 2, Role.Healer));
            r.Items.Add(Items.Make(w, GearSlot.Legs, 2, Role.Siege, PathId.Blight));
            while (sq.Pack.Count < Balance.PackSize - 2) sq.Pack.Add(Items.Make(w, GearSlot.Chest, 1, Role.Melee));
            Assert.Equal("the pack has room for 2 of its 3 pieces", Spoils.Block(w, sq, r, SpoilsChoice.Loot));
            Assert.Null(Spoils.Block(w, sq, r, SpoilsChoice.Scrap));

            sq.Pack.Clear();
            var items = r.Items.ToList();
            Assert.True(Spoils.Take(w, sq, r, SpoilsChoice.Loot));
            Assert.All(items, it => Assert.Contains(it, sq.Pack));
        }

        [Fact]
        public void Time_away_from_home_quietly_builds_luck_and_home_resets_it()
        {
            var w = Scenarios.Blank(6);
            var sq = Scenarios.AddSquad(w, new Vec2(40f, 40f), 0, CommandType.DefensiveFormation);
            for (int i = 0; i < 20 * 5; i++) w.Step();
            Assert.Equal(5f, sq.AwayTime, 1);
            Assert.Equal(5f / 60f * Balance.DeepLuckPerMinute, Spoils.Luck(sq), 4);
            sq.AwayTime = 3600f;
            Assert.Equal(Balance.DeepLuckCap, Spoils.Luck(sq), 3);

            foreach (var m in sq.Members) m.Pos = w.BasePos;
            w.Step();
            Assert.Equal(0f, sq.AwayTime);
        }

        [Fact]
        public void Masterwork_gear_is_stronger_than_plain_gear_of_its_tier()
        {
            var w = Scenarios.Blank(7);
            var plain = Items.Make(w, GearSlot.Chest, 2, Role.Tank);
            var fine = Items.Make(w, GearSlot.Chest, 2, Role.Tank);
            fine.Exceptional = true;
            Items.Rename(fine);
            Assert.True(fine.Armor > plain.Armor && fine.Health > plain.Health);
            Assert.StartsWith("Masterwork ", fine.Name);
            var tier1 = Items.Make(w, GearSlot.Weapon, 1, Role.Melee);
            tier1.Exceptional = true;
            Assert.True(tier1.Power > 0f); // even a tier-1 masterwork is worth something
        }

        [Fact]
        public void A_level_up_eases_wounds_and_restores_mana_and_stamina()
        {
            var w = Scenarios.Blank(8);
            var sq = Scenarios.AddSquad(w, new Vec2(40f, 40f), 0, CommandType.DefensiveFormation);
            var mender = sq.Member(Role.Healer);
            mender.Wound = 0.4f;
            mender.Mana = 0f;
            mender.Stamina = 0f;
            int gained = PlayerUnits.AddXp(w, mender, Balance.LevelXp[1] - mender.Xp + 0.01f);
            Assert.Equal(1, gained);
            Assert.Equal(0.4f * (1f - Balance.LevelUpWoundHeal), mender.Wound, 3);
            Assert.Equal(mender.MaxMana * Balance.LevelUpRestore, mender.Mana, 1);
            Assert.Equal(mender.MaxStamina * Balance.LevelUpRestore, mender.Stamina, 1);
        }

        [Fact]
        public void A_wipe_ends_the_run()
        {
            var w = Scenarios.Blank(11);
            var sq = Scenarios.AddSquad(w, new Vec2(60f, 60f), 0, CommandType.DefensiveFormation);
            var maw = Scenarios.AddPack(w, new Vec2(60f, 80f), UnitKind.Cratermaw).Members[0];
            foreach (var m in sq.Members.ToList()) Combat.Deal(w, maw, m, 99999f, DamageType.Kinetic, HitFlags.Melee);
            Assert.True(sq.Wiped);
            Assert.True(w.Defeat);
            Assert.Equal(w.Time, w.DefeatAt);
        }

        [Fact]
        public void A_team_revive_brings_the_wiped_band_home_whole_but_the_haul_is_lost()
        {
            var w = Scenarios.Blank(12);
            w.Base.TeamRevives = 1;
            var sq = Scenarios.AddSquad(w, new Vec2(60f, 60f), 0, CommandType.DefensiveFormation);
            sq.Pack.Add(Items.Make(w, GearSlot.Chest, 2, Role.Healer));
            sq.Essence = 25f;
            var maw = Scenarios.AddPack(w, new Vec2(60f, 80f), UnitKind.Cratermaw).Members[0];
            sq.Member(Role.Healer).Wound = 0.5f;
            foreach (var m in sq.Members.ToList()) Combat.Deal(w, maw, m, 99999f, DamageType.Kinetic, HitFlags.Melee);

            Assert.False(w.Defeat);
            Assert.False(sq.Wiped);
            Assert.Equal(0, w.Base.TeamRevives);
            Assert.All(sq.Members, m =>
            {
                Assert.Equal(LifeState.Active, m.Life);
                Assert.Equal(0f, m.Wound);
                Assert.True(Vec2.Distance(m.Pos, w.Base.CradleDoor()) < 6f);
            });
            Assert.Empty(sq.Pack);
            Assert.Equal(0f, sq.Essence);
            Assert.Empty(w.Base.CradleQueue);
            Assert.Contains(w.Events, e => e.Type == SimEventType.TeamRevive);

            // The next wipe, with no revive left, ends the run.
            foreach (var m in sq.Members.ToList()) Combat.Deal(w, maw, m, 99999f, DamageType.Kinetic, HitFlags.Melee);
            Assert.True(w.Defeat);
        }

        [Fact]
        public void Retreating_home_ends_the_fight_and_brings_the_downed_in()
        {
            var w = Scenarios.Blank(14);
            var sq = Scenarios.AddSquad(w, new Vec2(60f, 60f), 0, CommandType.DefensiveFormation);
            var maw = Scenarios.AddPack(w, new Vec2(60f, 66f), UnitKind.Cratermaw).Members[0];
            for (int i = 0; i < 20 * 3 && !sq.InCombat; i++) w.Step();
            Assert.True(sq.InCombat);
            var tank = sq.Member(Role.Tank);
            Combat.Down(w, tank);
            Assert.Equal(LifeState.Downed, tank.Life);

            SquadSystem.Garrison(w, sq); // the band made it home with the fight still on
            Assert.False(sq.InCombat);
            Assert.Null(sq.Fight);
            Assert.Equal(LifeState.Active, tank.Life);
            Assert.True(tank.Garrisoned);
            Assert.NotEmpty(w.Reports);
        }

        [Fact]
        public void Beating_Rustmaw_banks_a_team_revive()
        {
            var w = Scenarios.BossArena(13);
            Assert.Equal(0, w.Base.TeamRevives);
            w.Boss.OnDeath(w);
            Assert.True(w.Victory);
            Assert.Equal(1, w.Base.TeamRevives);
        }

        [Fact]
        public void A_Juggernaut_is_bigger_heavier_steadier_and_braced_against_heavies()
        {
            var w = Scenarios.Blank(9);
            var sq = Scenarios.AddSquad(w, new Vec2(40f, 40f), 0, CommandType.DefensiveFormation);
            var tank = sq.Member(Role.Tank);
            float radius = tank.Radius, mass = tank.Mass;
            var rock = Scenarios.AddPack(w, new Vec2(40f, 70f), UnitKind.Rockback).Members[0];
            var maw = Scenarios.AddPack(w, new Vec2(60f, 70f), UnitKind.Cratermaw).Members[0];
            float rockHit = Combat.Deal(w, rock, tank, 40f, DamageType.Thermal, HitFlags.Melee);
            float mawHit = Combat.Deal(w, maw, tank, 40f, DamageType.Thermal, HitFlags.Melee);

            PlayerUnits.SetLevel(tank, 3);
            PlayerUnits.Learn(w, tank, AbilityId.IronHide, false);
            Assert.Equal(PathId.Juggernaut, tank.Spec);
            Assert.Equal(radius * Balance.JuggernautSize, tank.Radius, 3);
            Assert.Equal(mass * Balance.JuggernautMass, tank.Mass, 3);

            Combat.Stun(w, tank, 2f);
            Assert.Equal(2f * (1f - Balance.JuggernautSteadfast), tank.Status.StunTime, 2);
            Assert.Equal(rockHit * (1f - Balance.JuggernautBrace), Combat.Deal(w, rock, tank, 40f, DamageType.Thermal, HitFlags.Melee), 2);
            Assert.Equal(mawHit, Combat.Deal(w, maw, tank, 40f, DamageType.Thermal, HitFlags.Melee), 2); // small enemies hit as hard

            PlayerUnits.ForgetPath(w, tank);
            Assert.Equal(radius, tank.Radius, 3);
        }

        [Fact]
        public void A_Bulwark_roar_reaches_small_enemies_further_and_its_aura_hits_only_them()
        {
            var w = Scenarios.Blank(10);
            var sq = Scenarios.AddSquad(w, new Vec2(40f, 40f), 0, CommandType.DefensiveFormation);
            var tank = sq.Member(Role.Tank);
            PlayerUnits.SetLevel(tank, 3);
            PlayerUnits.Learn(w, tank, AbilityId.BulwarkBarrier, false);
            Assert.Equal(PathId.Bulwark, tank.Spec);

            float reach = Titan.TauntRadius(tank, AbilityDefs.Get(AbilityId.TauntRoar));
            float d = reach + Balance.BulwarkTauntReach * 0.6f;
            var maw = Scenarios.AddPack(w, tank.Pos + new Vec2(d, 0f), UnitKind.Cratermaw).Members[0];
            var rock = Scenarios.AddPack(w, tank.Pos + new Vec2(-d - 1.2f, 0f), UnitKind.Rockback).Members[0];
            AbilitySystem.Resolve(w, tank, AbilityId.TauntRoar, 0, tank.Pos, Vec2.Forward);
            Assert.Equal(tank.Id, maw.Status.TauntBy);
            Assert.Equal(AbilityDefs.Get(AbilityId.TauntRoar).Duration * (1f + Balance.BulwarkTauntHold), maw.Status.TauntTime, 2);
            Assert.NotEqual(tank.Id, rock.Status.TauntBy); // a heavy is out of reach

            maw.Pos = tank.Pos + new Vec2(1.5f, 0f);
            rock.Pos = tank.Pos + new Vec2(-2f, 0f);
            float mawHp = maw.Hp, rockHp = rock.Hp;
            Combat.BulwarkAura(w, tank, 1f);
            Assert.True(maw.Hp < mawHp);
            Assert.Equal(rockHp, rock.Hp);
        }
    }
}
