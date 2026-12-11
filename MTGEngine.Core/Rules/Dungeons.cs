namespace MTGEngine.Core;

/// <summary>
/// Venture into the dungeon: a player enters the first room of a dungeon or advances to the next, choosing the branch,
/// and the room's effect happens; leaving the last room completes the dungeon. One dungeon is modelled, Lost Mine of
/// Phandelver (the dungeon cards aren't in the corpus), so every venture is into it, whatever the card names.
/// </summary>
public sealed partial class Game
{
    public const string LostMineOfPhandelver = "Lost Mine of Phandelver";
    public const string TombOfAnnihilation = "Tomb of Annihilation";

    /// <summary>The rooms of Lost Mine of Phandelver by number: name, and the rooms it leads to (none from the last).</summary>
    static readonly (string Name, int[] Next)[] _lostMine =
    [
        ("", []),
        ("Cave Entrance", [2, 3]),
        ("Goblin Lair", [4, 5]),
        ("Mine Tunnels", [5, 6]),
        ("Storeroom", [7]),
        ("Dark Pool", [7]),
        ("Fungi Cavern", [7]),
        ("Temple of Dumathoin", []),
    ];

    /// <summary>The rooms of Tomb of Annihilation by number: name, and the rooms it leads to (none from the last).</summary>
    static readonly (string Name, int[] Next)[] _tomb =
    [
        ("", []),
        ("Trapped Entrance", [2, 3]),
        ("Veils of Fear", [4]),
        ("Oubliette", [5]),
        ("Sandfall Cell", [5]),
        ("Cradle of the Death God", []),
    ];

    public static string DungeonRoomName(int room, string dungeon = null)
    {
        var rooms = dungeon == TombOfAnnihilation ? _tomb : _lostMine;
        return room > 0 && room < rooms.Length ? rooms[room].Name : null;
    }

    /// <summary>Ventures into the dungeon for <paramref name="player"/>: into the first room, or on to a next room of their choice, whose effect happens.</summary>
    public void Venture(PlayerId player, EffectContext ctx)
    {
        if (Barred(player, "VentureMoreThanOne") && State.ThisTurnEventList.OfType<Ventured>().Any(x => x.Player == player))
            return;
        var p = State.Player(player);
        var current = p.DungeonRoom;
        var dungeon = current == 0
            ? (Decide(new ChooseOne(player, "Choose a dungeon", [LostMineOfPhandelver, TombOfAnnihilation])).Index == 1 ? TombOfAnnihilation : LostMineOfPhandelver)
            : (p.Dungeon ?? LostMineOfPhandelver);
        var rooms = dungeon == TombOfAnnihilation ? _tomb : _lostMine;
        var options = current == 0 ? [1] : rooms[current].Next;
        if (options.Length == 0)
            return;
        var room = options.Length == 1 ? options[0]
            : options[Math.Clamp(Decide(new ChooseOne(player, "Venture into the dungeon", options.Select(x => rooms[x].Name).ToImmutableList())).Index, 0, options.Length - 1)];
        Emit(new Ventured(player, room, dungeon));
        var roomTimes = 1 + Characteristics.ActiveStatics(State).Count(x => x.Source.Controller == player && x.Effect is AdditionalTriggers { Event: "DungeonRoom" });
        for (var i = 0; i < roomTimes; i++)
        {
            if (dungeon == TombOfAnnihilation)
                EnterTombRoom(player, room);
            else
                EnterRoom(player, room, ctx);
        }
        if (rooms[room].Next.Length == 0)
            Emit(new DungeonCompleted(player, dungeon));
    }

