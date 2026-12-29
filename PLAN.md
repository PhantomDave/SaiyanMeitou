# Saiyan transformation for Meitou: plan

**Goal:** a key transforms the selected Saiyans for 90 seconds, with bonuses and a golden aura, then leaves them exhausted for 180. Stages 0-4 are version 0.1.0. Stages 5-10 are the next version: mastery, Zenkai, unlocking by kills, different values for pure and hybrid Saiyans, sounds and golden hair.

**Architecture:** a separate mod, a C# DLL plus a `.mod` with no records. The key queues a command, a simulation system validates it and applies a status effect, and the interface draws the aura from the list of active characters. Meitou's status effects handle duration and bonuses, and are already part of its saves.

**Base:** .NET 11, `Meitou.References` 0.57.0. Documentation: [modding.md](https://github.com/VlcekM/MeitouClient/blob/master/docs/modding.md), [status effects](https://github.com/VlcekM/MeitouClient/blob/master/docs/modding-status-effects.md).

## Assumptions

- The first feature is the transformation, with a single form.
- It works for both races, pure and hybrid, and only for your own characters.
- Default key `U`: Meitou 0.57.0 does not use it. It can be changed in the game's controls.
- Single player. Multiplayer would also need `RegisterCommand` (`apiVersion` 9).

| Value                             | Initial                              |
| --------------------------------- | ------------------------------------ |
| Strength, martial arts, run speed | +25%                                 |
| Duration                          | 90 s of play at 1x speed             |
| Exhaustion                        | 180 s, hunger x2, no transformation  |
| Aura                              | rgb (1, 0.8, 0.2), strength 0.5      |

The numbers of the next version are guesses to confirm by playing:

| Value                                | Pure                               | Hybrid       |
| ------------------------------------ | ---------------------------------- | ------------ |
| Kills to unlock the transformation   | 10                                 | 5            |
| Zenkai: XP to each of the 3 stats    | 2                                  | 1            |
| Zenkai: at most once every           | 24 game hours                      | same         |
| Mastery: exhaustion                  | 6 s less per transformation, down from 180 s to 60 s | same |

## Constraints

- Do not copy or change Saiyan Race's files, models or textures: its author requires permission, also for changes made with generative AI.
- The world changes only in a system's serial phases (`Inputs`, `SlowWorld`, `Ready`). Key and frame callbacks run on the interface thread: they read, and queue commands.
- No `Random` and no system clock in the simulation.
- Always test on a copy of the save.

## Files

| File                  | Content                                                              |
| --------------------- | -------------------------------------------------------------------- |
| `SaiyanMod.cs`        | `IMod`: registers effects, system, key and aura                      |
| `TransformCommand.cs` | the command the key queues (stage 2)                                 |
| `SaiyanSystem.cs`     | recognises Saiyans, validates, transforms, exhausts (stages 1-3)     |
| `mod/`                | `meitou.json` and the `.mod` with no records                         |
| `SaiyanForm.cs`       | the values that differ between pure and hybrid (stage 8)             |
| `mod/*.wav`           | the two sounds (stage 9)                                             |
| `test.sh`             | starts Meitou on `test-save` with only the mods of `test-mods.cfg`   |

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

| Your code                 | When                                       | Thread     | May it change the world? |
| ------------------------- | ------------------------------------------ | ---------- | ------------------------ |
| `Initialize`              | once at startup, before any world exists   | startup    | no, it only registers    |
| `Ready`                   | once per game, before the first tick       | simulation | yes                      |
| `Inputs`                  | at the start of every tick (30/s at 1x)    | simulation | yes                      |
| `SlowWorld`               | at the end of every tick, despite the name | simulation | yes                      |
| `AddKeyAction` callback   | on every key press                         | interface  | no: it queues a command  |
| `AddFrame` callback       | on every drawn frame                       | interface  | no: it reads and draws   |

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

| Case                                | What to do                                                       |
| ----------------------------------- | ---------------------------------------------------------------- |
| dead (`Medical.Dead`)               | `super.Remove(world, id)` and leave the list, no `tired`         |
| alive, `super.On(world, id)` is null | apply `tired` and leave the list                                |
| alive, still has `super`            | stays                                                            |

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

## Before stages 5-10

The snippets of these stages were compiled against `Meitou.References` 0.57.0 and run without graphics on `test-save` with a scripted test: `mod-check` passed over 3000 ticks. What a script cannot show, such as sounds, the look on screen and a save made in game, is in each stage's check.

Do the stages in order. Each one works on its own, so you can stop and release after any of them.

Two things make testing faster:

- **Dev console** (`Insert`, or `Ctrl` and the backquote key): `heal` heals the selected character.
- **Debug menu** (`F10`): it has a row that damages characters.

## Stage 5: mastery

**Result:** every completed transformation makes the next exhaustion 6 seconds shorter, down to 60. The count survives a save.

**Why a count and not the time:** every transformation lasts the same 90 seconds, so counting them measures the time spent transformed.

### 5.1 Keep a number on a character

- [ ] In `SaiyanSystem`, add the key and the two helpers.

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

- [ ] In `Ready`, for each Saiyan of the squad, read every key and set it again.

After a load, `Int` reads what the save held, but only values set in this session go into the next save. Without this step a number you did not touch would be lost at the second save.

```csharp
CharacterId id = world.Characters.IdOf(i);
foreach (var key in new[] { Mastery })
    if (world.SaveFields.Int(id, CharacterSaveRecord.Stats, key) is { } value)
        Set(world, id, key, value);
```

Put it in the branch that already logs the squad's Saiyans. The next stages only add their keys to the array.

### 5.3 Count, and shorten the exhaustion

- [ ] In `SlowWorld`, in the case where `super` has run out, count the transformation and compute the duration.

```csharp
int times = Get(world, id, Mastery) + 1;
Set(world, id, Mastery, times);
int seconds = Math.Max(60, 180 - 6 * (times - 1));
tired.Apply(world, id, seconds / World.SecondsPerGameHour);
```

The first exhaustion still lasts 180 seconds, and the 21st reaches the minimum. Dying while transformed does not count, because that case comes first and leaves the list.

### 5.4 Check

- [ ] In game, with the step raised from 6 to 60 so that you see it at once:
  - first transformation: 180 seconds of exhaustion; second: 120; third and later: 60;
  - save, load, save again, load again: the next exhaustion is still the short one.
- [ ] Put the step back to 6, then commit.

## Stage 6: Zenkai

**Result:** a Saiyan who recovers from a coma gains some Strength, Toughness and Martial Arts, at most once every 24 game hours.

**What counts as near death:** Kenshi's recovery coma. `Medical.Coma` turns on when a vital part falls below the character's knockout point, and off when no vital part is below zero any more. A plain knockout does not set it.

**Why not `IKnockoutObserver`:** Meitou has an interface that tells you when a character faints or wakes up. The coma can start after the faint and is over by the time of waking, so its message does not say whether there was one. Looking once a second is simpler and right.

### 6.1 Remember the coma

- [ ] Add the keys, also to the array in `Ready`, and a helper to recognise a Saiyan of the squad.

```csharp
const string Coma = "saiyan coma", ZenkaiAt = "saiyan zenkai";

bool IsSaiyan(CharacterCold? who) =>
    who is { IsPlayer: true, Race: { } race } && raceIds.Contains(race.StringId);
```

`Coma` is 1 from the start of the coma until the reward. As a saved number it also survives a save made while the character lies on the ground. `ZenkaiAt` is the game hour of the last Zenkai.

### 6.2 Look once a second

- [ ] In `SlowWorld`, call `CheckZenkai` **before** the line that returns when `_active` is empty: Zenkai has nothing to do with being transformed.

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
        // back on their feet: the reward (6.3)
    }
}
```

### 6.3 Give the reward

- [ ] Check the cooldown, then give the experience.

```csharp
int hour = (int)world.GameHours;
if (world.SaveFields.Int(id, CharacterSaveRecord.Stats, ZenkaiAt) is { } last && hour - last < 24) continue;
Set(world, id, ZenkaiAt, hour);

