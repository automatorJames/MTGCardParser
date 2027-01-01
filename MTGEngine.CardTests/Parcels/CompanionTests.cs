using System.Collections.Immutable;
using MTGEngine.Agents;
using MTGEngine.Agents.Heuristics;
using MTGEngine.Agents.Search;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Companion (702.139), for the ten cards that have it: what a starting deck must be like, the card revealed before the game, and the {3} that puts it into the hand, once.</summary>
public sealed class CompanionTests : CardPlay
{
    /// <summary>"2 Shock, Sol Ring", and Forests to <paramref name="size"/> cards.</summary>
    static ImmutableList<CardDefinition> Cards(string named, int size = 60, string fill = "Forest")
    {
        var cards = named.Split(" + ", StringSplitOptions.RemoveEmptyEntries).SelectMany(x => char.IsDigit(x[0]) && x.Split(' ', 2) is [var count, var name] ? Enumerable.Repeat(Named(name), int.Parse(count)) : [Named(x)]).ToList();
        return [.. cards, .. Enumerable.Repeat(Named(fill), size - cards.Count)];
    }

    static Game Begun(string companions, string deck, IDecisionMaker mine, IDecisionMaker theirs = null, string theirCompanion = "", int size = 60, int fewest = 60, bool shuffle = false, int hand = 0) =>
        Game.Start([new Deck("A", Cards(deck, size), Cards(companions, companions.Split(" + ").Length), fewest), new Deck("B", Cards("", 60, "Plains"), theirCompanion == "" ? null : Cards(theirCompanion, 1))],
            [mine, theirs ?? new Do()], seed: 1, handSize: hand, shuffle: shuffle);

