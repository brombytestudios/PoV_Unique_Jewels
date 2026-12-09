![PoV Unique Jewels](https://cdn.hexium.gg/upload/3558/images/73fd8913a4a2d82dd28879ea.png)

# PoV Unique Jewels

> **Unofficial sub mod** by Valheim_Senfdeckel. It is not part of Path of Valheiman and is not made, supported or endorsed by treextr or by the authors of the other mods it works with.

> **For Path of Valheiman 7 (7.5.1).** PoV 7 is not on Hexium yet, so this package lists no PoV dependency: install **Path of Valheiman 7.5.1** yourself. This package replaces **PoV Unique Jewels PoV 7 temporary**, which is no longer listed. It is the same plugin: remove the old package before you install this one, and never install both. Settings and jewels carry over (same plugin ID and config file).

Unofficial add-on for **Path of Valheiman 7.5.1**: 67 additional unique jewels for the jewel sockets of the passive tree. Each has its own Norse name, its own effect lines, an inventory icon and a socket icon. They drop from PoV's unique jewel pool and from ten bosses.

## Features

- **67 unique jewels**, registered as extra jewel kinds in PoV when the game starts. As with PoV's own unique jewels, each kind can be socketed once. They go into normal jewel sockets and into the ring sockets behind a cluster jewel.
- **Four tiers** set how often a jewel drops from the pool and from which level on:

  | Tier | Jewels | Relative weight | Weight per jewel at default | Minimum level |
  |---|---|---|---|---|
  | Common | 26 | 2 | about 4.1 | 20 |
  | Uncommon | 20 | 1.5 | about 3.1 | 43 |
  | Rare | 14 | 0.8 | about 1.7 | 77 |
  | Boss tier | 7 | 0.5 | about 1.0 | 97 |

- **Pool drops:** all 67 jewels are in PoV's unique jewel pool. One setting, `TotalPoolWeight` (default 200), is the weight of all of them together; it is split by tier as above. For comparison, one ordinary PoV unique has weight 10. In an automated run at level 200 with PoV Cluster Jewels installed, the jewels of this mod made up about 45% of the unique jewel pool. Lower the setting if that is too much.
- **Boss drops:** 21 of the jewels can also drop from a boss, through ten extra loot tables. Each kill rolls once: 4% for Eikthyr, The Elder and Bonemass, 3% for the seven other bosses. On a hit the boss drops one of its jewels, each equally likely. The chance is per kill and is not raised by PoV's quantity and rarity bonuses.
- **Where the jewels land:** drops are ordinary PoV loot. They lie at the place of the kill and are unidentified, like PoV's own jewels; identify them with PoV's Insight rune. The mod puts nothing into your inventory by itself, so a full inventory loses nothing: the jewel stays on the ground until you pick it up. The test command `sfu_give` gives only as many jewels as you have free slots and never drops anything.
- **Radius:** 25 jewels have a radius (small 400, medium 500, large 600; 1, 15 and 9 jewels). They convert or replace values of the passives inside it and use the same node boosts as PoV. A node value is converted only once per recalculation and a notable is replaced by one jewel only, so overlapping jewels do not stack on the same node.
- **Born corrupted:** 19 jewels.
- **Effects PoV has no stat for** are done by the plugin, for the local player only: values with a condition or a count (while burning or chilled, per buff, per magic item, per ailment; checked again every 0.5 s), conversions inside the radius, and events (on kill, when hit, when staggered, when a minion blocks, reserved life, sprout stacks). Sprouts and reserved life are shown as status effects.
- **Heimdall's Eye** rolls lines that work only while a certain PoV aura affects you, your own or one cast on you.
- Each jewel can be switched off in the config. It then no longer drops; copies that exist keep working.
- Console commands: `sfu_selftest` runs a self-check and writes `[SFU selftest] <n> ok, <m> fehlgeschlagen` to the BepInEx log (it also runs once about 5 seconds after your first spawn). Since 1.0.3 it also compares the faster value calculation with the way of 1.0.2 on your own tree and switches the faster way off for the session if the two differ. Its info lines are written at warning level; they are not errors. `sfu_give <Key|all> [level]` needs `devcommands` and creates jewels through PoV's loot API. Heimdall's Eye from this command always has two aura lines, whatever level you give.

## All jewels

67 jewels in four tiers: 26 common, 20 uncommon, 14 rare, 7 boss tier. Ranges are rolled per jewel.

- **Drop:** "Pool" is PoV's unique jewel pool. A boss name means the jewel is also in that boss's table. Bosses: Eikthyr (3 jewels), The Elder (3), Bonemass (1), Moder (1), Yagluth (1), The Queen (1), Fader (1) and PoV's own bosses Morgrim (`PT_Morgrim`, 6), Mist Mother (`PT_MistMother`, 3) and Rungard (`PT_Rungard`, 1).
- **Traits:** S, M, L is the radius; "corrupted" means born corrupted.
- "In radius" always means allocated passives inside the jewel's radius, unless the line says unallocated.

### Common (26)

| Jewel | Drop | Traits | Effect |
|---|---|---|---|
| Song of Embers | Pool | – | +10–15% fire resistance, +15–25% elemental ailment resistance (burning, chill, shock) |
| Thunder Cloak | Pool | – | +10–15% lightning resistance, +15–25% elemental ailment resistance |
| Unmoving Stone | Pool | – | +100–200% stagger recovery, 10–20% increased block power |
| Jarl's Guile | Pool | – | 15–20% increased accuracy, 4–6% increased Dexterity |
| Jarl's Iron | Pool | – | 8–10% increased damage, 4–6% increased Strength |
| Jarl's Counsel | Pool | – | 20–30% increased critical chance, 4–6% increased Intelligence |
| Brittle Guard | Pool | – | 10–15% increased block power, −10% elemental ailment resistance |
| Bared Guard | Pool | corrupted | 10–15% increased block power, 8–12% increased damage taken |
| Barrow Dust | Pool | corrupted | Minions: 10–20% reduced duration, 8–12% increased damage, 7–10% increased attack speed, +3–5% movement speed |
| Fetch-Wraiths | Pool | – | Minions: +5–10% movement speed, 3–5% reduced damage taken |
| Blood Offering | Pool | corrupted | On kill: lose 1% of maximum life and rune shield (never below 1 life) and recover 2% of maximum Eitr |
| Ox Shoulders | Pool | – | 4–6% increased Strength, 4–6% increased Dexterity, 10–15% reduced Intelligence |
| Thin Ice Ward | Pool | corrupted | Rune shield recharge starts 20% sooner; 10% increased damage taken while the rune shield is full |
| Kindling | Pool | corrupted | 20–30% increased burning damage, −10% item quantity |
| Raider's Thrift | Pool | – | 3% reduced Eitr cost, 4% increased effect duration, 4% increased reservation efficiency |
| Raider's Endurance | Pool | – | +10% elemental ailment resistance, 10% increased mead power |
| Raider's Rite | Pool | – | 4% increased curse effect, 8% increased mead power, +3% aura effect |
| Ironbound Host | Pool | – | Minions: 5–15% increased maximum life; they recover 2% of their life when they block |
| Burning Haste | Pool | – | 10–20% increased movement, attack and cast speed while burning |
| Fire and Rime | Pool | – | 18–25% increased fire damage, 18–25% increased frost damage, 5% increased burning and chill buildup |
| Black Smoke | Pool | – | 10–15% increased fire damage, 10% increased burning damage |
| Blood Tithe | Pool | – | No Eitr regeneration; on kill: recover 1% of maximum life and rune shield |
| Raider's Fury | Pool | – | 4% increased effect duration, +5 rage, 5% reduced Eitr cost |
| Frozen Haste | Pool | – | 10–20% increased movement, attack and cast speed while chilled |
| Funeral Spark | Pool | – | 10–15% increased fire damage, 5% chance that a burning enemy explodes when killed |
| Hersir's Reach | Pool | – | 10% increased attack damage, 5% increased melee range |

### Uncommon (20)

| Jewel | Drop | Traits | Effect |
|---|---|---|---|
| Völva's Bane | Pool | – | +5–15 Intelligence; killing a cursed enemy gives +100% elemental ailment resistance for 4 s |
| Scarred Hide | Pool | – | 20–30% of the damage of a hit that staggers you is recovered as life |
| Jarl's Dominion | Pool | – | 4% increased maximum life, +5% defences, 3–5% increased Strength, Dexterity and Intelligence (each rolled on its own) |
| Quenched Sinew | Pool, Eikthyr | M | Removes the Strength of passives in radius; 2% increased life regeneration per 10 Strength removed |
| Quenched Thought | Pool, Eikthyr | M | Removes the Intelligence of passives in radius; 2% increased Eitr regeneration per 10 Intelligence removed |
| Quenched Stride | Pool, Eikthyr | M | Removes the Dexterity of passives in radius; 1% increased movement speed per 10 Dexterity removed |
| Weight of Dread | Pool | – | +10–15% elemental resistances and two of these three: 20–30% increased curse duration, 10–15% increased curse effect, 5–8% increased damage against cursed enemies |
| Fevered Rune | Pool | S, corrupted | +5–10 Intelligence; each notable in radius instead grants 10% increased Eitr cost and 20% increased spell damage |
| Shieldwall Oath | Pool | M, corrupted | Minions deal 35–45% increased damage and take 10–12% reduced damage; each notable in radius instead grants: minions take 20% increased damage |
| Dormant Seed | Pool | corrupted | 8–12% increased damage for each magic item equipped |
| Hastening Oath | Pool | M, corrupted | Minions have 12–16% increased attack speed; each notable in radius instead grants: minions have 25% reduced maximum life |
| Penitent's Scourge | Pool | corrupted | 10–20% increased damage for each elemental ailment on you |
| Healer's Lore | Pool | M | 6–8% increased maximum life; +1 maximum life per 3 Intelligence on passives in radius |
| Night-Stalker's Haste | Pool | – | 10% increased Eitr regeneration, 4% increased movement, attack and cast speed |
| Spring Bud | Pool | – | Gain a Fragile Sprout every second, up to 10; each regenerates 0.5% of maximum life per second; all are lost when you are hit |
| Hearthfire Chant | Pool | – | 2–3% increased fire damage per buff on you, up to 10 buffs |
| Bare-Knuckle Saga | Pool | M | 10–15% increased fist range; small passives in radius also grant 1% increased unarmed attack speed |
| Woodsman's Aim | Pool | – | Projectiles pierce 1 more target; 10% increased projectile damage |
| Wounded Bud | Pool | – | When hit you have 5 Fragile Sprouts and lose one every second; each regenerates 0.5% of maximum life per second |
| Thunder in the Veins | Pool | M | 2–3% of physical damage gained as extra lightning damage, plus 1% per 10 Dexterity on passives in radius |

### Rare (14)

| Jewel | Drop | Traits | Effect |
|---|---|---|---|
| Skadi's Draw | Pool, Bonemass | M | Melee modifiers of passives in radius apply to bows instead |
| Bifrost Gleam | Pool, Moder | – | +10–15% aura effect |
| Ascended Sinew | Pool, The Elder | M | Removes the Strength of passives in radius; 3% increased life regeneration per 10 Strength removed, 2% reduced per 10 Strength on unallocated passives in radius; +5% critical damage per 10 Strength on unallocated passives in radius |
| Ascended Thought | Pool, The Elder | M | Removes the Intelligence of passives in radius; 3% increased Eitr regeneration per 10 Intelligence removed, 2% reduced per 10 on unallocated passives in radius; 3% increased ailment damage per 10 Intelligence on unallocated passives in radius |
| Ascended Stride | Pool, The Elder | M | Removes the Dexterity of passives in radius; 3% increased movement speed per 10 Dexterity removed, 2% reduced per 10 on unallocated passives in radius; 5% increased accuracy per 10 Dexterity on unallocated passives in radius |
| Troll's Riddle | Pool, Morgrim | L, corrupted | +16–24 Intelligence; Strength of passives in radius becomes Intelligence |
| Fox's Scheme | Pool, Morgrim | L, corrupted | +16–24 Dexterity; Intelligence of passives in radius becomes Dexterity |
| Smith's Lesson | Pool, Morgrim | L, corrupted | +16–24 Strength; Intelligence of passives in radius becomes Strength |
| Owl's Patience | Pool, Morgrim | L, corrupted | +16–24 Intelligence; Dexterity of passives in radius becomes Intelligence |
| River's Dance | Pool, Morgrim | L, corrupted | +16–24 Dexterity; Strength of passives in radius becomes Dexterity |
| Boulder's Rest | Pool, Morgrim | L, corrupted | +16–24 Strength; Dexterity of passives in radius becomes Strength |
| Rimesteel | Pool | M | Increases and reductions to physical damage (also blunt, slashing, piercing) on passives in radius apply to frost damage instead, and those to frost damage apply to physical damage |
| Born of Muspel | Pool | M | Increases and reductions to physical, frost, lightning, poison and spirit damage on passives in radius apply to fire damage instead |
| Every Arm a Hammer | Pool | M | Dexterity and Intelligence on passives in radius also count as Strength |

### Boss tier (7)

| Jewel | Drop | Traits | Effect |
|---|---|---|---|
| Draugr's Bargain | Pool, The Queen | – | No rune shield, 15–20% more maximum life. Life lost to hits by enemies or players is reserved and lost only after 2 s without a new hit. One hit can reserve at most the life you had before it, less what is already reserved; the rest is lost at once. The open amount is saved with the character and cleared on death |
| Ymir's Blood | Pool, Yagluth | – | −70 to −80% elemental resistances; the caps of fire, frost and lightning resistance all become the highest of the three, minus 4–6 points |
| Heimdall's Eye | Pool, Fader | – | 4–6% increased maximum life, maximum Eitr and rune shield (each rolled on its own), plus 2 different aura lines from the table below, 3 from item level 150 |
| Runes into Iron | Pool, Mist Mother | L, corrupted | 15–20% increased armour; increases and reductions to rune shield on passives in radius are converted to armour at 200% of their value |
| Rune-Warded Heart | Pool, Mist Mother | L, corrupted | 3–6% increased rune shield; increases and reductions to maximum life on passives in radius are converted to rune shield at 100% of their value |
| Seidr Blood | Pool, Mist Mother | L, corrupted | 15–20% increased maximum Eitr; increases and reductions to maximum life on passives in radius are converted to maximum Eitr at 200% of their value |
| Skald's Devotion | Pool, Rungard | – | +1–2 levels to gems of one rolled kind: Fire, Frost, Lightning, Physical, Poison, Spirit, Minion, Spell, Attack, Projectile or Area |

### Aura lines of Heimdall's Eye

27 lines, three for each of nine PoV auras. A line works only while that aura affects you.

| Aura | Lines |
|---|---|
| Rune Veil | 10–15% increased maximum rune shield; 15–25% increased rune shield recharge rate; 15–25% faster start of rune shield recharge |
| Plague Breath | 15–25% increased poison damage; +15–25% poison resistance; 10–15% increased duration of ailments you inflict |
| Warm Hearth | 20–30% increased health regeneration; 15–20% increased stamina regeneration; +15–20% frost resistance |
| Steadfast Circle | 10–15% increased block power; 15–20% increased stagger resistance; 3–5% reduced damage taken |
| Circle of Gifts | 10–20% increased buff duration; 5–8% increased reservation efficiency; 6–10% increased maximum Eitr |
| Storm Crown | 15–25% increased lightning damage; +15–20% lightning resistance; 4–6% increased movement speed |
| Answering Heat | 15–25% increased fire damage; +15–20% fire resistance; 15–20% increased burning damage |
| Rain Underfoot | 15–25% increased frost damage; 15–25% increased effect of Wet; 15–20% increased Eitr regeneration |
| Circle of Malice | 8–12% increased effect of ailments you inflict; 15–25% increased critical strike chance; 8–12% increased damage |

## Installation

Install with a mod manager (for example Gale), or put the DLL into `BepInEx/plugins/Valheim_Senfdeckel-PoV_Unique_Jewels/`.

**Install on the server and on every player, in the same version.** The plugin registers its jewel kinds and boss tables when it loads, also on a dedicated server (which skips the icons). Jewel effects are computed on each player's PC for the local player. There is no config sync: every machine reads its own config file at start, so keep the drop settings the same everywhere and restart after a change.

## Configuration

`BepInEx/config/senfdeckel.povuniquejewels.cfg`, created on first start (the descriptions in the file and the log lines of the mod are in German for now):

| Section | Setting | Default | Meaning |
|---|---|---|---|
| Drops | TotalPoolWeight | 200 | Weight of all jewels of this mod together in PoV's unique jewel pool; 0 = no pool drops |
| Drops | `Enable.<Key>` | true | One entry per jewel (67). Off: the jewel no longer drops from the pool or a boss, and the weight is spread over the others; existing copies keep working |
| Drops | `BossChance.<Boss>` | 0.04 for `Eikthyr`, `gd_king`, `Bonemass`; 0.03 for `Dragon`, `GoblinKing`, `SeekerQueen`, `Fader`, `PT_Morgrim`, `PT_MistMother`, `PT_Rungard` | Chance per kill that this boss drops one of its jewels; 0 = no table for this boss |
| Debug | LogTriggers | false | One log line `[SFU trigger]` each time an event effect fires (kill, hit, stagger, minion block, reserved life) |

`<Key>` is the jewel's name with only letters and digits, for example `HeimdallsEye`, `SkadisDraw`, `VolvasBane`.

## Compatibility

- **Path of Valheiman 7.5.1:** live on our server since 2026-12-09 (our Version 3.0.0), on the server and on every player. Version 1.0.4 is the same code as 1.0.3.
  - Server run without players: 77 plugins loaded, 0 failed; this mod 67 of 67 jewels active, 10 of 10 boss tables.
  - Free test by one player, about 17 minutes: the client loaded 101 plugins, 0 failed, with no error line of this mod. The self-check gave 16 ok and 0 failed, with all bound calls on (8.17 ms against 14.29 ms the way 1.0.2 did it, on a tree of 4,385 nodes).
  - Offline against the PoV 7.5.1 file: 81 tests without a failure (3 skipped; 4 with PoV Cluster Jewels), the same as under PoV 7.5.0 and 7.4.0.
- Earlier checked with PoV 7.3.0 and 7.2.1; its automated checks passed under both. It needs PoV 7.0 or later; with PoV 6 it stays off and writes a warning to the log. Its offline tests also pass against PoV 7.0.2, but it has been started in the game only under 7.2.1, 7.3.0 and 7.5.1. If a PoV update removes something the plugin needs, it stays off completely or switches off only the affected effects, and says so in the log; the jewels then keep the lines PoV handles itself. The faster value calculation of 1.0.3 checks itself against the way of 1.0.2 when it is set up; a part that does not fit runs as in 1.0.2 (same values, slower) and the log warns once.
- **Changes in PoV 7.3.0 that touch jewels.** Both come from PoV itself, and neither has been tried in the game with jewels of this mod:
  - PoV 7.3.0 adds the class Raven's Shadow with nest sockets. Read from PoV's code: PoV refuses unique jewels in a nest socket ("Unique jewels cannot be socketed in the ravens' nest"). The jewels of this mod are registered as unique jewels, so the rule applies to them as it does to PoV's own. The mod has no nest code of its own.
  - PoV 7.3.0 moved 13 keystones and gave six formerly empty passives stamina values. At three jewel sockets (those that now have the keystone Unshakeable, Unbroken Footing or Levitation inside a large radius) the passives inside a radius are no longer the same as under 7.2.1. Radius jewels in these sockets, PoV's own and those of this mod, can have other values after the update.
- **PoV Cluster Jewels** is optional. Both mods add jewel kinds to the same PoV list. In an automated run with PoV Cluster Jewels 2.2.0 (the same code as 2.2.1) both sets were present and jewels of this mod sat in the ring sockets of a cluster ring. Cluster sockets take only cluster jewels.
- **PoV Pockets** (Valorshine) 1.1.0: with its "Auto-store pickups" setting on, a jewel you pick up goes into the worn jewel pocket, not into the bag. There is a known problem between PoV 7 and PoV Pockets, which this mod does not cause and which also affects PoV's own jewels: when PoV itself hands a jewel back (for example a jewel put down from the passive tree cursor) while Auto-store is on, the pocket gets a fresh copy. A unique jewel then has newly rolled values. In an automated run without the fix named below, a Ymir's Blood came back with −79.02% instead of −79.56% resistances. Read from the code and not seen by hand: taking a jewel out of its socket with the inventory open is not affected. [PoV Pockets Jewel Fix](https://valheim.hexium.gg/mods/Valheim_Senfdeckel/PoV_Pockets_Jewel_Fix) by the same author is meant to fix this on the player's side. With its version 1.0.0 installed, the same step passed in our automated runs under PoV 7.2.1 and 7.3.0: the Ymir's Blood arrived in the pocket with the rolls it had in the socket. From PoV 7.5.0 on, PoV has fixed the cause itself (read from PoV's code) and PoV Pockets Jewel Fix switches itself off; since our Version 3.0.0 it is no longer part of our setup. This step has not been run again under PoV 7.5.
- **Earlier checks (automated only), version 1.0.3:**
  - Offline: 81 tests without a failure in each of six runs (PoV 7.0.2, 7.2.1 and 7.3.0, each with and without PoV Cluster Jewels 2.2.0). The values the mod hands to PoV were compared with those of 1.0.2 under PoV 7.0.2, 7.2.1 and 7.3.0 (7,250 handovers, all 24 radius lines): the same, byte for byte. All 18 patch targets exist in PoV 7.0.2 and 7.2.1; that check was not repeated for 7.3.0.
  - Local dedicated test server, PoV 7.3.0: loads without a warning of this mod, 67 of 67 jewels active, 10 of 10 boss tables.
  - Scripted test client in a local world, PoV 7.3.0, with PoV Cluster Jewels 2.2.0, PoV Pockets 1.1.0 and PoV Pockets Jewel Fix 1.0.0: 137 of 137 checks in two game starts, self-check 16 ok and 0 failed. Covered: the pool (67 jewels at level 200, only the 26 common ones at level 30; 3,000 draws gave 1,358 jewels of this mod, 1,345 expected), the boss tables (1,500 rolls on one table gave 65 jewels, 60 expected), Heimdall's Eye from a boss table with 2 lines at level 100 and 3 at level 200, socketing through the tree window, Draugr's Bargain (hit, reserve, loss after 2 s), the resistance caps of Ymir's Blood (75% to 71%), the values of Jarl's Iron, Blood Offering on a kill, an Eikthyr kill with the chance set to 1 (one jewel from its table at the place of the kill, picked up, identified and socketed), `sfu_give all` with two free slots (two jewels given, nothing on the ground), and after a restart the same jewels with the same rolls in the same sockets.
  - The same client under PoV 7.2.1, two runs: in the first, 96 of 98 checks passed and both failed checks were mistakes in the test script; a shorter second run passed 68 of 68.
  - Test client joining the local dedicated test server, PoV 7.3.0, 1.0.3 on both sides: the join was accepted and the self-check on the client gave 16 ok and 0 failed.
  - Speed: in the run under PoV 7.3.0 the self-check timed the reading of the passives inside one socket radius both ways in the same game start, on a tree of 4,373 nodes: 12.4 ms with the bound calls of 1.0.3 against 21.7 ms the way 1.0.2 did it, and 11.1 ms against 15.4 ms after the restart.
  - Version 1.0.2 under PoV 7.2.1: the dedicated test server loaded it without a warning of this mod (67 of 67 jewels, 10 of 10 boss tables) and the scripted test client passed 62 of 63 checks; the failed check was the PoV Pockets problem above.
- **Not checked in the game:** most jewels one by one (only Draugr's Bargain, Ymir's Blood, Blood Offering and Jarl's Iron were socketed and measured), radius effects on a real tree (the self-check compares the two ways of calculating there, it has no expected values), minion block, the stagger effect, Heimdall's Eye when an aura switches on and off, the sprouts and their status display, whether Funeral Spark explodes only burning enemies, a boss drop at the default chance, drops and jewel effects while playing on a dedicated server (only the join and the self-check above), a jewel of this mod in a nest socket, radius jewels in the three sockets changed by PoV 7.3.0, and how the icons look. Version 1.0.3 is in regular play on our server since 2026-12-07, with PoV 7.3.0 and since 2026-12-09 with PoV 7.5.1; the points above have not been checked one by one there. Version 1.0.2 ran there under PoV 7.2.1 on 2026-12-07.
- **Do not remove the mod once its jewels exist.** The jewel kinds exist only while the plugin is loaded, and removing it has not been tried; expect loose jewels in inventories and chests to be lost. To stop new drops, set `TotalPoolWeight` and the boss chances to 0 instead.

## Credits

- [Path of Valheiman](https://valheim.hexium.gg/mods/treextr/PathOfValheiman) by treextr. This is an **unofficial add-on**, not affiliated with or endorsed by treextr. It ships no Path of Valheiman code or graphics and hooks into PoV at runtime.
- Icons and models are original work, rendered with the author's own tools.

## Download

Releases are on Hexium: https://valheim.hexium.gg/mods/Valheim_Senfdeckel/PoV_Unique_Jewels

## Building

C# 5, compiled with `csc` from .NET Framework 4 by the `Build-*.ps1` script in this repository. The script expects a
local Valheim dedicated server with BepInEx (and Path of Valheiman where needed) in a `server` folder next to the
`Tools` folder this project came from; adjust the paths to build elsewhere. Offline tests, where present, are in `test/`.

## License

All rights reserved. The source is published for reading and reference; no permission is granted to copy, modify or
redistribute it. See `LICENSE`.