stats.Gain(StatsEnumerated.Strength, 2f);
stats.Gain(StatsEnumerated.Toughness, 2f);
stats.Gain(StatsEnumerated.MartialArts, 2f);
```

- **`world.GameHours`** is the game's clock in hours, as a `double`. It is saved with the game.
- **Read `ZenkaiAt` without `Get`:** `Get` turns "never" into 0, and hour 0 would block the first Zenkai of a new game.
- **`Gain(stat, amount)`** gives experience, not levels. Kenshi's curve shrinks it as the stat grows, and the race multiplies it. With 2, in the scripted test a Saiyan with 25 Strength gained 1.1 levels; near 100 the gain is almost nothing. That curve is already the upper limit you need. It ignores amounts above 20.

A coma during the cooldown gives nothing and is not kept for later.

### 6.4 Say it

- [ ] Show a line above the character.

`DialogueSystem` is one of the game's own systems, and `SystemOf` finds it. `Say` shows a speech bubble. It can be called only in the serial phases, like everything that changes the world.

```csharp
using Meitou.Simulation.Dialogue; // DialogueSystem

world.SystemOf<DialogueSystem>()?.Say(world, id, "I came back stronger!");
```

### 6.5 Check

- [ ] In game:
  - damage a Saiyan until the coma, then `heal`: the line shows and the three stats go up;
  - again at once: nothing;
  - a plain knockout: nothing;
  - save during the coma, load, heal: the reward arrives;
  - Mu, the Greenlander, after a coma: nothing.
- [ ] Commit.

## Stage 7: unlock by kills

**Result:** a Saiyan can transform only after 10 kills. Before that, the key only says how many are missing.

**What counts as a kill:** the killing blow, from a melee weapon, a bolt or an execution. In Kenshi most enemies are knocked out and then bleed to death, and Meitou names no killer for those. So 10 kills take longer than 10 fights won: keep this in mind when you tune the number.

Your Saiyans in existing saves start from zero, even if they have already transformed.

### 7.1 Hear about deaths

- [ ] Declare `ICharacterDeathObserver` on `SaiyanSystem`, next to `IWorldReady`, and collect the killers.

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
- **`death.Faction != death.KillerFaction`** leaves out victims of your own faction, otherwise killing your recruits would be the quickest way to unlock.
- **`in`** is part of the signature: here the interface forces it, so a mistake does not compile.

Blows land before `SlowWorld`, so the list is empty again when the tick ends and has nothing to save.

### 7.2 Count

- [ ] Add the key, also to the array in `Ready`, and at the start of `SlowWorld`, before the early return, count and empty the list.

```csharp
const string Kills = "saiyan kills";
const int KillsToUnlock = 10;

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

