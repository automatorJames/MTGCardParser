using System.Collections.Immutable;
using MTGEngine.Agents.Heuristics;
using MTGEngine.Agents.Search;

namespace MTGEngine.Tests;

/// <summary>Plain waste found by the second round of games against Opus (25 December): mana, cards and attacks given away for nothing. Each fails with its switch off.</summary>
public sealed class BotWastedPlaysTests
{
    static readonly PlayerId P0 = new(0), P1 = new(1);

    static CardDefinition Named(string name) => name is "Forest" or "Plains" or "Island" or "Swamp" or "Mountain" ? Cards.Basic(name) : Cards.Named(name);

    static ObjectId Put(Game game, string name, PlayerId owner, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, Named(name), owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        return id;
    }

    /// <summary>A game with nothing in hand but these, the first player's third turn, its creatures able to attack.</summary>
    static Game Board(IDecisionMaker first, string[] mine, string[] theirs, params string[] hand)
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Island"), 20), (Cards.Basic("Swamp"), 20));
        var game = GameExtensions.Started(deck, deck, first ?? new PassiveAgent(), new PassiveAgent(), 0);
        foreach (var player in new[] { P0, P1 })
            foreach (var card in game.State.Player(player).Hand.ToList())
                game.MoveToZone(card, Zone.Library);
        foreach (var card in mine)
            Put(game, card, P0);
        foreach (var card in theirs)
            Put(game, card, P1);
        foreach (var card in hand)
            Put(game, card, P0, Zone.Hand);
        game.Emit(new TurnBegan(3, P0));
        game.Emit(new SummoningSicknessCleared(P0));
        game.Emit(new SummoningSicknessCleared(P1));
        return game;
    }

    static SearchAgent Bot(Func<SearchOptions, SearchOptions> with = null)
    {
        var options = new SearchOptions(Rollouts: 16, Seed: 1, RolloutPolicy: s => new HeuristicAgent(s), HoldTricks: true, HoldInstants: true, Parallelism: 2);
        return new SearchAgent(new HeuristicAgent(1), with?.Invoke(options) ?? options);
    }

    /// <summary>What it weighs doing at a step of the first player's turn, in words.</summary>
    static List<string> Weighed(Game game, Step step, Func<SearchOptions, SearchOptions> with)
    {
        game.Emit(new StepBegan(step, P0));
        game.Emit(new PriorityGiven(P0));
        var options = game.LegalActions(P0);
        return [.. Bot(with).Candidates(game.State, options).Select(i => new Plan(i).Describe(game.State, options))];
    }

    static ObjectId The(Game game, string name) => game.State.Objects.Values.First(x => x.Card.Name.StartsWith(name, StringComparison.Ordinal)).Id;

    /// <summary>What it weighs, plain waste struck out, at its first choice in that step of the first player's turn, in words; what it does where only that is left.</summary>
    static List<string> Plans(Game game, Watching watching)
    {
        game.PlayTurn(P0);
        return watching.Weighed ?? [];
    }

    sealed class Watching(SearchAgent bot, Step step) : IGameDecisionMaker
    {
        readonly HeuristicAgent _otherwise = new(0);
        public List<string> Weighed { get; private set; }

        public DecisionResponse Decide(GameState state, Decision decision) => decision is ChooseAction { Paying: null } ? DecisionResponse.Pass : _otherwise.Decide(state, decision);

        public DecisionResponse Decide(Game game, Decision decision)
        {
            if (Weighed is null && game.State.Step == step && game.State.ActivePlayer == P0 && decision is ChooseAction { Paying: null } choose && choose.Player == P0)
            {
                bot.Decide(game, decision);
                Weighed = [bot.LastTaken, .. bot.LastSearch.Select(x => x.Plan.ToString())];
            }
            return Decide(game.State, decision);
        }
    }

    /// <summary>At its first choice of a play with a land to play, which of its plays the bot begins with where it has chosen one.</summary>
    sealed class Ordering(SearchAgent bot, string chosen) : IGameDecisionMaker
    {
        readonly HeuristicAgent _otherwise = new(0);
        public string First { get; private set; }

        public DecisionResponse Decide(GameState state, Decision decision) => decision is ChooseAction { Paying: null } ? DecisionResponse.Pass : _otherwise.Decide(state, decision);

        public DecisionResponse Decide(Game game, Decision decision)
        {
            if (First is null && game.State.Step == Step.Main1 && decision is ChooseAction { Paying: null } choose)
            {
                var plans = bot.Plans(game, choose);
                First = bot.FirstOfTwo(game, choose, plans.First(x => x.Describe(game.State, choose.Options).StartsWith($"cast {chosen}", StringComparison.Ordinal)), plans).Describe(game.State, choose.Options);
            }
            return Decide(game.State, decision);
        }
    }

    // 152609 T9: Unable to Scream was cast before Gremlin Tamer ("whenever an enchantment you control enters, create a 1/1 Gremlin"), which waited for the Plains in hand.
    [Fact]
    public void Two_plays_are_put_in_order_also_where_a_land_must_come_first()
    {
        string First(bool landed, string beside)
        {
            var bot = Bot(x => x with { Landed = landed });
            var ordering = new Ordering(bot, "Unable to Scream");
            Board(ordering, ["Island", "Island"], ["Hill Giant"], "Unable to Scream", "Plains", beside).PlayTurn(P0);
            return $"{ordering.First} [{bot.LastOrder}]";
        }
        Assert.StartsWith("cast Unable to Scream", First(false, "Gremlin Tamer"));
        Assert.StartsWith("play Plains", First(true, "Gremlin Tamer"));
        // No order of these makes a difference.
        Assert.StartsWith("cast Unable to Scream", First(true, "Savannah Lions"));
    }

    // 151331 T15 and 153905 T24: Shepherding Spirits ({4}{W}{W}, a 4/5 flier, plainscycling {2}) went for a Plains with eight lands in play and a land in hand.
    [Fact]
    public void A_creature_it_can_cast_is_not_given_up_for_a_land_it_has_no_need_of()
    {
        bool Cycles(bool cycled, int plains, int swamps, string[] hand = null, string[] graveyard = null)
        {
            var game = Board(null, [.. Enumerable.Repeat("Plains", plains), .. Enumerable.Repeat("Swamp", swamps)], ["Hill Giant"], ["Shepherding Spirits", .. hand ?? []]);
            foreach (var card in graveyard ?? [])
                Put(game, card, P0, Zone.Graveyard);
            return Weighed(game, Step.Main1, x => x with { Cycled = cycled }).Any(x => x.StartsWith("activate Shepherding Spirits", StringComparison.Ordinal));
        }
        Assert.True(Cycles(false, 4, 4));
        Assert.False(Cycles(true, 4, 4));
        // Lands are wanted: five in play, or the second white source.
        Assert.True(Cycles(true, 3, 2));
        Assert.True(Cycles(true, 1, 7));
        // Something in hand wants a color still.
        Assert.True(Cycles(true, 4, 4, ["Raging Goblin"]));
        // The graveyard has a use for it: returned for four mana, but not for five or six.
        Assert.True(Cycles(true, 4, 4, ["Rite of the Moth"]));
        Assert.False(Cycles(true, 4, 4, null, ["Rite of the Moth"]));
        Assert.False(Cycles(true, 4, 4, ["Emerge from the Cocoon"]));
        // (Osseous Sticktwister counts the card types there.)
        Assert.True(Cycles(true, 4, 4, ["Osseous Sticktwister"]));
        Assert.False(Cycles(true, 4, 4, ["Murder"]));
    }

    // 152615 T2: with Jump Scare ({W}, a trick) in hand and no creature, the Plains went down on the first turn and Raucous Carnival, which enters tapped, stayed for a later one.
    [Fact]
    public void An_untapped_land_is_not_played_for_a_trick_without_a_creature()
    {
        string Land(bool unused, string[] mine, params string[] hand) => Weighed(Board(null, mine, [], [.. hand, "Raucous Carnival", "Plains", "Mountain"]), Step.Main1, x => x with { Unused = unused }).Single(x => x.StartsWith("play", StringComparison.Ordinal));
        Assert.Equal("play Plains", Land(false, [], "Jump Scare", "Glimmer Seeker"));
        Assert.Equal("play Raucous Carnival", Land(true, [], "Jump Scare", "Glimmer Seeker"));
        // With no such land the choice is as it was: the one that pays for the trick.
        Assert.Contains("play Plains", Weighed(Board(null, [], [], "Jump Scare", "Hand That Feeds", "Mountain", "Plains"), Step.Main1, x => x));
        // With a creature to cast, or one there for the trick, the mana has a use.
        Assert.Equal("play Plains", Land(true, [], "Savannah Lions", "Jump Scare"));
        Assert.Equal("play Plains", Land(true, ["Grizzly Bears"], "Jump Scare"));
    }

    // 150653 T4: on two Forests, five black cards in hand and no land, a surveil kept Monstrous Emergence, which it could cast. Good players won 37% of the games with it gone, 24% with it kept.
    [Theory]
    [InlineData("Surveil: cards to put into your graveyard"), InlineData("Scry: cards to put on the bottom")]
    public void With_two_lands_and_none_to_come_a_surveil_digs_for_one(string prompt)
    {
        string[] Away(bool digs, string[] lands, string[] hand, params string[] top)
        {
            var game = Board(null, lands, [], hand);
            var ids = top.Select(x => TargetRef.Of(Put(game, x, P0, Zone.Library))).ToImmutableList();
            return [.. (Bot(x => x with { Digs = digs }).Decide(game, new ChooseTargets(P0, prompt, ids, 0, ids.Count)).Targets ?? []).Select(x => game.State.Object(x.Object.Value).Card.Name)];
        }
        string[] forests = ["Forest", "Forest"], held = ["Murder", "Innocuous Rat", "Final Vengeance"];
        Assert.Empty(Away(false, forests, held, "Grizzly Bears"));
        Assert.Equal(["Grizzly Bears"], Away(true, forests, held, "Grizzly Bears"));
        Assert.Equal(["Grizzly Bears"], Away(true, ["Forest"], [.. held, "Forest"], "Grizzly Bears"));
        // A land stays, and then a spell under it too: that is the third.
        Assert.Empty(Away(true, forests, held, "Swamp", "Grizzly Bears"));
        Assert.Empty(Away(true, ["Forest", "Forest", "Forest"], held, "Grizzly Bears"));
        // Nothing waits for a land.
        Assert.Empty(Away(true, forests, ["Grizzly Bears", "Murder"], "Grizzly Bears"));
    }

    /// <summary>What the bot does where it would have passed at its first choice with these options, in words; "pass" where it leaves it at that.</summary>
    sealed class Passing(SearchAgent bot) : IGameDecisionMaker
    {
        readonly HeuristicAgent _otherwise = new(0);
        public string Instead { get; private set; }

        public DecisionResponse Decide(GameState state, Decision decision) => decision is ChooseAction { Paying: null } ? DecisionResponse.Pass : _otherwise.Decide(state, decision);

        public DecisionResponse Decide(Game game, Decision decision)
        {
            if (Instead is null && game.State.Step == Step.Main1 && decision is ChooseAction { Paying: null } choose)
                Instead = bot.HasteFirst(game, choose, new Plan(choose.Options.FindIndex(x => x is PassPriority)), bot.Plans(game, choose))?.Describe(game.State, choose.Options) ?? "pass";
            return Decide(game.State, decision);
        }
    }

    // 151452 T6: one Mountain open, Clockwork Percussionist (1/1, haste) and Scorching Dragonfire in hand, the opponent without an untapped creature: it attacked first and cast the
    // Percussionist after combat, for in the rollouts a second untapped creature frightened the opponent's three Gremlins off.
    [Fact]
    public void A_haste_creature_is_cast_before_combat_when_it_takes_nothing_elses_mana()
    {
        string At(string[] lands, params string[] hand)
        {
            var passing = new Passing(Bot());
            Board(passing, lands, ["Hill Giant"], [.. hand, "Raging Goblin"]).PlayTurn(P0);
            return passing.Instead;
        }
        Assert.Equal("cast Raging Goblin", At(["Mountain"], "Murder"));
        // Three lands pay for Murder, and not for both; four do.
        Assert.Equal("pass", At(["Swamp", "Swamp", "Mountain"], "Murder"));
        Assert.Equal("cast Raging Goblin", At(["Swamp", "Swamp", "Mountain", "Swamp"], "Murder"));
        // The dearer of two instants counts.
        Assert.Equal("pass", At(["Mountain", "Plains"], "Lightning Bolt", "Lightning Helix"));
        // A counterspell with nothing to counter yet, and what the bot may mean to cast after combat.
        Assert.Equal("pass", At(["Island", "Island", "Mountain"], "Cancel"));
        Assert.Equal("pass", At(["Mountain", "Mountain", "Mountain"], "Hill Giant", "Murder"));
    }

    // (And the search does as much with its own choice; a Forest manifested face down is no second mana, as it was there.)
    [Fact]
    public void A_land_face_down_makes_no_open_mana()
    {
        var game = Board(null, ["Mountain", "Forest"], []);
        Assert.Equal(2, Restraint.ManaAvailable(game.State, P0));
        game.Emit(new TurnedFace(The(game, "Forest"), FaceDown: true));
        Assert.Equal(1, Restraint.ManaAvailable(game.State, P0));
    }

    // 151448 T10: Chainsaw without a counter (+0/+0) went on Clockwork Percussionist for three of five mana, with Hand That Feeds and Turn Inside Out in hand.
    [Fact]
    public void An_equipment_that_gives_nothing_yet_is_not_paid_for()
    {
        List<string> At(Step step, bool worn, int counters, string equipment, params string[] hand)
        {
            // (No creature of the opponent's: the three damage as Chainsaw enters would kill it, and that is a counter.)
            var watching = new Watching(Bot(x => x with { Worn = worn }), step);
            var game = Board(watching, ["Mountain", "Mountain", "Mountain", "Grizzly Bears", equipment], [], hand);
            if (counters > 0)
                game.Emit(new CountersChanged(The(game, equipment), "rev", counters));
            return [.. Plans(game, watching).Where(x => x.StartsWith("activate", StringComparison.Ordinal))];
        }
        Assert.NotEmpty(At(Step.Main1, false, 0, "Chainsaw"));
        Assert.Empty(At(Step.Main1, true, 0, "Chainsaw"));
        Assert.NotEmpty(At(Step.Main1, true, 1, "Chainsaw"));
        // After combat, with nothing else for the mana, it may as well.
        Assert.NotEmpty(At(Step.Main2, true, 0, "Chainsaw"));
        Assert.Empty(At(Step.Main2, true, 0, "Chainsaw", "Hill Giant", "Raging Goblin"));
        Assert.NotEmpty(At(Step.Main1, true, 0, "Cursed Windbreaker"));
    }
}
