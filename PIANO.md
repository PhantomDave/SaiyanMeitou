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

- [x] In `Initialize`, raccogli gli ID: `c.Data.OfType(FcsRecordType.Race)`, filtrando `BaseName` che contiene `Saiyan`. Usa `BaseName` e non `Name`, che è tradotto. Logga `StringId`, `BaseName` e `DefinedBy`; se non ne trovi, `c.LogError`.
- [x] Registra il sistema: `c.AddSystem("saiyan", _ => new SaiyanSystem(ids, c.Log), SystemAnchor.End)`.
- [x] In `Ready(World world, bool fromSave)`, scorri `0..world.Characters.HighWater`. `world.Characters.Cold(slot)` dà `CharacterCold?`; ti servono `IsPlayer`, `Race?.StringId`, `Name`. Logga i Saiyan della squadra.
- [x] Verifica con un salvataggio che contiene un Saiyan e un non Saiyan: nel log compare solo il primo. Controlla che i record trovati siano solo le due razze; se ce ne sono altri, passa agli ID esatti appena letti.
- [x] Commit.

## Come ti chiama Meitou (vale per le tappe 2-4)

Il gioco ha due thread che ti riguardano, e ogni tuo metodo gira su uno solo dei due.

| Codice tuo                      | Quando                                             | Thread      | Può cambiare il mondo? |
| ------------------------------- | -------------------------------------------------- | ----------- | ---------------------- |
| `Initialize`                    | una volta all'avvio, prima che esista un mondo     | avvio       | no, registra soltanto  |
| `Ready`                         | una volta per partita, prima del primo tick        | simulazione | sì                     |
| `Inputs`                        | all'inizio di ogni tick (30 al secondo a 1x)       | simulazione | sì                     |
| `SlowWorld`                     | alla fine di ogni tick, nonostante il nome         | simulazione | sì                     |
| funzione di `AddKeyAction`      | a ogni pressione del tasto                         | interfaccia | no: accoda un comando  |
| funzione di `AddFrame`          | a ogni fotogramma disegnato                        | interfaccia | no: legge e disegna    |

`Inputs` e `SlowWorld` sono metodi di `ITickSystem`, con corpo vuoto predefinito. `IWorldReady` eredita da `ITickSystem`, quindi `SaiyanSystem` li ha già: basta dichiararli `public` con la firma esatta. Se sbagli la firma compila lo stesso, ma nessuno li chiama.

Tre tipi che ritrovi ovunque:

- **`CharacterId`**: l'identità di un personaggio, un piccolo struct da passare e conservare. Contiene lo slot e una "generazione", quindi non finisce mai per indicare un altro personaggio che ha riusato lo stesso slot. Non conservare mai lo slot da solo.
- **`CharacterCold`**: i dati del personaggio (`Name`, `Race`, `IsPlayer`, `Stats`, `Medical`). Lo leggi dallo slot con `world.Characters.Cold(slot)`, solo dal thread della simulazione.
- **`World`**: la partita in corso. Ti arriva come parametro: non salvarlo in un campo, a ogni caricamento ne nasce uno nuovo.

Un'eccezione non chiude il gioco: Meitou la scrive in `log.txt` e smette di chiamare quel sistema, quel tasto o quel fotogramma. Se qualcosa smette di funzionare, guarda lì.

## Tappa 2: tasto e bonus

**Risultato:** premi `U` e i Saiyan selezionati ricevono "Super Saiyan" per 90 secondi.

**Percorso:** tasto (interfaccia) → comando in coda → `Inputs` (simulazione) → effetto sul personaggio.

### 2.1 Registrare i due effetti

- [x] In `Initialize`, crea `super` e `tired` e passali al costruttore di `SaiyanSystem`.

Uno `StatusEffect` è uno stato con un nome, un colore e una lista di modifiche. `AddStatusEffect` lo fa conoscere al gioco e te lo restituisce: conserva quell'oggetto, perché è quello che userai per applicarlo. Nessun personaggio cambia finché non chiami `Apply`.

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

