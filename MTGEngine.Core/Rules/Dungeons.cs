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
    public const string Undercity = "Undercity";

    /// <summary>The rooms of Undercity by number, the dungeon of the initiative (it can be ventured into only by taking it or holding it).</summary>
    static readonly (string Name, int[] Next)[] _undercity =
    [
        ("", []),
        ("Secret Entrance", [2, 3]),
        ("Forge", [4, 5]),
        ("Lost Well", [5, 6]),
        ("Trap!", [7]),
        ("Arena", [7, 8]),
        ("Stash", [8]),
        ("Archives", [9]),
        ("Catacombs", [9]),
        ("Throne of the Dead Three", []),
    ];

    static (string Name, int[] Next)[] RoomsOf(string dungeon) =>
        dungeon == TombOfAnnihilation ? _tomb : dungeon == Undercity ? _undercity : _lostMine;

    /// <summary>"You take the initiative": <paramref name="player"/> takes it from whoever has it, and ventures into Undercity (725.2, also when they had it).</summary>
    internal void TakeInitiative(PlayerId player, EffectContext ctx)
    {
        Emit(new TookInitiative(player));
        Venture(player, ctx, undercity: true);
    }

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
        var rooms = RoomsOf(dungeon);
        return room > 0 && room < rooms.Length ? rooms[room].Name : null;
    }

    /// <summary>
    /// Ventures into the dungeon for <paramref name="player"/>: into the first room, or on to a next room of their choice, whose
    /// effect happens. Venturing into Undercity (the initiative) enters it when not in a dungeon, and else goes on in the one
    /// they're in.
    /// </summary>
    public void Venture(PlayerId player, EffectContext ctx, bool undercity = false)
    {
        if (Barred(player, "VentureMoreThanOne") && State.ThisTurnEventList.OfType<Ventured>().Any(x => x.Player == player))
            return;
        var p = State.Player(player);
        var current = p.DungeonRoom;
        var dungeon = current == 0 && undercity ? Undercity
            : current == 0
            ? (Decide(new ChooseOne(player, "Choose a dungeon", [LostMineOfPhandelver, TombOfAnnihilation])).Index == 1 ? TombOfAnnihilation : LostMineOfPhandelver)
            : (p.Dungeon ?? LostMineOfPhandelver);
        var rooms = RoomsOf(dungeon);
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
            else if (dungeon == Undercity)
                EnterUndercityRoom(player, room);
            else
                EnterRoom(player, room, ctx);
        }
        if (rooms[room].Next.Length == 0)
            Emit(new DungeonCompleted(player, dungeon));
    }

    void EnterUndercityRoom(PlayerId player, int room)
    {
        switch (room)
        {
            case 1: // Secret Entrance: Search your library for a basic land card, reveal it, put it into your hand, then shuffle.
            {
                var basics = State.Player(player).Library.Where(id => State.Object(id) is { } card && card.Card.IsLand && card.Card.Supertypes.Contains("Basic")).Select(TargetRef.Of).ToImmutableList();
                if (basics.Count > 0 && Decide(new ChooseTargets(player, "Search for a basic land card (Secret Entrance)", basics, 0, 1)).FirstOffered(basics, basics[0]) is { IsObject: true } found)
                    MoveToZone(found.Object.Value, Zone.Hand);
                Shuffle(player);
                break;
            }
            case 2: // Forge: Put two +1/+1 counters on target creature.
                if (ChooseCreature(player, "Choose a target creature to put two +1/+1 counters on (Forge)") is { } forged)
                    Emit(new CountersChanged(forged, "+1/+1", 2));
                break;
            case 3: // Lost Well: Scry 2.
                KeywordActions.Scry(this, player, 2, toGraveyard: false);
                break;
            case 4: // Trap!: Target player loses 5 life.
            {
                var players = State.PlayersInGame.Select(TargetRef.Of).ToImmutableList();
                var opponent = State.OpponentsOf(player).Select(TargetRef.Of).DefaultIfEmpty(players[0]).First();
                if (Decide(new ChooseTargets(player, "Choose a target player to lose 5 life (Trap!)", players, 1, 1)).FirstOffered(players, opponent) is { IsPlayer: true } trapped)
                    ChangeLife(trapped.Player.Value, -5, "Trap!");
                break;
            }
            case 5: // Arena: Goad target creature.
                if (ChooseCreature(player, "Choose a target creature to goad (Arena)") is { } goaded)
                    Emit(new TemporaryEffectAdded(new TemporaryEffect(goaded, 0, 0, [], Interpreter.UntilNextTurnOf(player), Restrictions: ["MustAttack", "Goaded"])));
                break;
            case 6: // Stash: Create a Treasure token.
                CreateToken(new TokenSpec(Predefined: "Treasure"), player);
                break;
            case 7: // Archives: Draw a card.
                Draw(player, 1);
                break;
            case 8: // Catacombs: Create a 4/1 black Skeleton creature token with menace.
                CreateToken(new TokenSpec(Types: ["Creature"], Subtypes: ["Skeleton"], Colors: ["Black"], Power: new Fixed(4), Toughness: new Fixed(1), Keywords: [new KeywordInstance("Menace")]), player);
                break;
            case 9: // Throne of the Dead Three: Reveal the top ten cards of your library. Put a creature card from among them onto the
                    // battlefield with three +1/+1 counters on it. It gains hexproof until your next turn. Then shuffle.
            {
                var creatures = State.Player(player).Library.Take(10).Where(id => State.Object(id)?.Card.IsCreature == true).Select(TargetRef.Of).ToImmutableList();
                if (creatures.Count > 0 && Decide(new ChooseTargets(player, "Put a creature card onto the battlefield (Throne of the Dead Three)", creatures, 1, 1)).FirstOffered(creatures, creatures[0]) is { IsObject: true } throned)
                {
                    var id = throned.Object.Value;
                    MoveToZone(id, Zone.Battlefield, player);
                    if (State.Object(id) is { Zone: Zone.Battlefield } entered)
                    {
                        Emit(new CountersChanged(entered.Id, "+1/+1", 3));
                        Emit(new TemporaryEffectAdded(new TemporaryEffect(entered.Id, 0, 0, ["Hexproof"], Interpreter.UntilNextTurnOf(player))));
                    }
                }
                Shuffle(player);
                break;
            }
        }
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

    public const string FaceDownPile = "#pileFaceDown";

    /// <summary>The pile picked of those separated last.</summary>
    internal const string PickedPile = "#pilePicked";

    /// <summary>A pile as <paramref name="viewer"/> sees it: its cards, or of one exiled face down and not turned up (Hostile Negotiations) no more than how many.</summary>
    internal string ShownPile(ImmutableList<TargetRef> pile, PlayerId viewer) =>
        pile.Count == 0 ? "(no cards)"
        : pile.All(x => x.IsObject && State.Object(x.Object.Value) is { Zone: Zone.Exile, FaceDown: true } hidden && !hidden.IsKnownTo(viewer)) ? $"(a face-down pile, {pile.Count} card{(pile.Count == 1 ? "" : "s")})"
        : string.Join(", ", pile.Select(x => x.IsObject ? State.Object(x.Object.Value)?.Card.Name ?? "?" : x.ToString()));

    /// <summary>The pile the chooser (the controller unless "of an opponent's choice") picks of the two separated before (bindings "#pile1" and "#pile2"); the other becomes "the rest".</summary>
    public ImmutableList<ObjectId> ChoosePile(EffectContext ctx, PlayerId? chooser = null)
    {
        if (ctx.Bindings is null || !ctx.Bindings.TryGetValue("#pile1", out var first) || !ctx.Bindings.TryGetValue("#pile2", out var second))
            return [];
        // (Asked once, however often what is done with the pile reads it: Make an Example.)
        if (ctx.Bindings.TryGetValue(PickedPile, out var before))
            return before.Where(x => x.IsObject).Select(x => x.Object.Value).ToImmutableList();
        var picking = chooser ?? ctx.Controller;
        var unseen = ctx.Bindings.TryGetValue(FaceDownPile, out var by) && by.Count > 0 && by[0] != TargetRef.Of(picking);
        string Shown(ImmutableList<TargetRef> pile, bool faceDown) => faceDown ? $"(the face-down pile, {pile.Count} card{(pile.Count == 1 ? "" : "s")})" : ShownPile(pile, picking);
        var pick = Decide(new ChooseOne(picking, "Choose a pile", [Shown(first, unseen), Shown(second, unseen && by.Count > 1)])).Index;
        var chosen = pick == 1 ? second : first;
        ctx.Bindings["#rest"] = pick == 1 ? first : second;
        ctx.Bindings[PickedPile] = chosen;
        return chosen.Where(x => x.IsObject).Select(x => x.Object.Value).ToImmutableList();
    }

    /// <summary>One player left of several: the game is over at once (104.2a), whatever the effect would do next.</summary>
    internal bool IsDecided
    {
        get
        {
            if (State.Over)
                return true;
            var (left, lost) = (0, 0);
            foreach (var player in State.Players)
                if (player.Lost)
                    lost++;
                else
                    left++;
            return lost > 0 && left <= 1;
        }
    }

    ObjectId? ChooseCreature(PlayerId player, string prompt)
    {
        var candidates = State.Battlefield.Where(x => Characteristics.Of(State, x).IsCreature).Select(x => TargetRef.Of(x.Id)).ToImmutableList();
        if (candidates.Count == 0)
            return null;
        return (Decide(new ChooseTargets(player, prompt, candidates, 1, 1)).FirstOffered(candidates, candidates[0])).Object;
    }
}