### 7.3 Block the transformation

- [ ] In `Inputs`, after the checks you already have and before `super.Apply`, stop those who are not ready.

```csharp
int kills = Get(world, command.Who, Kills);
if (kills < KillsToUnlock)
{
    world.SystemOf<DialogueSystem>()?.Say(world, command.Who, $"Not strong enough yet: {kills} of {KillsToUnlock} kills.");
    continue;
}
```

### 7.4 Check

- [ ] In game, with `KillsToUnlock` at 2:
  - `U` at once: the line with "0 of 2", no transformation;
  - a kill by Mu does not raise the Saiyans' count, and the two Saiyans count separately;
  - at the second kill the line shows and `U` works;
  - save and load in between: the count stays;
  - the console's `kill` command does not count, because it names no killer.
- [ ] Put it back to 10, then commit.

## Stage 8: pure and hybrid

**Result:** hybrids unlock with half the kills, and pure Saiyans gain twice as much from a Zenkai.

In Dragon Ball, Goten and Trunks transform as children: this is where the lower number comes from. The smaller Zenkai is a balance choice, not lore.

### 8.1 Describe the two forms

- [ ] Create `SaiyanForm.cs`.

```csharp
sealed record SaiyanForm(int KillsToUnlock, float ZenkaiXp)
{
    public static readonly SaiyanForm Pure = new(KillsToUnlock: 10, ZenkaiXp: 2f);
    public static readonly SaiyanForm Hybrid = new(KillsToUnlock: 5, ZenkaiXp: 1f);
}
```

### 8.2 Tie them to the races

- [ ] In `Initialize`, turn the set of ids into a dictionary and pass it to `SaiyanSystem` in place of `raceIds`.

Saiyan Race has two race records: `1535099-Saiyan Race.mod`, "Pure Blooded Saiyan", and `1535101-Saiyan Race.mod`, "Saiyan-Human Hybrid".

```csharp
using Meitou.Data.Fcs; // FcsRecordType

var forms = c.Data.OfType(FcsRecordType.Race)
    .Where(r => r.BaseName.Contains("Saiyan"))
    .ToDictionary(r => r.StringId, r => r.StringId == "1535101-Saiyan Race.mod" ? SaiyanForm.Hybrid : SaiyanForm.Pure);
```

