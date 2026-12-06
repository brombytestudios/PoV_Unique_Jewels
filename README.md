# PoV Unique Jewels

> **Unofficial sub mod** by Valheim_Senfdeckel. It is not part of Path of Valheiman and is not made, supported or endorsed by treextr or by the authors of the other mods it works with.

BepInEx plugin that adds 67 unique jewels to the passive tree jewel system of Path of Valheiman 7. Each jewel has its own Norse name, an inventory icon and a socket icon, and drops from PoV's unique pool or from boss loot tables.

## Features

- 67 unique jewels, registered as additional jewel kinds in PoV at startup. Like PoV's own uniques, each can be socketed only once.
- Four rarity tiers in the drop pool (common, medium, rare, boss) with minimum levels 20, 43, 77 and 97. The tiers carry the relative weights 2, 1.5, 0.8 and 0.5. One setting scales the total weight of all jewels of this mod in PoV's unique pool.
- 21 jewels have a boss that can drop them, through 10 loot tables (`sfu.boss-<prefab>`) registered with PoV's loot API. Each table has its own drop chance setting.
- Many jewels use a jewel radius (small, medium or large: 400, 500 and 600 units). Those jewels convert or change the values of allocated passives inside the radius, and respect PoV's jewel boosts.
- Some jewels are born corrupted.
- Effects that PoV has no stat for are implemented by the plugin in three ways: conditional or counted values (for example while burning, per buff, per magic item), conversions inside the radius, and event effects (on kill, on hit, on stagger, minion block, a reserved-life debt, sprout stacks).
- Heimdall's Eye rolls lines that only work while a specific PoV aura is active on you.
- Every jewel can be switched off in the config: it then no longer drops, and existing copies keep working.
- Works with or without PoV Cluster Jewels.
- Test commands in the game console: `sfu_selftest` runs the in-game self test (it also runs once automatically about 5 seconds after the first spawn) and writes `[SFU selftest] <n> ok, <m> fehlgeschlagen` to the BepInEx log. `sfu_give <Key|all> [level]` creates jewels through PoV's loot API and puts them in your inventory; it needs the `devcommands` cheat mode. The key is the jewel's key from the config, for example `HeimdallsEye`.
- Optional log line `[SFU trigger]` for every event effect that fires (off by default).

## Jewels

Source column: tier (common, medium, rare, boss), then radius if any, `corrupted` if born corrupted, and the boss whose loot table can drop it (PoV boss prefab name). Jewels without a boss come from the unique pool only. The effects are shortened; the exact line texts are in the source.

