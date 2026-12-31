using Meitou.Data.Fcs;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Combat;
using Meitou.Simulation.Dialogue;
using Meitou.Simulation.Population;

namespace SaiyanMeitou;

// An enemy placed on the map: beating it opens one form for the whole squad. Strength and martial arts are the ones in the fight, transformed:
// martial arts decide who lands the blows. Strength and toughness are low because they set the damage of a blow: with 35 and 100 one blow took 98 of the
// 110 points of a chest. Damage taken makes up for it.
sealed record SaiyanBoss(string Key, string Name, float MartialArts, float Strength, float Toughness, float DamageTaken, int Form, float FormBonus,
    int Unlocks, float X, float Z, string[] Clothes, string Hint, string Greeting, string Accept, string AcceptReply, string Refuse, string RefuseReply, string Defeat)
{
    // in players' saves: do not change them
    public string RecordId => $"boss_{Key}-SaiyanMeitou.mod";
    public string SquadId => $"boss_{Key}_squad-SaiyanMeitou.mod";

    public static readonly SaiyanBoss[] All =
    [
        new("broly", "Broly", MartialArts: 170, Strength: 5, Toughness: 25, DamageTaken: 0.015f, Form: 2, FormBonus: 0.5f, Unlocks: 4, X: -103968, Z: 6912, Clothes: [SaiyanNpcs.Trousers, SaiyanNpcs.Boots],
            Hint: "There is something beyond this. I feel a huge power in Vain.",
            Greeting: "You smell like a Saiyan. The beasts here stopped fighting me long ago.",
            Accept: "Then fight me.", AcceptReply: "Good. Drop the blade, only your fists can reach me.",
            Refuse: "Not today.", RefuseReply: "Come back stronger. I will still be here.",
            Defeat: "So warm... that is not rage. What are you?"),
        new("black", "Goku Black", MartialArts: 185, Strength: 5, Toughness: 25, DamageTaken: 0.012f, Form: 6, FormBonus: 1.5f, Unlocks: 5, X: 86688, Z: 115776, Clothes: [SaiyanNpcs.Shirt, SaiyanNpcs.Trousers, SaiyanNpcs.Boots],
            Hint: "There is something beyond this. I feel a dark power in the Ashlands.",
            Greeting: "Look at this land. Mortals did this to it, and still you ask to be spared.",
            Accept: "I'm not asking.", AcceptReply: "Then let me show you a god's colour.",
            Refuse: "We're leaving.", RefuseReply: "Run. It changes nothing.",
            Defeat: "A mortal... with that light..."),
    ];

    const string Pure = "1535099-Saiyan Race.mod";
    public const string Faction = "boss_faction-SaiyanMeitou.mod";

    static string Id(string name) => $"{name}-SaiyanMeitou.mod";
    static FcsReference Ref(string id, int value = 0) => new(id, value, 0, 0);

    public static void AddTo(ModDataContext c)
    {
        if (c.Data.Find(Pure) is not { } race)
        {
            c.LogError("Saiyan Race is missing: no Broly and no Goku Black");
            return;
        }

        // neutral to everyone, until attacked
        var faction = c.Add(Faction, FcsRecordType.Faction, "Saiyan legends");
        faction.Ints["default relation"] = 0;
        faction.Floats["effect of anger"] = 0; // whoever lost can come back and talk

        Action("boss_talk", "action name", 2);   // walk up and open the conversation
        Action("boss_attack", "action name", 6); // attack, and chase
        var isPlayer = Action("boss_is_player", "condition name", 36);
        isPlayer.Ints["who"] = 1; // the one spoken to

        // the race multiplies the starting skills
        var multiplier = RaceData.From(race, c.Data);
        foreach (var boss in All) boss.Add(c, multiplier);

        FcsRecord Action(string id, string field, int code)
        {
            var action = c.Add(Id(id), FcsRecordType.DialogAction, id);
            action.Ints[field] = code;
            return action;
        }
    }

    void Add(ModDataContext c, RaceData race)
    {
        var stats = c.Add(Id($"boss_{Key}_stats"), FcsRecordType.Stats, Name);
        foreach (var stat in StatsInfo.RecordStats)
        {
            float value = stat switch
            {
                StatsEnumerated.MartialArts => MartialArts / (1 + FormBonus),
                StatsEnumerated.Strength => Strength / (1 + FormBonus),
                StatsEnumerated.Toughness => Toughness,
                _ => 80,
            };
            stats.Floats[StatsInfo.FieldName(stat)!] = value / race.StatMultiplier(stat);
        }

        var who = c.Add(RecordId, FcsRecordType.Character, Name);
        who.Ints["female chance"] = 0;
        who.Ints["stats randomise"] = 0;
        who.References["race"] = [Ref(Pure, 100)];
        who.References["stats"] = [Ref(stats.StringId)];
        who.References["clothing"] = [.. Clothes.Select(item => new FcsReference(item, 1, 100, 0))];
        who.References["dialogue package"] = [Ref(Id($"boss_{Key}_dialogue"))];

        var squad = c.Add(SquadId, FcsRecordType.SquadTemplate, Name);
        squad.Bools["dont multiply"] = true;
        squad.References["leader"] = [Ref(RecordId, 1)];
        squad.References["faction"] = [Ref(Faction)];
        squad.References["AI packages"] = [Ref(SaiyanNpcs.Id("vegeta_ai"))]; // stays where it is

        // on sight of the player they walk up (event 3), then the conversation opens (event 1)
        var sight = Dialogue("sight", Line("sight", "You there.", effect: "boss_talk"));
        sight.References["conditions"] = [Ref(Id("boss_is_player"), 1)];
        sight.Ints["repetition limit"] = 2; // 6 hours

        var talk = Dialogue("talk", Line("greeting", Greeting, null,
            Line("accept", Accept, null, Line("accept_reply", AcceptReply, "boss_attack")),
            Line("refuse", Refuse, null, Line("refuse_reply", RefuseReply))));

        foreach (string choice in (string[])["accept", "refuse"]) lines[choice].Ints["speaker"] = 1; // the player

        c.Add(Id($"boss_{Key}_dialogue"), FcsRecordType.DialoguePackage, Name).References["dialogs"] = [Ref(sight.StringId, 3), Ref(talk.StringId, 1)];

        FcsRecord Dialogue(string id, FcsRecord line)
        {
            var root = c.Add(Id($"boss_{Key}_{id}"), FcsRecordType.Dialogue, $"{Name}: {id}");
            root.Bools["monologue"] = true;
            Always(root);
            root.References["lines"] = [Ref(line.StringId)];
            return root;
        }

        FcsRecord Line(string id, string text, string? effect = null, params FcsRecord[] next)
        {
            var line = lines[id] = c.Add(Id($"boss_{Key}_line_{id}"), FcsRecordType.DialogueLine, $"{Name}: {id}");
            line.Strings["text0"] = text;
            Always(line);
            if (effect is not null) line.References["effects"] = [Ref(Id(effect))];
            if (next.Length > 0) line.References["lines"] = [.. next.Select(n => Ref(n.StringId))];
            return line;
        }

        static void Always(FcsRecord record) => record.Ints["chance permanent"] = record.Ints["chance temporary"] = 100;
    }

    readonly Dictionary<string, FcsRecord> lines = [];
}

