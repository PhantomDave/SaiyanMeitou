# Saiyan transformation for Meitou: plan

Versions 0.1.0 to 1.0.0 are done: the transformation up to Super Saiyan 3, unlocking by kills, levels, permanent forms, Zenkai and its rows, pure and hybrid values, sounds, golden hair and the hairstyles. The steps that built them are in the git history of this file.

1.1 adds the Saiyans of the world: roaming squads that transform, and Vegeta. It also adds Super Saiyan God and Blue, each opened by beating a boss on the map.

What is left: the [checks in game](#checks-in-game) that nobody has ticked yet. What they turn up goes into a patch release.

**Base:** .NET 11, `Meitou.References` 0.57.0. Documentation: [modding.md](https://github.com/VlcekM/MeitouClient/blob/master/docs/modding.md), [status effects](https://github.com/VlcekM/MeitouClient/blob/master/docs/modding-status-effects.md).

## Rules of the game today

`U` goes up one form, `Shift+U` goes down one. It works for pure and hybrid Saiyans of your own squad, in single player: multiplayer would also need `RegisterCommand` (`apiVersion` 9).

The kills and hours for permanent forms are agreed. Everything else in these tables is a guess to confirm by playing:

| Value                    | Super Saiyan                      | Super Saiyan 2                    | Super Saiyan 3                     |
| ------------------------ | --------------------------------- | --------------------------------- | ---------------------------------- |
| Strength, martial arts   | +25%                              | +50%                              | +100%                              |
| Run speed                | +25%                              | +25%                              | +25%                               |
| Hunger while transformed | x1.5                              | x2.5                              | x4                                 |
| Unlocked by              | 10 kills (pure), 5 kills (hybrid) | level 5                           | level 15                           |
| Lasts                    | 90 s, +60 s for each level        | 90 s, +60 s for each level past 5 | 90 s, +60 s for each level past 15 |
| Lasts at most            | 600 s (level 9)                   | 600 s (level 14)                  | 600 s (level 24)                   |
| Permanent with           | 120 kills **and** 2 h in the form | 300 kills **and** 4 h in the form | 600 kills **and** 6 h in the form  |

| Value                    | Super Saiyan God                   | Super Saiyan Blue                   |
| ------------------------ | ---------------------------------- | ----------------------------------- |
| Strength, martial arts   | +125%                              | +150%                               |
| Run speed                | +25%                               | +25%                                |
| Hunger while transformed | x3                                 | x5                                  |
| Unlocked by              | beating Broly, in Vain             | beating Goku Black, in the Ashlands |
| Lasts                    | 90 s, +60 s for each level past 20 | 90 s, +60 s for each level past 25  |
| Permanent with           | 1000 kills **and** 8 h in the form | 1500 kills **and** 10 h in the form |

God asks for less food than the third form, so it is the one to live in. A form that a boss holds has no level to reach, and it opens for every Saiyan of the squad.

The bonus of the third form continues the doubling, and its requirements continue the series of the other two. Super Saiyan 2 reaches its longest duration at level 14, so level 15 opens the next form just after.

| Value           | Initial                                                                                                 |
| --------------- | ------------------------------------------------------------------------------------------------------- |
| Level           | (kills + completed transformations) / 10, one level for all forms                                       |
| Exhaustion      | 180 s on returning to base: the form ran out, or you stepped down to it                                 |
| While exhausted | you cannot go up                                                                                        |
| Changing form   | up keeps the share of time left: half of one form becomes half of the other. Each step down halves it   |
| Hours           | of play at 1x speed: 3600 seconds of simulation, not hours of Kenshi's clock                            |
| Kills           | the character's total, in any form or in none; the same number for all forms                            |
| Zenkai          | 2 XP (pure) or 1 XP (hybrid) to 3 stats, at most once every 24 game hours                               |

**The other Saiyans.** All their skills have the same value, which already counts the race's bonus:

| Who                  | Skills | Transforms                                        |
| -------------------- | ------ | ------------------------------------------------- |
| Saiyan Warrior       | 40     | never                                             |
| Saiyan Captain       | 55     | Super Saiyan when wounded                         |
| Saiyan Elite         | 70     | Super Saiyan when wounded                         |
| Saiyan Elite Captain | 75     | the same, then Super Saiyan 2 at half health      |
| Vegeta               | 85     | as soon as he fights, then Super Saiyan 2 at half health |

A form of theirs always starts with its full 90 seconds, also when it follows another one, then 180 seconds of exhaustion. It never becomes permanent, and they have no kills, level or Zenkai. "Half health" looks at the worst vital part. Each kind of squad is about one roaming squad in twenty of its regions. Vegeta also takes a tenth of the damage until he joins ("Saiyan Pride"): without it a Super Saiyan 3 with every skill at 100 knocks him out, or kills him for good, with one bare-handed punch: 205 points on a chest of 110. With it the same fighter needs 8 to 20 hits, with 90 the duel can go either way, with 80 or less Vegeta wins (one against one, in the real game). Vegeta joins with 50 kills, which is level 5: Super Saiyan 2 is open and nothing is permanent.

**The bosses.** The values are the ones in the fight, transformed:

| Who        | Where    | Martial arts | Strength | Toughness | Damage taken | Fights as         |
| ---------- | -------- | ------------ | -------- | --------- | ------------ | ----------------- |
| Broly      | Vain     | 170          | 5        | 25        | 1.5%         | Super Saiyan 2    |
| Goku Black | Ashlands | 185          | 5        | 25        | 1.2%         | Super Saiyan Rosé |

Martial arts decide who lands the blows: an unarmed block is 70%, plus 1.2 points for each point above the attacker and minus 1.5 for each below. So a boss must stay near the transformed value of the player. A bare-handed blow is worth (0.8 x toughness + strength + 10) x a factor that grows with martial arts, and single blows vary up to four times: with strength 35 and toughness 100 Broly took up to 98 of the 110 points of a chest in one blow, from someone with toughness 100. That is why both values are low and the damage taken is tiny.

Measured without a window on Meitou 0.60.0, one Saiyan against the boss, wins of the player over fights:

| Fight                                                | Skills 90 | Skills 100 | Length with 100 | Hardest blow taken |
| ---------------------------------------------------- | --------- | ---------- | --------------- | ------------------ |
| Broly, Super Saiyan 3, bare-handed                   | 2/6       | 5/5        | 22-36 s         | 56                 |
| Broly, Super Saiyan 3, with a Horse Chopper          |           | 3/5        | 64-96 s         | 37                 |
| Goku Black, God, bare-handed                         | 2/4       | 3/3        | 22-26 s         | about 70           |

Two Super Saiyan 3 against Goku Black win 5 of 5 with skills 100, in 16 to 18 seconds, and lose 6 of 6 with 85. With a weapon in hand the fight uses the weapon skill, so the forms' martial arts do not count. Judge a change by the damage of single blows too, not only by who wins. A boss already placed in a save keeps its old skills.

The Kamehameha goes through the same damage taken: at 180 it takes about 3% of a part from Broly and Goku Black and 9% from Vegeta.

Why these rules hold together:

- **No free refill.** Going up keeps the share of time left and stepping down halves it, so alternating `U` and `Shift+U` only loses time. Returning to base blocks going up for 180 seconds. A timed form stays timed until base, see "Forms" below.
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

**Kamehameha**, on `G`, all numbers still to confirm by playing:

| Value          | Initial                                                                          |
| -------------- | -------------------------------------------------------------------------------- |
| Who            | transformed Saiyans of level 3                                                   |
| Damage         | 80, 120, 180 by form; half to enemies within 4 metres of whoever is struck       |
| Range, charge  | 60 metres, 2 seconds                                                             |
| Cost           | 15 hunger and 60 seconds of "Drained"; refused below 150 hunger                  |
| While casting  | from the key until the beam is gone they stand still, and neither attack nor defend |

For comparison, an Eagle's Cross does 50 to 100 and a harpoon turret 75. It costs no time of the form, or a permanent form would shoot for free.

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

They are in players' saves or settings: the ids of the records in `SaiyanNpcs`, `SaiyanBoss` and `SaiyanHair`, the `Key` of each boss, the status effect ids, the ids of the rows in `SaiyanStats`, the keys passed to `SaveFields`, the tag keys `saiyan.meitou` and `saiyan.meitou.beaten`, and the action names `transform` and `transform-down`.

### Forms

- A character has at most one form on at a time. `forms[0]` is form 1, and form 0 is the base.
- `Apply` takes **game hours**: divide seconds by `World.SecondsPerGameHour` (about 109). `double.PositiveInfinity` makes a permanent effect, which Meitou saves like the others.
- Meitou removes an effect that runs out without telling anyone. `SlowWorld` notices it on the next tick by comparing with `_active`, and `Inputs` skips a character in that gap.
- `_active` is read by the interface thread: never change the array, assign a new one.
- `Medical.Dead` says whether a character is dead. `world.Characters.IsAlive(id)` only says that the slot is in use, and a corpse still uses it.
- Do not decide who glows from `CharacterSnapshot.Effects`: it is filled in only for selected or inspected characters.
- Glow strength goes from 0 to 4.
- Reaching the goal while transformed does not change the timer that is running.
- **A timed form stays timed until base**, also when the next form up or down is a permanent one. Otherwise, with Super Saiyan 2 permanent and Super Saiyan 3 about to end, `Shift+U` twice and `U` twice would give a full Super Saiyan 3 without exhaustion.
- **A permanent form makes the ones below it permanent too.** Otherwise someone with the requirements of Super Saiyan 2 but not the 2 hours of Super Saiyan would always arrive there with a timer running.

### Saved numbers

- After a load, `SaveFields.Int` reads what the save held, but only values set in this session go into the next save. So `Ready` sets every key again: **add every new key to that array**.
- `SetInt` works only in the serial phases, and throws for a character that is not in the world.
- The rows of the stats window are only a copy, except the three of Zenkai, and nothing reads them to decide. The whole part is the level and the decimals are the bar. Meitou saves them too. It cannot hide a row for one character, so everyone has them, at 0.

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
- The three "Zenkai" rows are the only record of the levels gained: Meitou saves them with the character, so they need no key in `Ready`. They start from 1.0.0, because nothing recorded the gains before.
- Each gain is measured with `stats.Stored`, by its name the skill without the bonuses of effects. The reference assemblies cannot show what it does: the check below settles it.
- A coma during the 24 hours of waiting gives nothing and is not kept for later.

### Other Saiyans

- `SaiyanNpcs.cs` adds every record in Meitou's data phase. To give another enemy a form, or put another unique character on the map, add a line to `Rises`, `Places` or `Hair`: nothing else needs to change.
- Kenshi multiplies the skills of a new character by the race's bonuses, so `Person` divides them first.
- `Places` works in existing saves. A squad is skipped when its leader is already in `world.Uniques`, which also remembers the dead and the recruited, or when its tag is on a platoon. So its leader must be `unique`.
- `SpawnPlatoon` answers -1 without a real home town, so `Place` gives the nearest one. The squad is held: off screen it does not travel.
- `ICharacterLoadedObserver` is told of a character before its id resolves: note the id and act in `SlowWorld`.
- After a fight two squads stay enemies for hours. `EndDuels` makes both sides forget as soon as Vegeta stands and nobody fights him, or the player's squad would attack him again before he can speak.
- The dialogue codes 1100 to 1109 are for Vegeta. A line without replies shows as a bubble and does not open the conversation window.

**Trying it without playing:** Meitou runs without a window and takes commands on a port. Spawn a `npc_elite_captain-SaiyanMeitou.mod` near the squad and order an attack.

```bash
MeitouClient --no-gpu --low-end --mods-cfg test-mods.cfg --load <save> --control-port 48100
# then, on the port, one line each: "1 help", "2 spawn-at <x> <z> npc_elite_captain-SaiyanMeitou.mod --aggro", "3 world --near <x> <z>"
```

### Bosses

- `SaiyanBosses.cs` holds their numbers, texts, records and what beating them opens. They use the same `Rises`, `Hair` and `Place` as the other Saiyans, but their form never runs out.
- They are not `unique`: Kenshi never brings back a unique character that died, and someone else could kill it. One killed by others is back after 72 game hours. The place on the map is held by the tag on its platoon, so a dead boss loses the tag.
- A boss counts as beaten when the player's side hurt it in the 5 minutes before the fall. It says its last line and dies 5 seconds later, because with that toughness it would get up again.
- "Legendary body", the effect that cuts the damage they take, is given for one hour at a time, so it leaves a boss who is recruited with another mod.
- Rosé is the last form in the list and only Goku Black has it: `Goals` has no row for it, and the keys stop at the last goal.
- They talk when they see the player, so one that faces the other way says nothing yet.
- Off screen characters appear some real seconds after you arrive, also when the game runs fast.

### Hair

Meitou has no function to change hair colour. The look is built from the character's sliders: the mod changes them, has the look rebuilt and puts them back at once, so no save ever holds the golden values. Meitou also rebuilds the look by itself, for example when clothes change: a new `Appearance` object means that the hair must be coloured again.

### Hairstyles

- The hairstyle is the string `hair style` in the same record as the sliders, and it is changed and put back in the same way. `SaiyanHair.For` says what each becomes.
- `SaiyanHair.cs` adds the hairstyles to the game data in Meitou's data phase, so `SaiyanMeitou.mod` does not hold them. Their ids are in the saves of those who chose one in the editor: do not change them.
- A hairstyle that a race does not list can still be worn. The five that the editor offers are in the races' `hairs` list with frequency 0, so new characters never get them by chance.
- The meshes follow the head bone. What hangs below the neck follows the upper back more and more, or it would go through the shoulders when the head turns.
- File names must not contain `saiyan_`: `SaiyanMod` recognises Saiyan Race's bodies by it, to hide the eyebrows.
- The strands' texture is Kenshi's own, named by its path and not copied.

### Super Saiyan 3's face

- **Eyebrows:** they are painted on Saiyan Race's head textures, which must not be copied or changed. `LookTint` cannot hide them, because it keeps the brightness. So `mod/brows.glsl`, a Meitou character surface hook, covers them with skin colour while the face is drawn, and no file is touched.
- `SaiyanFace.cs` holds the skin colour next to the brows of each of the ten heads, measured on their textures. The game shades the skin as texture x (1 - `SkinToneParameter`), and so does the mod. A head that is not in the list keeps its eyebrows.
- Meitou checks the shader file as text: it may not hold the words `uniform`, `in`, `out` or `discard`, so avoid them in comments too. A shader that fails is left out with a line in `log.txt`, and the eyebrows stay.

### Kamehameha

- The shot is Meitou's own bolt (`CombatSystem.ModShot`, which needs `apiVersion` 10): walls, armour, crime and kills follow a crossbow's rules. The blast is one more bolt, straight down, for each enemy around, so it does too.
- The beam is only drawn, between the hands and the bolt. At close range the bolt lands before any frame shows it, so the hit gives the end of the beam.
- A default key that the game already uses is dropped with one line in `log.txt`. A key's label has 48 characters at most, or the mod does not start.
- `ModFrame.Seconds` is the length of one frame, not the time: what fades on the screen needs its own clock.
- The pose is `KamehamehaPose`: it turns the bones over whatever animation plays, for the picture only. The bolt still leaves from a point in front of the chest, while light and beam are drawn from the hands.
- Meitou does not tell a system about a bolt that ends on a wall: it does not explode, and the Saiyan is let go 1.5 seconds after the shot.
- Meitou blames a player's shooter through the attack order they were given. Ours has none, so the mod charges the assault with `CrimeSystem.Assault` and lowers the relations itself (`Blame`).
- The Saiyan is held with `CharacterCold.ModHold`, which Meitou does not save: a load always sets them free. Casting drops the orders they had.

### Sounds

16-bit PCM, 20 seconds at most. The repository and the Workshop page are public: use only sounds you made or whose licence allows it.

Play them with `ModSounds.Play`, never with `PostSound` alone. Meitou's instant replay (Advanced settings, on by default) drops every mod's `.wav` in single player without a line in `log.txt`, in 0.57.0 and 0.59.2. The published 1.0.0 is affected: until an update, its players hear the sounds only with instant replay off.

## Checks in game

Run `dotnet build`, then `./test.sh`. It starts in debug mode, with every form open and permanent, no block from exhaustion and no wait between Zenkai: right for the third form's face, the hair, the aura, the sounds and the Zenkai rows. For everything about unlocking, timers, exhaustion, kills and levels, use `SAIYAN_DEBUG=0 ./test.sh`. The dev console (`Insert`, or `Ctrl` and the backquote key) has `heal`. The debug menu (`F10`) has a row under Combat that damages characters.

**Forms and saves**

- [ ] End of the transformation: "Exhausted" shows, hunger runs twice as fast and `U` does nothing.
- [ ] Save and load halfway through: it resumes with the time left, then exhaustion follows.
- [ ] Death while transformed: no exhaustion.
- [ ] The aura stays on after deselecting, goes off when the transformation ends, and is absent after loading another game.
- [ ] Both sounds play with instant replay on, get quieter from afar and follow the effects slider. Loading a save made while transformed does not repeat the first one.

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

**Super Saiyan 3**, with temporary levels and goals

- [ ] `U` three times: the three forms in order. A fourth time does nothing.
- [ ] Below its level: "I can't go further yet: level 5 of 15."
- [ ] `Shift+U` from the third form: the second one, with half of the time left.
- [ ] Super Saiyan 2 permanent, the third form near its end, `Shift+U` twice and `U` twice: the third form has only a few seconds, not a full timer.
- [ ] Save and load twice in the third form: same form, same time left, and the time spent in it stays.
- [ ] The glow is stronger than in the second form, and not too bright at night.

**Zenkai**

- [ ] Damage a Saiyan until the coma, then `heal`: the line shows and the three stats go up. Again at once: nothing.
- [ ] A plain knockout: nothing. Mu, the Greenlander, after a coma: nothing.
- [ ] Save during the coma, load, heal: the reward arrives.
- [ ] Each "Zenkai" row goes up by as much as its skill did, also while transformed: then compare with the skill without the bonus.
- [ ] A second Zenkai, 24 game hours later, adds to the first.
- [ ] Save and load twice: the rows stay. If they do not, keep the gains in `SaveFields` like the other numbers.
- [ ] Mu stays at 0.

**Other Saiyans.** Checked without a window on Meitou 0.59.2: the forms and their times, Vegeta in an old save, both ends of the duel, the four things he says, recruiting, death, and saving at each step. Left to see and to judge:

- [ ] A wounded captain gets golden hair, the aura and the sound, and loses them at the end.
- [ ] Walk far away from a transformed enemy and come back: still golden, with less time left.
- [ ] Vegeta has his own hair and stands on open ground.
- [ ] A Super Saiyan with good skills beats Vegeta, a beginner does not. If not, change his 85 in `SaiyanNpcs.cs` or the 0.1 of "Saiyan Pride" in `SaiyanMod.cs`.
- [ ] You meet Saiyan squads now and then, not at every step. If not, change the weights of `Roam`.

**God, Blue and the bosses.** Checked without a window on Meitou 0.59.2: both places, the talk, the fight, the forms, the unlocking, saving and loading at each step, and the return after someone else kills one. The keys and the pictures cannot be tried that way. Left to see and to judge:

- [ ] `U` from the third form before beating Broly: "There is something beyond this. I feel a huge power in Vain." After it: Super Saiyan God. Then the same with Goku Black and Blue.
- [ ] God has red hair of the character's own shape and a red aura, Blue the first form's shape in blue. Goku Black turns pink.
- [ ] Broly has Broly's hair and Goku Black has Goku's, black and without a beard, before they transform.
- [ ] The two fights with your own mods, skills and armour: hard but not endless. If not, change the numbers in `SaiyanBosses.cs`.
- [ ] Crossbows and other shots do not make them too easy.
- [ ] The fight goes on when you run, but they do not follow you across the map.
- [ ] "Refuse", leave and come back: they speak again after some hours.

**Golden hair**

- [ ] The hair turns gold and back, with no flicker or visible stall.
- [ ] The beard follows the hair's colour: decide whether you like it.
- [ ] Take a helmet off and put it on while transformed: still gold.
- [ ] **Save while transformed, disable SaiyanMeitou, load:** the hair must have the original colour. If it is golden, remove the golden hair and write here what went wrong.
- [ ] Load the same save with the mod: golden, then normal at the end.

**Hairstyles**

- [ ] `log.txt` has no "Missing ssjhair" line.
- [ ] `U` three times: Goku's three forms, then long hair. `Shift+U` back to base: the character's own hairstyle and colour. Try a man and a woman.
- [ ] The character editor lists "Saiyan: Goku", Vegeta, Trunks, Gohan and Broly, at the end of the hairstyles, for men and women. Each one has its own first two forms.
- [ ] The hair sits on the skull: no skin through it, no gap at the forehead, ears free. Look also from behind and while running.
- [ ] Super Saiyan 3's and Broly's long hair, with a backpack and lying on the ground: decide whether it is bearable.
- [ ] The locks are solid, with no holes, and have the right brightness by day and at night. If not, change the texture or `alpha rejection` in `SaiyanHair.cs`.
- [ ] A helmet hides the hair as it does Kenshi's own.
- [ ] Save in each form, disable SaiyanMeitou, load: the original hairstyle.

**Super Saiyan 3's face**

- [ ] The eyebrows go away in the third form and come back after it. If they stay, look for `brows.glsl` in `log.txt`. If the patch of skin is lighter or darker than the face, correct the colour in `SaiyanFace.cs`.
- [ ] Look at the face by day, at night and in the portrait, and with a helmet on.

**Kamehameha**, with `SAIYAN_DEBUG=0` for level, waiting and the refusal below 150 hunger: debug mode skips all three and lets you aim at anyone outside the squad

- [ ] The hands are cupped at the right hip during the charge and out in front with the beam, for men and women, also in armour and with a backpack, and the arms come back down smoothly.
- [ ] A group of enemies: those within 4 metres of the target are hurt too, and nobody else is.
- [ ] Hunger goes down by 15, "Drained" shows for 60 seconds and stays after a load.
- [ ] A hum climbs during the charge and stops with it, also after a knock-out and at 5x speed. The shot has its own sound.
- [ ] `G` on Mu, the Greenlander: nothing at all.
- [ ] Knocked out during the charge: no shot, no cost, and they move again once awake. Same after a load during the charge, and if the target dies meanwhile.
- [ ] Shooting someone neutral with witnesses around: the assault is reported, their faction's relations go down and they fight back.
- [ ] A kill raises "Kills".

**Determinism**

- [ ] `meitou-tools` loads a save three times and compares the world tick by tick. Use a save made halfway through a transformation, better with at least 64 characters in the world: below that number threading mistakes do not show.

```bash
KENSHI_PATH=$(cat kenshi-path.txt) \
  ~/.local/share/Meitou/versions/0.57.0/meitou-tools mod-check \
  ~/.local/share/Meitou-saiyan-test/save/<save> \
  --mod "$(cat kenshi-path.txt)/mods/SaiyanMeitou"
```

Expected: `PASS`. Keep `--mod`: without it the tool checks the mods enabled in your normal list, and if SaiyanMeitou is not there the `PASS` says nothing about it. The line `running the code of SaiyanMeitou` confirms that it was loaded.

## Out of scope

Particles, the Great Ape and the tail as a weak point. For the last two Meitou offers no full moon a mod can read, no ready-made way to change a character's body, and Saiyan Race's tail is not a separate body part.
