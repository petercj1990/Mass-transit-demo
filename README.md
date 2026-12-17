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
| Spoils (after a mob falls) | Click Loot, Scrap or Essence on each mob's cache in the spoils panel ("all essence" / "all scrap" take everything) | D-pad up/down picks a cache; A loot, X scrap, Y essence |
| Orders | H go home and deposit, J garrison, K stop | Y go home |
| Kin-band window | I gear, F2 workshops (also War Hall tab); click a building to open it | View toggles it |
| Map | Minimap top-right (right-click to march there); M opens the full map of explored ground | |
| Panels | Tab inspects the next Vhorn, F1 help, F3 battle reports, Esc closes; click a unit to inspect it | D-pad left/right inspect, up/down zoom; Menu = help |
| Playtest helpers | F7 drill: Doctrine tier 3, level 6, every Vhorn's default path trained (the Shieldbearer gets Titan Form), F9 game speed x1/x2/x4, F10 skip Rustmaw to its next phase, F11 reveal map | |

Steering moves the party's **banner** (the glowing pole). The kin-band forms up around it out of combat. In combat they
fight around it, and walking the banner drags the fight with you. You never cast abilities yourself, and the game never
pauses (the F9 speed-up exists only for testing).

## The loop (about 45-55 minutes)

1. **Venture out and fight.** Walk Ember Kin to the nearby Cratermaw dens. Camps further from home are tougher (+30%
   health and damage per tier) and pay better.
2. **Pick through the spoils.** What a mob carries stays hidden until its last member falls. Then its spoils appear
   as one cache where it fell, and the panel lists every cache within 30 m. For each **mob**, take **one**:
   - **Loot:** all the gear it dropped (up to 3 pieces, shown with which class each fits and whether it's an
     upgrade). It goes into the **pack** (8 items), which needs room for every piece.
   - **Scrap:** materials (hide, stone, scrap, ferrite) for crafting. They ride in the packs and slow a loaded band.
   - **Essence:** the currency for training. It also restores 12% mana and stamina to everyone right away.
   Caches rot if you walk away. The pack and any carried essence are lost if the kin-band is wiped.
   **Hidden:** the longer the band stays away from home, the better the spoils quietly get (more essence, a chance of
   an essence surge, better tiers, and rare **masterwork** pieces that glow pink). Going home resets it.
3. **Level up in the field.** Every kill is XP for everyone who sees the fight through. Levels add health, mana,
   stamina and power, and open new abilities to train (level 2: the class's third ability; 3: first path ability;
   6: second path ability). Each level gained also closes a quarter of a Vhorn's wounds and gives back a quarter of
   its mana and stamina.
4. **Push your luck.** Every hit leaves a wound (the dark red end of the health bar) that only rest at home heals.
   Shields and wards soak hits before they can wound. Classes wound at different rates: the Shieldbearer shrugs them
   off (x0.5), the Warwright takes the normal rate, the Bruiser and Siegewright a little more (x1.25) and the Mender
   the most (x1.75). Tanking well and keeping the healer out of reach is what keeps an expedition going.
   **A wipe ends the run.** If the whole kin-band falls, the game is over (retry the world or start a new one).
   Falling back (8, or H to head home) when a fight turns keeps the run alive: whoever is down gets up when the band
   reaches home. Beating Rustmaw banks a **team revive**: the next wipe carries everyone home to the Kin Cradle
   instead (the pack and essence are still lost). For now it only matters if you keep playing after the boss.
5. **Come home** (H, or J to garrison). The pack empties into the **stash**, essence is banked, and wounds close. While
   garrisoned, the **War Hall** trains abilities (essence + a few seconds each) and the Smelter and Salvage Bench run.
6. **Build the kin-band.** In the kin-band window (I):
   - **Gear tab:** five slots per Vhorn (head, chest, legs, weapon, tool). Wear upgrades from the pack anywhere out of
     combat, and from the stash at home. Salvage what nobody needs.
   - **War Hall tab:** train abilities. A Vhorn's first path ability commits it to that path (unlearning costs 15 essence).
   - **Workshops tab:** ferrite weapons and armour for the whole band (any slot where plain ferrite is an upgrade;
     better loot stays on), scrap tools, and the Breach Sigil.
7. **Rustmaw.** Craft the Sigil, go in rested, in ferrite gear, around level 6-8, ideally built for a single armoured
   target. Without ferrite gear a kin-band almost never wins.

## Classes, paths and bonds

Each class starts with its core abilities, learns a third at level 2, and at level 3 picks one of two paths:

