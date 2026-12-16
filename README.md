# KINFORGE: Unity MVP (The Craters slice)

A playable first slice of the KINFORGE design doc. You are the raid leader of one kin-band of five Vhorn, seen from a
third-person camera that rides with the party, like leading a WoW group through a dungeon. You steer where they go,
pick the strategy they fight under, and decide what to do with everything you kill: loot its gear, scrap it for
materials, or take its essence to train new abilities at home. The Vhorn level up in the field, follow one of two
paths per class, and wear five pieces of gear. The slice covers the Craters biome and the Rustmaw raid boss.
Everything is generated from code (terrain, models, effects, UI), so there are no art assets to import.

## Open it

1. Get this branch on its own:
   ```bash
   git clone --branch claude/kinforge-mvp --single-branch https://github.com/petercj1990/Mass-transit-demo.git kinforge
   ```
   (Optional: move it into its own repo with `git remote set-url origin <new repo>` then `git push -u origin claude/kinforge-mvp:main`.)
   Already have it? `git pull origin claude/kinforge-mvp`.
2. Unity Hub > **Add project from disk** > pick the `kinforge` folder.
   - It targets **Unity 6 (6000.0 LTS)**, uses the built-in render pipeline and needs no extra packages.
   - Unity 2022.3 LTS also works. If Hub says the exact editor version is missing, pick any Unity 6 or 2022.3 version
     you have installed.
3. On first open an editor script creates `Assets/Kinforge/Scenes/Main.unity` and opens it. Press **Play**.
   - The game also starts if you press Play in any scene, or from the menu **Kinforge > Open Main Scene and Play**.
4. If you see an "Input is disabled" message, set **Edit > Project Settings > Player > Other Settings > Active Input
   Handling** to **Both**. The prototype uses the classic Input Manager.
5. **Controller:** on load, the editor script adds the stick, trigger and d-pad axes the game reads (named "KF ...") to
   the Input Manager. You can also run **Kinforge > Set Up Gamepad Axes**. Button numbers follow the Xbox layout on
   Windows (A=0, B=1, X=2, Y=3, LB=4, RB=5, View=6, Menu=7, stick clicks 8/9).

The world uses a fixed seed (1337) so feedback is comparable. The help screen (F1) has a "New random world" button.

## Controls

| Action | Keyboard and mouse | Gamepad |
| --- | --- | --- |
| Walk the kin-band (camera-relative) | WASD or arrows | Left stick |
| Look around | Drag with either mouse button, Q/E turn | Right stick |
| Zoom / swing behind the party | Mouse wheel / Space | Triggers / right stick click |
| Strategy | Hotbar 1-0: 1 Charge, 2 Defend, 3 Hold, 4 Kite, 5 Focus Fire, 6 Spread Out, 7 Stack, 8 Fall Back, 9 Rest, 0 Fortify (the old letter keys still work too) | LB/RB cycle; B Fall Back, left stick click Rest |
| Act on things | Right-click ground to march, an enemy to focus it, a resource to gather, a kin-core cache to recover, the base to go home | A: recover / gather / garrison at whatever is next to the banner; X: focus the enemy ahead |
| Spoils (after a fight) | Click Loot, Scrap or Essence on each body in the spoils panel ("all essence" / "all scrap" take everything) | D-pad up/down picks a body; A loot, X scrap, Y essence |
| Orders | H go home and deposit, J garrison, K stop | Y go home |
| Kin-band window | I gear, F2 workshops (also War Hall tab); click a building to open it | View toggles it |
| Map | Minimap top-right (right-click to march there); M opens the full map of explored ground | |
| Panels | Tab inspects the next Vhorn, F1 help, F3 battle reports, Esc closes; click a unit to inspect it | D-pad left/right inspect, up/down zoom; Menu = help |
| Playtest helpers | F7 drill: Doctrine tier 3, level 6, every Vhorn's default path trained (the Shieldbearer gets Titan Form), F9 game speed x1/x2/x4, F10 skip Rustmaw to its next phase, F11 reveal map | |

