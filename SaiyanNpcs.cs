using System.Numerics;
using Meitou.Data.Fcs;
using Meitou.Data.Gameplay.Bodies;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;
using Meitou.Simulation.Combat;
using Meitou.Simulation.Dialogue;
using Meitou.Simulation.Factions;
using Meitou.Simulation.Population;

namespace SaiyanMeitou;

// The Saiyans this mod puts in the world: two kinds of roaming squads, hostile to everyone, and Vegeta.
static class SaiyanNpcs
{
    // in players' saves: do not change them
    public static string Id(string name) => $"npc_{name}-SaiyanMeitou.mod";
    public static readonly string Vegeta = Id("vegeta");

    // at or below this share of health the enemy goes to this form. A record that is not here never transforms
    static readonly Dictionary<string, (float Health, int Form)[]> Rises = new()
    {
        [Id("captain")] = [(1, 1)],
        [Id("elite")] = [(1, 1)],
        [Id("elite_captain")] = [(1, 1), (0.5f, 2)],
        [Vegeta] = [(1, 1), (0.5f, 2)],
        [SaiyanBoss.All[0].RecordId] = [(1, SaiyanBoss.All[0].Form)],
        [SaiyanBoss.All[1].RecordId] = [(1, SaiyanBoss.All[1].Form)],
    };

    public static int FormAt(string? record, float health) =>
        record is not null && Rises.TryGetValue(record, out var rises) ? rises.Where(r => health <= r.Health).Max(r => (int?)r.Form) ?? 0 : 0;

    // the hairstyle of each one until recruited; the others get one of the races' own
    public static readonly Dictionary<string, string> Hair = new()
    {
        [Vegeta] = SaiyanHair.Id("vegeta"),
        [SaiyanBoss.All[0].RecordId] = SaiyanHair.Id("broly"),
        [SaiyanBoss.All[1].RecordId] = SaiyanHair.Id("goku"),
    };

    // the squads that stand at one point of the map, one of each in every game
    public static readonly (string Squad, string Leader, string Faction, Vector2 At)[] Places =
    [
        (Id("vegeta_squad"), Vegeta, Id("vegeta_faction"), new(-84000, 18000)) // east of Admag, in Stenn Desert
    ];

    public const int StandingCode = 1100; // the dialogue condition: what Vegeta thinks of who speaks to him
    public const int Stranger = 0, Challenger = 1, Winner = 2, SuperWinner = 3;

    const string Pure = "1535099-Saiyan Race.mod";
    const string Sandals = "557-gamedata.base", ChestPlate = "2156-gamedata.base";
    public const string Boots = "549-gamedata.base", Trousers = "2305-clothes_v1.mod", Shirt = "2214-gamedata.base";
    const string AttackEnemies = "197-gamedata.base", ProtectAllies = "957-gamedata.base", Medic = "1360-gamedata.base", ShortPatrol = "2672-gamedata.base";

    static FcsReference Ref(string id, int a = 0, int b = 0) => new(id, a, b, 0);