var tired = c.AddStatusEffect(new StatusEffect("saiyan.meitou.tired", "Sfinito")
{
    Tone = StatusEffectTone.Bad,
    Terms = [new StatusEffectTerm(ModifierTarget.Of(BodyNumber.HungerRate), ModifierOp.Multiply, 2f)],
});
```

- **ID** (primo argomento): finisce nei salvataggi, quindi non cambiarlo più. **Nome** (secondo): quello che leggi in gioco.
- **`Tone`**: solo il colore del nome.
- **`Terms`**: ogni voce dice cosa cambia, come e di quanto. `StatsEnumerated` sono le abilità, `BodyNumber` gli altri numeri del corpo.
- **`Scale` 0.25** aggiunge il 25%. **`Multiply` 2** raddoppia.

`tired` in questa tappa viene solo controllato. Lo applichi nella tappa 3.

### 2.2 Definire il comando

- [x] Crea `TransformCommand`, il messaggio che il tasto manda alla simulazione.

`SimCommand` è la classe base dei messaggi verso la simulazione. Serve perché il tasto gira sul thread dell'interfaccia e non può toccare il mondo: descrive cosa vuoi e la simulazione lo esegue al momento giusto. Il record contiene solo dati, nessuna logica.

```csharp
using Meitou.Simulation; // SimCommand, CharacterId

sealed record TransformCommand(CharacterId Who) : SimCommand;
```

`SimCommand` ha già una proprietà `required long Tick`, il tick in cui eseguire il comando: il compilatore ti obbliga a impostarla quando lo crei.

### 2.3 Collegare il tasto

- [ ] In `Initialize`, registra l'azione e accoda un comando per ogni personaggio selezionato.

`AddKeyAction` aggiunge una riga nella pagina dei controlli del gioco, dove il tasto si può cambiare. Riceve il nome interno (chiave del salvataggio dei tasti), l'etichetta visibile, la funzione da eseguire e il tasto predefinito. La funzione parte una volta per pressione, solo quando la vista di gioco ha la tastiera: non mentre scrivi in un campo di testo.

```csharp
using Meitou.Game.Host.Input; // Key, Binding, ModKeyContext

c.AddKeyAction("transform", "Trasformazione Saiyan", k =>
{
    foreach (var id in k.Selected)
        k.Enqueue(new TransformCommand(id) { Tick = k.Tick });
}, Binding.Of(Key.U));
```

`k` è un `ModKeyContext`: `k.Selected` sono i `CharacterId` selezionati, `k.Tick` il tick corrente, `k.Enqueue` mette il comando in coda. Qui non filtrare nulla: i controlli li fa la simulazione, che vede lo stato vero.

In pausa il comando resta in coda e parte quando riprendi il gioco.

### 2.4 Ricevere il comando

- [ ] In `SaiyanSystem`, aggiungi `Inputs` e prendi solo i tuoi comandi.

Meitou chiama `Inputs` a ogni tick e passa a tutti i sistemi tutti i comandi di quel tick, anche quelli del gioco. La lista è spesso vuota.

```csharp
using Meitou.Simulation; // World, SimCommand

public void Inputs(World world, IReadOnlyList<SimCommand> commands)
{
    foreach (var command in commands.OfType<TransformCommand>())
    {
        // controlli (2.5), poi applicazione (2.6)
    }
}
```

### 2.5 Controllare il personaggio

- [ ] Scarta il comando se il personaggio non esiste più, non è tuo, non è Saiyan, è morto, oppure ha già `super` o `tired`.

`TryResolveNext` traduce un `CharacterId` nel suo slot e dice `false` se quel personaggio non è più nel mondo. Dallo slot arrivi ai dati.

```csharp
if (!world.Characters.TryResolveNext(command.Who, out int slot)) continue;
if (world.Characters.Cold(slot) is not { IsPlayer: true, Race: { } race, Medical.Dead: false }) continue;

