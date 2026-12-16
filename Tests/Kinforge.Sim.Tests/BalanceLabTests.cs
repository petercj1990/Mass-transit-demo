using System;
using System.Collections.Generic;
using System.Linq;
using Kinforge.Sim;
using Xunit;

namespace Kinforge.Sim.Tests
{
    /// <summary>Knobs are global, so these tests run on their own, after the parallel ones.</summary>
    [CollectionDefinition("Tuning", DisableParallelization = true)]
    public sealed class TuningCollection { }

    [Collection("Tuning")]
    public sealed class BalanceLabTests : IDisposable
    {
        public BalanceLabTests() => Tuning.ResetAll();
        public void Dispose() => Tuning.ResetAll();

        [Fact]
        public void Every_knob_starts_at_its_default_and_its_range_holds_the_default()
        {
            Assert.True(Tuning.All.Count >= 60);
            Assert.Equal(Tuning.All.Count, Tuning.All.Select(k => k.Id).Distinct().Count());
            foreach (var k in Tuning.All)
            {
                Assert.False(k.Changed, k.Id);
                Assert.True(k.Min <= k.Default && k.Default <= k.Max, $"{k.Id}: default {k.Default} outside {k.Min}-{k.Max}");
                Assert.Contains(k.Group, Tuning.Groups);
                Assert.False(string.IsNullOrWhiteSpace(k.Help), k.Id);
            }
            Assert.Equal(0, Tuning.ChangedCount);
            Assert.Equal("defaults", Tuning.Describe());
        }

        [Fact]
        public void Set_reset_and_find_are_case_insensitive_and_reject_unknown_knobs()
        {
            Assert.True(Tuning.Set("healerwounds", 2.5f));
            Assert.Equal(2.5f, Balance.HealerWounds);
            Assert.Equal(1, Tuning.ChangedCount);
            Assert.Contains("HealerWounds", Tuning.Describe());
            Assert.False(Tuning.Set("NoSuchKnob", 1f));
            Assert.True(Tuning.Set(nameof(Balance.RustmawHoundsPerWave), 4.6f));
            Assert.Equal(5, Balance.RustmawHoundsPerWave); // integer knobs round
            Tuning.ResetAll();
            Assert.Equal(1.75f, Balance.HealerWounds);
            Assert.Equal(0, Tuning.ChangedCount);
        }

        [Fact]
        public void Presets_round_trip_and_report_problems_by_line()
        {
            Tuning.Set(nameof(Balance.RustmawHp), 15000f);
            Tuning.Set(nameof(Balance.EnemyDamageMul), 1.2f);
            string preset = Tuning.Save();
            Assert.Contains("RustmawHp = 15000", preset);
            Assert.DoesNotContain("HealerWounds", preset); // only changed knobs

            Tuning.ResetAll();
            var errors = new List<string>();
            Assert.Equal(2, Tuning.Load(preset, errors));
            Assert.Empty(errors);
            Assert.Equal(15000f, Balance.RustmawHp);
            Assert.Equal(1.2f, Balance.EnemyDamageMul, 4);

            errors.Clear();
            int n = Tuning.Load("# comment\nTankWounds = 0.25\nBogus = 3\nDpsWounds = lots\nno equals sign\n", errors, resetFirst: true);
            Assert.Equal(1, n);
            Assert.Equal(3, errors.Count);
            Assert.Contains(errors, e => e.StartsWith("line 3") && e.Contains("Bogus"));
            Assert.Equal(0.25f, Balance.TankWounds);
            Assert.Equal(18000f, Balance.RustmawHp); // resetFirst put the rest back
        }

        [Fact]
        public void Knobs_reach_the_defs_that_copy_them()
        {
            Tuning.Set(nameof(Balance.BondShieldwall), 0.5f);
            Tuning.Set(nameof(Balance.BulwarkShield), 0.35f);
            Tuning.Set(nameof(Balance.RustmawSwipe), 120f);
            Tuning.Set(nameof(Balance.HealerWounds), 3f);
            Assert.Contains("50%", ClassDefs.Bonds.First(b => b.Bit == ClassDefs.ShieldwallBit).Text);
            Assert.Equal(0.35f, ClassDefs.Path(PathId.Bulwark).BasePower);
            Assert.Contains("35%", ClassDefs.Path(PathId.Bulwark).Passive);
            Assert.Equal(120f, AbilityDefs.Get(AbilityId.RustmawSwipe).Power);
            Assert.Equal(3f, UnitDefs.Get(UnitKind.Mender).WoundMul);
            Tuning.ResetAll();
            Assert.Equal(80f, AbilityDefs.Get(AbilityId.RustmawSwipe).Power);
            Assert.Contains("30%", ClassDefs.Bonds.First(b => b.Bit == ClassDefs.ShieldwallBit).Text);
        }