| Class | Starts with | Level 2 | Path | Rank I (level 3) | Rank II (level 6, War Hall 2) | Passive |
| --- | --- | --- | --- | --- | --- | --- |
| Shieldbearer | Taunt Roar, Shield Bash | Shockwave Slam | **Bulwark** (shields, crowd-keeping) | Bulwark Barrier: shield itself for 18% health | Aegis Link: shield the 2 most threatened kin | shields 20% stronger; Taunt Roar reaches small enemies 2 m further and holds them 50% longer; a weak aura (5 damage per second) hits small enemies within 3.5 m |
| | | | **Juggernaut** (an immovable wall) | Iron Hide: -40% damage for 6 s | **Titan Form** | +10% health, +10 armour; 20% bigger and twice as heavy (hard to knock around); stuns, roots and slows 60% shorter; hits from large enemies (Rockbacks, Rustmaw) 35% weaker |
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
| Roguelike spoils | Each mob's spoils are hidden until the whole mob is down, then it is one choice: loot its gear, scrap it for materials, or absorb its essence. Loot tier and drop chance rise with camp tier; essence, scrap and XP too. A hidden luck that grows with time away from home improves them |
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
| Rustmaw | The doc's worked example (The Charge, Scrap Brood, Overheat), retuned for a built kin-band; drops guaranteed rustforged gear, a hoard of essence and a team revive |
| Defeat | A wipe ends the run, unless a team revive (one per boss beaten) brings the band home |