bool isSaiyan = raceIds.Contains(race.StringId);
bool isTransformed = super.On(world, command.Who) is not null;
```

- **`effect.On(world, id)`** restituisce l'effetto attivo su quel personaggio, con `TicksLeft`, oppure `null` se non ce l'ha.
- **Per sapere se è morto usa `Medical.Dead`.** `world.Characters.IsAlive(id)` inganna: dice solo che lo slot è occupato, e un cadavere lo occupa ancora.
- Un personaggio svenuto passa questi controlli. Se non vuoi che si trasformi, usa `Medical.Incapacitated: false`, che copre svenuti e morti.

### 2.6 Applicare l'effetto

- [ ] Applica `super` per 90 secondi.

`Apply` mette l'effetto sul personaggio e fa partire il timer. Quando il tempo finisce, Meitou toglie da solo effetto e bonus.

```csharp
super.Apply(world, command.Who, 90 / World.SecondsPerGameHour);
```

La durata è in **ore di gioco**, non in secondi. `World.SecondsPerGameHour` (circa 109) è quanti secondi a velocità 1x dura un'ora di gioco, quindi la divisione converte 90 secondi. A velocità 2x o 5x passano più in fretta, come tutto il resto.

`Apply` restituisce `false` se il personaggio non è nel mondo.

### 2.7 Verifica

- [ ] In gioco, con `dotnet build` e poi `./prova.sh`:
  - `U` su un Saiyan: lo stato mostra "Super Saiyan" e le statistiche salgono;
  - `U` su Mu, o su tutti e tre insieme: cambiano solo i Saiyan;
  - `U` premuto due volte: il timer non riparte;
  - allo scadere: valori come prima.
- [ ] Commit.

## Tappa 3: sfinimento e salvataggi

**Risultato:** a fine trasformazione arriva "Sfinito" per 180 secondi, e tutto funziona anche dopo salva e carica.

**Problema da risolvere:** Meitou toglie `super` alla scadenza ma non ti avvisa. Devi ricordare chi era trasformato e accorgerti che non lo è più.

### 3.1 Ricordare chi è trasformato

- [ ] In `SaiyanSystem`, tieni l'elenco dei trasformati ed esponilo come `Active`. Aggiungi l'ID quando `Apply` restituisce `true`.

```csharp
using Meitou.Simulation; // CharacterId

volatile CharacterId[] _active = [];
public IReadOnlyList<CharacterId> Active => _active;
```

Nella tappa 4 l'aura leggerà `Active` dal thread dell'interfaccia mentre la simulazione lo cambia. Per questo non modificare mai l'array: creane uno nuovo e assegnalo in un colpo solo, per esempio `_active = [.. _active, id];`. Chi legge vede l'elenco vecchio o quello nuovo, mai uno a metà, e non servono lock.

### 3.2 Accorgersi della fine

- [ ] Aggiungi `SlowWorld` e, per ogni ID in `_active`, decidi se resta, se si è sfinito o se è morto.

`SlowWorld` è l'ultima fase in cui il tuo sistema gira nel tick. I timer degli effetti scalano subito dopo, quindi vedi la scadenza al tick seguente, 1/30 di secondo più tardi.

```csharp
using Meitou.Simulation; // World

public void SlowWorld(World world)
{
    if (_active.Length == 0) return; // gira 30 volte al secondo: esci subito se non c'è nulla da fare
    // per ogni ID: i tre casi qui sotto, poi assegna il nuovo array
}
```

| Caso                               | Cosa fare                                                    |
| ---------------------------------- | ------------------------------------------------------------ |
| morto (`Medical.Dead`)             | `super.Remove(world, id)` ed esce dall'elenco, niente `tired` |
| vivo, `super.On(world, id)` è null | applica `tired` ed esce dall'elenco                          |
| vivo, ha ancora `super`            | resta                                                        |

Controlla la morte per prima. `Remove` toglie subito effetto e bonus, e restituisce `false` se il personaggio non lo aveva.

```csharp
tired.Apply(world, id, 180 / World.SecondsPerGameHour);
super.Remove(world, id);
```

Se il personaggio ha lasciato il mondo, `On` dà `null` e `Apply` dà `false` senza errori: basta toglierlo dall'elenco.

### 3.3 Ricostruire l'elenco dopo un caricamento

- [ ] In `Ready`, riempi `_active` con chi ha già `super`.

Meitou salva gli effetti con il tempo rimasto e li rimette sui personaggi prima di chiamare `Ready`. Il tuo array invece non viene salvato: senza questo passo, dopo un caricamento nessuno riceverebbe lo sfinimento. È lo stesso ciclo sugli slot della tappa 1.

```csharp
if (world.Characters.Cold(slot)?.Stats is { } stats && super.On(stats) is not null)
{
    CharacterId id = world.Characters.IdOf(slot);
}
```

- **`On(stats)`** è la versione di `On` da usare quando hai già i dati del personaggio.
- **`IdOf(slot)`** fa il contrario di `TryResolveNext`: dallo slot al `CharacterId`.

Qui non filtrare per razza: conta solo chi ha l'effetto.

### 3.4 Verifica

- [ ] In gioco:
  - fine trasformazione: compare "Sfinito", la fame corre il doppio e `U` non fa nulla;
  - salva e ricarica a metà trasformazione: riprende dal tempo rimasto e poi arriva lo sfinimento;
  - morte da trasformato: niente sfinimento.
- [ ] Controlla il determinismo. `meitou-tools`, accanto all'eseguibile di Meitou, ricarica un salvataggio tre volte e confronta il mondo tick per tick: trova `Random`, orologio di sistema ed errori tra thread. Usa un salvataggio fatto a metà trasformazione, meglio con almeno 64 personaggi nel mondo: sotto quel numero gli errori tra thread non si vedono.

```bash
KENSHI_PATH=/home/dave/Mount/GameSpace/SteamLibrary/steamapps/common/Kenshi \
  ~/.local/share/Meitou/versions/0.57.0/meitou-tools mod-check \
  ~/.local/share/Meitou-prova-saiyan/save/<salvataggio> \
  --mod /home/dave/Mount/GameSpace/SteamLibrary/steamapps/common/Kenshi/mods/SaiyanMeitou