    /// <summary>A game with Jegantha revealed, in the first main phase of its owner.</summary>
    static Game Revealed(string outside = "Jegantha, the Wellspring", IDecisionMaker theirs = null)
    {
        var game = Begun(outside, "", new Do(outside.Split(" + ")[0]), theirs);
        game.Emit(new TurnBegan(1, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static TakeCompanion Fetch(Game game, string mana, PlayerId? by = null)
    {
        Pool(game, mana, by);
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).OfType<TakeCompanion>().SingleOrDefault();
    }

    [Theory]
    // Its creature cards alone, each of one of the five types.
    [InlineData("Kaheera, the Orphanguard", "Steppe Lynx + Shock + Sol Ring", true)]
    [InlineData("Kaheera, the Orphanguard", "Air Elemental + Polluted Mire", true)]
    [InlineData("Kaheera, the Orphanguard", "Steppe Lynx + Goblin Guide", false)]
    // {X} is 0, and a split card both its halves: Fire // Ice is 4, Wear // Tear 3.
    [InlineData("Gyruda, Doom of Depths", "Counterspell + Ornithopter + Fire // Ice", true)]
    [InlineData("Gyruda, Doom of Depths", "Counterspell + Shock", false)]
    [InlineData("Gyruda, Doom of Depths", "Fireball", false)]
    [InlineData("Gyruda, Doom of Depths", "Wear // Tear", false)]
    [InlineData("Obosh, the Preypiercer", "Shock + Fireball + Wear // Tear", true)]
    [InlineData("Obosh, the Preypiercer", "Shock + Counterspell", false)]
    [InlineData("Obosh, the Preypiercer", "Shock + Ornithopter", false)]
    // One type that all of them have.
    [InlineData("Umori, the Collector", "Ornithopter + Steppe Lynx + Courser of Kruphix", true)]
    [InlineData("Umori, the Collector", "Ornithopter + Steppe Lynx + Sol Ring", false)]
    [InlineData("Umori, the Collector", "Shock + Counterspell", true)]
    [InlineData("Umori, the Collector", "Shock + Ponder", false)]
    [InlineData("Lutri, the Spellchaser", "Shock + Counterspell + Sol Ring", true)]
    [InlineData("Lutri, the Spellchaser", "2 Shock + Counterspell", false)]
    // Instants and sorceries may cost what they will.
    [InlineData("Lurrus of the Dream-Den", "Steppe Lynx + Walking Ballista + Cryptic Command", true)]
    [InlineData("Lurrus of the Dream-Den", "Steppe Lynx + Courser of Kruphix", false)]
    [InlineData("Keruga, the Macrosage", "Courser of Kruphix + Cryptic Command + Bonecrusher Giant // Stomp", true)]
    [InlineData("Keruga, the Macrosage", "Courser of Kruphix + Shock", false)]
    // Equip, cycling and loyalty abilities are activated, and a Forest has its mana ability; an ability it gives others is not its own.
    [InlineData("Zirda, the Dawnwaker", "Bonesplitter + Llanowar Elves + Elvish Aberration + Jace Beleren + Shock", true)]
    [InlineData("Zirda, the Dawnwaker", "Bonesplitter + Steppe Lynx", false)]
    [InlineData("Zirda, the Dawnwaker", "Cryptolith Rite", false)]
    [InlineData("Zirda, the Dawnwaker", "Glacial Chasm", false)]
    [InlineData("Jegantha, the Wellspring", "Lightning Helix + Cryptolith Rite + Fireball", true)]
    [InlineData("Jegantha, the Wellspring", "Counterspell", false)]
    [InlineData("Jegantha, the Wellspring", "Walking Ballista", false)]
    [InlineData("Jegantha, the Wellspring", "Kitchen Finks", false)]
    // (The symbols of both halves: {1}{R}{1}{U}.)
    [InlineData("Jegantha, the Wellspring", "Fire // Ice", false)]
    public void A_companion_is_offered_only_to_a_starting_deck_that_is_as_it_asks(string companion, string deck, bool met)
    {
        var asked = new Asked(new Do(companion));
        // (Two cards that none of the ten conditions would let pass are beside it: a sideboard isn't the starting deck.)
        var game = Begun($"{companion} + Serra Angel + Goblin Guide", deck, asked);
        Assert.Equal(met ? [Game.CompanionPrompt] : [], asked.Prompts);
        Assert.Equal(met ? companion : null, game.State.CompanionOf(P0)?.Card.Name);
    }

    [Theory]
    [InlineData(80, 60, true)]
    [InlineData(79, 60, false)]
    [InlineData(60, 40, true)]
    [InlineData(59, 40, false)]
    public void Yorion_wants_twenty_cards_more_than_the_fewest_allowed(int cards, int fewest, bool met) =>
        Assert.Equal(met, Begun("Yorion, Sky Nomad", "", new Do("Yorion, Sky Nomad"), size: cards, fewest: fewest).State.CompanionOf(P0) is not null);

    [Fact]
    public void Of_several_one_companion_is_revealed_and_the_opponent_sees_that_one_alone()
    {
        var game = Begun("Lurrus of the Dream-Den + Jegantha, the Wellspring", "", new Do("Jegantha, the Wellspring"));
        Assert.Equal([("Jegantha, the Wellspring", true), ("Lurrus of the Dream-Den", false)], game.State.OutsideOf(P0).Select(x => (x.Card.Name, x.IsKnownTo(P1))).Order());
        // What the opponent reckons with has it too, and not the rest of the sideboard.
        Assert.Equal(["Jegantha, the Wellspring"], HiddenInformation.Redeal(game.State, P1, new Random(1)).OutsideOf(P0).Select(x => x.Card.Name));
    }

    [Fact]
    public void A_companion_declined_stays_unseen_and_cannot_be_had_later()
    {
        var asked = new Asked(new Do("nobody", few: true));
        var game = Begun("Jegantha, the Wellspring", "", asked);
        game.Emit(new TurnBegan(1, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        Assert.Equal([Game.CompanionPrompt], asked.Prompts);
        Assert.False(Assert.Single(game.State.OutsideOf(P0)).IsKnownTo(P1));
        Assert.Null(Fetch(game, "{9}"));
    }

    sealed class Noting(IDecisionMaker by, List<string> told) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision)
        {
            told.Add($"{decision.Player}: {decision.Prompt}, {state.Player(decision.Player).Hand.Count} in hand");
            return by.Decide(state, decision);
        }
    }

    [Fact]
    public void The_starting_player_reveals_first_and_both_before_any_card_is_drawn()
    {
        List<string> told = [];
        Begun("Jegantha, the Wellspring", "", new Noting(new Do(), told), new Noting(new Do(), told), "Lurrus of the Dream-Den", hand: 7);
        Assert.Equal([$"P0: {Game.CompanionPrompt}, 0 in hand", $"P1: {Game.CompanionPrompt}, 0 in hand"], told);
    }

    [Fact]
    public void A_companion_changes_nothing_of_the_shuffle()
    {
        static string Drawn(string beside) => string.Join(",", Begun(beside, "20 Shock", new Do(), shuffle: true, hand: 7).P0().Hand.Select(x => x.Value));
        Assert.Equal(Drawn("Serra Angel"), Drawn("Jegantha, the Wellspring"));
    }

    [Fact]
    public void A_companion_comes_to_the_hand_for_three_mana_without_the_stack_once()
    {
        var told = new Asked(new Do());
        var game = Revealed(theirs: told);
        Assert.Null(Fetch(game, "{2}"));
        var fetch = Fetch(game, "{4}");
        game.Take(fetch, P0);
        Assert.Equal((Zone.Hand, 1, 0, 1), (In(game, fetch.Card), Hand(game), game.State.Stack.Count, game.P0().Pool.Total));
        Assert.Empty(told.Prompts);
        // In the hand it is known still, and a card like any other: cast for its own cost, and buried when it dies.
        Assert.True(game.State.Object(fetch.Card).IsKnownTo(P1));
        Assert.Null(Fetch(game, "{9}"));
        Assert.False(Castable(game, fetch.Card, "{3}{G}"));
        Assert.True(Castable(game, fetch.Card, "{4}{G}"));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == fetch.Card), P0);
        Settle(game);
        Assert.Equal("5/5", PT(game, fetch.Card));
        Dies(game, fetch.Card);
        Assert.Equal(Zone.Graveyard, In(game, fetch.Card));
        Assert.Null(Fetch(game, "{9}"));
    }

