# Trasformazione Saiyan per Meitou: piano

**Obiettivo:** un tasto trasforma i Saiyan selezionati per 90 secondi, con bonus e aura dorata, poi li lascia sfiniti per 180.

**Architettura:** mod separata, DLL C# più un `.mod` senza record. Il tasto accoda un comando, un sistema della simulazione lo valida e applica un effetto di stato, l'interfaccia disegna l'aura leggendo i personaggi attivi. Durata e bonus li gestisce Meitou con i suoi effetti di stato, che finiscono già nei salvataggi.

**Base:** .NET 11, `Meitou.References` 0.57.0. Documentazione: [modding.md](https://github.com/VlcekM/MeitouClient/blob/master/docs/modding.md), [effetti di stato](https://github.com/VlcekM/MeitouClient/blob/master/docs/modding-status-effects.md).

## Ipotesi da correggere

- La prima funzione è la trasformazione, con una sola forma.
- Vale per entrambe le razze, puro e ibrido, e solo per i tuoi personaggi.
- Tasto predefinito `U`: Meitou 0.57.0 non lo usa. Si cambia dai controlli del gioco.
- Partita singola. Per il multiplayer servirebbe anche `RegisterCommand` (`apiVersion` 9).

| Valore                                  | Iniziale                                    |
| --------------------------------------- | ------------------------------------------- |
| Forza, arti marziali, velocità di corsa | +25%                                        |
| Durata                                  | 90 s di gioco a velocità 1x                 |
| Sfinimento                              | 180 s, fame x2, niente nuova trasformazione |
| Aura                                    | rgb (1, 0.8, 0.2), intensità 0.5            |

## Vincoli

- Non copiare né modificare file, modelli o texture di Saiyan Race: l'autore chiede il permesso, anche per modifiche con IA generativa.
- Il mondo si cambia solo dalle fasi seriali di un sistema (`Inputs`, `SlowWorld`, `Ready`). Tasto e frame girano sul thread dell'interfaccia: leggono e accodano comandi.
- Niente `Random` né orologio di sistema nella simulazione.
- Prova sempre su una copia del salvataggio.

## File

| File                  | Contenuto                                                   |
| --------------------- | ----------------------------------------------------------- |
| `SaiyanMod.cs`        | `IMod`: registra effetti, sistema, tasto e aura             |
| `TransformCommand.cs` | il comando accodato dal tasto (tappa 2)                     |
| `SaiyanSystem.cs`     | riconosce i Saiyan, valida, trasforma, sfinisce (tappe 1-3) |
| `mod/`                | `meitou.json` e il `.mod` senza record                      |

---

## Tappa 0: la mod si carica

- [x] Aggiorna Meitou alla 0.57.0, oppure metti in `MeitouVersion` la versione che hai.
- [x] `git init`, poi `dotnet build`. Atteso: `dist/SaiyanMeitou/` con DLL, `.mod` e `meitou.json`.
- [x] Copia `dist/SaiyanMeitou` nella cartella `mods` di Kenshi, o imposta `KenshiMods` nel `.csproj`.
- [x] Attivala nel launcher sotto Saiyan Race e avvia. In `log.txt`, accanto all'eseguibile di Meitou, attesi: `saiyan.meitou: loaded from SaiyanMeitou` e `saiyan.meitou: inizializzata`.
- [x] Commit.

## Tappa 1: riconoscere un Saiyan

**Produce:** `sealed class SaiyanSystem(HashSet<string> raceIds, Action<string> log) : IWorldReady`

- [ ] In `Initialize`, raccogli gli ID: `c.Data.OfType(FcsRecordType.Race)`, filtrando `BaseName` che contiene `Saiyan`. Usa `BaseName` e non `Name`, che è tradotto. Logga `StringId`, `BaseName` e `DefinedBy`; se non ne trovi, `c.LogError`.
- [ ] Registra il sistema: `c.AddSystem("saiyan", _ => new SaiyanSystem(ids, c.Log), SystemAnchor.End)`.
- [ ] In `Ready(World world, bool fromSave)`, scorri `0..world.Characters.HighWater`. `world.Characters.Cold(slot)` dà `CharacterCold?`; ti servono `IsPlayer`, `Race?.StringId`, `Name`. Logga i Saiyan della squadra.
- [ ] Verifica con un salvataggio che contiene un Saiyan e un non Saiyan: nel log compare solo il primo. Controlla che i record trovati siano solo le due razze; se ce ne sono altri, passa agli ID esatti appena letti.
- [ ] Commit.

## Tappa 2: tasto e bonus

**Produce:**

- `sealed record TransformCommand(CharacterId Who) : SimCommand`
- `SaiyanSystem(HashSet<string> raceIds, StatusEffect super, StatusEffect tired, Action<string> log)`

- [ ] In `Initialize`, registra i due effetti con `c.AddStatusEffect(new StatusEffect(id, nome) { Tone, Terms })`:
  - `saiyan.meitou.super`, `Good`: termini `Scale` 0.25 su `ModifierTarget.Of(StatsEnumerated.Strength)`, `Of(StatsEnumerated.MartialArts)`, `Of(BodyNumber.RunSpeed)`.
  - `saiyan.meitou.tired`, `Bad`: `Multiply` 2 su `Of(BodyNumber.HungerRate)`.
- [ ] Aggiungi il tasto: `c.AddKeyAction("transform", "Transform", k => ..., Binding.Of(Key.U))`. Per ogni `k.Selected` chiama `k.Enqueue(new TransformCommand(id) { Tick = k.Tick })`.
- [ ] In `Inputs(World, IReadOnlyList<SimCommand>)` gestisci solo `TransformCommand`. Applica `super` se il personaggio esiste (`TryResolveNext`), è vivo, è tuo, è Saiyan e non ha già `super` o `tired` (`effect.On(world, id)`).
- [ ] La durata di `Apply(world, id, hours)` è in ore di gioco: `90 / World.SecondsPerGameHour`.
- [ ] Verifica in gioco:
  - `U` su un Saiyan: lo stato mostra "Super Saiyan" e le statistiche salgono;
  - `U` su un non Saiyan o su un gruppo misto: cambiano solo i Saiyan;
  - `U` premuto due volte: il timer non riparte;
  - allo scadere: valori come prima.
- [ ] Commit.

## Tappa 3: sfinimento e salvataggi

**Produce:** `IReadOnlyList<CharacterId> SaiyanSystem.Active`

- [ ] Tieni i trasformati in `volatile CharacterId[] _active`, sostituendo sempre l'intero array: l'aura lo legge da un altro thread.
- [ ] In `SlowWorld`, chi è in `_active` ma non ha più `super` esce dalla lista e riceve `tired` per `180 / World.SecondsPerGameHour`. Chi è morto esce e basta: togli `super`.
- [ ] In `Ready`, ricostruisci `_active` da chi ha `super`: gli effetti tornano dal salvataggio, la tua lista no.
- [ ] Verifica in gioco:
  - fine trasformazione: compare lo sfinimento, la fame corre il doppio e `U` non fa nulla;
  - salva e ricarica a metà trasformazione: riprende dal tempo rimasto e poi arriva lo sfinimento;
  - morte da trasformato: niente sfinimento.
- [ ] Controlla il determinismo con lo strumento distribuito con Meitou: `meitou-tools mod-check <cartella salvataggio>`. Atteso: nessuna differenza. Usa un salvataggio fatto a metà trasformazione; sotto i 64 personaggi non rileva gli errori tra thread.
- [ ] Commit.

## Tappa 4: aura

**Usa:** `SaiyanSystem.Active`

- [ ] La factory di `AddSystem` crea un sistema nuovo a ogni partita: tieni in `Initialize` il riferimento all'ultimo creato.
- [ ] In `c.AddFrame(...)`, per ogni attivo richiama `c.Glow(GlowTarget.Character(id), new Vector3(1f, .8f, .2f), 1f, .5f)`. Rinnovarlo prima che scada lo tiene acceso, e finisce da solo entro un secondo.
- [ ] Non leggere `CharacterSnapshot.Effects` per decidere chi brilla: è compilato solo per i personaggi selezionati o ispezionati.
- [ ] Verifica in gioco: aura accesa anche dopo aver deselezionato, spenta a fine trasformazione, assente dopo aver caricato un'altra partita.
- [ ] Commit.

## Fuori dal piano

Seconda forma, sblocco a uccisioni, suoni, particelle e capelli dorati. Per i capelli non ho trovato una funzione pronta in Meitou: serve prima una prova a parte.