| Jewel | Source | Effect |
|---|---|---|
| Skadi's Draw | rare, medium radius, Bonemass | Melee modifiers on allocated passives in radius apply to bows instead |
| Song of Embers | common | +10-15% fire resistance, +15-25% elemental ailment resistance |
| Völva's Bane | medium | +5-15 Intelligence; killing a cursed enemy grants +100% elemental ailment resistance for 4 s |
| Thunder Cloak | common | +10-15% lightning resistance, +15-25% elemental ailment resistance |
| Unmoving Stone | common | Better stagger recovery, 10-20% increased block power |
| Scarred Hide | medium | 20-30% of damage from hits that stagger you is recovered as life |
| Draugr's Bargain | boss, SeekerQueen | No rune shield, 15-20% more maximum life; life lost to hits is reserved and only lost after 2 s without taking damage |
| Jarl's Guile | common | 15-20% increased accuracy, 4-6% increased Dexterity |
| Jarl's Dominion | medium | 4% increased maximum life, +5% defences, 3-5% increased to each attribute |
| Jarl's Iron | common | 8-10% increased damage, 4-6% increased Strength |
| Jarl's Counsel | common | 20-30% increased critical chance, 4-6% increased Intelligence |
| Ymir's Blood | boss, GoblinKing | -70 to -80% elemental resistances; elemental resistance caps follow your highest maximum, lowered by 4-6% |
| Brittle Guard | common | 10-15% increased block power, -10% elemental ailment resistance |
| Bifrost Gleam | rare, Dragon | 10-15% increased aura effect |
| Quenched Sinew | medium, medium radius, Eikthyr | Radius: -1 Strength per 1 Strength on allocated passives; 2% increased life regeneration per 10 Strength there |
| Quenched Thought | medium, medium radius, Eikthyr | Radius: -1 Intelligence per 1; 2% increased Eitr regeneration per 10 Intelligence there |
| Quenched Stride | medium, medium radius, Eikthyr | Radius: -1 Dexterity per 1; 1% increased movement speed per 10 Dexterity there |
| Weight of Dread | medium | +10-15% elemental resistance and two of: curse duration, curse ailment effect, damage against cursed enemies |
| Ascended Sinew | rare, medium radius, gd_king | Like Quenched Sinew (3%), with penalties and a critical damage bonus for unallocated passives |
| Ascended Thought | rare, medium radius, gd_king | Like Quenched Thought (3%), with penalties and an ailment damage bonus for unallocated passives |
| Ascended Stride | rare, medium radius, gd_king | Like Quenched Stride (3%), with penalties and an accuracy bonus for unallocated passives |
| Heimdall's Eye | boss, Fader | 4-6% increased life, Eitr and rune shield, plus rolled lines that work only while a specific PoV aura is active |
| Troll's Riddle | rare, large radius, corrupted, PT_Morgrim | +16-24 Intelligence; Strength from passives in radius is transformed to Intelligence |
| Fox's Scheme | rare, large radius, corrupted, PT_Morgrim | +16-24 Dexterity; Intelligence from passives in radius is transformed to Dexterity |
| Smith's Lesson | rare, large radius, corrupted, PT_Morgrim | +16-24 Strength; Intelligence from passives in radius is transformed to Strength |
| Owl's Patience | rare, large radius, corrupted, PT_Morgrim | +16-24 Intelligence; Dexterity from passives in radius is transformed to Intelligence |
| River's Dance | rare, large radius, corrupted, PT_Morgrim | +16-24 Dexterity; Strength from passives in radius is transformed to Dexterity |
| Boulder's Rest | rare, large radius, corrupted, PT_Morgrim | +16-24 Strength; Dexterity from passives in radius is transformed to Strength |
| Runes into Iron | boss, large radius, corrupted, PT_MistMother | 15-20% increased armour; rune shield increases in radius also apply to armour at 200% |
| Rune-Warded Heart | boss, large radius, corrupted, PT_MistMother | 3-6% increased rune shield; maximum life increases in radius also apply to rune shield at 100% |
| Fevered Rune | medium, small radius, corrupted | +5-10 Intelligence; notable passives in radius instead grant 10% increased Eitr cost and 20% increased spell damage |
| Shieldwall Oath | medium, medium radius, corrupted | Minions deal 35-45% increased and take 10-12% less damage; notable passives in radius instead make minions take 20% increased damage |
| Seidr Blood | boss, large radius, corrupted, PT_MistMother | 15-20% increased maximum Eitr; maximum life increases in radius also apply to maximum Eitr at 200% |
| Dormant Seed | medium, corrupted | 8-12% increased damage for each magic item equipped |
| Hastening Oath | medium, medium radius, corrupted | Minions have 12-16% increased attack speed; notable passives in radius instead give minions 25% reduced maximum life |
| Bared Guard | common, corrupted | 10-15% increased block power, 8-12% increased damage taken |
| Penitent's Scourge | medium, corrupted | 10-20% increased damage for each curse or elemental ailment on you |
| Barrow Dust | common, corrupted | Minions: 10-20% shorter duration, 8-12% more damage, 7-10% attack speed, 3-5% movement speed |
| Healer's Lore | medium, medium radius | 6-8% increased maximum life; +1 life per 3 Intelligence on allocated passives in radius |
| Fetch-Wraiths | common | Minions: 5-10% movement speed, 3-5% less damage taken |
| Night-Stalker's Haste | medium | 10% increased Eitr regeneration, 4% increased movement, attack and cast speed |
| Blood Offering | common, corrupted | On kill: lose 1% of life and rune shield (never fatal) and recover 2% of Eitr |
| Ox Shoulders | common | 4-6% increased Strength and Dexterity, 10-15% reduced Intelligence |
| Thin Ice Ward | common, corrupted | 20% shorter rune shield delay; 10% increased damage taken while the rune shield is full |
| Rimesteel | rare, medium radius | Physical damage modifiers in radius apply to frost damage and the other way round |
| Kindling | common, corrupted | 20-30% increased burning damage, 10% reduced item quantity |
| Raider's Thrift | common | 3% reduced Eitr cost, 4% increased effect duration, 4% reservation efficiency |
| Raider's Endurance | common | 10% elemental ailment resistance, 10% increased mead power |
| Raider's Rite | common | 4% curse ailment effect, 8% mead power, 3% aura effect |
| Born of Muspel | rare, medium radius | Damage modifiers of other types in radius apply to fire damage |
| Ironbound Host | common | Minions have 5-15% increased maximum life and recover 2% of their life when they block |
| Spring Bud | medium | Gain a fragile sprout every second (up to 10); each regenerates 0.5% of life per second; all are lost when you are hit |
| Burning Haste | common | 10-20% increased movement, attack and cast speed while burning |
| Fire and Rime | common | 18-25% increased fire and frost damage, 5% increased burning and chill build-up |
| Hearthfire Chant | medium | 2-3% increased fire damage per buff on you, up to 10 buffs |
| Bare-Knuckle Saga | medium, medium radius | 10-15% increased fist range; small passives in radius give extra unarmed speed |
| Every Arm a Hammer | rare, medium radius | Dexterity and Intelligence on allocated passives in radius also count as Strength |
| Black Smoke | common | 10-15% increased fire damage, 10% increased burning damage |
| Woodsman's Aim | medium | Projectiles pierce one more target, 10% increased projectile damage |
| Blood Tithe | common | No Eitr regeneration; on kill recover 1% of life and rune shield |
| Raider's Fury | common | 4% increased effect duration, +5 rage, 5% reduced Eitr cost |
| Wounded Bud | medium | Gain 5 fragile sprouts when hit and lose one every second; each regenerates 0.5% of life per second |
| Frozen Haste | common | 10-20% increased movement, attack and cast speed while chilled |
| Thunder in the Veins | medium, medium radius | Attacks gain 2-3% of physical damage as extra lightning, plus 1% per 10 Dexterity on allocated passives in radius |
| Funeral Spark | common | 10-15% increased fire damage, 5% chance to explode burning enemies on kill |
| Hersir's Reach | common | 10% increased attack damage, 5% increased melee range |
| Skald's Devotion | boss, PT_Rungard | +1-2 levels to gems of one rolled kind (fire, frost, lightning, physical, poison, spirit, minion, spell, attack, projectile or area) |

