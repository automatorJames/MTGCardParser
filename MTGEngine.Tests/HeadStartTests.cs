using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>Games that begin with something ahead: lands and permanents in play, more cards in hand, rules of the house.</summary>
public sealed class HeadStartTests
{
    static readonly PlayerId P0 = new(0), P1 = new(1);

    /// <summary>Mulligans so many times, and otherwise only passes.</summary>
    sealed class Picky(int mulligans) : IDecisionMaker
    {
        int _taken;
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            YesNo { Prompt: var asked } when asked.StartsWith(Game.KeepPrompt) => new DecisionResponse(Yes: _taken++ >= mulligans),
            ChooseAction => DecisionResponse.Pass,
            _ => new DecisionResponse(),
        };
    }

    static Deck Deck(string name, params (string Land, int Count)[] lands) =>
        Cards.DeckOf(name, [.. lands.Select(x => (Cards.Basic(x.Land), x.Count)), (Cards.Vanilla("Bear", "{1}{G}", 2, 2), 40 - lands.Sum(x => x.Count))]);

    static Game Start(HeadStart ours, HeadStart theirs = null, IReadOnlyList<HouseRule> house = null, int mulligans = 0, int seed = 3) =>
        Game.Start([Deck("A", ("Swamp", 5), ("Forest", 12)), Deck("B", ("Plains", 17))], [new Picky(mulligans), new Picky(0)], seed, mulligans: true, ahead: ours is null && theirs is null ? null : [ours, theirs], house: house);

    static IEnumerable<string> InPlay(Game game, int player) => game.BattlefieldOf(player).Select(x => x.Card.Name);

    [Theory]
    [InlineData(1, "Forest")]
    [InlineData(2, "Forest Swamp")]
    [InlineData(4, "Forest Forest Swamp Swamp")]
    [InlineData(30, "Forest Forest Forest Forest Forest Forest Forest Forest Forest Forest Forest Forest Swamp Swamp Swamp Swamp Swamp")]
    public void Lands_ahead_come_from_the_library_one_of_each_type_first(int lands, string which)
    {
        var game = Start(new HeadStart(lands));
        Assert.Equal(which, string.Join(" ", InPlay(game, 0).Order()));
        Assert.Empty(InPlay(game, 1));
        Assert.Equal((7, 33 - InPlay(game, 0).Count()), (game.P0().Hand.Count, game.P0().Library.Count));
        Assert.Equal((7, 33), (game.P1().Hand.Count, game.P1().Library.Count));
        Assert.All(game.BattlefieldOf(0), x => Assert.False(x.Tapped || x.EnteredThisTurn));
        // The same again from the same seed.
        Assert.Equal(game.P0().Hand, Start(new HeadStart(lands)).P0().Hand);
    }

    [Theory]
    [InlineData(0, 9)]
    [InlineData(1, 8)]
    [InlineData(3, 6)]
    public void Cards_ahead_are_there_after_a_mulligan_too(int mulligans, int hand)
    {
        var game = Start(new HeadStart(Lands: 2, Cards: 2), mulligans: mulligans);
        Assert.Equal((hand, 38 - hand), (game.P0().Hand.Count, game.P0().Library.Count));
        Assert.Equal(["Forest", "Swamp"], InPlay(game, 0).Order());
        Assert.Equal(7, game.P1().Hand.Count);
    }

    [Fact]
    public void What_is_in_play_was_there_already()
    {
        // A creature that draws a card as it enters, one that gains life for each other, and one that enters with counters.
        var game = Start(null, new HeadStart(InPlay: [Cards.Named("Soul Warden"), Cards.Named("Elvish Visionary"), Cards.Named("Clockwork Beast")]));
        Assert.Equal((7, 33, 20), (game.P1().Hand.Count, game.P1().Library.Count, game.P1().Life));
        Assert.Empty(InPlay(game, 0));
        Assert.All(game.BattlefieldOf(1), x => Assert.Equal((P1, false), (x.Owner, x.EnteredThisTurn)));
        Assert.Equal(7, Characteristics.Of(game.State, game.Find("Clockwork Beast", Zone.Battlefield)).Power);
        game.CheckStateAndTriggers();
        Assert.Empty(game.State.Stack);
        Assert.Equal(20, game.P1().Life);
        // It isn't the deck's, but a card: it goes to its owner's hand like any.
        var warden = game.Find("Soul Warden", Zone.Battlefield).Id;
        game.MoveToZone(warden, Zone.Hand);
        Assert.Contains(warden, game.P1().Hand);
    }

    [Fact]
    public void What_is_in_play_has_no_say_in_the_opening_hands()
    {
        // "You draw two cards instead", "each player can't draw more than one card each turn", "whenever an opponent draws a card, … 1 damage".
        var game = Start(new HeadStart(InPlay: [Cards.Named("Thought Reflection"), Cards.Named("Underworld Dreams")]), new HeadStart(InPlay: [Cards.Named("Spirit of the Labyrinth")]), mulligans: 1);
        game.CheckStateAndTriggers();
        Assert.Equal((6, 7), (game.P0().Hand.Count, game.P1().Hand.Count));
        Assert.Equal((20, 20), (game.P0().Life, game.P1().Life));
        Assert.Empty(game.State.Stack);
        // From then on it has.
        game.Emit(new TurnBegan(1, P0));
        game.Draw(P0, 3);
        Assert.Equal(7, game.P0().Hand.Count);
    }

    [Fact]
    public void A_rule_of_the_house_is_for_both_players_and_cannot_be_removed()
    {
        var game = Start(new HeadStart(InPlay: [Cards.Vanilla("Ox", "{1}{W}", 2, 2)]), new HeadStart(InPlay: [Cards.Vanilla("Cow", "{1}{W}", 2, 2)]), [new HouseRule(Cards.Named("Glorious Anthem"), Each: true)]);
        Assert.Equal((3, 3), (Characteristics.Of(game.State, game.Find("Ox")).Power, Characteristics.Of(game.State, game.Find("Cow")).Power));
        Assert.Equal(["Ox", "Cow"], game.State.Battlefield.Select(x => x.Card.Name));
        Assert.Equal([P0, P1], game.State.Emblems.Select(x => x.Controller));
        Assert.Equal((7, 7), (game.P0().Hand.Count, game.P1().Hand.Count));
        // It lasts, and is no card of anyone's deck.
        game.Run(3);
        Assert.Equal(3, Characteristics.Of(game.State, game.Find("Cow")).Power);
        Assert.DoesNotContain("Glorious Anthem", MTGEngine.Agents.Search.DeckModel.Seen(game.State, P1, P0).Keys);
    }

    [Fact]
    public void One_that_speaks_of_everyone_is_there_once()
    {
        var game = Start(null, house: [new HouseRule(Cards.Named("Howling Mine"))]);
        game.Run(4);
        // The first player has no draw on the first turn but the mine's; then two cards a turn each. (Seven at most are kept.)
        int Drawn(PlayerId player) => game.Log.OfType<Drew>().Count(x => x.Player == player);
        Assert.Equal((7 + 1 + 2, 7 + 2 + 2), (Drawn(P0), Drawn(P1)));
    }

    [Fact]
    public void A_game_with_nothing_ahead_is_as_it_was()
    {
        var (plain, none) = (Start(null), Game.Start([Deck("A", ("Swamp", 5), ("Forest", 12)), Deck("B", ("Plains", 17))], [new Picky(0), new Picky(0)], 3, mulligans: true, ahead: [null, new HeadStart()], house: []));
        Assert.Equal(plain.P0().Hand, none.P0().Hand);
        Assert.Equal(plain.P1().Hand, none.P1().Hand);
        Assert.Equal(plain.Log.Select(x => x.GetType()), none.Log.Select(x => x.GetType()));
        Assert.DoesNotContain(plain.Log, x => x is BeganAhead or HouseRuled);
    }

    [Fact]
    public void Simple_bots_keep_a_hand_that_has_its_lands_in_play_already()
    {
        // Whole games, with lands ahead for both and a creature for one.
        for (var seed = 0; seed < 5; seed++)
        {
            var game = Game.Start([Deck("A", ("Forest", 17)), Deck("B", ("Forest", 17))], [new MTGEngine.Agents.Heuristics.HeuristicAgent(seed), new MTGEngine.Agents.Heuristics.HeuristicAgent(seed + 1)], seed, mulligans: true,
                lives: [8, 9], ahead: [new HeadStart(2), new HeadStart(2, 1, [Cards.Vanilla("Ox", "{1}{G}", 2, 2)])]);
            game.Run(60);
            Assert.True(game.State.Over);
        }
    }
}