    public static void AddTo(ModDataContext c)
    {
        if (c.Data.Find(Pure) is not { } race)
        {
            c.LogError("Saiyan Race is missing: no enemy Saiyans");
            return;
        }
        var multipliers = RaceData.From(race, c.Data);

        var raiders = c.Add(Id("raiders_faction"), FcsRecordType.Faction, "Saiyan Raiders");
        raiders.Ints["default relation"] = -100;
        raiders.Ints["fundamental type"] = 8; // bandits

        Person("warrior", "Saiyan Warrior", 40, Shirt, Trousers, Sandals);
        Person("captain", "Saiyan Captain", 55, ChestPlate, Trousers, Boots);
        Person("elite", "Saiyan Elite", 70, ChestPlate, Trousers, Boots);
        Person("elite_captain", "Saiyan Elite Captain", 75, ChestPlate, Shirt, Trousers, Boots);

        Squad("raiders", "Saiyan Raiders", "captain", "raiders_faction", ShortPatrol).References["squad"] = [Ref(Id("warrior"), 2, 3)];
        Squad("elites", "Saiyan Elite", "elite_captain", "raiders_faction", ShortPatrol).References["squad"] = [Ref(Id("elite"), 1, 2)];

        // about one roaming squad in twenty of each region
        Roam("raiders", "51287-rebirth.mod", 8);   // Stenn Desert
        Roam("raiders", "51359-rebirth.mod", 6);   // Spider Plains
        Roam("raiders", "55621-rebirth.mod", 23);  // The Great Desert
        Roam("elites", "48462-Newwworld.mod", 11); // Ashlands
        Roam("elites", "55939-rebirth.mod", 7);    // Sonorous Dark
        Roam("elites", "65823-rebirth.mod", 4);    // The Pits

        AddVegeta();

        FcsRecord Person(string id, string name, float skill, params string[] clothes)
        {
            var stats = c.Add(Id(id + "_stats"), FcsRecordType.Stats, name);
            foreach (var stat in StatsInfo.RecordStats)
                stats.Floats[StatsInfo.FieldName(stat)!] = skill / multipliers.StatMultiplier(stat); // the game multiplies them again

            var who = c.Add(Id(id), FcsRecordType.Character, name);
            who.Ints["stats randomise"] = 5;
            who.Ints["female chance"] = 50;
            who.Ints["armour grade"] = 2;
            who.References["race"] = [Ref(Pure, 100)];
            who.References["stats"] = [Ref(stats.StringId)];
            who.References["clothing"] = [.. clothes.Select(item => Ref(item, 1, 100))];
            return who;
        }

        FcsRecord Squad(string id, string name, string leader, string faction, string package)
        {
            var squad = c.Add(Id(id), FcsRecordType.SquadTemplate, name);
            squad.References["leader"] = [Ref(Id(leader), 1)];
            squad.References["faction"] = [Ref(Id(faction))];
            squad.References["AI packages"] = [Ref(package)];
            return squad;
        }

        void Roam(string squad, string region, int weight)
        {
            if (c.Data.Find(region) is null)
            {
                c.LogError($"Region {region} is missing: no Saiyans there");
                return;
            }
            var refs = c.Edit(region).References;
            refs["homeless spawns"] = [.. refs.TryGetValue("homeless spawns", out var others) ? others : [], Ref(Id(squad), weight)];
        }

        void AddVegeta()
        {
            var faction = c.Add(Id("vegeta_faction"), FcsRecordType.Faction, "Saiyan Prince");
            faction.Ints["default relation"] = 0;
            faction.Ints["fundamental type"] = 9;
            faction.Floats["effect of anger"] = 0; // a duel is not a war

            // stays where he is
            var stay = c.Add(Id("vegeta_ai"), FcsRecordType.AiPackage, "Vegeta");
            stay.References["Leader AI Goals"] = [Ref(AttackEnemies, 0, 100), Ref(ProtectAllies, 0, 100), Ref(Medic, 0, 100)];

            var who = Person("vegeta", "Vegeta", 85, ChestPlate, Shirt, Trousers, Boots);
            who.Ints["stats randomise"] = 0;
            who.Ints["female chance"] = 0;
            who.Bools["unique"] = true;
            who.References["dialogue package"] = [Ref(Id("vegeta_dialogue"))];

            Squad("vegeta_squad", "Vegeta", "vegeta", "vegeta_faction", stay.StringId).Bools["dont multiply"] = true;

            Action("vegeta_attack", "action name", 6);
            Action("vegeta_join", "action name", 18);
            Action("vegeta_standing", "condition name", StandingCode).Ints["who"] = 1; // the one spoken to

            var talk = c.Add(Id("vegeta_talk"), FcsRecordType.Dialogue, "Vegeta");
            talk.Bools["monologue"] = true;
            Always(talk);
            talk.References["lines"] =
            [
                Greeting("stranger", Stranger, "Don't waste my time. I only speak to Saiyans."),
                Greeting("challenger", Challenger, "Another Saiyan, out here? You call that a power level?",
                    Reply("fight", "Fight me and find out.", Line("fight_answer", "Finally, something worth my time. Come!", "vegeta_attack")),
                    Reply("leave", "Not today.", Line("leave_answer", "Hmph. Come back when you find your courage.", null))),
                Greeting("winner", Winner, "You got lucky. I will never follow a Saiyan who can't even become a Super Saiyan."),
                Greeting("super", SuperWinner, "Tch. So you did reach it. You fight like a true Saiyan.",
                    Reply("join", "Fight at my side.", Line("join_answer", "Fine. But only until I surpass you.", "vegeta_join")),
                    Reply("part", "Go your own way.", Line("part_answer", "I was not asking for your permission.", null))),
            ];
            c.Add(Id("vegeta_dialogue"), FcsRecordType.DialoguePackage, "Vegeta").References["dialogs"] = [Ref(talk.StringId, 1)]; // event 1: spoken to
        }

        FcsRecord Action(string id, string field, int code)
        {
            var action = c.Add(Id(id), FcsRecordType.DialogAction, id);
            action.Ints[field] = code;
            return action;
        }

        FcsRecord Line(string id, string text, string? effect, params FcsRecord[] next)
        {
            var line = c.Add(Id("vegeta_line_" + id), FcsRecordType.DialogueLine, "Vegeta: " + id);
            line.Strings["text0"] = text;
            Always(line);
            if (effect is not null) line.References["effects"] = [Ref(Id(effect))];
            if (next.Length > 0) line.References["lines"] = [.. next.Select(n => Ref(n.StringId))];
            return line;
        }

        FcsReference Greeting(string id, int standing, string text, params FcsRecord[] replies)
        {
            var line = Line(id, text, null, replies);
            line.References["conditions"] = [Ref(Id("vegeta_standing"), standing)];
            return Ref(line.StringId);
        }

        FcsRecord Reply(string id, string text, FcsRecord answer)
        {
            var line = Line(id, text, null, answer);
            line.Ints["speaker"] = 1; // the player
            return line;
        }

        static void Always(FcsRecord record) => record.Ints["chance permanent"] = record.Ints["chance temporary"] = 100;
    }
}

