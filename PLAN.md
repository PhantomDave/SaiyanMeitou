# Saiyan transformation for Meitou: plan

**Goal:** a key transforms the selected Saiyans for 90 seconds, with bonuses and a golden aura, then leaves them exhausted for 180. Stages 0-4 are version 0.1.0. Stages 5-12 are version 0.2.0: a second form, a key to step down, unlocking by kills, a level that makes transformations last longer, permanent forms earned with kills and time, Zenkai, different values for pure and hybrid Saiyans, sounds and golden hair.

**Architecture:** a separate mod, a C# DLL plus a `.mod` with no records. The key queues a command, a simulation system validates it and applies a status effect, and the interface draws the aura from the list of active characters. Meitou's status effects handle duration and bonuses, and are already part of its saves.

**Base:** .NET 11, `Meitou.References` 0.57.0. Documentation: [modding.md](https://github.com/VlcekM/MeitouClient/blob/master/docs/modding.md), [status effects](https://github.com/VlcekM/MeitouClient/blob/master/docs/modding-status-effects.md).

## Assumptions

- The first feature is the transformation, with a single form.
- It works for both races, pure and hybrid, and only for your own characters.
- Default key `U`: Meitou 0.57.0 does not use it. It can be changed in the game's controls.
- Single player. Multiplayer would also need `RegisterCommand` (`apiVersion` 9).

| Value                             | Initial                             |
| --------------------------------- | ----------------------------------- |
| Strength, martial arts, run speed | +25%                                |
| Duration                          | 90 s of play at 1x speed            |
| Exhaustion                        | 180 s, hunger x2, no transformation |
| Aura                              | rgb (1, 0.8, 0.2), strength 0.5     |

### The next version

Decided:

- `U` goes up one form: base, Super Saiyan, Super Saiyan 2. `Shift+U` goes down one form at a time.
- Kills and completed transformations raise a level. The level makes a form last longer, up to 10 minutes.
- Three knock-outs count as one kill, for unlocking, for the level and for permanent forms.
- A form becomes permanent only with **both** enough kills and enough time spent in that form: 120 kills and 2 hours for Super Saiyan, 300 kills and 4 hours for Super Saiyan 2.
- "Exhausted" and a form are never on together. Stepping down from Super Saiyan 2 to Super Saiyan costs half of the time left. Exhaustion comes only on returning to base, by key or because the time ran out.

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

- **No free refill.** Going up keeps the share of time left and stepping down halves it, so alternating `U` and `Shift+U` only loses time. Returning to base blocks going up for 180 seconds. A permanent Super Saiyan reached by stepping down is timed, see stage 8.5.
- **No way around the requirements.** The level stops at 10 minutes, so it never makes a form permanent in practice.
- **Permanent is not free.** The form's hunger multiplies the race's own 1.75.
- **Standing still while transformed does count as time.** Goku and Gohan mastered Super Saiyan by living in it, and the kills cannot be had by waiting. If it turns out too easy, count a second only when `world.Characters.Cold(slot)?.InCombat` is true: it is one more condition in stage 8.4.
- **Stepping down does not count** as a completed transformation: only a form that runs out does. Otherwise pressing two keys would raise the level. From level 5 a player can still shorten a form by alternating the keys and let it run out, which gives a point sooner. It never helps the permanent forms, so it is accepted.

**How long it takes in real life**, without pauses:

| Reaching                                      | 1x    | 2x    | 5x     |
| --------------------------------------------- | ----- | ----- | ------ |
| Super Saiyan, transforming again at once      | 3 h   | 1.5 h | 35 min |
| Super Saiyan 2 after that, same way           | 5.2 h | 2.6 h | 1 h    |
| Super Saiyan, transformed a third of the time | 6 h   | 3 h   | 1.2 h  |
| Super Saiyan 2 after that, same way           | 12 h  | 6 h   | 2.4 h  |

The first two rows are the minimum: about 20 and 24 transformations, each followed by 180 seconds of exhaustion, with the kills coming in evenly. The last two are closer to normal play. All rows assume that the kills keep up, and that is the open question: at 1x, a third of the time transformed means about 20 killing blows an hour by the same character. If you make fewer, the kills decide how long it takes, not the hours.

**Saves of version 0.1.0** keep working. The first effect keeps its id, so a Saiyan saved while transformed stays transformed for the time left. Kills, hours and level start from zero, so that Saiyan must then earn the 10 or 5 kills.

## Constraints

- Do not copy or change Saiyan Race's files, models or textures: its author requires permission, also for changes made with generative AI.
- The world changes only in a system's serial phases (`Inputs`, `SlowWorld`, `Ready`). Key and frame callbacks run on the interface thread: they read, and queue commands.
- No `Random` and no system clock in the simulation.
- Always test on a copy of the save.

## Files

| File                  | Content                                                            |
| --------------------- | ------------------------------------------------------------------ |
| `SaiyanMod.cs`        | `IMod`: registers effects, system, key and aura                    |
| `TransformCommand.cs` | the command the key queues (stage 2)                               |
| `SaiyanSystem.cs`     | recognises Saiyans, validates, transforms, exhausts (stages 1-3)   |
| `SaiyanStats.cs`      | the "Saiyan" rows of the stats window (stages 7 and 8)             |
| `mod/`                | `meitou.json` and the `.mod` with no records                       |
| `SaiyanRace.cs`       | the values that differ between pure and hybrid (stage 10)          |
| `mod/*.wav`           | the two sounds (stage 11)                                          |
| `test.sh`             | starts Meitou on `test-save` with only the mods of `test-mods.cfg` |

---

## Stage 0: the mod loads

- [x] Update Meitou to 0.57.0, or set `MeitouVersion` to the version you have.
- [x] `git init`, then `dotnet build`. Expected: `dist/SaiyanMeitou/` with the DLL, `.mod` and `meitou.json`.
- [x] Copy `dist/SaiyanMeitou` into Kenshi's `mods` folder, or write the Kenshi folder in `kenshi-path.txt` to have the build do it.
- [x] Enable it in the launcher below Saiyan Race and start the game. In `log.txt`, next to Meitou's executable, expect `saiyan.meitou: loaded from SaiyanMeitou` and `saiyan.meitou: Initialized`.
- [x] Commit.

## Stage 1: recognise a Saiyan

**Produces:** `sealed class SaiyanSystem(HashSet<string> raceIds, Action<string> log) : IWorldReady`

- [x] In `Initialize`, collect the ids: `c.Data.OfType(FcsRecordType.Race)`, keeping those whose `BaseName` contains `Saiyan`. Use `BaseName`, not `Name`, which is translated. Log `StringId`, `BaseName` and `DefinedBy`; if there are none, `c.LogError`.
- [x] Register the system: `c.AddSystem("saiyan", _ => new SaiyanSystem(ids, c.Log), SystemAnchor.End)`.
- [x] In `Ready(World world, bool fromSave)`, walk `0..world.Characters.HighWater`. `world.Characters.Cold(slot)` gives a `CharacterCold?`; you need `IsPlayer`, `Race?.StringId` and `Name`. Log the Saiyans of the squad.
- [x] Check with a save that holds a Saiyan and a non-Saiyan: only the first shows in the log. Check that the records found are just the two races; if there are others, switch to the exact ids you just read.
- [x] Commit.

## How Meitou calls you (stages 2-4)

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

## Stage 2: key and bonuses

**Result:** press `U` and the selected Saiyans get "Super Saiyan" for 90 seconds.

**Path:** key (interface) → queued command → `Inputs` (simulation) → effect on the character.

### 2.1 Register the two effects

- [x] In `Initialize`, create `super` and `tired` and pass them to `SaiyanSystem`'s constructor.

A `StatusEffect` is a state with a name, a colour and a list of changes. `AddStatusEffect` makes the game know it and returns it: keep that object, it is the one you apply. No character changes until you call `Apply`.

```csharp
using Meitou.Data.Gameplay.Bodies; // StatsEnumerated
using Meitou.Simulation.Bodies;    // StatusEffect, StatusEffectTerm, ModifierTarget, ModifierOp, BodyNumber

var super = c.AddStatusEffect(new StatusEffect("saiyan.meitou.super", "Super Saiyan")
{
    Tone = StatusEffectTone.Good,
    Terms =
    [
        new StatusEffectTerm(ModifierTarget.Of(StatsEnumerated.Strength), ModifierOp.Scale, 0.25f),
        new StatusEffectTerm(ModifierTarget.Of(StatsEnumerated.MartialArts), ModifierOp.Scale, 0.25f),
        new StatusEffectTerm(ModifierTarget.Of(BodyNumber.RunSpeed), ModifierOp.Scale, 0.25f),
    ],
});

var tired = c.AddStatusEffect(new StatusEffect("saiyan.meitou.tired", "Exhausted")
{
    Tone = StatusEffectTone.Bad,
    Terms = [new StatusEffectTerm(ModifierTarget.Of(BodyNumber.HungerRate), ModifierOp.Multiply, 2f)],
});
```

- **Id** (first argument): it goes into saves, so never change it. **Name** (second): what you read in game.
- **`Tone`**: only the colour of the name.
- **`Terms`**: each entry says what changes, how and by how much. `StatsEnumerated` holds the skills, `BodyNumber` the body's other numbers.
- **`Scale` 0.25** adds 25%. **`Multiply` 2** doubles.

In this stage `tired` is only checked. You apply it in stage 3.

### 2.2 Define the command

- [x] Create `TransformCommand`, the message the key sends to the simulation.

`SimCommand` is the base class of messages to the simulation. It is needed because the key runs on the interface thread and cannot touch the world: it describes what you want, and the simulation does it at the right time. The record holds only data, no logic.

```csharp
using Meitou.Simulation; // SimCommand, CharacterId

sealed record TransformCommand(CharacterId Who) : SimCommand;
```

`SimCommand` already has a `required long Tick` property, the tick to run the command at: the compiler makes you set it when you create one.

### 2.3 Hook up the key

- [x] In `Initialize`, register the action and queue one command per selected character.

`AddKeyAction` adds a row to the game's controls page, where the key can be changed. It takes the internal name (the key its bindings are saved under), the visible label, the function to run and the default key. The function runs once per press, only when the game view has the keyboard: not while you type in a text field.

```csharp
using Meitou.Game.Host.Input; // Key, Binding, ModKeyContext

c.AddKeyAction("transform", "Saiyan Transformation", k =>
{
    foreach (var id in k.Selected)
        k.Enqueue(new TransformCommand(id) { Tick = k.Tick });
}, Binding.Of(Key.U));
```

`k` is a `ModKeyContext`: `k.Selected` holds the selected `CharacterId`s, `k.Tick` is the current tick, `k.Enqueue` queues the command. Do not filter here: the simulation does the checks, as it sees the real state.

While the game is paused the command stays queued and runs when you resume.

### 2.4 Receive the command

- [x] In `SaiyanSystem`, add `Inputs` and take only your own commands.

Meitou calls `Inputs` on every tick and gives every system all the commands of that tick, the game's own included. The list is often empty.

```csharp
using Meitou.Simulation; // World, SimCommand

public void Inputs(World world, IReadOnlyList<SimCommand> commands)
{
    foreach (var command in commands.OfType<TransformCommand>())
    {
        // checks (2.5), then apply (2.6)
    }
}
```

### 2.5 Check the character

- [x] Drop the command if the character no longer exists, is not yours, is not a Saiyan, is dead, or already has `super` or `tired`.

`TryResolveNext` turns a `CharacterId` into its slot and says `false` if that character is no longer in the world. From the slot you reach the data.

```csharp
if (!world.Characters.TryResolveNext(command.Who, out int slot)) continue;
if (world.Characters.Cold(slot) is not { IsPlayer: true, Race: { } race, Medical.Dead: false }) continue;

if (!raceIds.Contains(race.StringId)) continue;
if (super.On(world, command.Who) is not null || tired.On(world, command.Who) is not null) continue;
```

- **Use `continue`, not `return`:** the other characters of the selection still have to be checked.
- **`effect.On(world, id)`** returns the effect on that character, with `TicksLeft`, or `null` if it does not have it.
- **To know whether it is dead use `Medical.Dead`.** `world.Characters.IsAlive(id)` is misleading: it only says the slot is in use, and a corpse still uses it.
- An unconscious character passes these checks. If you do not want it to transform, use `Medical.Incapacitated: false`, which covers both unconscious and dead.

### 2.6 Apply the effect

- [x] Apply `super` for 90 seconds.

`Apply` puts the effect on the character and starts the timer. When time runs out, Meitou removes the effect and its bonuses by itself.

```csharp
super.Apply(world, command.Who, 90 / World.SecondsPerGameHour);
```

The duration is in **game hours**, not seconds. `World.SecondsPerGameHour` (about 109) is how many seconds a game hour lasts at 1x speed, so the division converts 90 seconds. At 2x or 5x they pass faster, like everything else.

`Apply` returns `false` if the character is not in the world.

### 2.7 Check

- [x] In game, with `dotnet build` and then `./test.sh`:
  - `U` on a Saiyan: the state line shows "Super Saiyan" and the stats go up;
  - `U` on Mu, or on all three together: only the Saiyans change;
  - `U` pressed twice: the timer does not restart;
  - when it runs out: values as before.
- [x] Commit.

## Stage 3: exhaustion and saves

**Result:** when the transformation ends, "Exhausted" follows for 180 seconds, and everything still works after a save and load.

**Problem to solve:** Meitou removes `super` when it runs out but does not tell you. You have to remember who was transformed and notice that they no longer are.

### 3.1 Remember who is transformed

- [x] In `SaiyanSystem`, keep the list of transformed characters and expose it as `Active`. Add the id when `Apply` returns `true`.

```csharp
using Meitou.Simulation; // CharacterId

volatile CharacterId[] _active = [];
public IReadOnlyList<CharacterId> Active => _active;
```

In stage 4 the aura reads `Active` from the interface thread while the simulation changes it. So never change the array: make a new one and assign it in one go, for example `_active = [.. _active, id];`. A reader sees the old list or the new one, never half of one, and no locks are needed.

### 3.2 Notice the end

- [x] Add `SlowWorld` and, for each id in `_active`, decide whether it stays, is exhausted or is dead.

`SlowWorld` is the last phase of the tick your system runs in. Effect timers count down right after it, so you see the end on the next tick, 1/30 of a second later.

```csharp
using Meitou.Simulation; // World

public void SlowWorld(World world)
{
    if (_active.Length == 0) return; // runs 30 times a second: leave at once when there is nothing to do
    // for each id: the three cases below, then assign the new array
}
```

| Case                                 | What to do                                               |
| ------------------------------------ | -------------------------------------------------------- |
| dead (`Medical.Dead`)                | `super.Remove(world, id)` and leave the list, no `tired` |
| alive, `super.On(world, id)` is null | apply `tired` and leave the list                         |
| alive, still has `super`             | stays                                                    |

Check for death first. `Remove` takes off the effect and its bonuses at once, and returns `false` if the character did not have it.

```csharp
tired.Apply(world, id, 180 / World.SecondsPerGameHour);
super.Remove(world, id);
```

If the character has left the world, `On` gives `null` and `Apply` gives `false` without errors: just drop it from the list.

### 3.3 Rebuild the list after a load

- [x] In `Ready`, fill `_active` with those who already have `super`.

Meitou saves effects with their remaining time and puts them back on the characters before it calls `Ready`. Your array is not saved: without this step nobody would get exhausted after a load. It is the same loop over the slots as in stage 1.

```csharp
if (world.Characters.Cold(slot)?.Stats is { } stats && super.On(stats) is not null)
{
    CharacterId id = world.Characters.IdOf(slot);
}
```

- **`On(stats)`** is the version of `On` to use when you already have the character's data.
- **`IdOf(slot)`** is the opposite of `TryResolveNext`: from the slot to the `CharacterId`.

Do not filter by race here: only having the effect matters.

### 3.4 Check

- [ ] In game:
  - end of the transformation: "Exhausted" shows, hunger runs twice as fast and `U` does nothing;
  - save and load halfway through: it resumes with the time left, then exhaustion follows;
  - death while transformed: no exhaustion.
- [ ] Check determinism. `meitou-tools`, next to Meitou's executable, loads a save three times and compares the world tick by tick: it finds `Random`, the system clock and threading mistakes. Use a save made halfway through a transformation, better with at least 64 characters in the world: below that number threading mistakes do not show.

```bash
KENSHI_PATH=$(cat kenshi-path.txt) \
  ~/.local/share/Meitou/versions/0.57.0/meitou-tools mod-check \
  ~/.local/share/Meitou-saiyan-test/save/<save> \
  --mod "$(cat kenshi-path.txt)/mods/SaiyanMeitou"
```

Expected: `PASS`. Keep `--mod`: without it the tool checks the mods enabled in your normal list, and if SaiyanMeitou is not there the `PASS` says nothing about it. The line `running the code of SaiyanMeitou` confirms that it was loaded.

- [x] Commit.

## Stage 4: aura

**Result:** transformed characters glow gold.

The aura is display only: it lives on the interface thread, reads `Active` and never touches the simulation.

### 4.1 Reach the system from the display side

- [x] In `SaiyanMod`, keep a reference to the last `SaiyanSystem` created.

The function you pass to `AddSystem` is a factory: Meitou calls it for every new or loaded game, and each time a different `SaiyanSystem` is born. So the field must always point to the last one. It is `volatile` because the creation can happen on another thread.

```csharp
using Meitou.Simulation; // SystemAnchor

// field of SaiyanMod
volatile SaiyanSystem? _system;

// in Initialize, in place of the current registration
c.AddSystem("saiyan", _ => _system = new SaiyanSystem(ids, super, tired, c.Log), SystemAnchor.End);
```

`"saiyan"` is the system's name within the mod. `SystemAnchor.End` puts it after the game's systems in every phase.

### 4.2 Turn on the aura

- [x] In `Initialize`, register a per-frame function that renews the glow of every id in `Active`.

`AddFrame` calls your function on every frame, so it must be light. `Glow` makes a target give off light for a while.

```csharp
using System.Numerics;  // Vector3
using Meitou.Modding;   // GlowTarget

c.AddFrame(_ =>
{
    foreach (var id in _system?.Active ?? [])
        c.Glow(GlowTarget.Character(id), new Vector3(1f, 0.8f, 0.2f), seconds: 1f, strength: 0.5f);
});
```

- **`GlowTarget.Character(id)`**: the whole character, clothes and weapons included.
- **`Vector3`**: the rgb colour, gold here.
- **`seconds`**: how long it lasts if you do not renew it, up to 30. Calling it again before it ends extends it without flicker, so when the id leaves `Active` the aura goes out by itself within a second.
- **`strength`**: the intensity, from 0 to 4. This is the value to tune by eye.

Do not decide who glows from `CharacterSnapshot.Effects`: it is filled in only for selected or inspected characters, and the aura would vanish on deselecting.

### 4.3 Check

- [ ] In game: aura still on after deselecting, off when the transformation ends, absent after loading another game.
- [x] Commit.

## Before stages 5-12

The snippets of these stages come from a prototype compiled against `Meitou.References` 0.57.0 and run without graphics on `test-save` with a scripted test. Every rule of the table above gave the expected result, and `mod-check` passed over 15,900 ticks. What a script cannot show is in each stage's check: keys, sounds, the look on screen and a save made in game.

Do the stages in order. Release only after stage 8: before that the numbers do not fit together yet.

Two things make testing faster:

- **Dev console** (`Insert`, or `Ctrl` and the backquote key): `heal` heals the selected character.
- **Debug menu** (`F10`): Combat has a row that damages characters.

## Stage 5: count the transformations

**Result:** each Saiyan remembers how many transformations they completed, also after a save. Stage 8 turns the count into a level.

### 5.1 Keep a number on a character

- [x] In `SaiyanSystem`, add the key and the two helpers.

`world.SaveFields` keeps small values on a character under a key you choose. Meitou writes them into the character's record in the save and includes them in the determinism check, so you need no file format of your own. The keys go into saves: never change them.

```csharp
using Meitou.Simulation;        // World, CharacterId
using Meitou.Simulation.Saving; // CharacterSaveRecord

const string Mastery = "saiyan transformations";

static int Get(World world, CharacterId id, string key) =>
    world.SaveFields.Int(id, CharacterSaveRecord.Stats, key) ?? 0;

static void Set(World world, CharacterId id, string key, int value) =>
    world.SaveFields.SetInt(id, CharacterSaveRecord.Stats, key, value);
```

- **`CharacterSaveRecord.Stats`** says which record of the save holds the value: the one with the character's skills.
- **`Int`** returns `null` when the character has no such value. There are also `Float`, `Bool` and `String`.
- **`SetInt`** works only in the serial phases (`Ready`, `Inputs`, `SlowWorld`). It throws for a character that is not in the world.

### 5.2 Carry the numbers over after a load

- [x] In `Ready`, for each Saiyan of the squad, read every key and set it again.

After a load, `Int` reads what the save held, but only values set in this session go into the next save. Without this step a number you did not touch would be lost at the second save.

```csharp
CharacterId id = world.Characters.IdOf(i);
foreach (var key in new[] { Mastery })
    if (world.SaveFields.Int(id, CharacterSaveRecord.Stats, key) is { } value)
        Set(world, id, key, value);
```

Put it in the branch that already logs the squad's Saiyans. The next stages only add their keys to the array.

### 5.3 Count

- [x] In `SlowWorld`, in the case where `super` has run out, add one. The exhaustion goes back to a fixed 180 seconds: the shorter one of the earlier plan is replaced by the longer transformations of stage 8.

```csharp
Set(world, id, Mastery, Get(world, id, Mastery) + 1);
tired.Apply(world, id, 180 / World.SecondsPerGameHour);
```

Dying while transformed does not count, because that case comes first and leaves the list.

### 5.4 Check

- [x] In game, with a temporary `log` of the count next to the `Set`: complete two transformations with a save and a load in between, and save and load once more before a third. The log says 1, 2, 3.
- [x] Commit.

## Stage 6: Super Saiyan 2 and the key to step down

**Result:** `U` goes up one form, `Shift+U` goes down one. Both forms still last 90 seconds, and there is no unlock yet.

### 6.1 Two effects in a list

- [x] In `Initialize`, build the two forms with a local function and pass the array to `SaiyanSystem` in place of `super`.

The place in the array is the form: `forms[0]` is form 1. Form 0 is the base, with no effect. Keep the first id as it is, because it is in your players' saves.

```csharp
StatusEffect Form(string id, string name, float bonus, float hunger) => c.AddStatusEffect(new StatusEffect(id, name)
{
    Tone = StatusEffectTone.Good,
    Terms =
    [
        new StatusEffectTerm(ModifierTarget.Of(StatsEnumerated.Strength), ModifierOp.Scale, bonus),
        new StatusEffectTerm(ModifierTarget.Of(StatsEnumerated.MartialArts), ModifierOp.Scale, bonus),
        new StatusEffectTerm(ModifierTarget.Of(BodyNumber.RunSpeed), ModifierOp.Scale, 0.25f),
        new StatusEffectTerm(ModifierTarget.Of(BodyNumber.HungerRate), ModifierOp.Multiply, hunger),
    ],
});

StatusEffect[] forms =
[
    Form("saiyan.meitou.super", "Super Saiyan", bonus: 0.25f, hunger: 1.5f),
    Form("saiyan.meitou.super2", "Super Saiyan 2", bonus: 0.5f, hunger: 2.5f),
];
```

A character has at most one of the two at a time. In `SaiyanSystem` the parameter becomes `IReadOnlyList<StatusEffect> forms`.

### 6.2 Two keys, one command

- [x] Give the command a direction.

```csharp
sealed record TransformCommand(CharacterId Who, int Step) : SimCommand; // +1 up, -1 down
```

- [x] Register the two actions.

```csharp
void AddStep(string name, string label, int step, Binding key) => c.AddKeyAction(name, label, k =>
{
    foreach (var id in k.Selected)
        k.Enqueue(new TransformCommand(id, step) { Tick = k.Tick });
}, key);

AddStep("transform", "Saiyan Transformation: up", +1, Binding.Of(Key.U));
AddStep("transform-down", "Saiyan Transformation: down", -1, Binding.Of(Key.U).With(KeyModifiers.Shift));
```

- **`With(KeyModifiers.Shift)`** makes a key combination. Meitou checks combinations first, and while that `U` is held down no plain `U` action fires. So `Shift+U` never also goes up.
- **Keep the name `"transform"`:** a player's own choice of key is saved under it.

### 6.3 Remember the form too

- [x] Change `_active` to hold the form with the id. You need it to know which effect ran out, and the aura can use it.

```csharp
volatile (CharacterId Id, int Form)[] _active = [];
public IReadOnlyList<(CharacterId Id, int Form)> Active => _active;

int FormOn(CharacterStats stats)
{
    for (int form = forms.Count; form > 0; form--)
        if (forms[form - 1].On(stats) is not null) return form;
    return 0;
}
```

- [x] In `Ready`, `super.On(stats) is not null` becomes `FormOn(stats) is > 0 and var form`, and you add `(id, form)`.
- [x] In `SlowWorld`, the loop becomes `foreach (var (id, form) in _active)`, and `super` becomes `forms[form - 1]`. The three cases stay the same.
- [x] In `AddFrame`, loop over `var (id, form)` and multiply the strength by `form`, so the second form glows more. At night the same glow looks much brighter, so it also follows the daylight:

```csharp
c.AddFrame(frame =>
{
    float day = (float)frame.Snapshot.Clock.ToGameClock().DaylightFactor; // 0 at night, 1 by day
    float strength = float.Lerp(0.125f, 0.5f, day);

    foreach (var (id, form) in _system?.Active ?? [])
        c.Glow(GlowTarget.Character(id), new Vector3(1f, 0.8f, 0.2f), seconds: 1f, strength * form);
});
```

### 6.4 Change form

- [x] In `Inputs`, replace the last check and the `Apply` with this. Read `Stats: { } stats` in the pattern that already reads `Race`.

```csharp
int form = FormOn(stats), next = form + command.Step;
if (next < 0 || next > forms.Count) continue;                              // already at the bottom or at the top
if (command.Step > 0 && tired.On(world, command.Who) is not null) continue; // exhausted: only down

ChangeForm(world, command.Who, form, next);
```

- [x] Before those checks, skip a form that has just run out. The effect ends after `SlowWorld`, so `Inputs` of the next tick comes before the exhaustion: without this line, `U` in that tick gave a full new form.

```csharp
if (form == 0 && _active.Any(a => a.Id == command.Who)) continue;
```

- [x] Add `ChangeForm`, the only place where a form starts or is left by key.

```csharp
static double SecondsOf(World world, CharacterId id, int form) => 90; // stage 8 makes it grow

void ChangeForm(World world, CharacterId id, int form, int next)
{
    double left = 1; // share of its time the old form still had
    if (form > 0)
    {
        var old = forms[form - 1].On(world, id)!.Value;
        double total = SecondsOf(world, id, form);
        if (!old.Forever && double.IsFinite(total))
            left = Math.Min(1, old.TicksLeft * world.TickSeconds / total);
        if (next < form) left /= 2; // stepping down costs half of the time left
        forms[form - 1].Remove(world, id);
    }

    _active = [.. _active.Where(a => a.Id != id)];
    if (next > 0)
    {
        forms[next - 1].Apply(world, id, SecondsOf(world, id, next) * left / World.SecondsPerGameHour);
        _active = [.. _active, (id, next)];
    }
    if (next == 0) tired.Apply(world, id, 180 / World.SecondsPerGameHour);
}
```

- **`On(...)`** returns the running effect: `TicksLeft` is its time left in ticks, and `Forever` says it has no end.
- **`world.TickSeconds`** is how long a tick lasts, so the product is in seconds.
- **No minimum for `left`:** a running effect has at least one tick left, so the duration is never 0. A minimum of 1% would let you hold a form forever by alternating the keys.
- **`Forever` and `IsFinite`** are for the permanent forms of stage 8. Without them the division by an infinite total would give 0.
- **`next == 0`:** only the return to base exhausts, so a bonus and "Exhausted" are never on together.

### 6.5 Check

- [x] Without graphics, on `test-save`, with the commands sent directly:
  - up twice: "Super Saiyan", then "Super Saiyan 2"; a third time does nothing;
  - up after 60 seconds: the second form lasts about 30 seconds, not 90;
  - down from the second form: back to the first with half of the time left and without "Exhausted";
  - up again: the second form with that same halved time, not a full one;
  - down from the first form: base and "Exhausted"; then going up does nothing for 180 seconds;
  - a form that runs out: base and "Exhausted", also from the second form;
  - save and load in the second form: same form, same time left, then "Exhausted".
- [x] In game:
  - `Shift+U` goes down one form and never goes up by mistake;
  - the glow is stronger in the second form, and not too bright at night.
- [x] Commit.

## Stage 7: unlock by kills

**Result:** a Saiyan can transform only after 10 kills. Before that, `U` only says how many are missing. The stats window shows what is locked and what is not.

**What counts as a kill:** a killing blow, from a melee weapon, fists, a bolt or an execution, or a death from wounds within 24 game hours: then the kill goes to the last Saiyan who hit the victim (7.6). Three knock-outs count as one kill (7.7), because a beginner's fists stun and rarely kill.

Your Saiyans in existing saves start from zero, even if they have already transformed.

### 7.1 Hear about deaths

- [x] Declare `ICharacterDeathObserver` on `SaiyanSystem`, next to `IWorldReady`, and collect the killers.

Meitou calls `Died` once for every death in the world, on the simulation thread. **During this call you may not change the world**, not even a saved number: other systems are halfway through their work. So write down the killer and count in `SlowWorld`, at the end of the same tick.

```csharp
using Meitou.Simulation;        // World, CharacterId
using Meitou.Simulation.Bodies; // ICharacterDeathObserver, CharacterDeath

readonly List<CharacterId> _killers = [];

public void Died(World world, in CharacterDeath death)
{
    if (death.Blow && death.Faction != death.KillerFaction)
        _killers.Add(death.Killer);
}
```

- **`death.Blow`** is true only for the three kinds of killing blow above.
- **`death.Faction != death.KillerFaction`** leaves out victims of your own faction, otherwise killing your recruits would be the quickest way to unlock. A recruit you dismiss changes faction at once, so killing them afterwards does count: Meitou keeps no trace that they were yours.
- **`in`** is part of the signature: here the interface forces it, so a mistake does not compile.

Blows land before `SlowWorld`, so these kills are counted in the same tick and the list has nothing to save.

### 7.2 Count

- [x] Add the key, also to the array in `Ready`, and a helper to recognise a Saiyan of the squad. At the start of `SlowWorld`, before the early return, count and empty the list.

```csharp
using Meitou.Simulation.Dialogue; // DialogueSystem

const string Kills = "saiyan kills";
const int KillsToUnlock = 10;

bool IsSaiyan(CharacterCold? who) =>
    who is { IsPlayer: true, Race: { } race } && raceIds.Contains(race.StringId);

// in SlowWorld
foreach (var id in _killers)
{
    if (!world.Characters.TryResolveNext(id, out int slot) || !IsSaiyan(world.Characters.Cold(slot))) continue;

    int kills = Get(world, id, Kills) + 1;
    Set(world, id, Kills, kills);
    if (kills == KillsToUnlock)
        world.SystemOf<DialogueSystem>()?.Say(world, id, "This power... I can feel it!");
}
_killers.Clear();
```

`DialogueSystem` is one of the game's own systems, and `SystemOf` finds it. `Say` shows a speech bubble. It can be called only in the serial phases, like everything that changes the world. It also lets the dead and the unconscious talk, so the code calls it through a small `Say` helper that checks `Medical.Incapacitated` first.

### 7.3 Block the transformation

- [x] Collect what stops a Saiyan from going up in one method, and call it in `Inputs` in place of the check on `tired`.

```csharp
bool MayRise(World world, CharacterId id, int next)
{
    if (tired.On(world, id) is not null) return false;

    int kills = Get(world, id, Kills);
    string? refusal = next == 1 && kills < KillsToUnlock ? $"Not strong enough yet: {kills} of {KillsToUnlock} kills." : null;
    if (refusal is null) return true;

    world.SystemOf<DialogueSystem>()?.Say(world, id, refusal);
    return false;
}

// in Inputs
if (command.Step > 0 && !MayRise(world, command.Who, next)) continue;
```

### 7.4 Show it in the stats window

`c.AddSkill` adds a row to the game's own stats window, where the skills are. The rows go under a heading of their own, "Saiyan", at the foot of the first skill column. A click on a row shows its description.

A skill is one number for each character. The window shows the whole part as the level and the decimals as the progress bar. So one row can say both what is unlocked and how far the next step is: 0.4 is "locked, 4 kills of 10", 1 is "unlocked".

- [x] Create `SaiyanStats.cs`.

```csharp
using Meitou.Simulation.Bodies; // ModSkill, SkillColumn

namespace SaiyanMeitou;

static class SaiyanStats
{
    static ModSkill Row(string id, string label, string description, params string[] steps) =>
        new("saiyan.meitou." + id, label, SkillColumn.Weapons) { Group = "Saiyan", Start = 0, Description = description, Training = steps };

    const string Stages = "0: locked. 1: unlocked. The bar is the way to the next number.";

    public static readonly ModSkill
        Kills = Row("kills", "Kills", "Killing blows with a weapon, a bolt or an execution."),
        SuperSaiyan = Row("ssj", "Super Saiyan", Stages, "1: 10 kills");

    public static readonly ModSkill[] All = [Kills, SuperSaiyan];
}
```

- **`Start = 0`** is what a character shows before you set anything. Without it the value is 1, so everyone would look unlocked.
- **`Training`** is a list of lines in the description. Here it holds the requirements.
- **Do not change the ids** after a release: Meitou saves the numbers under them.

- [x] In `Initialize`, before `AddSystem`, register the rows.

```csharp
foreach (var row in SaiyanStats.All) c.AddSkill(row);
```

- [x] In `SaiyanSystem`, add `ShowStats` and call it once a second in `SlowWorld`, after the loop over `_killers` and before the early return.

```csharp
void ShowStats(World world)
{
    for (int i = 0; i < world.Characters.HighWater; i++)
    {
        if (world.Characters.Cold(i) is not { Stats: { } stats } who || !IsSaiyan(who)) continue;

        int kills = Get(world, world.Characters.IdOf(i), Kills);
        SaiyanStats.Kills.Set(stats, kills);
        SaiyanStats.SuperSaiyan.Set(stats, Math.Min(1, (float)kills / KillsToUnlock));
    }
}

// in SlowWorld
if (world.Tick % 30 == 0) ShowStats(world);
```

**The rows are only a copy.** The numbers you save with `Set` stay the truth, and `MayRise` never reads a row. So a wrong row can never unlock anything, and after a load the rows are right within a second.

**Everyone has the rows.** Meitou cannot hide a skill for one character, so Mu shows "Saiyan" too, always at 0.

### 7.5 Check

- [x] In game, with `KillsToUnlock` at 2:
  - `U` at once: the line with "0 of 2", no transformation;
  - a kill by Mu does not raise the Saiyans' count, and the two Saiyans count separately;
  - at the second kill the line shows and `U` works;
  - save and load in between: the count stays;
  - in the stats window, under "Saiyan": at the first kill "Super Saiyan" is 0 with half a bar, at the second it is 1; Mu stays at 0;
  - the console's `kill` command does not count on an enemy no Saiyan has hit.
- [x] Put it back to 10, then commit.

### 7.6 Count the deaths from wounds

- [x] Remember who wounded each victim, and use it when Meitou names no killer.

In Kenshi most enemies are knocked out and bleed to death later. Meitou reports those deaths with `Blow` false and no killer.

- **`ICombatHitObserver.HitResolved`** is called for every blow or bolt that lands, on the simulation thread. As in `Died`, you may not change the world there: write the pair down and use it in `SlowWorld`.
- **`world.LastingIds.GetOrGive(id)`** gives a character an id that stays the same after a load. A `CharacterId` does not. `Find` goes the other way.
- **`world.CharacterTags`** keeps one text per mod on a character. It is saved with the game and stays with that character, so a new one in the same slot starts without it. The mod writes the Saiyan's lasting id and the hour of the blow on the victim.
- In `Died`, only `DeathSite.Other` with `BloodLoss` or `VitalPart` counts: not hunger, butchering, the rack or being eaten. After 24 game hours the wound no longer counts. Victims of your own faction do not count.

These deaths are reported after `SlowWorld` or before it, depending on the tick, so some are counted one tick later. A save made exactly in between loses that kill.

- [x] Without graphics, on `test-save`: a real fight followed by bleeding to death; two Saiyans, or a Saiyan and Mu, on the same victim; a killing blow by someone else; a blow stopped by armour; a wound 25 hours old; hunger; an own squad member; a save between the wound and the death.
- [ ] In game: knock an enemy out, leave them to bleed to death: "Kills" goes up by one.

### 7.7 Count the knock-outs

- [x] Three knock-outs count as one kill. `KillsOf` returns kills plus a third of the knock-outs, and everything that asks for kills reads it.

Meitou calls `HitResolved` after the blow has done its work. So the blow knocked the victim out when `VictimWasIncapacitated` is false and the victim's `Medical.Unconscious` is now true. This leaves out those who faint later from hunger or loss of blood.

- **The same victim counts once every 24 game hours**, whoever knocks them out. The tag of 7.6 also holds who did it and when.
- **A victim who then dies** to the same Saiyan within 24 game hours is only a kill: the knock-out is taken back. If the kill goes to another Saiyan, the first keeps the knock-out, so nobody's count ever goes down.
- **Not counted:** victims of your own faction, blows on a captive by an execution job, and stealth knock-outs, which are not a fight and which Meitou does not report as a hit. Training on a dummy is not a hit on a character.
- The number is saved as "saiyan knockouts" and is in the array in `Ready`. In the stats window the bar of "Kills" shows the thirds.

- [x] Without graphics, on `test-save`: one knock-out; the same victim again at once and after 25 hours; a knock-out followed by death; a knock-out by Mu; a victim who faints later; an own squad member; 4 kills and 3 knock-outs unlock a hybrid; 49 kills and 3 knock-outs open Super Saiyan 2; a beginner without weapons in a real fight; saving and loading.
- [ ] In game: knock out three enemies: "Kills" goes up by one, and its bar by a third each time.

## Stage 8: the level, and permanent forms

**Result:** kills and completed transformations raise a level. Each level adds 60 seconds, up to 10 minutes, and Super Saiyan 2 opens at level 5. With enough kills and enough time in a form, that form becomes permanent.

### 8.1 Compute the level

- [x] Add `LevelOf`. The level is not saved: it always comes from the two numbers that are.

```csharp
static int LevelOf(World world, CharacterId id) =>
    (Get(world, id, Kills) + Get(world, id, Mastery)) / 10;
```

### 8.2 Announce it

- [x] Add one method that raises a number, and use it in the two places where you count: kills and completed transformations.

```csharp
static void AddPoint(World world, CharacterId id, string key)
{
    int before = LevelOf(world, id);
    Set(world, id, key, Get(world, id, key) + 1);
    int level = LevelOf(world, id);
    if (level > before)
        world.SystemOf<DialogueSystem>()?.Say(world, id, $"I'm getting used to this power. Level {level}!");
}
```

In the loop over `_killers`, the three lines after the check become:

```csharp
AddPoint(world, id, Kills);
if (Get(world, id, Kills) == KillsToUnlock)
    world.SystemOf<DialogueSystem>()?.Say(world, id, "This power... I can feel it!");
```

A second `Say` replaces the first, so at the tenth kill of a pure Saiyan, which is also level 1, you see the unlock line.

### 8.3 Describe the goals

- [x] Add what each form needs to become permanent.

```csharp
static readonly (string Name, string TimeKey, int Seconds, int Kills)[] Goals =
[
    ("Super Saiyan", "saiyan seconds 1", 2 * 3600, 120),
    ("Super Saiyan 2", "saiyan seconds 2", 4 * 3600, 300),
];
```

- [x] In `Ready`, add `Goals[0].TimeKey` and `Goals[1].TimeKey` to the array of keys.

The time is saved as whole seconds, one number for each form. An `int` is enough.

### 8.4 Count the time

- [x] In `SlowWorld`, in the case where the form is still on, add one second every 30 ticks.

```csharp
still.Add((id, form));
if (world.Tick % 30 == 0)
{
    string key = Goals[form - 1].TimeKey;
    Set(world, id, key, Get(world, id, key) + 1);
}
```

This counts simulated seconds: at 2x and 5x they pass faster, like the duration of the forms, and they stop while the game is paused. Do not use `DateTime` or `Stopwatch` to count real time: two runs of the same game would give different numbers, and `mod-check` would fail.

### 8.5 Make the forms last

- [x] Replace the fixed `SecondsOf` of stage 6.

```csharp
const int LevelForSecondForm = 5;

static bool Mastered(World world, CharacterId id, int form)
{
    var goal = Goals[form - 1];
    return Get(world, id, goal.TimeKey) >= goal.Seconds && Get(world, id, Kills) >= goal.Kills;
}

static double SecondsOf(World world, CharacterId id, int form)
{
    int first = form == 1 ? 0 : LevelForSecondForm;
    return Math.Min(600, 90 + 60 * Math.Max(0, LevelOf(world, id) - first));
}
```

- [x] In `ChangeForm`, make the new form permanent when it is mastered. The first part and the `Apply` become:

```csharp
double left = 1; // share of its time the old form still had
bool timed = false; // the old form was running out
if (form > 0)
{
    var old = forms[form - 1].On(world, id)!.Value;
    timed = !old.Forever;
    if (timed) left = Math.Min(1, old.TicksLeft * world.TickSeconds / SecondsOf(world, id, form));
    if (next < form) left /= 2; // stepping down costs half of the time left
    forms[form - 1].Remove(world, id);
}

// inside if (next > 0), in place of the old Apply
bool forever = Mastered(world, id, next) && (next > form || !timed);
double seconds = forever ? double.PositiveInfinity : SecondsOf(world, id, next) * left;
forms[next - 1].Apply(world, id, seconds / World.SecondsPerGameHour);
```

`Apply` accepts `double.PositiveInfinity`: the effect then has no timer and stays until `Remove`. Meitou saves it like the others.

**Why `next > form || !timed`:** without it, a permanent Super Saiyan could step down from Super Saiyan 2 just before its end and go up again with a full timer. With it, stepping down from a timed Super Saiyan 2 gives a timed Super Saiyan with half of the time left. To have the permanent one again, return to base, wait out the exhaustion and press `U`. The effect's own timer is the only thing to remember, so it also holds after a save and a load.

Reaching the goal while transformed does not change the timer that is running. The next transformation is the permanent one.

### 8.6 Unlock the second form

- [x] In `MayRise`, add the second reason.

```csharp
int kills = Get(world, id, Kills), level = LevelOf(world, id);
string? refusal =
    next == 1 && kills < KillsToUnlock ? $"Not strong enough yet: {kills} of {KillsToUnlock} kills." :
    next == 2 && level < LevelForSecondForm ? $"I can't go further yet: level {level} of {LevelForSecondForm}." : null;
```

### 8.7 Show the progress

- [x] Say where the Saiyan stands every time they leave a form: at the end of `ChangeForm`, with `if (next < form) SayProgress(world, id, form);`, and in `SlowWorld`, after `tired.Apply`, where the form has run out.

```csharp
static void SayProgress(World world, CharacterId id, int form)
{
    var goal = Goals[form - 1];
    string text = Mastered(world, id, form)
        ? $"{goal.Name}: from base, I can hold it for as long as I want."
        : $"Level {LevelOf(world, id)}. {goal.Name}: {Get(world, id, goal.TimeKey) / 60} of {goal.Seconds / 60} minutes, "
          + $"{Get(world, id, Kills)} of {goal.Kills} kills.";
    world.SystemOf<DialogueSystem>()?.Say(world, id, text);
}
```

`form` is the form they are leaving. The line shows, for example: "Level 3. Super Saiyan: 42 of 120 minutes, 31 of 120 kills." It takes the place of the level line of 8.2, which is why it repeats the level.

### 8.8 Complete the stats window

- [x] In `SaiyanStats`, change the text of the stages and add two rows. `Kills` stays as it is.

```csharp
const string Stages = "0: locked. 1: unlocked. 2: permanent. The bar is the way to the next number.";

    Level = Row("level", "Saiyan level", "Every level makes a transformation last longer.",
        "10 kills or completed transformations for each level"),
    SuperSaiyan = Row("ssj", "Super Saiyan", Stages, "1: 10 kills", "2: 120 kills and 2 hours in this form"),
    SuperSaiyan2 = Row("ssj2", "Super Saiyan 2", Stages, "1: level 5", "2: 300 kills and 4 hours in this form");

public static readonly ModSkill[] All = [Kills, Level, SuperSaiyan, SuperSaiyan2];
```

- [x] In `ShowStats`, replace the lines after the check.

```csharp
CharacterId id = world.Characters.IdOf(i);
int kills = Get(world, id, Kills), level = LevelOf(world, id);
SaiyanStats.Kills.Set(stats, kills);
SaiyanStats.Level.Set(stats, (kills + Get(world, id, Mastery)) / 10f);
SaiyanStats.SuperSaiyan.Set(stats, kills < KillsToUnlock ? (float)kills / KillsToUnlock : 1 + TowardPermanent(world, id, 1));
SaiyanStats.SuperSaiyan2.Set(stats, level < LevelForSecondForm ? (float)level / LevelForSecondForm : 1 + TowardPermanent(world, id, 2));
```

```csharp
// 0 to 1: the requirement that is further behind decides
static float TowardPermanent(World world, CharacterId id, int form)
{
    var goal = Goals[form - 1];
    float time = (float)Get(world, id, goal.TimeKey) / goal.Seconds, kills = (float)Get(world, id, Kills) / goal.Kills;
    return Math.Min(1, Math.Min(time, kills));
}
```

For example, with 40 kills, 10 transformations and one hour in the first form: "Saiyan level" 5, "Super Saiyan" 1 with a third of the bar (40 of 120 kills, although the time is at half), "Super Saiyan 2" 1 with an empty bar.

A row at 2 means that the next transformation is permanent, as in 8.5.

### 8.9 Check

- [ ] In game, with temporary numbers: divide by 1 in `LevelOf`, `KillsToUnlock` at 1, and goals of 60 seconds with 6 kills and 60 seconds with 8 kills:
  - one kill, then `U`: the form lasts 150 seconds; `U` again: "level 1 of 5";
  - `Shift+U`: the line shows the minutes and the kills;
  - 60 seconds in the form but fewer than 6 kills: still not permanent;
  - from level 5: the second form opens, and its time is counted apart from the first;
  - with both requirements: Super Saiyan has no timer; it survives a save and a load; `Shift+U` ends it, with "Exhausted";
  - from permanent Super Saiyan, let the second form run out: base and "Exhausted";
  - from permanent Super Saiyan, `U`, then `Shift+U` near the end: Super Saiyan has a short timer, and `U` does not give a full second form;
  - in the stats window the two forms go from 0 to 1 to 2 at the same moments;
  - save and load halfway to a goal: minutes and kills stay.
- [ ] Play a while with a permanent form and watch the food: if hunger is not a real price, raise the two multipliers of 6.1.
- [x] Put all the numbers back, then commit.

## Stage 9: Zenkai

**Result:** a Saiyan who recovers from a coma gains some Strength, Toughness and Martial Arts, at most once every 24 game hours.

**What counts as near death:** Kenshi's recovery coma. `Medical.Coma` turns on when a vital part falls below the character's knockout point, and off when no vital part is below zero any more. A plain knockout does not set it.

**Why not `IKnockoutObserver`:** Meitou has an interface that tells you when a character faints or wakes up. The coma can start after the faint and is over by the time of waking, so its message does not say whether there was one. Looking once a second is simpler and right.

### 9.1 Remember the coma

- [x] Add the two keys, also to the array in `Ready`.

```csharp
const string Coma = "saiyan coma", ZenkaiAt = "saiyan zenkai";
```

`Coma` is 1 from the start of the coma until the reward. As a saved number it also survives a save made while the character lies on the ground. `ZenkaiAt` is the game hour of the last Zenkai.

### 9.2 Look once a second

- [x] In `SlowWorld`, call `CheckZenkai` **before** the line that returns when `_active` is empty: Zenkai has nothing to do with being transformed.

```csharp
if (world.Tick % 30 == 0) CheckZenkai(world);
```

`world.Tick` counts the ticks, 30 per second at 1x. Use it for anything periodic, never the system clock.

```csharp
using Meitou.Data.Gameplay.Bodies; // StatsEnumerated
using Meitou.Simulation;           // World, CharacterId, CharacterCold

void CheckZenkai(World world)
{
    for (int i = 0; i < world.Characters.HighWater; i++)
    {
        if (world.Characters.Cold(i) is not { Medical: { Dead: false } medical, Stats: { } stats } who) continue;
        if (!IsSaiyan(who)) continue;

        CharacterId id = world.Characters.IdOf(i);
        bool wasInComa = Get(world, id, Coma) == 1;

        if (medical.Coma)
        {
            if (!wasInComa) Set(world, id, Coma, 1);
            continue;
        }
        if (!wasInComa || medical.Unconscious) continue;

        Set(world, id, Coma, 0);
        // back on their feet: the reward (9.3)
    }
}
```

### 9.3 Give the reward

- [x] Check the cooldown, then give the experience.

```csharp
int hour = (int)world.GameHours;
if (world.SaveFields.Int(id, CharacterSaveRecord.Stats, ZenkaiAt) is { } last && hour - last < 24) continue;
Set(world, id, ZenkaiAt, (int)Math.Ceiling(world.GameHours)); // rounded up: never under 24 hours

stats.Gain(StatsEnumerated.Strength, 2f);
stats.Gain(StatsEnumerated.Toughness, 2f);
stats.Gain(StatsEnumerated.MartialArts, 2f);
```

- **`world.GameHours`** is the game's clock in hours, as a `double`. It is saved with the game.
- **Read `ZenkaiAt` without `Get`:** `Get` turns "never" into 0, and hour 0 would block the first Zenkai of a new game.
- **`Gain(stat, amount)`** gives experience, not levels. Kenshi's curve shrinks it as the stat grows, and the race multiplies it. With 2, in the scripted test a Saiyan with 25 Strength gained 1.1 levels; near 100 the gain is almost nothing. That curve is already the upper limit you need. It ignores amounts above 20.

A coma during the cooldown gives nothing and is not kept for later.

### 9.4 Say it

- [x] Show a line above the character.

```csharp
world.SystemOf<DialogueSystem>()?.Say(world, id, "I came back stronger!");
```

### 9.5 Check

- [ ] In game:
  - damage a Saiyan until the coma, then `heal`: the line shows and the three stats go up;
  - again at once: nothing;
  - a plain knockout: nothing;
  - save during the coma, load, heal: the reward arrives;
  - Mu, the Greenlander, after a coma: nothing.
- [x] Commit.

## Stage 10: pure and hybrid

**Result:** hybrids unlock the first form with half the kills, and pure Saiyans gain twice as much from a Zenkai.

In Dragon Ball, Goten and Trunks transform as children: this is where the lower number comes from. The smaller Zenkai is a balance choice, not lore. The level and the durations are the same for both.

### 10.1 Describe the two races

- [x] Create `SaiyanRace.cs`.

```csharp
sealed record SaiyanRace(int KillsToUnlock, float ZenkaiXp)
{
    public static readonly SaiyanRace Pure = new(KillsToUnlock: 10, ZenkaiXp: 2f);
    public static readonly SaiyanRace Hybrid = new(KillsToUnlock: 5, ZenkaiXp: 1f);
}
```

### 10.2 Tie them to the race records

- [x] In `Initialize`, turn the set of ids into a dictionary and pass it to `SaiyanSystem` in place of `raceIds`.

Saiyan Race has two race records: `1535099-Saiyan Race.mod`, "Pure Blooded Saiyan", and `1535101-Saiyan Race.mod`, "Saiyan-Human Hybrid".

```csharp
using Meitou.Data.Fcs; // FcsRecordType

var races = c.Data.OfType(FcsRecordType.Race)
    .Where(r => r.BaseName.Contains("Saiyan"))
    .ToDictionary(r => r.StringId, r => r.StringId == "1535101-Saiyan Race.mod" ? SaiyanRace.Hybrid : SaiyanRace.Pure);
```

### 10.3 Use them

- [x] Replace `IsSaiyan` with `RaceOf`, remove the `KillsToUnlock` constant, and read both values from the race.

```csharp
SaiyanRace? RaceOf(CharacterCold? who) =>
    who is { IsPlayer: true, Race: { } race } ? races.GetValueOrDefault(race.StringId) : null;
```

Where you wrote `if (!IsSaiyan(who)) continue;`, write `if (RaceOf(who) is not { } race) continue;`, then use `race.KillsToUnlock` and `race.ZenkaiXp`. The race check in `Inputs` becomes the same line, and `MayRise` gets `race` as a parameter. In `ShowStats` too, `KillsToUnlock` becomes `race.KillsToUnlock`.

- [x] In `SaiyanStats`, the first requirement of "Super Saiyan" becomes `"1: 10 kills, 5 for a hybrid"`: the text is the same for every character.

### 10.4 Check

- [ ] In game, `U` on both Saiyans of `test-save`: one says "0 of 10", the other "0 of 5". After one kill each, the hybrid's bar in the stats window is twice as long.
- [x] Commit.

## Stage 11: sounds

**Result:** one sound when a Saiyan goes up a form and one when they go down or the form runs out.

### 11.1 Add the files

- [x] Put `power-up.wav` and `power-down.wav` in `mod/`: 16-bit PCM, 20 seconds at most.
- [x] In `SaiyanMeitou.csproj`, add `mod/*.wav` to `ModFile`, so that the build copies them and the CI puts them in the zip.

```xml
<ModFile Include="$(TargetPath);mod/SaiyanMeitou.mod;mod/meitou.json;mod/*.wav" />
```

The repository and the Workshop page are public: use sounds you made or that have a licence allowing it, not ones taken from the anime or from a game.

### 11.2 Play them

- [x] Pass a function that plays a sound to `SaiyanSystem`, and call it in the two places.

`c.PostSound(name, id)` plays a sound where the character is. A name ending in `.wav` is a file in your mod's folder. It can be called from any thread and does not change the world.

```csharp
// SaiyanSystem's constructor gets one more parameter
Action<string, CharacterId> play

// SaiyanMod, where the system is created
(sound, id) => c.PostSound(sound, id)
```

- `play(command.Step > 0 ? "power-up.wav" : "power-down.wav", command.Who)` in `Inputs`, after `ChangeForm`.
- `play("power-down.wav", id)` in `SlowWorld`, where the form has run out.

The lambda is needed because `PostSound` has optional parameters, so it cannot be passed directly. A missing file does not raise an error: it is written once to `log.txt`.

### 11.3 Check

- [ ] In game: both sounds play, they get quieter from afar, the effects slider changes them, and loading a save made while transformed does not repeat the first one.
- [x] Commit.

## Stage 12: golden hair (trial first)

**Result:** golden hair in both forms, the original colour afterwards.

**This is the uncertain one.** Meitou has no function to change hair colour, so this uses a detour. In the scripted test the colour changed and came back, and the character's own record stayed intact. Nobody has seen it on screen yet. Do the trial on a branch, and drop the stage if it looks wrong.

**How it works:** a character has a record with the sliders of the character editor, and Meitou builds the look from it. The record goes into the save, the look does not. So you change the sliders, have the look rebuilt, and put the sliders back **at once**, in the same method: no save can ever see the golden values.

### 12.1 The trial

- [x] On a branch, add the method and call it from `SlowWorld` for those who are still transformed.

```csharp
using Meitou.Data.Characters;        // CharacterAppearance
using Meitou.Simulation;             // CharacterId, CharacterCold
using Meitou.Simulation.Bodies;      // CharacterRefresh, CharacterRefreshKind
using Meitou.Simulation.Population;  // PopulationData

static readonly (string Slider, float Value)[] Gold =
    [("Hair Colour", 13), ("Hair Saturation", 80), ("Hair Brightness", 100)];

readonly Dictionary<CharacterId, CharacterAppearance?> _golden = [];

void GoldenHair(CharacterId id, CharacterCold who)
{
    if (_golden.TryGetValue(id, out var last) && ReferenceEquals(last, who.Appearance)) return;

    if (who.Appearance?.Loadout?.Appearance.Record is { } body)
    {
        var before = Gold.Select(g => body.Floats.TryGetValue(g.Slider, out float v) ? v : (float?)null).ToArray();
        foreach (var (slider, value) in Gold) body.Floats[slider] = value;

        CharacterRefresh.Refresh(data, who, CharacterRefreshKind.Look);

        for (int i = 0; i < Gold.Length; i++)
            if (before[i] is { } v) body.Floats[Gold[i].Slider] = v;
            else body.Floats.Remove(Gold[i].Slider);
    }
    _golden[id] = who.Appearance;
}
```

- **`data`** is one more constructor parameter, a `PopulationData`: pass `c.Population`.
- **`Refresh(…, Look)`** rebuilds the look from the record, the clothes and the limbs. Serial phases only.
- **The sliders** go from 0 to 100: hue, saturation, brightness. These are the values to tune by eye.
- **Why the dictionary:** Meitou also rebuilds the look by itself, for example when the character changes clothes, and the hair goes back to normal. A new look is a new object, so when `Appearance` is not the one you made, you do it again. The same comparison colours the hair again after a load.

### 12.2 Go back

- [x] Restore the look when the form runs out, when the character dies, and in `Inputs` when `Shift+U` brings them to base (`next == 0`).

```csharp
void RestoreHair(CharacterId id, CharacterCold who)
{
    if (_golden.Remove(id)) CharacterRefresh.Refresh(data, who, CharacterRefreshKind.Look);
}
```

The record already holds the original colour, so rebuilding is enough. For a character that is no longer in the world, just call `_golden.Remove(id)`.

### 12.3 Decide

- [x] Without graphics, on `test-save`: the hair is golden in both forms and goes back at the end, on `Shift+U` to base and on death; when Meitou rebuilds the look it is golden again; a save written while transformed holds the original sliders, and after loading it the hair is golden again.

- [ ] In game, before merging the branch:
  - the hair turns gold and back, with no flicker or visible stall;
  - the beard follows the hair's colour: decide whether you like it;
  - take a helmet off and put it on while transformed: still gold;
  - **save while transformed, disable SaiyanMeitou, load:** the hair must have the original colour. If it is golden, do not merge;
  - load the same save with the mod: golden, then normal at the end.
- [ ] If everything holds, merge and commit. Otherwise delete the branch and write here what went wrong.

## Release

- [ ] Check determinism as in stage 3.4.
- [x] Update the README, raise `version` in `mod/meitou.json` and follow "Release an update" in the README.

## Out of scope

A third form, particles, the Great Ape and the tail as a weak point. For the last two Meitou offers no full moon a mod can read, no ready-made way to change a character's body, and Saiyan Race's tail is not a separate body part.
