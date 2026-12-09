# Changelog

## 1.0.4 (2026-12-09)
- Same code as 1.0.3 (only the version number changed). Published as the main package for PoV 7; replaces PoV Unique Jewels PoV 7 temporary.
- Live on our server since 2026-12-09 with Path of Valheiman 7.5.1; the offline tests pass against PoV 7.5.1 (81 tests, none failed).

## 1.0.3 (2026-12-07)
- Checked with Path of Valheiman 7.3.0. It still runs with 7.2.1.
- Faster value calculation for jewels with a radius: the passives inside the radius are read through bound calls, no longer through reflection for every node of the tree. PoV runs this step on every recalculation of your values, several times for one tooltip in the passive tree window. In our automated run it took 12.4 ms instead of 21.7 ms per socket radius.
- The 0.5 s check of conditions and events reads the socketed jewels once instead of twice.
- Same jewels, effect lines, values, drops and boss tables as 1.0.2. In an offline comparison the values handed to PoV were the same as with 1.0.2, byte for byte.
- If a PoV update changes one of the bound places, that part runs as in 1.0.2 and the log warns once. `sfu_selftest` compares both ways on your own tree.

## 1.0.2 (2026-12-06)
- First release on Hexium, as PoV Unique Jewels PoV 7 temporary.
- 67 unique jewels for Path of Valheiman 7.2.1 with their own icons, from PoV's unique jewel pool and from ten boss tables.
- Boss tables roll once per kill with the chance from the config. PoV's scaling of attempts and chance with quantity and rarity is off for these tables; before, a boss could drop more than one of its jewels.

## 1.0.1 (2026-12-06, not published)
- Heimdall's Eye has two aura lines, three from item level 150. Before, it always had one.

## 1.0.0 (2026-12-06, not published)
- First build.
