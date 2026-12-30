# Saiyan transformation for Meitou: plan

Versions 0.1.0 to 0.2.1 are done: the transformation, Super Saiyan 2, unlocking by kills, levels, permanent forms, Zenkai, pure and hybrid values, sounds and golden hair. The steps that built them are in the git history of this file.

What is left:

1. [Checks in game](#checks-in-game) of what is already released.
2. [Stage 13](#stage-13-super-saiyan-3): Super Saiyan 3.
3. [Stage 14](#stage-14-show-the-zenkai-gains): show the Zenkai gains.
4. [Release 0.3.0](#release-030).

**Base:** .NET 11, `Meitou.References` 0.57.0. Documentation: [modding.md](https://github.com/VlcekM/MeitouClient/blob/master/docs/modding.md), [status effects](https://github.com/VlcekM/MeitouClient/blob/master/docs/modding-status-effects.md).

## Rules of the game today

`U` goes up one form, `Shift+U` goes down one. It works for pure and hybrid Saiyans of your own squad, in single player: multiplayer would also need `RegisterCommand` (`apiVersion` 9).

The kills and hours for permanent forms are agreed. Everything else in these tables is a guess to confirm by playing:

| Value                    | Super Saiyan                      | Super Saiyan 2                    |
| ------------------------ | --------------------------------- | --------------------------------- |
| Strength, martial arts   | +25%                              | +50%                              |
| Run speed                | +25%                              | +25%                              |
| Hunger while transformed | x1.5                              | x2.5                              |
| Unlocked by              | 10 kills (pure), 5 kills (hybrid) | level 5                           |
| Lasts                    | 90 s, +60 s for each level        | 90 s, +60 s for each level past 5 |
| Lasts at most            | 600 s (level 9)                   | 600 s (level 14)                  |
| Permanent with           | 120 kills **and** 2 h in the form | 300 kills **and** 4 h in the form |

| Value           | Initial                                                                                                 |
| --------------- | ------------------------------------------------------------------------------------------------------- |
| Level           | (kills + completed transformations) / 10, one level for both forms                                      |
| Exhaustion      | 180 s on returning to base: the form ran out, or you stepped down to it                                 |
| While exhausted | you cannot go up                                                                                        |
| Changing form   | up keeps the share of time left: half of one form becomes half of the other. Down from 2 to 1 halves it |
| Hours           | of play at 1x speed: 3600 seconds of simulation, not hours of Kenshi's clock                            |
| Kills           | the character's total, in any form or in none; the same number for both forms                           |
| Zenkai          | 2 XP (pure) or 1 XP (hybrid) to 3 stats, at most once every 24 game hours                               |

Why these rules hold together:

- **No free refill.** Going up keeps the share of time left and stepping down halves it, so alternating `U` and `Shift+U` only loses time. Returning to base blocks going up for 180 seconds. A permanent Super Saiyan reached by stepping down is timed, see "Forms" below.
- **No way around the requirements.** The level stops at 10 minutes, so it never makes a form permanent in practice.
- **Permanent is not free.** The form's hunger multiplies the race's own 1.75.
- **Standing still while transformed does count as time.** Goku and Gohan mastered Super Saiyan by living in it, and the kills cannot be had by waiting. If it turns out too easy, count a second only when `world.Characters.Cold(slot)?.InCombat` is true: it is one more condition where `SlowWorld` adds the second.
- **Stepping down does not count** as a completed transformation: only a form that runs out does. Otherwise pressing two keys would raise the level. From level 5 a player can still shorten a form by alternating the keys and let it run out, which gives a point sooner. It never helps the permanent forms, so it is accepted.

**How long it takes in real life**, without pauses:

| Reaching                                      | 1x    | 2x    | 5x     |
| --------------------------------------------- | ----- | ----- | ------ |
| Super Saiyan, transforming again at once      | 3 h   | 1.5 h | 35 min |
| Super Saiyan 2 after that, same way           | 5.2 h | 2.6 h | 1 h    |
| Super Saiyan, transformed a third of the time | 6 h   | 3 h   | 1.2 h  |
| Super Saiyan 2 after that, same way           | 12 h  | 6 h   | 2.4 h  |

The first two rows are the minimum: about 20 and 24 transformations, each followed by 180 seconds of exhaustion, with the kills coming in evenly. The last two are closer to normal play. All rows assume that the kills keep up, and that is the open question: at 1x, a third of the time transformed means about 20 killing blows an hour by the same character. If you make fewer, the kills decide how long it takes, not the hours.

## Constraints

- Do not copy or change Saiyan Race's files, models or textures: its author requires permission, also for changes made with generative AI.
- The world changes only in a system's serial phases (`Inputs`, `SlowWorld`, `Ready`). Key and frame callbacks run on the interface thread: they read, and queue commands.
- No `Random` and no system clock in the simulation.
- Always test on a copy of the save.

## How it works

The game has two threads that matter to you, and each of your methods runs on only one of them.

| Your code               | When                                       | Thread     | May it change the world? |
| ----------------------- | ------------------------------------------ | ---------- | ------------------------ |
| `Initialize`            | once at startup, before any world exists   | startup    | no, it only registers    |
| `Ready`                 | once per game, before the first tick       | simulation | yes                      |
| `Inputs`                | at the start of every tick (30/s at 1x)    | simulation | yes                      |
| `SlowWorld`             | at the end of every tick, despite the name | simulation | yes                      |
| `AddKeyAction` callback | on every key press                         | interface  | no: it queues a command  |
| `AddFrame` callback     | on every drawn frame                       | interface  | no: it reads and draws   |

`Inputs` and `SlowWorld` are methods of `ITickSystem`, with an empty default body. `IWorldReady` inherits from `ITickSystem`, so `SaiyanSystem` already has them: just declare them `public` with the exact signature. With a wrong signature the code still compiles, but nobody calls them.

Three types you meet everywhere:

- **`CharacterId`**: a character's identity, a small struct to pass around and keep. It holds the slot and a "generation", so it never ends up naming another character that reused the slot. Never keep the slot alone.
- **`CharacterCold`**: the character's data (`Name`, `Race`, `IsPlayer`, `Stats`, `Medical`). Read it from the slot with `world.Characters.Cold(slot)`, only on the simulation thread.
- **`World`**: the running game. You get it as a parameter: do not store it in a field, every load makes a new one.

An exception does not close the game: Meitou writes it to `log.txt` and stops calling that system, key or frame callback. If something stops working, look there.

What the code does not say by itself:

### Ids that must never change

They are in players' saves or settings: the status effect ids, the ids of the rows in `SaiyanStats`, the keys passed to `SaveFields`, the tag key `saiyan.meitou` and the action names `transform` and `transform-down`.

### Forms

- A character has at most one form on at a time. `forms[0]` is form 1, and form 0 is the base.
- `Apply` takes **game hours**: divide seconds by `World.SecondsPerGameHour` (about 109). `double.PositiveInfinity` makes a permanent effect, which Meitou saves like the others.
- Meitou removes an effect that runs out without telling anyone. `SlowWorld` notices it on the next tick by comparing with `_active`, and `Inputs` skips a character in that gap.
- `_active` is read by the interface thread: never change the array, assign a new one.
- `Medical.Dead` says whether a character is dead. `world.Characters.IsAlive(id)` only says that the slot is in use, and a corpse still uses it.
- Do not decide who glows from `CharacterSnapshot.Effects`: it is filled in only for selected or inspected characters.
- Glow strength goes from 0 to 4.
- Reaching the goal while transformed does not change the timer that is running.

### Saved numbers

- After a load, `SaveFields.Int` reads what the save held, but only values set in this session go into the next save. So `Ready` sets every key again: **add every new key to that array**.
- `SetInt` works only in the serial phases, and throws for a character that is not in the world.
- The rows of the stats window are only a copy, and nothing reads them to decide. The whole part is the level and the decimals are the bar. Meitou saves them too. It cannot hide a row for one character, so everyone has them, at 0.

### Kills

- `Died` and `HitResolved` run while other systems are halfway through their work: they may not change the world. They write down, and `SlowWorld` counts.
- Meitou names no killer for a death from wounds. The mod writes the Saiyan's lasting id and the hour on the victim with `world.CharacterTags`. A `CharacterId` does not survive a load, a lasting id does.
- Some of these deaths are counted one tick later. A save made exactly in between loses that kill.
- A recruit you dismiss changes faction at once, so killing them afterwards counts.
- Not counted: victims of your own faction, blows on a captive by an execution job, stealth knock-outs and training dummies.

### Zenkai

- Near death is Kenshi's recovery coma, `Medical.Coma`: a plain knockout does not set it. The mod looks once a second, because `IKnockoutObserver` does not say whether there was a coma.
- `ZenkaiAt` is read without `Get`, which would turn "never" into hour 0 and block the first Zenkai of a new game.
- `Gain` gives experience, not levels. Kenshi's curve shrinks it as the stat grows: with 2, a Saiyan with 25 Strength gained 1.1 levels in the scripted test, and near 100 the gain is almost nothing.
- A coma during the 24 hours of waiting gives nothing and is not kept for later.

### Hair

Meitou has no function to change hair colour. The look is built from the character's sliders: the mod changes them, has the look rebuilt and puts them back at once, so no save ever holds the golden values. Meitou also rebuilds the look by itself, for example when clothes change: a new `Appearance` object means that the hair must be coloured again.

### Sounds

16-bit PCM, 20 seconds at most. The repository and the Workshop page are public: use only sounds you made or whose licence allows it.

## Checks in game

Run `dotnet build`, then `./test.sh`. The dev console (`Insert`, or `Ctrl` and the backquote key) has `heal`. The debug menu (`F10`) has a row under Combat that damages characters.

**Forms and saves**

- [ ] End of the transformation: "Exhausted" shows, hunger runs twice as fast and `U` does nothing.
- [ ] Save and load halfway through: it resumes with the time left, then exhaustion follows.
- [ ] Death while transformed: no exhaustion.
- [ ] The aura stays on after deselecting, goes off when the transformation ends, and is absent after loading another game.
- [ ] Both sounds play, get quieter from afar and follow the effects slider. Loading a save made while transformed does not repeat the first one.

**Kills**

- [ ] Knock an enemy out and leave them to bleed to death: "Kills" goes up by one.
- [ ] Knock out three enemies: "Kills" goes up by one, and its bar by a third each time.
- [ ] `U` on both Saiyans of `test-save`: one says "0 of 10", the other "0 of 5". After one kill each, the hybrid's bar is twice as long.

**Level and permanent forms**, with temporary numbers: divide by 1 in `LevelOf`, `KillsToUnlock` at 1, and goals of 60 seconds with 6 kills and 60 seconds with 8 kills

- [ ] One kill, then `U`: the form lasts 150 seconds. `U` again: "level 1 of 5".
- [ ] `Shift+U`: the line shows the minutes and the kills.
- [ ] 60 seconds in the form but fewer than 6 kills: still not permanent.
- [ ] From level 5 the second form opens, and its time is counted apart from the first.
- [ ] With both requirements Super Saiyan has no timer. It survives a save and a load, and `Shift+U` ends it with "Exhausted".
- [ ] From permanent Super Saiyan, let the second form run out: base and "Exhausted".
- [ ] From permanent Super Saiyan, `U`, then `Shift+U` near the end: Super Saiyan has a short timer, and `U` does not give a full second form.
- [ ] In the stats window the two forms go from 0 to 1 to 2 at the same moments.
- [ ] Save and load halfway to a goal: minutes and kills stay.
- [ ] Put the numbers back.
- [ ] Play a while with a permanent form and watch the food: if hunger is not a real price, raise the hunger multipliers in `SaiyanMod.cs`.

**Zenkai**

- [ ] Damage a Saiyan until the coma, then `heal`: the line shows and the three stats go up. Again at once: nothing.
- [ ] A plain knockout: nothing. Mu, the Greenlander, after a coma: nothing.
- [ ] Save during the coma, load, heal: the reward arrives.

**Golden hair**

- [ ] The hair turns gold and back, with no flicker or visible stall.
- [ ] The beard follows the hair's colour: decide whether you like it.
- [ ] Take a helmet off and put it on while transformed: still gold.
- [ ] **Save while transformed, disable SaiyanMeitou, load:** the hair must have the original colour. If it is golden, remove the golden hair and write here what went wrong.
- [ ] Load the same save with the mod: golden, then normal at the end.

**Determinism**

- [ ] `meitou-tools` loads a save three times and compares the world tick by tick. Use a save made halfway through a transformation, better with at least 64 characters in the world: below that number threading mistakes do not show.

```bash
KENSHI_PATH=$(cat kenshi-path.txt) \
  ~/.local/share/Meitou/versions/0.57.0/meitou-tools mod-check \
  ~/.local/share/Meitou-saiyan-test/save/<save> \
  --mod "$(cat kenshi-path.txt)/mods/SaiyanMeitou"
```

Expected: `PASS`. Keep `--mod`: without it the tool checks the mods enabled in your normal list, and if SaiyanMeitou is not there the `PASS` says nothing about it. The line `running the code of SaiyanMeitou` confirms that it was loaded.

## Stage 13: Super Saiyan 3

**Result:** a third `U` reaches Super Saiyan 3, the strongest form and the hungriest.

| Value                  | Super Saiyan 3                     |
| ---------------------- | ---------------------------------- |
| Strength, martial arts | +100%                              |
| Run speed              | +25%                               |
| Hunger                 | x4                                 |
| Unlocked by            | level 15                           |
| Lasts                  | 90 s, +60 s for each level past 15 |
| Lasts at most          | 600 s (level 24)                   |
| Permanent with         | 600 kills **and** 6 h in the form  |

These are proposals. The bonus doubles at each form (25, 50, 100). Super Saiyan 2 reaches its longest duration at level 14, so level 15 opens the next form just after. The requirements continue the series 120, 300, 600 kills and 2, 4, 6 hours.

**Approaches considered:** a third entry in the lists the code already has (chosen), or a separate mode with its own key and rules, which would repeat `ChangeForm`, the timers and the saves. Super Saiyan 3's long hair is left out: Meitou can recolour the hair by the sliders the mod already uses, but changing the hairstyle has not been tried.

**A third form opens a hole in the timers.** With Super Saiyan 2 already permanent and Super Saiyan 3 about to end, `Shift+U` twice and `U` twice would give a full Super Saiyan 3 without exhaustion: the step up from a timed Super Saiyan gives a permanent Super Saiyan 2, which forgets the time left. Step 13.3 closes it.

### 13.1 Add the form

- [ ] In `SaiyanMod.cs`, add the third entry of `forms`. The keys, the aura, the sounds and the hair already work for any number of forms.

```csharp
Form("saiyan.meitou.super3", "Super Saiyan 3", bonus: 1f, hunger: 4f),
```

### 13.2 Put the level in the goals

- [ ] In `SaiyanSystem.cs`, delete `LevelForSecondForm` and give each goal its level.

```csharp
// the level that opens each form (the first one opens by kills), and what it needs to become permanent
static readonly (string Name, int Level, string TimeKey, int Seconds, int Kills)[] Goals =
[
    ("Super Saiyan", 0, "saiyan seconds 1", 2 * 3600, 120),
    ("Super Saiyan 2", 5, "saiyan seconds 2", 4 * 3600, 300),
    ("Super Saiyan 3", 15, "saiyan seconds 3", 6 * 3600, 600),
];
```

- [ ] In `Ready`, take every time key, or the time in the third form is lost at the second save.

```csharp
foreach (string key in (string[])[Mastery, Kills, Knockouts, Coma, ZenkaiAt, .. Goals.Select(g => g.TimeKey)])
```

- [ ] In `MayRise`, the second reason becomes:

```csharp
level < Goals[next - 1].Level ? $"I can't go further yet: level {level} of {Goals[next - 1].Level}." : null;
```

- [ ] `SecondsOf` becomes one line:

```csharp
return Math.Min(600, 90 + 60 * Math.Max(0, LevelOf(world, id) - Goals[form - 1].Level));
```

### 13.3 Keep a timed form timed until base

- [ ] In `ChangeForm`:

```csharp
// a timed form stays timed until base, or going down and up again would refill the form above
bool forever = Mastered(world, id, next) && !timed;
```

- [ ] A permanent form now has to make the ones below it permanent too. Otherwise someone with the requirements of Super Saiyan 2 but not the 2 hours of Super Saiyan would always arrive there with a timer running.

```csharp
// a permanent form makes the ones below it permanent too
static bool Mastered(World world, CharacterId id, int form) =>
    Goals.Skip(form - 1).Any(g => Get(world, id, g.TimeKey) >= g.Seconds && KillsOf(world, id) >= g.Kills);
```

- [ ] At the start of `TowardPermanent`, so that the row agrees:

```csharp
if (Mastered(world, id, form)) return 1;
```

### 13.4 Show it in the stats window

- [ ] In `SaiyanStats.cs`, replace `SuperSaiyan` and `SuperSaiyan2` with an array. The two old ids stay the same.

```csharp
public static readonly ModSkill[] Forms =
[
    Row("ssj", "Super Saiyan", Stages, "1: 10 kills, 5 for a hybrid", "2: 120 kills and 2 hours in this form"),
    Row("ssj2", "Super Saiyan 2", Stages, "1: level 5", "2: 300 kills and 4 hours in this form"),
    Row("ssj3", "Super Saiyan 3", Stages, "1: level 15", "2: 600 kills and 6 hours in this form"),
];

public static readonly ModSkill[] All = [Kills, Level, .. Forms];
```

- [ ] In `ShowStats`, `SaiyanStats.SuperSaiyan` becomes `SaiyanStats.Forms[0]`, and the line of the second form becomes a loop.

```csharp
for (int form = 2; form <= Goals.Length; form++)
{
    int needed = Goals[form - 1].Level;
    SaiyanStats.Forms[form - 1].Set(stats, level < needed ? (float)level / needed : 1 + TowardPermanent(world, id, form));
}
```

### 13.5 Check

- [ ] In game, with temporary levels and goals:
  - `U` three times: the three forms in order, and a fourth time does nothing;
  - below its level: "I can't go further yet: level 5 of 15.";
  - `Shift+U` from the third form: the second one, with half of the time left;
  - Super Saiyan 2 permanent, the third form near its end, `Shift+U` twice and `U` twice: the third form has only a few seconds, not a full timer;
  - save and load twice in the third form: same form, same time left, and the time spent in it stays;
  - the glow is stronger than in the second form, and not too bright at night.
- [ ] Commit.

## Stage 14: show the Zenkai gains

**Result:** the stats window has three more rows under "Saiyan": the levels of strength, toughness and martial arts that this character has gained from Zenkai. For example 3 with a third of the bar is 3.3 levels.

**Why a new number is needed:** a Zenkai gives experience that melts into the skill, and today nothing records it. So the count starts from this version: earlier Zenkai cannot be recovered.

**Approaches considered:** rows in the stats window (chosen: they are always in view and the mod already has the group), a line said by the character on a key press (one more key, and the text goes away), or a single row with the number of Zenkai (shorter, but it does not say how much they gave, because the gain shrinks as the skill grows).

### 14.1 Add the rows

- [ ] In `SaiyanStats.cs`, with `using Meitou.Data.Gameplay.Bodies;`:

```csharp
const string FromZenkai = "Levels gained from Zenkai since version 0.3.0. They are already part of the skill.";

// these rows are the only record of the gains: Meitou saves them with the character
public static readonly (StatsEnumerated Stat, ModSkill Row)[] Zenkai =
[
    (StatsEnumerated.Strength, Row("zenkai.strength", "Zenkai: strength", FromZenkai)),
    (StatsEnumerated.Toughness, Row("zenkai.toughness", "Zenkai: toughness", FromZenkai)),
    (StatsEnumerated.MartialArts, Row("zenkai.martial", "Zenkai: martial arts", FromZenkai)),
];

public static readonly ModSkill[] All = [Kills, Level, .. Forms, .. Zenkai.Select(z => z.Row)];
```

### 14.2 Measure each gain

- [ ] In `CheckZenkai`, replace the three `Gain` lines.

```csharp
foreach (var (stat, row) in SaiyanStats.Zenkai)
{
    float before = stats.Stored(stat);
    stats.Gain(stat, race.ZenkaiXp);
    row.Set(stats, row.Level(stats) + stats.Stored(stat) - before);
}
```

- **`Stored`**, by its name, is the skill without the bonuses of effects, so a Zenkai while transformed would not be counted too high. It compiles, but the reference assemblies cannot show what it does: the first check below settles it.
- **Unlike the other rows, these are the record and not a copy.** They need no key in `Ready`. If the save check fails, keep the gains in `SaveFields` like the other numbers.

### 14.3 Check

- [ ] In game:
  - damage a Saiyan until the coma, then `heal`: each row goes up by as much as its skill did;
  - the same while transformed: still the same amount as the skill without the bonus;
  - a second Zenkai, 24 game hours later, adds to the first;
  - save and load twice: the rows stay;
  - Mu stays at 0.
- [ ] Commit.

## Release 0.3.0

- [ ] Finish the checks in game, determinism included.
- [ ] Update the README: the third form, the Zenkai rows, and the rule that a timed form stays timed until base.
- [ ] Raise `version` in `mod/meitou.json` and follow "Release an update" in the README.

## Out of scope

Super Saiyan 3's long hair, particles, the Great Ape and the tail as a weak point. For the last two Meitou offers no full moon a mod can read, no ready-made way to change a character's body, and Saiyan Race's tail is not a separate body part.
