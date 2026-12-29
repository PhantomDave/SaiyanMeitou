# Saiyan transformation for Meitou: plan

**Goal:** a key transforms the selected Saiyans for 90 seconds, with bonuses and a golden aura, then leaves them exhausted for 180.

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

## Out of scope

A second form, unlocking by kills, sounds, particles and golden hair. For the hair I found no ready-made function in Meitou: it needs a separate trial first.