    [Theory]
    [InlineData("Kaheera, the Orphanguard")]
    [InlineData("Gyruda, Doom of Depths")]
    [InlineData("Obosh, the Preypiercer")]
    [InlineData("Umori, the Collector")]
    [InlineData("Lutri, the Spellchaser")]
    [InlineData("Lurrus of the Dream-Den")]
    [InlineData("Keruga, the Macrosage")]
    [InlineData("Zirda, the Dawnwaker")]
    [InlineData("Jegantha, the Wellspring")]
    public void Each_companion_is_fetched_with_lands(string companion)
    {
        var game = Revealed(companion);
        var lands = Enumerable.Range(0, 3).Select(_ => Put(game, "Forest")).ToList();
        game.Take(Fetch(game, ""), P0);
        Assert.Equal(companion, game.State.Object(Assert.Single(game.P0().Hand)).Card.Name);
        Assert.All(lands, x => Assert.True(Tapped(game, x)));
    }

    [Theory]
    [InlineData(Step.Upkeep, 0, false)]
    [InlineData(Step.Main1, 0, true)]
    [InlineData(Step.DeclareBlockers, 0, false)]
    [InlineData(Step.Main2, 0, true)]
    [InlineData(Step.End, 0, false)]
    [InlineData(Step.Main1, 1, false)]
    public void A_companion_is_fetched_only_when_a_sorcery_could_be_cast(Step step, int turnOf, bool offered)
    {
        var game = Revealed();
        game.Emit(new TurnBegan(2, new PlayerId(turnOf)));
        game.Emit(new StepBegan(step, new PlayerId(turnOf)));
        Assert.Equal(offered, Fetch(game, "{3}") is not null);
        Assert.Null(Fetch(game, "{3}", P1));
        if (!offered)
            return;
        // Nor with a spell on the stack.
        Cast(game, "Shock", settle: false);
        Assert.Null(Fetch(game, "{3}"));
    }