// Watches the bosses: what they wear, who brings them down, what that opens.
sealed class BossSystem(IReadOnlyDictionary<string, SaiyanRace> races, StatusEffect[] guard, PopulationData data, Action<string> log)
    : ITickSystem, ICombatHitObserver, IModSaveData, IStateHashed
{
    const int LastWords = 5 * 30; // ticks between the fall and the death

    const int ReturnHours = 72; // one that others killed is back after this long

    readonly bool[] _beaten = new bool[SaiyanBoss.All.Length];

    // the game hour from which each may be on the map
    readonly int[] _returns = new int[SaiyanBoss.All.Length];

    // the ones in a fight now: SaiyanSystem transforms them
    readonly List<CharacterId> _fighting = [];
    public IReadOnlyList<CharacterId> Fighting => _fighting;

    // since when each lies beaten, in ticks
    readonly Dictionary<CharacterId, long> _down = [];

    const int FightTicks = 5 * 60 * 30; // a fall this long after the squad's last blow is not theirs

    // the last of the player's side to hurt each boss, and when. Not saved: a boss that lies beaten in a save gets up again
    readonly Dictionary<CharacterId, (CharacterId By, long Tick)> _hurt = [];

    public bool Opened(int form) => Array.FindIndex(SaiyanBoss.All, b => b.Unlocks == form) is var i && (i < 0 || _beaten[i]);
    public static SaiyanBoss? Holding(int form) => SaiyanBoss.All.FirstOrDefault(b => b.Unlocks == form);

    public static bool Is(World world, CharacterId id) => world.Characters.TryResolveNext(id, out int slot) && Of(world.Characters.Cold(slot)) >= 0;

    static int Of(CharacterCold? who) => who is { IsPlayer: false } ? Array.FindIndex(SaiyanBoss.All, b => b.RecordId == who.RecordId) : -1;

    // the world may not change here: it only writes down
    public void HitResolved(World world, in CombatHit hit)
    {
        if (!world.Characters.TryResolveNext(hit.Victim, out int slot) || Of(world.Characters.Cold(slot)) < 0) return;
        if (world.Characters.TryResolveNext(hit.Attacker, out int by) && world.Characters.Cold(by) is { IsPlayer: true })
            _hurt[hit.Victim] = (hit.Attacker, world.Tick);
    }

    public void SlowWorld(World world)
    {
        if (world.Tick % 300 == 0)
            for (int i = 0; i < _beaten.Length; i++)
                if (!_beaten[i] && world.GameHours >= _returns[i] && SaiyanBoss.All[i] is var b)
                    SaiyanNpcSystem.Place(world, data, b.SquadId, SaiyanBoss.Faction, new(b.X, b.Z));

        _fighting.Clear();
        for (int slot = 0; slot < world.Characters.HighWater; slot++)
        {
            if (Of(world.Characters.Cold(slot)) is not (>= 0 and var boss)) continue;

            var who = world.Characters.Cold(slot)!;
            CharacterId id = world.Characters.IdOf(slot);
            bool ours = _hurt.TryGetValue(id, out var hurt) && (_down.ContainsKey(id) || world.Tick - hurt.Tick <= FightTicks);

            if (who.Medical is not { } medical) continue;
            if (medical.Dead)
            {
                if (ours) Beat(world, boss, hurt.By);
                // without the tag the body no longer holds the place on the map
                if (world.Platoons.FindByTag(SaiyanNpcSystem.ModId, SaiyanBoss.All[boss].SquadId) is { } squad && squad.SquadId == who.SquadId)
                {
                    squad.ModTags.Remove(SaiyanNpcSystem.ModId);
                    _returns[boss] = (int)world.GameHours + ReturnHours;
                }
                Forget(id);
                continue;
            }

            if (guard[boss].On(world, id) is null) guard[boss].Apply(world, id, 1); // an hour at a time: it leaves one who is recruited

            if (!medical.Unconscious)
            {
                _down.Remove(id);
                if (who.InCombat) _fighting.Add(id);
                continue;
            }
            // knocked out by a beast: they get up again
            if (!ours) continue;

            if (_down.TryAdd(id, world.Tick)) world.SystemOf<DialogueSystem>()?.Say(world, id, SaiyanBoss.All[boss].Defeat, LastWords / 30f);
            // with their toughness they would never bleed to death
            else if (world.Tick - _down[id] >= LastWords) medical.Kill();
        }
    }

    void Beat(World world, int boss, CharacterId by)
    {
        if (_beaten[boss]) return;
        _beaten[boss] = true;
        log($"{SaiyanBoss.All[boss].Name} was beaten");

        // the winner says it, or the first Saiyan standing if the winner is none
        CharacterId speaker = Speaks(world, by) ? by : Enumerable.Range(0, world.Characters.HighWater).Select(world.Characters.IdOf).FirstOrDefault(id => Speaks(world, id));
        if (Speaks(world, speaker)) world.SystemOf<DialogueSystem>()?.Say(world, speaker, "Something changed in us. We can go further.");
    }

    bool Speaks(World world, CharacterId id) =>
        world.Characters.TryResolveNext(id, out int slot)
        && world.Characters.Cold(slot) is { IsPlayer: true, Medical.Incapacitated: false, Race: { } race } && races.ContainsKey(race.StringId);

    void Forget(CharacterId id)
    {
        _down.Remove(id);
        _hurt.Remove(id);
    }

    public void Write(Stream stream)
    {
        using var writer = new StreamWriter(stream, leaveOpen: true);
        writer.Write(string.Join(' ', SaiyanBoss.All.Select((b, i) => _beaten[i] ? b.Key : $"{b.Key}@{_returns[i]}")));
    }

    public void Read(Stream stream)
    {
        using var reader = new StreamReader(stream, leaveOpen: true);
        string[] keys = reader.ReadToEnd().Split(' ');
        for (int i = 0; i < _beaten.Length; i++)
        {
            string key = SaiyanBoss.All[i].Key;
            _beaten[i] = keys.Contains(key);
            _returns[i] = keys.FirstOrDefault(k => k.StartsWith(key + "@")) is { } hour && int.TryParse(hour[(key.Length + 1)..], out int at) ? at : 0;
        }
    }

    public void Hash(ref StateHasher hasher)
    {
        foreach (bool beaten in _beaten) hasher.Add(beaten ? 1 : 0);
        foreach (int hour in _returns) hasher.Add(hour);
    }
}
