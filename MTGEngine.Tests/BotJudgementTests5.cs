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
        Put(game, "Mountain", P0, Zone.Hand);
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

    // Two mulligans, and of Island, Island, Swamp, Swamp, Twist Reality, Unable to Scream and Kaito it kept two lands of five cards.
    [Fact]
    public void A_five_card_hand_with_a_three_drop_keeps_three_lands()
    {
        string[] Kept(int bottom, params string[] hand)
        {
            var game = Board(null, 0, hand);
            var ids = game.State.Player(P0).Hand.Select(TargetRef.Of).ToImmutableList();
            var away = Mulligans.Bottom(game.State, new ChooseTargets(P0, Game.BottomPrompt, ids, bottom, bottom)).ToList();
            return ids.Where(x => !away.Contains(x)).Select(x => game.State.Object(x.Object.Value).Card.Name).Order().ToArray();
        }
        Assert.Equal(["Island", "Island", "Swamp", "Twist Reality", "Unable to Scream"], Kept(2, "Island", "Swamp", "Swamp", "Twist Reality", "Kaito, Bane of Nightmares", "Unable to Scream", "Island"));
        // Cheap spells ask for no third land.
        Assert.Equal(2, Kept(2, "Island", "Island", "Island", "Unable to Scream", "Unable to Scream", "Unable to Scream", "Final Vengeance").Count(x => x == "Island"));
    }

    /// <summary>A search bot, and every plan it had to choose from.</summary>
    sealed class Listing(SearchAgent bot) : IGameDecisionMaker
    {
        public List<string> Plans { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision) => bot.Decide(state, decision);

        public DecisionResponse Decide(Game game, Decision decision)
        {
            if (decision is ChooseAction { Paying: null } choose && game.CanCopy)
                Plans.AddRange(bot.Plans(game, choose).Select(x => x.Describe(game.State, choose.Options)));
            return bot.Decide(game, decision);
        }
    }

    static Game At(Game game, Step step, PlayerId active)
    {
        game.Emit(new TurnBegan(active == P0 ? 5 : 6, active));
        game.Emit(new StepBegan(step, active));
        game.Emit(new PriorityGiven(P0));
        return game;
    }

    // Two Tunnels of Hate, and both double strikes went to Tunnel Surveyor; the 2/2 beside it, unblocked, hit once.
    [Fact]
    public void The_second_double_strike_goes_to_another_attacker()
    {
        var game = Board(new HeuristicAgent(1), 0);
        foreach (var _ in new[] { 1, 2 })
            SecondDoorOpen(game, "Ticket Booth // Tunnel of Hate");
        Put(game, "Hill Giant", P0);
        Put(game, "Grizzly Bears", P0);
        game.Emit(new SummoningSicknessCleared(P0));
        game.PlayTurn(P0);
        Assert.Equal(10, game.State.Player(P1).Life);
    }

    // Its survival counts the cards it exiles, and it left the only card in a graveyard, a spent Terramorphic Expanse, for being its own.
    [Theory]
    [InlineData("Terramorphic Expanse", true), InlineData("Grizzly Bears", false)]
    public void Veteran_Survivor_exiles_a_card_its_player_wont_miss(string own, bool taken)
    {
        string[] Exiled(params string[] theirs)
        {
            var game = Board(null, 0, taken ? [] : ["Reanimate"]);
            var survivor = Put(game, "Veteran Survivor", P0);
            foreach (var (card, owner) in theirs.Select(x => (x, P1)).Prepend((own, P0)))
                Put(game, card, owner, Zone.Graveyard);
            var ability = game.State.Object(survivor).Card.Abilities.OfType<MTGRulesIR.Model.TriggeredAbility>().Single();
            var slot = MTGRulesIR.Lowering.NodeWalker.Nodes(ability).OfType<MTGRulesIR.Model.ObjectSelector>().Single(x => x.Quantifier == MTGRulesIR.Model.Quantifier.Target);
            var ids = game.State.Player(P0).Graveyard.Concat(game.State.Player(P1).Graveyard).Select(TargetRef.Of).ToImmutableList();
            return (new HeuristicAgent(1).Decide(game.State, new ChooseTargets(P0, "Choose a target", ids, 0, 1, survivor, slot)).Targets ?? []).Select(x => game.State.Object(x.Object.Value).Card.Name).ToArray();
        }
        Assert.Equal(taken ? [own] : [], Exiled());
        Assert.Equal(["Lightning Bolt"], Exiled("Lightning Bolt"));
    }

    // Turn Inside Out, +3/+0, on its own tapped Spineseeker Centipede in the opponent's main phase, the last card in its hand.
    [Fact]
    public void A_trick_isnt_for_a_creature_with_no_fight_left_this_turn()
    {
        var game = Board(null, 1, "Turn Inside Out");
        var (trick, bear) = (game.State.Player(P0).Hand.Single(), Put(game, "Grizzly Bears", P0));
        bool Nothing(Step step, PlayerId active, bool tapped)
        {
            At(game, step, active);
            game.Emit(tapped ? new Tapped(bear) : new Untapped(bear));
            return Restraint.NoFightLeft(game.State, P0, trick, TargetRef.Of(bear));
        }
        Assert.True(Nothing(Step.Main1, P1, true));
        Assert.False(Nothing(Step.Main1, P1, false));
        Assert.True(Nothing(Step.Main2, P1, false));
        Assert.False(Nothing(Step.Main1, P0, false));
        Assert.True(Nothing(Step.Main1, P0, true));
    }

    // Insidious Fungus given up to destroy a Glimmer Seeker its own Unable to Scream had made a 0/2.
    [Fact]
    public void A_card_isnt_spent_on_what_its_own_aura_has_dealt_with()
    {
        List<string> Tried(bool held)
        {
            var listing = new Listing(Bot(1));
            var game = Board(listing, 2);
            Put(game, "Insidious Fungus", P0);
            var seeker = Put(game, "Glimmer Seeker", P1);
            if (held)
                game.Emit(new Attached(Put(game, "Unable to Scream", P0), seeker));
            else
                Put(game, "Patchwork Beastie", P1);
            game.PlayTurn(P0);
            return listing.Plans.Where(x => x.Contains("Destroy target artifact")).ToList();
        }
        Assert.Empty(Tried(true));
        Assert.NotEmpty(Tried(false));
    }

    // An amount that is 0 now is no better than no target: Roaring Furnace deals as much as there are cards in hand.
    [Fact]
    public void What_counts_to_nothing_waits()
    {
        var game = Board(null, 2);
        Put(game, "Grizzly Bears", P1);
        var room = SecondDoorOpen(game, "Roaring Furnace // Steaming Sauna");
        var held = Put(game, "Roaring Furnace // Steaming Sauna", P0, Zone.Hand);
        // In hand it counts itself no more once it's cast; the other one opened counts it.
        Assert.True(Restraint.ArrivesIdle(game.State, P0, new CastSpell(held)));
        Assert.False(Restraint.ArrivesIdle(game.State, P0, new UnlockDoor(room, false)));
        Put(game, "Mountain", P0, Zone.Hand);
        Assert.False(Restraint.ArrivesIdle(game.State, P0, new CastSpell(held)));
        foreach (var card in game.State.Player(P0).Hand.ToList())
            game.MoveToZone(card, Zone.Library);
        Assert.True(Restraint.ArrivesIdle(game.State, P0, new UnlockDoor(room, false)));
    }

    [Fact]
    public void A_creature_isnt_given_up_for_no_tokens()
    {
        bool Pointless(string card, Func<MTGRulesIR.Model.ActivatedAbility, bool> which, Action<Game, ObjectId> then)
        {
            var game = Board(null, 6);
            var id = Put(game, card, P0);
            then(game, id);
            var index = Characteristics.AbilitiesOf(game.State, game.State.Object(id)).FindIndex(x => x is MTGRulesIR.Model.ActivatedAbility a && which(a));
            Assert.True(index >= 0);
            return Restraint.Pointless(game.State, P0, new ActivateAbility(id, index, ""));
        }
        static bool Makes(MTGRulesIR.Model.ActivatedAbility x) => x.Effect is MTGRulesIR.Model.CreateTokens;
        Assert.True(Pointless("Twitching Doll", Makes, (_, _) => { }));
        Assert.False(Pointless("Twitching Doll", Makes, (game, id) => game.Emit(new CountersChanged(id, "nest", 1))));
        Assert.True(Pointless("Broodspinner", Makes, (_, _) => { }));
        Assert.False(Pointless("Broodspinner", Makes, (game, _) => Put(game, "Grizzly Bears", P0, Zone.Graveyard)));
    }
}
