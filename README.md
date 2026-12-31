# SaiyanMeitou

A Super Saiyan transformation for [MeitouClient](https://github.com/VlcekM/MeitouClient), the open reimplementation of the Kenshi engine. It is a companion to [Saiyan Race](https://www.nexusmods.com/kenshi/mods/247) by Selphadur, which it needs and does not include or change.

Select your Saiyans: `U` goes up one form, `Shift+U` goes down one (both rebindable in the game's controls).

- **Super Saiyan**: +25% strength, martial arts and run speed, hunger x1.5. Unlocked by 10 kills, 5 for a hybrid.
- **Super Saiyan 2**: +50% strength and martial arts, +25% run speed, hunger x2.5. Unlocked at level 5.
- **Super Saiyan 3**: +100% strength and martial arts, +25% run speed, hunger x4. Unlocked at level 15.
- **Super Saiyan God**: +125% strength and martial arts, +25% run speed, hunger x3. Unlocked by beating Broly.
- **Super Saiyan Blue**: +150% strength and martial arts, +25% run speed, hunger x5. Unlocked by beating Goku Black.
- **Exhausted**, 180 seconds after returning to base: hunger runs twice as fast and they cannot transform again. Stepping down to a lower form costs half of the time left instead.
- **Kills**: a killing blow counts, and so does an enemy who dies of wounds within 24 game hours of being hit: the last Saiyan who hit them gets the kill. If someone else lands the killing blow, the kill is theirs.
- **Knock-outs**: three count as one kill, for everything that asks for kills. It must be the Saiyan's own blow that knocks the enemy out, and the same enemy counts once every 24 game hours. If the enemy then dies to the same Saiyan, only the kill counts.
- **Levels**: every 10 kills or completed transformations give a level. A form lasts 90 seconds at first and up to 10 minutes.
- **Permanent forms**: Super Saiyan with 120 kills and 2 hours spent in it, Super Saiyan 2 with 300 kills and 4 hours, Super Saiyan 3 with 600 kills and 6 hours, God with 1000 kills and 8 hours, Blue with 1500 kills and 10 hours. A permanent form makes the ones below it permanent too. While a form is running out, moving to another one keeps the timer: return to base to have the permanent one again.
- **Zenkai**: a Saiyan who recovers from a coma gains some strength, toughness and martial arts, at most once every 24 game hours. Pure Saiyans gain more. The stats window shows the levels gained this way.
- **Kamehameha**: `G` with the mouse over an enemy, for transformed Saiyans of level 3. They cup their hands at the hip and charge for 2 seconds, standing still and defenceless until the beam is gone, and hit up to 60 metres away for 80, 120 or 180 damage by form, and half of that to the enemies within 4 metres. Each shot costs 15 hunger and 60 seconds of waiting, and below 150 hunger they refuse. A knock-out during the charge cancels it at no cost. Shooting someone who is not an enemy counts as an assault.

Hair turns golden and changes shape while transformed. Choose Goku, Vegeta, Trunks, Gohan or Broly among the hairstyles of the character editor, for men and women, and each has its own Super Saiyan and Super Saiyan 2. Any other hairstyle turns into Goku's. Super Saiyan 3 is the same for everyone: long hair down the back and, on the heads that come with Saiyan Race, no eyebrows. God keeps the character's own hairstyle, in red, and Blue has the shape of Super Saiyan, in blue. Transforming does not change the look in your save. Before removing the mod, give those who wear one of its five hairstyles another one.

The stats window shows kills, level and what is locked, unlocked or permanent, and the Zenkai gains, under "Saiyan".

**Updating from 0.1.0:** your saves keep working, but Super Saiyan must now be unlocked with kills, and the count starts from zero.

The keys work for pure and hybrid Saiyans of your own squad, in single player.

## Other Saiyans

They appear also in games that you have already started.

- **Saiyan Raiders**, a captain with two or three warriors, roam Stenn Desert, Spider Plains and the Great Desert. The captain becomes a Super Saiyan when wounded.
- **Saiyan Elite**, a captain with one or two elites, roam the Ashlands, Sonorous Dark and the Pits. All of them become Super Saiyans when wounded, and the captain a Super Saiyan 2 below half health.
- **Vegeta** waits east of Admag, in Stenn Desert, and fights only if a Saiyan challenges him or you attack him. If you lose he leaves you there. If you win and let him live, a Saiyan who has unlocked Super Saiyan can ask him to join. If he dies, he is gone for good.

- **Broly** waits in Vain and **Goku Black** stands in the Ashlands. They come to talk, and fight only if you accept or attack them. Train first: a Super Saiyan 3 with 80 in martial arts loses. Beating one opens a new form for all your Saiyans. If someone else kills them, they are back after three game days.

The two squads are hostile to everyone. An enemy's form lasts 90 seconds, then they are exhausted for 180. Broly and Goku Black never tire.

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

`test.sh` starts in debug mode: every form is open and permanent, exhaustion does not stop you and Zenkai has no 24-hour wait. `SAIYAN_DEBUG=0 ./test.sh` uses the real rules.

`test.sh` also needs Saiyan Race Game Starts. [PLAN.md](PLAN.md) explains how the mod works and what comes next.

### Change the hairstyles

`hair/styles.py` describes every lock of hair, `hair/build.py` turns it into the meshes of `mod/hair` with Blender's Python module. The first lines of both explain how.

### Release an update

1. Raise `version` in `mod/meitou.json`, commit and push.
2. Push a tag that matches it, for example `v0.1.1` for `0.1.1`. The CI attaches `SaiyanMeitou.zip` to the release.
3. For the Steam Workshop, copy the files from the zip into the `contentfolder` of your `workshop.vdf`, update `changenote` and run `steamcmd +login <account> +workshop_build_item <path to workshop.vdf> +quit`. Check `visibility` first, because every upload applies it: `0` is public, `2` is private.

## AI disclosure

The documentation, preview image, sounds and hair models were made with AI. The code was written by me with AI assistance.

## License

[GPL-3.0](LICENSE)
