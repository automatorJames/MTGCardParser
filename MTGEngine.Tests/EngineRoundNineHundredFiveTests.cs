namespace MTGEngine.Tests;

/// <summary>
/// Engine round nine hundred and five, from harness playtests. "Name a nonland card" offered only the names the player
/// had seen, so Cabal Therapy couldn't name a card still hidden in the opponent's hand: where the host knows every card
/// (<see cref="Game.CardNamed"/>) any card's name of the kind may be typed (<see cref="ChooseOne.AnyName"/>,
/// <see cref="DecisionResponse.Text"/>), and a name that isn't one is asked again. And "sacrifice it unless you sacrifice
/// creatures with total power 12 or greater" asked "Sacrifice to prevent: …?": the question now quotes what paying is and
/// what not paying does.
/// </summary>
public sealed class EngineRoundNineHundredFiveTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class Agent(Func<ChooseOne, DecisionResponse> name = null) : IDecisionMaker
    {
        public List<Decision> Asked { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Asked.Add(decision);
            return decision switch
            {
                ChooseOne one when name is not null => name(one),
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Where(x => x.IsPlayer && x.Player != targets.Player).DefaultIfEmpty(targets.Candidates[0]).Take(Math.Max(targets.Min, 1))),
                YesNo => new DecisionResponse(Yes: false),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
        }
    }

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static readonly CardDefinition Secret = Cards.Vanilla("Secret Weapon", "{2}", 2, 2);

    static CardDefinition Lookup(string name) =>
        name.Equals("Secret Weapon", StringComparison.OrdinalIgnoreCase) ? Secret
        : name.Equals("Island", StringComparison.OrdinalIgnoreCase) ? Cards.Basic("Island")
        : null;

    static (Game Game, ObjectId Hidden, ObjectId Therapy) Therapy(Agent me, bool host = true)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Swamp"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), me, new Agent(), 0);
        if (host)
            game.CardNamed = Lookup;
        game.Emit(new StepBegan(Step.Main1, P0));
        var hidden = Put(game, Secret, P1, Zone.Hand);
        var therapy = Put(game, Cards.Named("Cabal Therapy"), P0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Black, 1));
        return (game, hidden, therapy);
    }

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }
    }

    [Fact]
    public void Cabal_therapy_names_a_card_the_caster_has_never_seen()
    {
        var me = new Agent(one => new DecisionResponse(Text: "secret weapon"));
        var (game, hidden, therapy) = Therapy(me);
        game.Take(new CastSpell(therapy), P0);
        Settle(game);
        var asked = me.Asked.OfType<ChooseOne>().First();
        Assert.Equal("NonlandCardName", asked.AnyName);
        Assert.DoesNotContain("Secret Weapon", asked.Options);
        Assert.Equal(Zone.Graveyard, game.State.Object(hidden).Zone);
    }

    [Theory]
    [InlineData("Island")]
    [InlineData("No Such Card")]
    public void A_name_that_isnt_a_nonland_cards_is_asked_again(string wrong)
    {
        var answers = new Queue<string>([wrong, "Secret Weapon"]);
        var me = new Agent(one => new DecisionResponse(Text: answers.Dequeue()));
        var (game, hidden, therapy) = Therapy(me);
        game.Take(new CastSpell(therapy), P0);
        Settle(game);
        var asks = me.Asked.OfType<ChooseOne>().ToList();
        Assert.Equal(2, asks.Count);
        Assert.Contains($"\"{wrong}\" isn't a nonland card's name", asks[1].Prompt);
        Assert.Equal(Zone.Graveyard, game.State.Object(hidden).Zone);
    }

    [Fact]
    public void Without_a_host_only_seen_names_are_offered_and_nothing_typed_is_taken()
    {
        var me = new Agent(one => new DecisionResponse(Text: "Secret Weapon"));
        var (game, hidden, therapy) = Therapy(me, host: false);
        game.Take(new CastSpell(therapy), P0);
        Settle(game);
        Assert.All(me.Asked.OfType<ChooseOne>(), x => Assert.Null(x.AnyName));
        Assert.Equal(Zone.Hand, game.State.Object(hidden).Zone);
    }

    [Fact]
    public void Dreadnoughts_question_says_what_paying_is_and_what_not_paying_does()
    {
        var me = new Agent();
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), me, new Agent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        var dreadnought = Put(game, Cards.Named("Phyrexian Dreadnought"), P0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Blue, 1));
        game.Take(new CastSpell(dreadnought), P0);
        Settle(game);
        var question = me.Asked.OfType<YesNo>().Single();
        Assert.Equal("Sacrifice any number of creatures with total power 12 or greater? If you don't: sacrifice it (Phyrexian Dreadnought).", question.Prompt);
        Assert.Equal(Zone.Graveyard, game.State.Object(dreadnought).Zone);
    }

    [Theory]
    [InlineData("when this creature enters, sacrifice it unless you sacrifice any number of creatures with total power 12 or greater.", "Sacrifice any number of creatures with total power 12 or greater", "sacrifice it")]
    [InlineData("at the beginning of your upkeep, sacrifice this creature unless you pay {u}.", "Pay {u}", "sacrifice this creature")]
    [InlineData("counter target spell unless its controller pays {3}.", null, null)]
    public void An_unless_you_line_splits_into_payment_and_otherwise(string line, string pay, string otherwise)
    {
        var split = Interpreter.UnlessYou(line);
        Assert.Equal(pay, split?.Pay);
        Assert.Equal(otherwise, split?.Otherwise);
    }
}