// Puts the unique Saiyans on the map, gives them their hairstyle, and remembers who beat Vegeta.
sealed class SaiyanNpcSystem(PopulationData data) : ICombatHitObserver, ICharacterLoadedObserver
{
    public const string ModId = "saiyan.meitou";
    const string Beaten = "saiyan.meitou.beaten";

    // observers may not change the world: SlowWorld does the rest
    readonly List<CharacterId> _beaten = [], _loaded = [];

    // each Vegeta that fought the player, and the player's faction. Not saved: after a load the next fight settles it
    readonly Dictionary<CharacterId, int> _fought = [];

    public static bool WasBeaten(World world, CharacterId id) => world.CharacterTags.Get(id, Beaten) is not null;

    public void SlowWorld(World world)
    {
        foreach (var id in _beaten)
            if (Cold(world, id) is not null) world.CharacterTags.Set(id, Beaten, "1");
        _beaten.Clear();

        foreach (var id in _loaded) GiveHair(world, id);
        _loaded.Clear();

        if (world.Tick % 10 == 0) EndDuels(world);
        if (world.Tick % 300 == 0) Place(world);
    }

    // also in games that began without the mod. No walkable point, or the data not ready: it tries again
    void Place(World world)
    {
        foreach (var (squad, leader, faction, at) in SaiyanNpcs.Places)
        {
            // met, recruited or dead; or placed and never met
            if (world.Uniques.Find(leader) is null) Place(world, data, squad, faction, at);
        }
    }

    // does nothing while the squad is there
    public static void Place(World world, PopulationData data, string squad, string faction, Vector2 at)
    {
        if (world.Platoons.FindByTag(ModId, squad) is not null) return;

        if (data.FactionIndex(faction) is not (>= 0 and var side)) return; // Saiyan Race is missing

        // the game refuses a squad without a home: the nearest place on the map
        int home = data.Sites.MinBy(s => Vector2.DistanceSquared(new(s.Position.X, s.Position.Z), at))!.Index;
        int id = world.SystemOf<PopulationSystem>()?.SpawnPlatoon(world, side, squad, home, at, 0, 500, 0) ?? -1;
        if (world.Platoons.Find(id) is not { } platoon) return;
        platoon.ModTags[ModId] = squad;
        PopulationSystem.HoldPlatoon(world, id, ModId, true);
    }

    public void Loaded(World world, in CharacterLoaded notice) => _loaded.Add(notice.Character);

    void GiveHair(World world, CharacterId id)
    {
        if (Cold(world, id) is not { IsPlayer: false, Appearance.Loadout.Appearance.Record: { } body } who) return;
        if (who.RecordId is null || !SaiyanNpcs.Hair.TryGetValue(who.RecordId, out string? style)) return;
        if (body.Strings.TryGetValue(SaiyanSystem.HairStyle, out string? now) && now == style) return;

        // black hair and no beard
        body.Strings[SaiyanSystem.HairStyle] = style;
        body.Strings["beard"] = "2722-gamedata.base";
        body.Floats["Hair Saturation"] = body.Floats["Hair Brightness"] = 0;
        CharacterRefresh.Refresh(data, who, CharacterRefreshKind.Look);
    }

    // someone fell in a fight between Vegeta and the player
    public void HitResolved(World world, in CombatHit hit)
    {
        if (hit.VictimWasIncapacitated || Cold(world, hit.Victim) is not { Medical: { Unconscious: true, Dead: false } } victim || Cold(world, hit.Attacker) is not { } attacker) return;

        if (IsVegeta(victim) && attacker.IsPlayer)
        {
            _beaten.Add(hit.Victim);
            _fought[hit.Victim] = attacker.Faction;
        }
        else if (IsVegeta(attacker) && victim.IsPlayer) _fought[hit.Attacker] = victim.Faction;
    }

    // Kenshi's squads stay enemies for hours after a fight: a duel ends when Vegeta stands and nobody fights him
    void EndDuels(World world)
    {
        foreach (var (vegeta, player) in _fought.ToArray())
        {
            if (Cold(world, vegeta) is not { Medical: { Dead: false } medical } who || world.SystemOf<DialogueSystem>() is not { } dialogue)
            {
                _fought.Remove(vegeta);
                continue;
            }
            if (who.InCombat && !medical.Unconscious) continue;
            if (!medical.Unconscious) _fought.Remove(vegeta);

            world.Characters.TryResolveNext(vegeta, out int slot);
            for (int i = 0; i < world.Characters.HighWater; i++)
            {
                if (world.Characters.Cold(i) is not { IsPlayer: true } other || other.Faction != player) continue;
                dialogue.Forgive(world, slot, world.Characters.IdOf(i));
                dialogue.Forgive(world, i, vegeta);
            }
        }
    }

    static CharacterCold? Cold(World world, CharacterId id) => world.Characters.TryResolveNext(id, out int slot) ? world.Characters.Cold(slot) : null;

    static bool IsVegeta(CharacterCold who) => !who.IsPlayer && who.RecordId == SaiyanNpcs.Vegeta;
}
