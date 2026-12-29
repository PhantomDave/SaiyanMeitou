# SaiyanMeitou

A Super Saiyan transformation for [MeitouClient](https://github.com/VlcekM/MeitouClient), the open reimplementation of the Kenshi engine. It is a companion to [Saiyan Race](https://www.nexusmods.com/kenshi/mods/247) by Selphadur, which it needs and does not include or change.

Select your Saiyans: `U` goes up one form, `Shift+U` goes down one (both rebindable in the game's controls).

- **Super Saiyan**: +25% strength, martial arts and run speed, hunger x1.5. Unlocked by 10 killing blows, 5 for a hybrid.
- **Super Saiyan 2**: +50% strength and martial arts, +25% run speed, hunger x2.5. Unlocked at level 5.
- **Exhausted**, 180 seconds after returning to base: hunger runs twice as fast and they cannot transform again. Stepping down from Super Saiyan 2 to Super Saiyan costs half of the time left instead.
- **Levels**: every 10 kills or completed transformations give a level. A form lasts 90 seconds at first and up to 10 minutes.
- **Permanent forms**: Super Saiyan with 120 kills and 2 hours spent in it, Super Saiyan 2 with 300 kills and 4 hours. Stepping down to Super Saiyan from a Super Saiyan 2 that is running out gives a timed one: return to base to have the permanent one again.
- **Zenkai**: a Saiyan who recovers from a coma gains some strength, toughness and martial arts, at most once every 24 game hours. Pure Saiyans gain more.

The stats window shows kills, level and what is locked, unlocked or permanent, under "Saiyan".

Version 0.1.0 has only the first form, for 90 seconds and without unlocking. The rest comes with the next release.

It works for pure and hybrid Saiyans of your own squad, in single player.

## Install

1. Install MeitouClient 0.57.0 and Saiyan Race.
2. Unzip `SaiyanMeitou.zip` from the [releases](https://github.com/PhantomDave/SaiyanMeitou/releases) into Kenshi's `mods` folder.
3. Enable SaiyanMeitou below Saiyan Race in the Meitou launcher.

## Build

You need the .NET 11 SDK.

```bash
echo "/path/to/steamapps/common/Kenshi" > kenshi-path.txt  # optional: installs the mod after every build
dotnet build
./test.sh                                                 # Linux: starts Meitou on test-save with only the needed mods
```

`test.sh` also needs Saiyan Race Game Starts. [PLAN.md](PLAN.md) explains how the mod works, step by step.

### Release an update

1. Raise `version` in `mod/meitou.json`, commit and push.
2. Push a tag that matches it, for example `v0.1.1` for `0.1.1`. The CI attaches `SaiyanMeitou.zip` to the release.
3. For the Steam Workshop, copy the files from the zip into the `contentfolder` of your `workshop.vdf`, update `changenote` and run `steamcmd +login <account> +workshop_build_item <path to workshop.vdf> +quit`. Check `visibility` first, because every upload applies it: `0` is public, `2` is private.

## Next steps

**Golden hair** while transformed, if a trial in game goes well. See stage 12 of [PLAN.md](PLAN.md).

## AI disclosure

The documentation, preview image and sounds were made with AI. The code was written by me with AI assistance.

## License

[GPL-3.0](LICENSE)