## Requirements

- Valheim with BepInEx.
- Path of Valheiman 7.0 or later (hard dependency, plugin GUID `treextr.pathofvalheiman`). The plugin stays off with a log warning on PoV 6 or if required PoV members cannot be found. The offline tests were run against PoV 7.0.2 and 7.2.1.
- Optional: PoV Cluster Jewels (soft dependency, GUID `senfdeckel.povclusterjewels`).
- No Jötunn dependency. PoV is reached only through reflection and Harmony.

## Installation

Put the DLL into `BepInEx/plugins/PoVUniqueJewels/`.

Install it on the server and on every client, with the same version. The plugin registers its jewel kinds in PoV and sets up the boss loot tables when it loads, also on a dedicated server (there it skips building icons). It computes jewel effects for the local player on the client. The code has no synced config, so keep the config files equal where drop settings matter.

## Configuration

`BepInEx/config/senfdeckel.povuniquejewels.cfg` (descriptions in the file are in German). The `<Key>` of a jewel is its name reduced to letters and digits (for example `HeimdallsEye`, `SkadisDraw`). The bosses are the prefabs `Eikthyr`, `gd_king`, `Bonemass`, `Dragon`, `GoblinKing`, `SeekerQueen`, `Fader`, `PT_Morgrim`, `PT_MistMother` and `PT_Rungard`.

| Section | Setting | Default | Meaning |
|---|---|---|---|
| Drops | TotalPoolWeight | 200 | Total weight of all jewels of this mod in PoV's general unique pool (an ordinary unique has 10); 0 = no pool drops |
| Drops | Enable.`<Key>` | true | One entry per jewel (67): whether it drops from the pool and from boss tables; off = it no longer drops, existing copies keep working |
| Drops | BossChance.`<Prefab>` | 0.04 for Eikthyr, gd_king and Bonemass; 0.03 for the other bosses | One entry per boss: chance that the boss drops one of its jewels from this mod; 0 = no table |
| Debug | LogTriggers | false | Log a `[SFU trigger]` line each time an event effect fires (kill, hit, stagger, minion block, debt payment) |

## Status

- Offline: 69 unit tests pass against PoV 7.0.2 and 7.2.1, each with and without Cluster Jewels (4 runs, 0 failures). A static check confirms that all Harmony patch targets exist (16 of 16).
- Offline tests cover: the 67 definitions, PoV accepting all jewel lines, kind registration, the value, radius and aura effects on a PoV stat set, the pure logic of the event effects, the boss tables, and the embedded icons (67 inventory and 67 socket images, 64 x 64).
- Not testable offline and not yet verified: random rolls, the in-game self test, socketing and recomputation with real tree progress and jewel boosts, all event hooks, aura switching, the status display of the sprouts, whether bosses actually drop the jewels, and how the icons look in the game.
- The mod has not been play-tested in the game yet. Treat it as experimental.

## Building

C# 5, compiled with `csc` from .NET Framework 4 by the `Build-*.ps1` script in this repository. The script expects a
local Valheim dedicated server with BepInEx (and Path of Valheiman where needed) in a `server` folder next to the
`Tools` folder this project came from; adjust the paths to build elsewhere. Offline tests, where present, are in `test/`.

## License

All rights reserved. The source is published for reading and reference; no permission is granted to copy, modify or
redistribute it. See `LICENSE`.