    [Fact]
    public void Mana_for_casting_alone_does_not_fetch_a_companion()
    {
        var game = Revealed();
        var workshop = Put(game, "Mishra's Workshop");
        Assert.Null(Fetch(game, ""));
        Put(game, "Sol Ring");
        Put(game, "Forest");
        game.Take(Fetch(game, ""), P0);
        Assert.False(Tapped(game, workshop));
    }

    [Fact]
    public void A_companion_fetched_by_a_wish_is_fetched()
    {
        var game = Revealed("Jegantha, the Wellspring");
        Cast(game, "Living Wish");
        Assert.Equal("Jegantha, the Wellspring", game.State.Object(Assert.Single(game.P0().Hand)).Card.Name);
        Assert.Null(Fetch(game, "{9}"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_computer_reveals_its_companion_pays_for_it_and_casts_it(bool searching)
    {
        IDecisionMaker Bot(int seed) => searching ? new SearchAgent(new HeuristicAgent(seed, restrain: true), new SearchOptions(Rollouts: 4, Seed: seed)) : new HeuristicAgent(seed, restrain: true);
        var game = Game.Start([new Deck("A", Cards("16 Steppe Lynx + 8 Shock + 18 Plains", 60, "Mountain"), Cards("Lurrus of the Dream-Den + Serra Angel", 2)), new Deck("B", Cards("20 Steppe Lynx", 60, "Plains"), Cards("Gyruda, Doom of Depths", 1))],
            [Bot(1), Bot(2)], seed: 5);
        var lurrus = game.State.CompanionOf(P0).Id;
        // The other's deck is no companion's of Gyruda: all Lions.
        Assert.Null(game.State.CompanionOf(P1));
        game.Run(40);
        var log = game.Log.ToList();
        Assert.True(game.State.Over);
        Assert.Equal(lurrus, Assert.Single(log.OfType<CompanionTaken>()).Card);
        Assert.InRange(log.FindIndex(x => x is SpellCast { Item.Spell: { } spell } && spell == lurrus), log.FindIndex(x => x is CompanionTaken), log.Count);
    }

    [Theory]
    [InlineData("Shock", 3, 0, false)]
    [InlineData("Shock", 4, 0, true)]
    [InlineData("Steppe Lynx", 3, 0, true)]
    [InlineData("Steppe Lynx", 3, 6, false)]
    public void The_computer_keeps_mana_for_a_trick_and_wants_no_eighth_card(string held, int lands, int more, bool fetches)
    {
        var game = Revealed();
        for (var i = 0; i < lands; i++)
            Put(game, "Mountain");
        for (var i = 0; i <= more; i++)
            Put(game, held, zone: Zone.Hand);
        game.Emit(new StepBegan(Step.Main2, P0));
        game.Emit(new PriorityGiven(P0));
        var options = game.LegalActions(P0).ToImmutableList();
        var asked = new ChooseAction(P0, options);
        Assert.Contains(options, x => x is TakeCompanion);
        var answer = Companions.RatherThanPass(game.State, asked, DecisionResponse.Choose(options.FindIndex(x => x is PassPriority)));
        Assert.Equal(fetches, options[answer.Index] is TakeCompanion);
    }

    [Fact]
    public void The_computer_reveals_no_companion_of_colors_it_has_not()
    {
        Assert.Null(Begun("Lurrus of the Dream-Den", "4 Shock", new HeuristicAgent(1)).State.CompanionOf(P0));
        Assert.NotNull(Begun("Jegantha, the Wellspring", "4 Shock", new HeuristicAgent(1)).State.CompanionOf(P0));
        // The cheapest of those it can cast.
        Assert.Equal("Umori, the Collector", Begun("Jegantha, the Wellspring + Umori, the Collector + Lurrus of the Dream-Den", "", new HeuristicAgent(1)).State.CompanionOf(P0).Card.Name);
    }
}
