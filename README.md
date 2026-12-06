# Subnautica Speedrun Randomizer

Seeded **Blueprints**, **Recipes** and **Spawn** randomizers for **Subnautica September 2018 (build 247)** using **SNSRModLoader**. Version 1.0.7. Generation ruleset 19.

SNSRModLoader reports a conflict with **BetterRNG, Practice & Race** (`ItsFrosti.SpeedrunningMod`) and skips both plugins when they are installed in the same game folder.

## Randomizers

- **Fragments and Blueprints** swaps families at the existing native fragment spawn sites. Fragment replacements fit the native slot size. Each site starts with its original count and probability, and the game transfers weight from unlocked randomized blueprints to the remaining ones. Safe Shallows uses its three ordinary fragment families as replacement sites. On Low, Seaglide favors Safe Shallows. Medium favors both Safe Shallows and Kelp Forest. High favors Grassy Plateaus and allows open-water habitats up to the 150 m biome tier. Super High has no Seaglide depth cap and favors deeper habitats. Seaglide always has an exterior spawn route and cannot trade habitats with Stasis Rifle. Other fragment families keep an open-water route at least as shallow as their native route where one exists. Scan requirements are capped at five and at the vanilla requirements of both the blueprint and the habitat it receives. Seventeen databox blueprints shuffle one for one through the original placement checks. The shuffle preserves the vanilla box locations and the number of sites per reward. Duplicate scans give seeded rewards by default. Native dedicated placement slots also participate when the game provides a scannable prefab and a spawn-table entry.
- **Recipes** uses the reference mod's Balanced approach, with its material values, primary ingredient target of 35–55% of recipe value, and 20% value tolerance. Raw and crafted materials, electronics, basic pickupable fish, seeds and eggs participate. Larger fish/hatchables are opt-in, as are tools, equipment and upgrades. All eggs are automatically discovered. Enameled Glass is known from the start. Picking up a Stalker Tooth also unlocks randomized recipes that directly use one, alongside their normal unlock routes. Structural base parts share a seeded mineral ingredient available in the Safe Shallows after resource and outcrop shuffles. Cave Sulphur is excluded from that shared ingredient. Output counts and linked outputs are preserved. Optional vanilla upgrade chains require the previous tier even when tools are otherwise excluded. This setting also requires exactly one Stalker Tooth in the randomized Enameled Glass recipe. Food/water, decorative items absent from the catalog, titanium salvage conversion and hatching enzymes retain native recipes.
- **Spawn** offers Vanilla, Entire Safe Shallows, Random more Shallow, Random less shallow, and Entire Map Random. Vanilla keeps the game's original spawn mask, with seeded selection. Entire Safe Shallows samples suitable surface water throughout Safe Shallows, including near-Aurora locations outside the initial radiation zone. It checks the pod footprint against biome boundaries and terrain, excluding Crash Zone, land and the 675 m initial radiation radius plus 10 m of pod clearance. The later radiation expansion can cover these starts. Random more Shallow and Random less shallow cap seafloor depth at 125 m and 250 m, respectively. Entire Map Random has no shallow depth cap. All three sample coordinates uniformly across the entire playable map, then reject positions that fail the terrain, depth, or radiation checks. Randomized starts check the pod footprint against the compiled terrain. The shallow modes also check the seafloor below the center and four points around the pod. Map and radiation exclusions still apply. All modes keep the pod at its normal sea-surface height.

- **Extra Randomization** defaults to Off. Seeded shuffles assign wild spawn types one for one at their original sites, with native counts and probabilities. Every loose resource can receive any of the ten loose-resource habitats, including its original one. Creatures exchange habitats within size and behavior groups. Related fish variants exchange paired habitats while staying apart. Other fish exchange habitat groups between biomes to vary their range while preserving native fish counts and weights, and eggs follow their creatures at more sites, with higher weights and extra coverage in starter biomes. Crabsquids are excluded from Safe Shallows and Kelp Forest. The ordinary Safe Shallows limestone habitat gets a single replacement, with the special sandstone cave sites handled separately. Stalkers receive one of the existing surface habitats that also has metal salvage. The loose pool is Ruby, Quartz, Magnetite, Uraninite, Salt, Gel Sack, Crystalline Sulphur, Kyanite, Lithium, and Nickel. Diamond and titanium are excluded from the loose-resource shuffle. With loose resources enabled, each seed has a 50% chance to swap wild Acid Mushroom and Deep Shroom habitats. When they trade places, recipe ingredients trade the full mushrooms and their spores, including vanilla recipes when the recipe randomizer is off. Swapped wild mushrooms use each species' native upright orientation. The optional Randomize Leviathans checkbox permutes Reapers, adult and juvenile Ghosts, and Sea Dragons, with one replacement per native placement. The Void follows the adult Ghost habitat assignment, and its original timer and cap are preserved. Reefbacks and Sea Treaders retain their native paths. Outcrops shuffle separately. When recipe randomization is enabled, recipe depth limits use the new habitats and the materials dropped by the new outcrops. Starter tools prefer reachable minerals from the randomized sources. The depth calculation uses biome tiers, not measured routes or terrain. New games use these rules. Existing saves retain their saved distributions and recipes.