    void EnterTombRoom(PlayerId player, int room)
    {
        switch (room)
        {
            case 1: // Trapped Entrance: Each player loses 1 life.
                foreach (var each in State.PlayersInGame.ToList())
                    ChangeLife(each, -1, "Trapped Entrance");
                break;
            case 2: // Veils of Fear: Each player loses 2 life unless they discard a card.
                foreach (var each in State.PlayersInGame.ToList())
                {
                    var hand = State.Player(each).Hand.Select(TargetRef.Of).ToImmutableList();
                    if (hand.Count > 0 && Decide(new YesNo(each, "Discard a card to avoid losing 2 life (Veils of Fear)?")).Yes
                        && Decide(new ChooseTargets(each, "Discard a card (Veils of Fear)", hand, 1, 1)).FirstOffered(hand, hand[0]) is { IsObject: true } disc)
                        Discard(each, disc.Object.Value);
                    else
                        ChangeLife(each, -2, "Veils of Fear");
                }
                break;
            case 3: // Oubliette: Discard a card, sacrifice a creature, sacrifice an artifact, and sacrifice a land.
            {
                var hand = State.Player(player).Hand.Select(TargetRef.Of).ToImmutableList();
                if (hand.Count > 0 && Decide(new ChooseTargets(player, "Discard a card (Oubliette)", hand, 1, 1)).FirstOffered(hand, hand[0]) is { IsObject: true } disc)
                    Discard(player, disc.Object.Value);
                foreach (var type in new[] { "Creature", "Artifact", "Land" })
                {
                    var owned = State.Battlefield.Where(x => x.Controller == player && Characteristics.Of(State, x).Types.Contains(type)).Select(x => TargetRef.Of(x.Id)).ToImmutableList();
                    if (owned.Count > 0 && Decide(new ChooseTargets(player, $"Sacrifice a {type.ToLowerInvariant()} (Oubliette)", owned, 1, 1)).FirstOffered(owned, owned[0]) is { IsObject: true } sac)
                        Sacrifice(player, sac.Object.Value);
                }
                break;
            }
            case 4: // Sandfall Cell: Each player loses 2 life unless they sacrifice a creature, artifact, or land of their choice.
                foreach (var each in State.PlayersInGame.ToList())
                {
                    var owned = State.Battlefield.Where(x => x.Controller == each && Characteristics.Of(State, x).Types.Any(t => t is "Creature" or "Artifact" or "Land")).Select(x => TargetRef.Of(x.Id)).ToImmutableList();
                    if (owned.Count > 0 && Decide(new YesNo(each, "Sacrifice a creature, artifact, or land to avoid losing 2 life (Sandfall Cell)?")).Yes
                        && Decide(new ChooseTargets(each, "Sacrifice a creature, artifact, or land (Sandfall Cell)", owned, 1, 1)).FirstOffered(owned, owned[0]) is { IsObject: true } sac)
                        Sacrifice(each, sac.Object.Value);
                    else
                        ChangeLife(each, -2, "Sandfall Cell");
                }
                break;
            case 5: // Cradle of the Death God: Create The Atropal, a legendary 4/4 black God Horror creature token with deathtouch.
                CreateToken(new TokenSpec(Name: "The Atropal", Types: ["Creature"], Subtypes: ["God", "Horror"], Colors: ["Black"], Power: new Fixed(4), Toughness: new Fixed(4), Keywords: [new KeywordInstance("Deathtouch")], Legendary: true), player);
                break;
        }
    }

    void EnterRoom(PlayerId player, int room, EffectContext ctx)
    {
        switch (room)
        {
            case 1:
                KeywordActions.Scry(this, player, 1, toGraveyard: false);
                break;
            case 2:
                CreateToken(new TokenSpec(Types: ["Creature"], Subtypes: ["Goblin"], Colors: ["Red"], Power: new Fixed(1), Toughness: new Fixed(1)), player);
                break;
            case 3:
                CreateToken(new TokenSpec(Predefined: "Treasure"), player);
                break;
            case 4:
                if (ChooseCreature(player, "Choose a target creature to put a +1/+1 counter on") is { } grown)
                    Emit(new CountersChanged(grown, "+1/+1", 1));
                break;
            case 5:
                foreach (var opponent in State.OpponentsOf(player).ToList())
                    ChangeLife(opponent, -1, "Dark Pool");
                ChangeLife(player, 1, "Dark Pool");
                break;
            case 6:
                if (ChooseCreature(player, "Choose a target creature to get -4/-0") is { } weakened)
                    Emit(new TemporaryEffectAdded(new TemporaryEffect(weakened, -4, 0, [], State.Turn)));
                break;
            case 7:
                Draw(player, 1);
                break;
        }
    }

    /// <summary>The pile the chooser (the controller unless "of an opponent's choice") picks of the two separated before (bindings "#pile1" and "#pile2"); the other becomes "the rest".</summary>
    public ImmutableList<ObjectId> ChoosePile(EffectContext ctx, PlayerId? chooser = null)
    {
        if (ctx.Bindings is null || !ctx.Bindings.TryGetValue("#pile1", out var first) || !ctx.Bindings.TryGetValue("#pile2", out var second))
            return [];
        string Describe(ImmutableList<TargetRef> pile) => pile.Count == 0 ? "(no cards)" : string.Join(", ", pile.Select(x => x.IsObject ? State.Object(x.Object.Value)?.Card.Name ?? "?" : x.ToString()));
        var pick = Decide(new ChooseOne(chooser ?? ctx.Controller, "Choose a pile", [Describe(first), Describe(second)])).Index;
        var chosen = pick == 1 ? second : first;
        ctx.Bindings["#rest"] = pick == 1 ? first : second;
        return chosen.Where(x => x.IsObject).Select(x => x.Object.Value).ToImmutableList();
    }

    ObjectId? ChooseCreature(PlayerId player, string prompt)
    {
        var candidates = State.Battlefield.Where(x => Characteristics.Of(State, x).IsCreature).Select(x => TargetRef.Of(x.Id)).ToImmutableList();
        if (candidates.Count == 0)
            return null;
        return (Decide(new ChooseTargets(player, prompt, candidates, 1, 1)).FirstOffered(candidates, candidates[0])).Object;
    }
}