Steering moves the party's **banner** (the glowing pole). The kin-band forms up around it out of combat. In combat they
fight around it, and walking the banner drags the fight with you. You never cast abilities yourself, and the game never
pauses (the F9 speed-up exists only for testing).

## The loop (about 30-45 minutes)

1. **Venture out and fight.** Walk Ember Kin to the nearby Cratermaw dens. Camps further from home are tougher (+30%
   health and damage per tier) and pay better.
2. **Pick through the spoils.** When a fight ends, a panel lists every body within 30 m. For each one, take **one**:
   - **Loot:** the gear it dropped (shown up front, with which class it fits and whether it's an upgrade). It goes into
     the **pack** (8 items).
   - **Scrap:** materials (hide, stone, scrap, ferrite) for crafting. They ride in the packs and slow a loaded band.
   - **Essence:** the currency for training. It also restores 12% mana and stamina to everyone right away.
   Bodies rot if you walk away. The pack and any carried essence are lost if the kin-band is wiped before it gets home.
3. **Level up in the field.** Every kill is XP for everyone who sees the fight through. Levels add health, mana,
   stamina and power, and open new abilities to train (level 2: the class's third ability; 3: first path ability;
   6: second path ability).
4. **Push your luck.** Every hit leaves a wound (the dark red end of the health bar) that only rest at home heals.
   Shields and wards soak hits before they can wound. Classes wound at different rates: the Shieldbearer shrugs them
   off (x0.5), the Warwright takes the normal rate, the Bruiser and Siegewright a little more (x1.25) and the Mender
   the most (x1.75). Tanking well and keeping the healer out of reach is what keeps an expedition going.
5. **Come home** (H, or J to garrison). The pack empties into the **stash**, essence is banked, and wounds close. While
   garrisoned, the **War Hall** trains abilities (essence + a few seconds each) and the Smelter and Salvage Bench run.
6. **Build the kin-band.** In the kin-band window (I):
   - **Gear tab:** five slots per Vhorn (head, chest, legs, weapon, tool). Wear upgrades from the pack anywhere out of
     combat, and from the stash at home. Salvage what nobody needs.
   - **War Hall tab:** train abilities. A Vhorn's first path ability commits it to that path (unlearning costs 15 essence).
   - **Workshops tab:** ferrite weapons and armour for the whole band (any slot still below ferrite; better loot stays
     on), scrap tools, and the Breach Sigil.
7. **Rustmaw.** Craft the Sigil, go in rested, in ferrite gear, around level 6-8, ideally built for a single armoured
   target. Without ferrite gear a kin-band almost never wins.

## Classes, paths and bonds

Each class starts with its core abilities, learns a third at level 2, and at level 3 picks one of two paths:

| Class | Starts with | Level 2 | Path | Rank I (level 3) | Rank II (level 6, War Hall 2) | Passive |
| --- | --- | --- | --- | --- | --- | --- |
| Shieldbearer | Taunt Roar, Shield Bash | Shockwave Slam | **Bulwark** (shields) | Bulwark Barrier: shield itself for 18% health | Aegis Link: shield the 2 most threatened kin | shields 20% stronger |
| | | | **Juggernaut** (mitigation, health) | Iron Hide: -40% damage for 6 s | **Titan Form** | +10% health, +10 armour |
| Mender | Mend Beam, Stabilize | Regen Field | **Lifebinder** (big heals) | Surge: big instant heal | Sanctuary Pulse: heal everyone nearby | direct heals 15% stronger |
| | | | **Warden** (prevention) | Ward: soak 80 damage on an ally | Renewal: heal 3 allies over time | wards and heals over time 20% stronger |
| Bruiser | Cleave, Gut Hook | Corrode Edge | **Reaver** (combo, burst) | Eviscerate: spend 3-5 combo points for a big hit | Blade Flurry: 40% faster attacks, double combo | builds combo points; finishers 15% stronger |
| | | | **Breaker** (crowd control) | Skull Crack: 2 s stun | Hamstring Sweep: root then slow a whole cone | stuns, roots and slows 25% longer |
| Siegewright | Burst Volley (+ hammer) | Mortar Pit | **Blight** (damage over time) | Corrosive Round: acid for 8 s | Contagion: acid cloud | damage over time 25% stronger |
| | | | **Barrage** (area) | Scatter Shot: a cone of shot | Frag Grenade: blast with knockback | area abilities 15% stronger |
| Warwright | Spike Field (+ shovel) | Snare Cage | **Sapper** (traps, earthworks) | Tremor Charge: area root | Earthen Bastion: a long, thick wall | ramparts and spikes 40% tougher and longer |
| | | | **Artificer** (constructs) | Overcharge: works fire 50% faster, repaired | Arc Pylon: chaining lightning tower | constructs 40% stronger and tougher |

**Bonds:** two paths that feed each other give the whole kin-band a bonus. The Gear tab shows which are active.

| Bond | Paths | Bonus |
| --- | --- | --- |
| Anvil and Hammer | Juggernaut + Breaker | +20% damage to stunned or rooted enemies |
| Shieldwall | Bulwark + Warden | all shields and wards 30% stronger |
| Open Wounds | Reaver + Blight | +15% damage to enemies that are bleeding, burning or corroding |
| Killing Field | Barrage + Sapper | area damage +25% against slowed or rooted enemies |
| Mended Steel | Lifebinder + Juggernaut | healing on the Shieldbearer +25% |
| Siege Line | Artificer + Barrage | turrets, mortars and pylons deal +25% damage |

**Gear:**
- Every piece is scrap (tier 1), ferrite (tier 2) or rustforged (tier 3, from Rustmaw and the deepest camps).
- A full ferrite kit matches the old ferrite arms and plate: +30% health and +15 armour from the three armour pieces,
  and +35% damage / +25% healing from the weapon.
- Looted armour and weapons are for one class and usually carry a **path affix** (+10/18/28% to that path's passive).
  The affix only works for a Vhorn on that path. So a plain ferrite helm versus a scrap Bulwark helm is a real choice.
- **Tools fit anyone:** a hammer builds Bolt Turrets, a shovel raises ramparts, a field kit gets downed kin back up.
  The Siegewright starts with a hammer and the Warwright with a shovel. Hand a shovel to the Shieldbearer and it walls
  off flanks too. A better tool tier makes its work stronger.

## What's in, mapped to the design doc

| Design doc | In this MVP |
| --- | --- |
| Command, don't click | You lead one kin-band directly (steer, march, gather, haul, garrison, recover, stop) and set 10 of the 12 combat strategies (all but Ambush and Lay Siege) |
| Roguelike spoils | Every kill leaves remains: loot the gear, scrap for materials, or absorb essence. Loot tier and drop chance rise with camp tier; essence, scrap and XP too |
| Levels and training | Field levels 1-10 from kills (+3% health, +5% mana and stamina, +2% damage and healing per level). New abilities are trained at the War Hall with essence, only while garrisoned |
| Classes and paths | 5 classes x 2 paths, 2 path abilities each, path passives, gear affixes, respec at the War Hall, 6 bonds between paths |
| Gear | Head, chest, legs, weapon and a tool per Vhorn; pack (8) in the field, unlimited stash at home; salvage for materials |
| Mana and stamina | Spells, walls, siege works, wards and Titan Form cost mana; heavy blows, shield work and dodges cost stamina. Exhaustion below 12% stamina. Absorbing essence tops both up |
| AI resource management | Abilities the Vhorn can't afford wait. From Doctrine tier 2 each unit keeps a learned reserve (Instinct) and scores spending below it as a cost |
| Utility AI | Per-role scoring of every option 4x per second, shaped by the strategy, gated by Doctrine tier and tuned by Instinct. Every path and tool ability has its own scoring (a test checks the AI uses each one in real fights). The inspector shows the live top 5 scores |
| Wounds (push your luck) | 10% of damage taken becomes wounds, being downed adds 15%, up to 75% of max health, scaled by class: Shieldbearer x0.5, Warwright x1, Bruiser and Siegewright x1.25, Mender x1.75. Heals stop at the ceiling; shields and wards soak damage before it wounds. Wounds close only at home |
| Titan Form | Now the Juggernaut's rank II ability: the tank grows 1.6x wide, 1.7x tall for 15 s, a living wall that stops Rustmaw's charge when braced and shelters kin from fire waves |
| Doctrine and Instinct | Unchanged: per-strategy mastery (behaviour gets smarter with tiers) and bounded learning of a few numbers per strategy and enemy family |
| Economy | Ferrite, crater stone, grass fibre, hide, ark salvage, plus essence. Smelter, Salvage Bench (bulk ferrite gear, tools, Sigil) and War Hall need a garrison |
| The Craters | Seeded terrain, ferrite in crater beds, meteor strikes, Cratermaws, Rockbacks, drones, Scrap Menders. Deeper camps are tougher (+30% health and damage per tier) and drop better loot |
| Rustmaw | The doc's worked example (The Charge, Scrap Brood, Overheat), retuned for a built kin-band; drops guaranteed rustforged gear and a hoard of essence |

**Not in this slice (next milestones):**
- Supply: roads, energy, conduits, convoys and outposts.
- Camps and outposts to rest at further from home (the design's answer to "resting further away from base").
- Biomes and enemy cities: Fissures, Growth and Citadel; enemy cities.
- Crafting progression: Forge, Core Lathe, ability cores, boss relics and commander powers.
- Squads: Ambush and Lay Siege; squad cohesion; Drill Grounds; more than one kin-band.
- Co-op multiplayer.

## Decisions I made (please push back on any of these)

- **One choice per body, made after the fight.** Gear, scrap or essence: you can't have all three. The item is rolled
  at the kill and shown up front, so the choice is informed.
- **Essence is the training currency** (and a small field top-up of mana and stamina). Carried essence is lost on a
  wipe, like the pack, so deep runs are a real gamble.
- **Levels are earned in the field, abilities at home.**
  - The War Hall no longer hands out flat stats; it trains abilities.
  - Its single upgrade (level 2) unlocks rank II path abilities.
- **A path is a commitment.** The first path ability locks the Vhorn in. Unlearning costs 15 essence and both path
  abilities.
- **Loot is class-specific, tools are universal.** Every drop fits one class (so the question is "is this worth it",
  not "who gets it"). Tools are the team-composition lever: who carries the hammer, shovel or field kit.
- **Bulk crafting stays** ("gathering and crafting stay the same"). The Salvage Bench still makes ferrite weapons and
  armour for the whole band. It just doesn't replace better looted gear.
- **Deeper camps are tougher and richer.** That keeps levelled bands from steamrolling everything and makes "one camp
  further out" a real push-your-luck call.
- **Titan Form moved to the Juggernaut path** (rank II, level 6). A Bulwark tank trades it for shields.
- **Kept from before:** one kin-band; third-person control; wounds; mana and stamina; Doctrine and Instinct; a wipe is
  never a dead end (cores come home, the Cradle regrows units it can't pay for at half speed).
- **The UI is IMGUI** (robust, code-only) and functional rather than pretty.

## Balance, measured headlessly

Numbers live in `Sim/Data/Balance.cs`, `UnitDefs.cs`, `AbilityDefs.cs` and `ClassDefs.cs`. The headless lab
(`Tools/SimLab`) runs scripted fights and a scripted player.

**Rustmaw vs one kin-band in ferrite gear, by build and level** (60 seeds on the flat test arena, Doctrine tier 3, Titan
Form on; "passive" holds Defensive Formation, "phases" is a scripted commander that switches strategies):

| Build | Level 6: passive / phases | Level 8: passive / phases |
| --- | --- | --- |
| Pack-clearing: Juggernaut, Lifebinder, Reaver, Barrage, Sapper | 43% / 53% | 63% / 70% |
| Control: Juggernaut, Warden, Breaker, Barrage, Sapper | 45% / 48% | 55% / 68% |
| Built for the boss: Bulwark, Lifebinder, Reaver, Blight, Artificer | 87% / 75% | 93% / 98% |

- **Gear is the gate:** without ferrite gear the boss build wins 0-5%.
- **Protect the healer:** Rustmaw's hounds and fire waves go for the Mender, who wounds fastest. Builds that shield
  the band (Bulwark, Warden) keep its heal ceiling up; builds that don't lose it mid-fight.
- **Composition matters:** area and crowd-control paths clear camps; shields, acid and constructs break the armoured
  boss. Respeccing before the raid is a real option.

**Camps:**
- A level 5 band clears tier 1 camps easily.
- Tier 3 camps (+60% health and damage) cost it 27-74% of its health on the hard packs, so wounds pile up.
- On the hardest tier 3 pack (2 Rockbacks and a Cratermaw), a band without shields carries the Mender out at 20%
  wounds, the Bruiser at 13% and the Shieldbearer at 5%. Shield builds keep the Mender at 2-5%.
- Shield-heavy builds (Bulwark, Warden) take far less, so they can push deeper between trips home.

**Campaign bot.** A scripted player plays the whole loop on real worlds:
- It picks through spoils: gear a member would wear, otherwise hide while short, otherwise essence for training.
- It wears upgrades, trains the default paths, crafts ferrite gear and the Sigil.
- It raids once every path is trained to rank II.
- Results across nine seeds (1337, 7, 42, 99, 5, 3, 11, 1, 2): all nine win, six on the first raid (31:22-42:19)
  and three on the second (43:53-48:31).
- Typical milestones:
  - Level 3 at 2-6 minutes, level 6 at 9-16.
  - Titan Form trained at 15-31 minutes, every path complete at 24-32.
  - Per run: 13-27 bodies looted, 6-13 scrapped, 45-55 absorbed.

## Balance Lab: change the numbers and test them

67 balance numbers are **knobs** you can change without editing code. Groups: wounds, enemies, Rustmaw, field
levels, essence and spoils, gear, paths, bonds, mana/stamina, Titan Form. The lab then runs one of three tests over
many seeds, headlessly and in parallel:

| Test | What runs | Typical cost |
| --- | --- | --- |
| Raid | One kin-band vs Rustmaw on the flat arena (pick level, gear, paths, Doctrine, phase commander) | 40 seeds in ~2 s |
| Camp | One camp fight (pick the camp, its tier, the strategy and the band) | 40 seeds in under 1 s |
| Campaign | The scripted player plays a whole generated world (pick its paths and raid level) | 12 worlds in ~5 s |

With knobs changed, it runs the test twice on **the same seeds**: once at the defaults, once tuned. Then it shows
win rate, fight time, deaths, wounds per class, campaign milestones and so on side by side. A **sweep** runs one
knob at several values instead.

**In Unity:** **Kinforge > Balance Lab**.
- Knobs are on the left: grouped sliders, a search box, "changed only", and an R button to reset one.
- The test setup is on the right: **Compare with defaults**, **Tuned only**, or **Sweep**.
- Results are coloured: green is better for the player, red is worse. Copy puts them on the clipboard.
- Presets save and load as text files in `BalancePresets/`, one `Id = value` per line.
- Changed knobs are remembered between sessions. They also apply when you press Play (turn off **Use in Play mode**
  to playtest the defaults). Builds never use them.

**From the command line** (`Tools/SimLab`):

```bash
cd Tools/SimLab
dotnet run -c Release -- tune knobs                                     # list every knob, camp and path
dotnet run -c Release -- tune raid HealerWounds=2.5                     # A/B against the defaults
dotnet run -c Release -- tune raid runs=60 sweep=HealerWounds:1,1.75,2.5
dotnet run -c Release -- tune camp camp=4 tier=3 level=5 EnemyDamageMul=0.8
dotnet run -c Release -- tune campaign runs=12 EnemyDamageMul=1.3 save=harder.txt
dotnet run -c Release -- tune raid preset=harder.txt paths=Bulwark,Warden,Blight level=7
```

Examples from the current build:
- **Healer wound rate, raid at level 6** (60 seeds): ×1 wins 73%, ×1.75 (now) 53%, ×2.5 40%.
- **Rustmaw's health** (24 seeds): 14,000 wins 67%, 18,000 (now) 63%, 22,000 21%. It is a steep lever.
- **Enemies 30% harder (not Rustmaw), whole campaign** (12 worlds): wins within 90 minutes drop from 12 of 12 to
  10 of 12, and wipes go from 0.5 to 2 per run.

Win rates carry a ± margin (shown with every result), so prefer 40+ seeds before trusting a few points of
difference. Knobs live in `Sim/Data/Balance.cs` (the `static` fields) and are registered in `Sim/Data/Tuning.cs`.
To make a new number tunable, change its `const` to `static` and add one line there. The lab itself is
`Sim/Lab/BalanceLab.cs`, and the campaign bot is `Sim/Lab/CampaignBot.cs`.

## Project layout

```
Assets/Kinforge/Scripts/Sim     engine-agnostic simulation (world gen, AI, combat, learning, economy, spoils, boss)
Assets/Kinforge/Scripts/Game    Unity layer: bootstrap, third-person camera, input (keyboard, mouse, gamepad), views, effects, HUD
Assets/Kinforge/Editor          first-open scene setup, gamepad axes, Balance Lab window + Kinforge menu
Tests/Kinforge.Sim.Tests        xUnit tests for the sim (dotnet test)
Tools/SimLab                    balance lab: dotnet run -- tune raid|camp|campaign|knobs [Knob=value ...] (see above)
                                older modes: fights | builds 20 5 1 | smoke 1 20 | learn | campaign 1337
                                titan 60 3 -1 2 (one kin-band, Titan Form off vs on) / raid 100 3 -1 2 (real Breach Holds)
                                env: KF_LEVEL=1..10 and KF_PATHS=Bulwark,Blight,... build the lab kin-band;
                                KF_CAMP_TIER=1..3 camp tier for fights/builds; KF_TITAN=0 Titan Form off;
                                KF_DMG=1 damage-taken breakdown; campaign: KF_PATHS bot build, KF_READY_LEVEL raid level
                                replay out.json [campSeed raidSeed campaignSeed] records a camp fight + spoils, a Rustmaw
                                raid and a whole bot campaign for the web replay viewer (replayscan finds eventful seeds)
Tools/UnityCompileCheck         compiles Assets/ against UnityEngine reference assemblies without the editor
Tools/EditorCompileCheck        same for the editor scripts
```

Run the checks with the .NET 8 SDK:

```bash
dotnet test Tests/Kinforge.Sim.Tests
dotnet build Tools/UnityCompileCheck
dotnet build Tools/EditorCompileCheck
KF_LEVEL=7 dotnet run --project Tools/SimLab -c Release -- titan 60 3 -1 2
```

## Feedback I'd most like

- **Spoils:** is the loot / scrap / essence choice interesting after every fight, or a chore? Should it be per body
  (now) or per fight?
- **Levels and training:** does levelling in the field and training at home feel right? Is essence too scarce or too
  plentiful?
- **Paths:** do the two paths per class feel different in play? Which ability is boring, too strong or never seen?
- **Gear and tools:** do path affixes make loot decisions interesting? Did you try a shovel on the tank or a field kit
  on the Bruiser?
- **Bonds and composition:** do you plan the band around bonds? Is the "pack build vs boss build" split fun?
- **Push your luck:** do deeper camps (tougher, richer) and losing the pack on a wipe make you think about when to
  turn back?
- **The design doc:** should I write this up in the doc in Claude Docs?