The algorithms and data follow the reference mod, adapted for the 2018 APIs and these fixed presets. Recipe dependencies include harvesting and construction requirements to avoid circular recipes. The original mod's complete dynamic progression/depth solver is not ported; full survival playthroughs and freedom from every access softlock have not been established.

## Seeds and settings

Open **Options > Randomizer**. All settings affect **new games**. The native panel has these sections:

| Section | Settings |
| --- | --- |
| Randomizer Mod | Seed Type: Random / Seeded; an always-editable native Seed text field |
| Spawn | Random Spawn Options: Vanilla / Entire Safe Shallows / Random more Shallow / Random less shallow / Entire Map Random |
| Fragments and Blueprints | Enable checkbox; Randomize Duplicate Scan Rewards (on) |
| Recipes | Enable checkbox; Recipe Cost; Distribution Difficulty; Use Larger Fish and Hatchables (off); Allow Recipes to Require Tools (off); Require Vanilla upgrade chains (off) |
| Extra Randomization | Creature Randomization: Off / Creatures / Fish / Creatures and Fish; Resource Randomization: Off / Outcrops Only / Resources Only / Outcrops and Resources; Randomize Leviathans (all default Off) |

Basic fish, seeds, eggs, egg discovery and base theming are always enabled with Recipes and have no separate switches. Balanced is the only recipe mode. Fixed limits are enforced internally and are no longer displayed as unchangeable controls. Hover each editable row for an explanation using the game's native tooltip system; no Nautilus is needed. Limits are described in the relevant tooltips and below.

| Recipe Cost | Multiplier |
| --- | ---: |
| Low | 0.50 |
| Medium (default) | 1.00 |
| High | 2.00 |
| Super High | 3.00 |

| Distribution Difficulty | Single ingredient maximum | Ingredient types | Inventory slots |
| --- | ---: | ---: | ---: |
| Low | 3 | 5 | 12 |
| Medium (default) | 4 | 6 | 20 |
| High | 6 | 8 | 30 |
| Super High | 8 | 10 | 40 |

Distribution uses the reference PreferLow / Normal / PreferHigh weighting (Super High also uses PreferHigh). Limits are hard caps, and inventory size uses each ingredient's native width × height. Eggs, hatched creatures, tools, equipment and upgrades are limited to one of each type per recipe.

The seed text uses a size that fits the options row, allows vertical glyph overflow, and refreshes its visible label immediately when edited. The Seed box uses the game's native text-entry prefab. Click it and type a number or text seed; typing selects Seeded and saves the pending seed immediately. Clearing the box selects Random. Choosing Random keeps the entered seed in settings and draws a fresh run seed. Selecting Seeded never auto-generates a value. A blank input starts a random-seed game, matching the reference mod's empty-for-random behavior.

Press **F1** during a game to see **Randomizer seed** immediately below the native biome lines. This uses the same debug-menu hook as the local SubnauticaSpeedrunningMod. It shows the current save's effective seed, independently of the next-new-game seed box. No active randomized save displays `N/A`; loading a save restores its seed. Text seeds containing braces are escaped safely for the native format string. The effective seed also appears in the loader log.

Settings are stored by SNSRModLoader in:

```text
Mods/Settings/ItsFrosti.SpeedrunRandomizer/settings.ini
```

```ini
Blueprints=True
Recipes=True
Seed=12345
SeedType=Seeded
Spawn=True
SpawnMode=Random
RandomizeDuplicateScanRewards=True
RecipeCost=Medium
DistributionDifficulty=Medium
UseLargerFishAndHatchables=False
MakeRecipesRequireTools=False
RequireVanillaUpgradeChains=False
```

Settings can also be edited with the game closed. Numeric seeds use signed 64-bit integer semantics; other seeds are case-sensitive text. Same seed, enabled randomizers, ruleset and game build reproduce the randomization. Each subsystem uses a separate stream, so enabling Spawn does not consume recipe or blueprint random numbers.