```

Atteso: `PASS`. Tieni `--mod`: senza, controlla le mod attive nella tua lista normale, e se SaiyanMeitou non c'è il `PASS` non dice nulla su di lei. La riga `running the code of SaiyanMeitou` conferma che l'ha caricata.

- [ ] Commit.

## Tappa 4: aura

**Risultato:** chi è trasformato brilla d'oro.

L'aura è solo grafica: vive sul thread dell'interfaccia, legge `Active` e non tocca la simulazione.

### 4.1 Arrivare al sistema dalla parte grafica

- [ ] In `SaiyanMod`, conserva il riferimento all'ultimo `SaiyanSystem` creato.

La funzione che passi ad `AddSystem` è una factory: Meitou la chiama a ogni partita nuova o caricata, e ogni volta nasce un `SaiyanSystem` diverso. Il campo deve quindi puntare sempre all'ultimo. È `volatile` perché la creazione può avvenire su un altro thread.

```csharp
using Meitou.Simulation; // SystemAnchor

// campo di SaiyanMod
volatile SaiyanSystem? _system;

// in Initialize, al posto della registrazione attuale
c.AddSystem("saiyan", _ => _system = new SaiyanSystem(ids, super, tired, c.Log), SystemAnchor.End);
```

`"saiyan"` è il nome del sistema dentro la mod. `SystemAnchor.End` lo mette dopo i sistemi del gioco in ogni fase.

### 4.2 Accendere l'aura

- [ ] In `Initialize`, registra una funzione per fotogramma che rinnova il bagliore di ogni ID in `Active`.

`AddFrame` chiama la tua funzione a ogni fotogramma, quindi deve essere leggera. `Glow` fa emettere luce a un bersaglio per un certo tempo.

```csharp
using System.Numerics;  // Vector3
using Meitou.Modding;   // GlowTarget

c.AddFrame(_ =>
{
    foreach (var id in _system?.Active ?? [])
        c.Glow(GlowTarget.Character(id), new Vector3(1f, 0.8f, 0.2f), seconds: 1f, strength: 0.5f);
});
```

- **`GlowTarget.Character(id)`**: tutto il personaggio, con vestiti e armi.
- **`Vector3`**: il colore rgb, qui oro.
- **`seconds`**: quanto dura se non la rinnovi, da 0 a 30. Richiamarla prima della scadenza la prolunga senza sfarfallio, quindi quando l'ID esce da `Active` l'aura si spegne da sola entro un secondo.
- **`strength`**: l'intensità, da 0 a 4. È il valore da ritoccare a occhio.

Non decidere chi brilla da `CharacterSnapshot.Effects`: è compilato solo per i personaggi selezionati o ispezionati, e l'aura sparirebbe deselezionando.

### 4.3 Verifica

- [ ] In gioco: aura accesa anche dopo aver deselezionato, spenta a fine trasformazione, assente dopo aver caricato un'altra partita.
- [ ] Commit.

## Fuori dal piano

Seconda forma, sblocco a uccisioni, suoni, particelle e capelli dorati. Per i capelli non ho trovato una funzione pronta in Meitou: serve prima una prova a parte.