        [Fact]
        public void Enemy_health_scales_every_enemy_but_Rustmaw_which_has_its_own_knob()
        {
            var w = Scenarios.Blank(1);
            var maw = Spawner.SpawnEnemy(w, UnitKind.Cratermaw, new Vec2(30f, 30f), null);
            var arena = Scenarios.BossArena(2);
            float mawHp = maw.MaxHp, bossHp = arena.Boss.Body.MaxHp;
            Tuning.Set(nameof(Balance.EnemyHealthMul), 2f);
            Assert.Equal(mawHp * 2f, maw.MaxHp, 2);
            Assert.Equal(bossHp, arena.Boss.Body.MaxHp, 2);
            Tuning.Set(nameof(Balance.RustmawHp), 9000f);
            Assert.Equal(bossHp * 0.5f, arena.Boss.Body.MaxHp, 2);
        }

        [Fact]
        public void Lab_runs_are_the_same_in_parallel_and_in_order()
        {
            var s = new LabSetup { Test = LabTest.Camp, Runs = 6, Level = 5, Doctrine = 2, Camp = 4, CampTier = 2 };
            var a = BalanceLab.Run(s, parallel: true);
            var b = BalanceLab.Run(s, parallel: false);
            Assert.Equal(6, a.Count);
            for (int i = 0; i < a.Count; i++)
            {
                Assert.Equal(a.Runs[i].Seed, b.Runs[i].Seed);
                Assert.Equal(a.Runs[i].Win, b.Runs[i].Win);
                Assert.Equal(a.Runs[i].Time, b.Runs[i].Time);
                Assert.Equal(a.Runs[i].Taken, b.Runs[i].Taken, 4);
            }
        }

        [Fact]
        public void Comparing_runs_defaults_first_and_leaves_the_tuning_as_it_was()
        {
            Tuning.Set(nameof(Balance.EnemyDamageMul), 2.5f);
            var s = new LabSetup { Test = LabTest.Camp, Runs = 4, Level = 5, Doctrine = 2, Camp = 4, CampTier = 3 };
            int progressCalls = 0;
            var (defaults, tuned) = BalanceLab.Compare(s, (d, t) => { System.Threading.Interlocked.Increment(ref progressCalls); Assert.Equal(8, t); });
            Assert.Equal("defaults", defaults.Tuning);
            Assert.Contains("EnemyDamageMul", tuned.Tuning);
            Assert.Equal(2.5f, Balance.EnemyDamageMul);
            Assert.Equal(8, progressCalls);
            // Same seeds, much harder enemies: the band takes far more damage.
            Assert.True(tuned.Mean(r => r.Taken) > defaults.Mean(r => r.Taken) * 1.5f,
                $"taken {defaults.Mean(r => r.Taken):P0} -> {tuned.Mean(r => r.Taken):P0}");
            Assert.Contains("change", BalanceLab.CompareTable(defaults, tuned));
        }

        [Fact]
        public void Sweeps_try_each_value_and_put_the_knob_back()
        {
            var knob = Tuning.Find(nameof(Balance.RustmawHp));
            var s = new LabSetup { Test = LabTest.Raid, Runs = 2, RaidSeconds = 20 };
            var results = BalanceLab.Sweep(s, knob, new[] { 6000f, 30000f });
            Assert.Equal(2, results.Count);
            Assert.Contains("6000", results[0].Tuning);
            Assert.Contains("30000", results[1].Tuning);
            Assert.False(knob.Changed);
            // After 20 s the weaker boss has lost a bigger share of its health.
            Assert.True(results[0].Mean(r => r.BossHpLeft) < results[1].Mean(r => r.BossHpLeft));
        }

        [Fact]
        public void The_lab_stops_when_asked()
        {
            var s = new LabSetup { Test = LabTest.Raid, Runs = 50 };
            var r = BalanceLab.Run(s, stop: () => true);
            Assert.True(r.Stopped);
            Assert.Empty(r.Runs);
        }

        [Fact]
        public void The_campaign_bot_starts_its_loop_on_a_real_world()
        {
            var bot = new CampaignBot(7) { Verbose = true };
            bot.Run(4);
            Assert.False(bot.W.Victory);
            Assert.Equal(4 * 60 * 20, bot.Ticks);
            Assert.True(bot.W.Reports.Count > 0, "it should have fought something in four minutes");
            Assert.True(bot.Absorbed + bot.Scrapped + bot.Looted > 0, "and picked through the spoils");
            Assert.Contains(bot.Log, l => l.Contains("spoils:"));
        }
    }
}