The effective seed, settings (including spawn mode), blueprint mappings, fragment counts/biomes/rates, duplicate-reward weights, generated recipes, common base ingredient and spawn coordinate are stored in `speedrun-randomizer.xml` and copied into the save slot through the native save system. Loading restores stored results regardless of menu settings. Old ruleset-1 and ruleset-2 saves retain their original generated results and spawn behavior. Ordinary saves without randomizer metadata are left unchanged. Invalid metadata is rejected instead of silently rerolling a save. `SpawnMode` supersedes the old `Spawn` boolean; old settings migrate automatically.

## Additional seeded world behavior

Following the local 2018 Set Seed mod's design, the mod uses stable hashing, location-based random streams, and scopes that restore Unity's previous RNG state. It seeds streamed entity choices, slot multi-spawn offsets, generic fragment rolls, one-shot random spawn/model choices, stored loot, breakable-resource drops, scale variance and Aurora explosion timing. Known-blueprint filtering is disabled during seeded slot selection so learning a blueprint cannot change later slot generation.

This is not a complete port of Set Seed's AI, drillable, stalker-tooth or other ongoing event systems. Randomizer seeds do not promise the same world as Set Seed Ruleset 8. Neither Set Seed nor its BepInEx loader is a dependency.

## Build and install

Requires a .NET SDK, NuGet access for the first restore, the September 2018 game and SNSRModLoader installed in it. Compiles against Unity 5.6's bundled framework libraries as well as its game assemblies, rather than assuming desktop .NET 3.5's entire API exists in old Mono.

```powershell
.\Build.ps1
```

Default game folder: `C:\Program Files (x86)\Steam\steamapps\common\Subnautica2018`.

Output: `dist/SubnauticaSpeedrunRandomizer.dll`. Game and loader libraries are references only and are not bundled. The script also validates the game hash and plugin metadata through the installed loader.

Close the game, then install:

```powershell
.\Build.ps1 -Install
```

Alternatively copy the DLL directly into the game's `Mods` folder. Start a **new game** to randomize it. To uninstall, close the game and remove the DLL. Keep the mod installed when continuing a randomized save, as its generated recipes and blueprint mappings require the mod.

Local paths can be overridden:

```powershell
.\Build.ps1 -GameDirectory 'D:\Games\Subnautica2018' -LoaderDirectory 'S:\Projects\Mods\SN1\SNSRModLoader\artifacts\package\Mods\Loader'
```

No Nautilus, BepInEx, QModManager or HootLib dependency.

Automatic updates use SNSRModLoader's built-in updater and `ItsFrostyYo/SubnauticaSpeedrunRandomizer`. Every normal `dotnet build` and `Build.ps1` invocation regenerates `dist/mod-updates.xml` from the compiled DLL, including its SHA-256, plugin version, game targets, release asset URL, and actual referenced loader SDK version. Assembly metadata remains in `Plugin/Plugin.cs`.

For a release, upload the exact generated DLL as `SubnauticaSpeedrunRandomizer.dll` on the version tag listed in the generated manifest, then publish the manifest at `main/dist/mod-updates.xml`. The loader handles update checks, its normal prompt, download verification, and installation after the game closes.

## Validation

```powershell
dotnet run --project Tests/Randomizer.Tests.csproj -c Release
.\Tests\Run-RuntimeSmoke.ps1
```

The first command checks all 128 preset/ingredient/upgrade-chain combinations, generation repeatability, dependency cycles, inventory limits, fragment limits, 10,000 rewards, 10,000 spawn seeds, and old/new save compatibility. The second launches a separate test game with its own loader settings and saves. See `Tests/VALIDATION.md` for observed results.

## Source layout and references

Assembly attributes and plugin registration live together in `Plugin/Plugin.cs`. All settings definitions, defaults, persistence and native menu construction live in `Plugin/PluginSettings.cs`; `Core` contains seeds and save data; `Randomizers` contains generation rules; `Patches` contains the 2018 game integration.

The [tinyhoot randomizer](https://github.com/tinyhoot/SubnauticaRandomiser/tree/acbdabcb5c7def34a4592c59b4236101efab90dd) supplies reference algorithms, `Data/recipeInformation.csv` and `Data/biomeSlots.csv`. Its MIT notice is preserved in `THIRD-PARTY-NOTICES.txt` and embedded in the DLL. The local **Subnautica 2018 Set Seed** source informed numeric/text seed semantics, domain separation, stable component/slot keys, scoped RNG state and save-lifecycle integration. All loader integration here is specific to SNSRModLoader and build 247.