### 8.3 Use them

- [ ] Replace `IsSaiyan` with `FormOf`, remove the `KillsToUnlock` constant, and read both values from the form.

```csharp
SaiyanForm? FormOf(CharacterCold? who) =>
    who is { IsPlayer: true, Race: { } race } ? forms.GetValueOrDefault(race.StringId) : null;
```

Where you wrote `if (!IsSaiyan(who)) continue;`, write `if (FormOf(who) is not { } form) continue;`, then use `form.KillsToUnlock` and `form.ZenkaiXp`. The race check in `Inputs` becomes the same line.

### 8.4 Check

- [ ] In game, `U` on both Saiyans of `test-save`: one says "0 of 10", the other "0 of 5".
- [ ] Commit.

## Stage 9: sounds

**Result:** one sound when the transformation starts and one when it ends.

### 9.1 Add the files

- [ ] Put `power-up.wav` and `power-down.wav` in `mod/`: 16-bit PCM, 20 seconds at most.
- [ ] In `SaiyanMeitou.csproj`, add `mod/*.wav` to `ModFile`, so that the build copies them and the CI puts them in the zip.

```xml
<ModFile Include="$(TargetPath);mod/SaiyanMeitou.mod;mod/meitou.json;mod/*.wav" />
```

The repository and the Workshop page are public: use sounds you made or that have a licence allowing it, not ones taken from the anime or from a game.

### 9.2 Play them

- [ ] Pass a function that plays a sound to `SaiyanSystem`, and call it in the two places.

`c.PostSound(name, id)` plays a sound where the character is. A name ending in `.wav` is a file in your mod's folder. It can be called from any thread and does not change the world.

```csharp
// SaiyanSystem's constructor gets one more parameter
Action<string, CharacterId> play

// SaiyanMod, where the system is created
(sound, id) => c.PostSound(sound, id)
```

- `play("power-up.wav", command.Who)` in `Inputs`, after `super.Apply` returned `true`.
- `play("power-down.wav", id)` in `SlowWorld`, after `tired.Apply`.

The lambda is needed because `PostSound` has optional parameters, so it cannot be passed directly. A missing file does not raise an error: it is written once to `log.txt`.

### 9.3 Check

- [ ] In game: both sounds play, they get quieter from afar, the effects slider changes them, and loading a save made while transformed does not repeat the first one.
- [ ] Commit.

## Stage 10: golden hair (trial first)

**Result:** golden hair while transformed, the original colour afterwards.

**This is the uncertain one.** Meitou has no function to change hair colour, so this uses a detour. In the scripted test the colour changed and came back, and the character's own record stayed intact. Nobody has seen it on screen yet. Do the trial on a branch, and drop the stage if it looks wrong.

**How it works:** a character has a record with the sliders of the character editor, and Meitou builds the look from it. The record goes into the save, the look does not. So you change the sliders, have the look rebuilt, and put the sliders back **at once**, in the same method: no save can ever see the golden values.

### 10.1 The trial

- [ ] On a branch, add the method and call it from `SlowWorld` for those who are still transformed.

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

### 10.2 Go back

- [ ] Restore the look when the transformation ends, when the character dies, and forget those who left the world.

```csharp
void RestoreHair(CharacterId id, CharacterCold who)
{
    if (_golden.Remove(id)) CharacterRefresh.Refresh(data, who, CharacterRefreshKind.Look);
}
```

The record already holds the original colour, so rebuilding is enough. For a character that is no longer in the world, just call `_golden.Remove(id)`.

### 10.3 Decide

- [ ] In game, before merging the branch:
  - the hair turns gold and back, with no flicker or visible stall;
  - the beard follows the hair's colour: decide whether you like it;
  - take a helmet off and put it on while transformed: still gold;
  - **save while transformed, disable SaiyanMeitou, load:** the hair must have the original colour. If it is golden, do not merge;
  - load the same save with the mod: golden, then normal at the end.
- [ ] If everything holds, merge and commit. Otherwise delete the branch and write here what went wrong.

## Release

- [ ] Check determinism as in stage 3.4.
- [ ] Update the README, raise `version` in `mod/meitou.json` and follow "Release an update" in the README.

## Out of scope

A second form, particles, the Great Ape and the tail as a weak point. For the last two Meitou offers no full moon a mod can read, no ready-made way to change a character's body, and Saiyan Race's tail is not a separate body part.