**Not in this slice (next milestones):**
- Supply: roads, energy, conduits, convoys and outposts.
- Camps and outposts to rest at further from home (the design's answer to "resting further away from base").
- A skill tree alongside the paths, with picks that may or may not synergise with the class's path.
- Biomes and enemy cities: Fissures, Growth and Citadel; enemy cities.
- Crafting progression: Forge, Core Lathe, ability cores, boss relics and commander powers.
- Squads: Ambush and Lay Siege; squad cohesion; Drill Grounds; more than one kin-band.
- Co-op multiplayer.

## Decisions (with your feedback)

- **One choice per mob, revealed when it's beaten.** Engaging a mob is a commitment: you don't see what it carries
  until its last member falls. Then the whole mob is one choice (gear, scrap or essence). A lone enemy is its own mob.
  A mob that resets before it's cleared takes its spoils with it.
- **Essence is the training currency.** Carried essence is lost on a wipe, like the pack, so deep runs are a gamble.
  Mana and stamina still recover on their own; absorbing essence gives a little back on top (12%).
- **Levels are earned in the field, abilities at home.** The War Hall trains abilities rather than handing out stats;
  its single upgrade (level 2) unlocks rank II path abilities. A level-up in the field closes 25% of each Vhorn's
  wounds and restores 25% of its mana and stamina.
- **A path is a commitment.** The first path ability locks the Vhorn in; unlearning costs 15 essence and both path
  abilities. A skill tree that may or may not synergise with the path is noted as a future milestone.
- **Loot is class-specific, tools are universal.** Every drop fits one class; tools (hammer, shovel, field kit) are the
  team-composition lever.
- **Bulk crafting stays.** The Salvage Bench makes ferrite weapons and armour for the whole band, but only for slots
  where plain ferrite is an upgrade (a looted piece the wearer would rather keep stays on).
- **Deeper camps are tougher and richer**, and staying out longer quietly improves the spoils:
  - Luck grows 3% per minute away from home, up to 60%. Going home resets it, and nothing on screen shows it.
  - At full luck, a mob's essence is up to 60% larger, and there's a 30% chance it surges to double that.
  - Each piece may also roll a tier higher, and one may be a **masterwork** (×1.5 stats, glows pink): about 2%
    of pieces at the start, 26% at full luck.
  - A mob may carry an extra piece.
  - Measured over 48 campaigns, luck brings victory about 4 minutes sooner and means fewer failed raids. That's a
    nudge, not a crutch.
- **Two tank paths with different jobs.**
  - **Juggernaut:** a wall against heavies. It's 20% bigger and twice as heavy, stuns on it are 60% shorter, and hits
    from large enemies are 35% weaker. It also gets Titan Form.
  - **Bulwark:** handles swarms. Its taunt reaches small enemies 2 m further and holds them 50% longer, and a weak
    aura (5 damage per second) hits small enemies close by.
  - Measured on tier-3 camps in scrap gear, the Juggernaut takes 61% damage against two Rockbacks and a Cratermaw,
    where the Bulwark takes 72%. Against five Cratermaws the Bulwark takes 28% (and the Mender comes out unwounded),
    where the Juggernaut takes 32%.
- **A wipe ends the run.** Retreat to keep it alive: whoever is down gets up when the band reaches home. Beating a
  boss banks a team revive that turns the next wipe into "everyone wakes up at the Kin Cradle, the haul is lost".
  Until a second biome exists, it only matters if you keep playing after Rustmaw.
- **Kept from before:** one kin-band; third-person control; wounds; mana and stamina; Doctrine and Instinct.
- **The UI is IMGUI** (robust, code-only) and functional rather than pretty; looks come later.

## Balance, measured headlessly

Numbers live in `Sim/Data/Balance.cs`, `UnitDefs.cs`, `AbilityDefs.cs` and `ClassDefs.cs`. The headless lab
(`Tools/SimLab`) runs scripted fights and a scripted player.

**Rustmaw vs one kin-band in ferrite gear, by build and level** (300 seeds on the flat test arena, Doctrine tier 3,
Titan Form on; "passive" holds Defensive Formation, "phases" is a scripted commander that switches strategies):

| Build | Level 6: passive / phases | Level 8: passive / phases |
| --- | --- | --- |
| Pack-clearing: Juggernaut, Lifebinder, Reaver, Barrage, Sapper | 53% / 62% | 77% / 84% |
| Pack-clearing with a Bulwark tank | 68% / 82% | 91% / 95% |
| Control: Juggernaut, Warden, Breaker, Barrage, Sapper | 55% / 59% | 71% / 78% |
| Built for the boss: Bulwark, Lifebinder, Reaver, Blight, Artificer | 90% / 97% | 98% / 99% |
| Built for the boss with a Juggernaut tank | 82% / 93% | 95% / 99% |

- **Gear is the gate:** without ferrite gear the boss build wins 1% at level 6 and 8% at level 8.
- **Protect the healer:** Rustmaw's hounds (small enemies) and fire waves go for the Mender, who wounds fastest.
  A Bulwark peels the hounds off, which is why it leads the Juggernaut in the boss fight. The gap closes when the
  rest of the band is built for the boss.
- **Composition matters:** area and crowd-control paths clear camps; shields, acid and constructs break the armoured
  boss. Respeccing before the raid is a real option.

**Camps:**
- A level 5 band clears tier 1 camps easily.
- Tier 3 camps (+60% health and damage) cost it 28-72% of its health in scrap gear, so wounds pile up. The Mender
  and Bruiser carry the most (up to 10-12% on the hardest pack), the Shieldbearer 2-4%.
- Pick the tank for the trip: a Juggernaut for Rockback country, a Bulwark for Cratermaw packs.

**Campaign bot.** A scripted player plays the whole loop on real worlds:
- For each mob it loots the gear only if it's clearly worth more than the essence given up while training still
  needs essence. Otherwise it takes hide while short, otherwise essence.
- It wears upgrades, trains the default paths, crafts ferrite gear and the Sigil.
- It retreats when two or fewer are left standing or the band is below 20% health, since a wipe ends the run.
- It raids once every path is trained to rank II.
- Results over 48 worlds (90-minute limit):
  - 98% win (one ran out of time) and none were lost to a wipe. Victory comes at about 47 minutes, almost
    always on the first raid.
  - Milestones: level 6 at about 15 minutes, Titan Form at 29, every path at rank II at 39, first raid at 43.
  - Per run: about 29 fights, 0.3 retreats, 12 mobs looted, 3 scrapped and 16 absorbed.

## Balance Lab: change the numbers and test them

83 balance numbers are **knobs** you can change without editing code. Groups: wounds, enemies, Rustmaw, field
levels, essence and spoils, deep-run luck, gear, paths (including the two tank identities), bonds, mana/stamina, Titan Form. The lab then runs one of three tests over
many seeds, headlessly and in parallel:

| Test | What runs | Typical cost |
| --- | --- | --- |
| Raid | One kin-band vs Rustmaw on the flat arena (pick level, gear, paths, Doctrine, phase commander) | 40 seeds in ~2 s |
| Camp | One camp fight (pick the camp, its tier, the strategy and the band) | 40 seeds in under 1 s |
| Campaign | The scripted player plays a whole generated world (pick its paths, raid level, and whether a wipe ends the run) | 24 worlds in ~10 s |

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
dotnet run -c Release -- tune campaign runs=24 EnemyDamageMul=1.3 save=harder.txt
dotnet run -c Release -- tune campaign runs=24 wipeloss=0                # old rule: wipes recover at the Cradle
dotnet run -c Release -- tune raid preset=harder.txt paths=Bulwark,Warden,Blight level=7
```

Examples from the current build:
- **Healer wound rate, raid at level 6** (60 seeds): ×1 wins 73%, ×1.75 (now) 53%, ×2.5 40%.
- **Rustmaw's health** (24 seeds): 14,000 wins 67%, 18,000 (now) 63%, 22,000 21%. It is a steep lever.
- **Enemies 30% harder (not Rustmaw), whole campaign** (24 worlds): wins within 90 minutes drop from 100% to 92%,
  every loss is a wipe, and retreats go from 0.4 to 0.7 per run.
- The healer and Rustmaw numbers above were measured before the tank-path and per-mob spoils changes.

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

- **Spoils:** with one hidden cache per mob, is the loot / scrap / essence call tense enough? Do you notice the
  spoils getting better on long trips without being told?
- **Wipe = loss:** does it make you retreat earlier, or just feel punishing?
- **Tanks:** do the Juggernaut and Bulwark feel like different jobs?
- **Levels and training:** does levelling in the field and training at home feel right? Is essence too scarce or too
  plentiful?
- **Paths:** do the two paths per class feel different in play? Which ability is boring, too strong or never seen?
- **Gear and tools:** do path affixes make loot decisions interesting? Did you try a shovel on the tank or a field kit
  on the Bruiser?
- **Bonds and composition:** do you plan the band around bonds? Is the "pack build vs boss build" split fun?
- **Push your luck:** do deeper camps (tougher, richer) and losing the pack on a wipe make you think about when to
  turn back?
- **The design doc:** should I write this up in the doc in Claude Docs?
