> [!WARNING]
> **Deprecated:** This mod is no longer maintained because its functionality is now built into **Bloobs Adventure Idle**.
> Existing users should remove `CraftTimeEstimator.dll` from `Bloobs Adventure Idle/BepInEx/plugins/`.

# Craft Time Estimator

A [BepInEx](https://docs.bepinex.dev/) mod for **Bloobs Adventure Idle** that shows how long it
will take to craft the full stack of a recipe. It adds a **"Time to craft all"** line under the
`(Can make: N)` value on every production recipe panel.

## Features

- Works on every production skill — Smithing, Cooking, Crafting (all stations), Bowcrafting,
  Herbology, and Imbuing (including the elemental Altars).
- **Speed-aware** — the estimate accounts for your current game speed (Turbo, banked 2x/3x) by
  reading the live time scale, and shows it (e.g. `(3x)`) so you know the number already includes it.
- Reads the base time and craftable count straight from the panel, so the estimate always matches
  the numbers you see.

## Requirements

- [BepInEx 5.4.23.2 (x64, Mono)](https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.2)
- Optional: [ConfigurationManager](https://github.com/BepInEx/BepInEx.ConfigurationManager) to
  tweak settings in-game with **F1**.

## Install

1. Install BepInEx 5.4.23.2 (x64) into your game folder and launch the game once to generate the
   `BepInEx/plugins` folder.
2. Download `CraftTimeEstimator.dll` from the [latest release](../../releases/latest).
3. Drop it into `Bloobs Adventure Idle/BepInEx/plugins/`.
4. Launch the game and open any production skill.

## Configuration

| Setting | Default | Description |
|---------|---------|-------------|
| `Enabled` | `true` | Show the estimate. |
| `ShowSpeedMultiplier` | `true` | Append the current game speed (e.g. `(3x)`) to the estimate. |

## Note

The estimate uses the displayed base craft time. If you own time-reduction upgrades, the real
craft is a bit faster than shown.

## Building

The `.csproj` references the game's assemblies via a `GameDir` property. Edit `GameDir` in
`CraftTimeEstimator.csproj` to point at your install, then:

```
dotnet build -c Release
```

The DLL is produced in `bin/Release/`.

## License

MIT — see [LICENSE](LICENSE).
