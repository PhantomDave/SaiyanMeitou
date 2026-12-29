# SaiyanMeitou

A Super Saiyan transformation for [MeitouClient](https://github.com/VlcekM/MeitouClient), the open reimplementation of the Kenshi engine. It is a companion to [Saiyan Race](https://www.nexusmods.com/kenshi/mods/247) by Selphadur, which it needs and does not include or change.

Select your Saiyans and press `U` (rebindable in the game's controls):

- **Super Saiyan**, 90 seconds: +25% strength, martial arts and run speed, with a golden aura.
- **Exhausted**, the next 180 seconds: hunger runs twice as fast and they cannot transform again.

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

Ideas for future versions, in no particular order:

- **Golden hair** during the transformation. MeitouClient has no ready-made function for it, so it needs a trial first.
- **Sounds** when the transformation starts and ends.
- **Unlocking by kills**: a Saiyan earns the transformation by fighting, and the count is kept in your saves.
- **Different forms** for pure and hybrid Saiyans.

## AI disclosure

The documentation and preview image were made with AI. The code was written by me with AI assistance.

## License

[GPL-3.0](LICENSE)
