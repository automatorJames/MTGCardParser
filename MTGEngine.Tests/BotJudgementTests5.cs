using System.Collections.Immutable;
using MTGEngine.Agents.Heuristics;
using MTGEngine.Agents.Search;

namespace MTGEngine.Tests;

/// <summary>What Opus, playing the Duskmourn draft decks to win and reading the games again, found the Search bot doing wrong, each in a small form.</summary>
public sealed class BotJudgementTests5
{
    static readonly PlayerId P0 = new(0), P1 = new(1);

    static CardDefinition Named(string name) => name is "Forest" or "Plains" or "Island" or "Swamp" or "Mountain" ? Cards.Basic(name) : Cards.Named(name);

    static ObjectId Put(Game game, string card, PlayerId owner, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, Named(card), owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        return id;
    }

    /// <summary>The duel service's bot, with fewer rollouts.</summary>
    static SearchAgent Bot(int seed) =>
        new(new HeuristicAgent(seed, restrain: true), new SearchOptions(Rollouts: 8, Horizon: 1, Seed: seed, Parallelism: 1, RolloutPolicy: s => new HeuristicAgent(s), HoldTricks: true, HoldInstants: true));

    /// <summary>A game with empty hands, the first player's third turn, with so many Mountains.</summary>
    static Game Board(IDecisionMaker first, int lands, params string[] hand)
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Mountain"), 40));
        var game = GameExtensions.Started(deck, deck, first ?? new PassiveAgent(), new PassiveAgent(), 0);
        foreach (var player in new[] { P0, P1 })
            foreach (var card in game.State.Player(player).Hand.ToList())
                game.MoveToZone(card, Zone.Library);
        for (var n = 0; n < lands; n++)
            Put(game, "Mountain", P0);
        foreach (var card in hand)
            Put(game, card, P0, Zone.Hand);
        game.Emit(new TurnBegan(3, P0));
        game.Emit(new SummoningSicknessCleared(P0));
        game.Emit(new SummoningSicknessCleared(P1));
        return game;
    }

    /// <summary>A room with its second door open and its first still locked.</summary>
    static ObjectId SecondDoorOpen(Game game, string room)
    {
        var id = Put(game, room, P0, Zone.Hand);
        game.Emit(new ZoneMoved(id, Zone.Hand, Zone.Battlefield, P0, Transformed: true));
        game.Emit(new ChoiceRecorded(id, Game.DoorsChoice, "Back"));
        Assert.Equal([false], Game.LockedDoors(game.State.Object(id)).Select(x => x.Back));
        return id;
    }

    // Glassworks (4 damage to a creature an opponent controls) was unlocked with none there, an empty hand and Shattered Yard open: read as a
    // card in hand the room said what the damage was for, and with its second half showing nothing did.
    [Theory]
    [InlineData("Glassworks // Shattered Yard"), InlineData("Roaring Furnace // Steaming Sauna"), InlineData("Meat Locker // Drowned Diner"), InlineData("Bottomless Pool // Locker Room")]
    [InlineData("Surgical Suite // Hospital Room"), InlineData("Mirror Room // Fractured Realm")]
    public void A_first_door_with_nothing_to_do_stays_locked_with_the_second_open(string card)
    {
        var game = Board(null, 3);
        var room = SecondDoorOpen(game, card);
        Assert.True(Restraint.ArrivesIdle(game.State, P0, new UnlockDoor(room, false), returns: true));
        Put(game, "Grizzly Bears", P0, Zone.Graveyard);
        Put(game, "Grizzly Bears", P0);
        Put(game, "Grizzly Bears", P1);
        Assert.False(Restraint.ArrivesIdle(game.State, P0, new UnlockDoor(room, false), returns: true));
    }

    [Theory]
    [InlineData(1), InlineData(2), InlineData(3)]
    public void Glassworks_is_unlocked_when_there_is_a_creature_to_hit(int seed)
    {
        bool Opened(params string[] across)
        {
            var game = Board(Bot(seed), 8);
            var room = SecondDoorOpen(game, "Glassworks // Shattered Yard");
            foreach (var card in across)
                Put(game, card, P1);
            game.PlayTurn(P0);
            return Game.FullyUnlocked(game.State.Object(room));
        }
        Assert.False(Opened());
        Assert.True(Opened("Hill Giant"));
    }

    static List<string> Away(Game game, string prompt, params string[] top)
    {
        var ids = top.Select(x => TargetRef.Of(Put(game, x, P0, Zone.Library))).ToImmutableList();
        return (new HeuristicAgent(1).Decide(game.State, new ChooseTargets(P0, prompt, ids, 0, ids.Count)).Targets ?? []).Select(x => game.State.Object(x.Object.Value).Card.Name).ToList();
    }

    static List<string> Surveiled(Game game, params string[] top) => Away(game, "Surveil: cards to put into your graveyard", top);

    // Three lands, none in hand, and four-drops waiting: a surveil left Midnight Mayhem on top, and four turns later Unsettling Twins.
    [Theory]
    [InlineData("Surveil: cards to put into your graveyard"), InlineData("Scry: cards to put on the bottom")]
    public void Short_of_lands_another_spell_it_cant_cast_goes(string prompt)
    {
        string[] held = ["Most Valuable Slayer", "Savior of the Small", "Hand That Feeds"];
        Assert.Equal(["Unsettling Twins"], Away(Board(null, 3, held), prompt, "Unsettling Twins"));
        Assert.Equal(["Midnight Mayhem"], Away(Board(null, 3, held), prompt, "Midnight Mayhem"));
        // What it can cast stays, and a land.
        Assert.Empty(Away(Board(null, 3, held), prompt, "Hand That Feeds"));
        Assert.Empty(Away(Board(null, 3, held), prompt, "Mountain"));
        // With the land under it, the four-drop is castable; and with one in hand, or nothing waiting for a land, it stays too.
        Assert.Empty(Away(Board(null, 3, held), prompt, "Unsettling Twins", "Mountain"));
        Assert.Empty(Away(Board(null, 3, [.. held, "Mountain"]), prompt, "Unsettling Twins"));
        Assert.Empty(Away(Board(null, 3, "Hand That Feeds"), prompt, "Unsettling Twins"));
        // A land's worth of a card, and one that comes down for less.
        Assert.Empty(Away(Board(null, 3, held), prompt, "Slavering Branchsnapper"));
        Assert.Empty(Away(Board(null, 3, held), prompt, "Overlord of the Floodpits"));
        Assert.Empty(Away(Board(null, 3, held), prompt, "Glassworks // Shattered Yard"));
        // Flooded, a further land goes, and the spell stays.
        Assert.Equal(["Mountain"], Away(Board(null, 6, "Hand That Feeds"), prompt, "Mountain", "Unsettling Twins"));
    }

    [Fact]
    public void A_surveil_counts_what_a_card_does_in_the_graveyard()
    {
        // Patchwork Beastie waits for four card types: with three, the card of the fourth goes while there is another to cast.
        Game Waiting(params string[] hand)
        {
            var game = Board(null, 4, hand);
            Put(game, "Patchwork Beastie", P0);
            foreach (var card in new[] { "Grizzly Bears", "Lightning Bolt", "Unable to Scream" })
                Put(game, card, P0, Zone.Graveyard);
            return game;
        }
        Assert.Equal(["Mountain"], Surveiled(Waiting("Hill Giant"), "Mountain"));
        Assert.Equal(["Final Vengeance"], Surveiled(Waiting("Hill Giant"), "Final Vengeance"));
        Assert.Empty(Surveiled(Waiting(), "Final Vengeance"));
        Assert.Empty(Surveiled(Waiting("Hill Giant"), "Murder"));
        // A scry puts nothing there.
        Assert.Empty(Away(Waiting("Hill Giant"), "Scry: cards to put on the bottom", "Final Vengeance"));
        // A creature that Reanimate would bring back.
        Assert.Equal(["Craw Wurm"], Surveiled(Board(null, 4, "Reanimate"), "Craw Wurm"));
        Assert.Empty(Surveiled(Board(null, 4, "Hill Giant"), "Craw Wurm"));
    }

    // Of the two cards, a creature it can turn up is the one to manifest: early on it had been a land.
    [Fact]
    public void Manifest_dread_keeps_the_creature_it_can_turn_up()
    {
        string Manifested(int lands, params string[] top)
        {
            var game = Board(null, lands);
            var ids = top.Select(x => TargetRef.Of(Put(game, x, P0, Zone.Library))).ToImmutableList();
            return game.State.Object(new HeuristicAgent(1).Decide(game.State, new ChooseTargets(P0, "Manifest dread: the card to manifest", ids, 1, 1)).Targets.Single().Object.Value).Card.Name;
        }
        Assert.Equal("Grizzly Bears", Manifested(3, "Mountain", "Grizzly Bears"));
        Assert.Equal("Grizzly Bears", Manifested(3, "Grizzly Bears", "Midnight Mayhem"));
        Assert.Equal("Hill Giant", Manifested(3, "Grizzly Bears", "Hill Giant"));
        Assert.Equal("Grizzly Bears", Manifested(1, "Grizzly Bears", "Craw Wurm"));
    }
}
