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

Planned for the next version, in this order. [PLAN.md](PLAN.md) has the steps, from stage 5 on:

1. **Super Saiyan 2** and a key to step down: `U` goes up one form, `Shift+U` goes down one. Stepping down to Super Saiyan halves the time left; returning to base exhausts.
2. **Unlocking by kills**: a Saiyan earns the transformation by fighting, and the count is kept in your saves. The stats window shows what is locked, unlocked or permanent.
3. **Levels and permanent forms**: kills and transformations make each form last longer, up to 10 minutes. A form becomes permanent with 120 kills and 2 hours spent in it, Super Saiyan 2 with 300 kills and 4 hours.
4. **Zenkai**: a Saiyan who recovers from a coma comes back a little stronger, at most once a day.
5. **Different values** for pure and hybrid Saiyans: hybrids unlock sooner, pure Saiyans gain more from a Zenkai.
6. **Sounds** when changing form.
7. **Golden hair** while transformed, if a trial in game goes well.

## AI disclosure

The documentation and preview image were made with AI. The code was written by me with AI assistance.

## License

[GPL-3.0](LICENSE)
