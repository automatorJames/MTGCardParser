namespace MTGEngine.Tests;

/// <summary>What things have in common, said of what a spell is about to do, of what is paid and of what is chosen, read by the rules and not from overrides.</summary>
public sealed class InCommonTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>Takes what it is told to where that can be taken, and else the first it is offered.</summary>
    sealed class Eager : IDecisionMaker
    {
        public List<TargetRef> Wanted { get; } = [];
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.OrderBy(x => !Wanted.Contains(x)).Take(targets.Max)),
            YesNo => new DecisionResponse(Yes: true),
            ChooseAction => DecisionResponse.Pass,
            _ => new DecisionResponse(),
        };
    }

    readonly Eager _mine = new();

    Game Start()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 40)), Cards.DeckOf("B", (Cards.Basic("Plains"), 40)), _mine, new Eager(), 0);
        game.Emit(new TurnBegan(1, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        foreach (var card in game.State.Player(P0).Hand.ToList())
            game.MoveToZone(card, Zone.Library);
        return game;
    }

    static ObjectId Put(Game game, CardDefinition card, int owner, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, new(owner), new(owner), Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, new(owner), position: 0);
        return id;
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

    static void Ready(Game game, PlayerId player, params Color[] colors)
    {
        foreach (var color in colors)
            game.Emit(new ManaAdded(player, color, 6));
        game.Emit(new PriorityGiven(player));
    }

    static CardDefinition Creature(string name, string cost, string type = "Bear") => Cards.Vanilla(name, cost, 2, 2, type);

    static bool Activatable(Game game, ObjectId source) => game.LegalActions(P0).OfType<ActivateAbility>().Any(x => x.Source == source);

    static void Activate(Game game, ObjectId source)
    {
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == source), P0);
        Settle(game);
    }

    /// <summary>"Counter target spell if it shares a color with a creature you control".</summary>
    [Theory]
    [InlineData("{U}", Zone.Graveyard)]
    [InlineData("{G}", Zone.Battlefield)]
    public void Jaded_response_counters_what_shares_a_color(string mine, Zone ends)
    {
        var game = Start();
        Put(game, Creature("Mine", mine), 0);
        var spell = Put(game, Creature("Theirs", "{U}"), 1, Zone.Hand);
        var response = Put(game, Cards.Named("Jaded Response"), 0, Zone.Hand);
        game.Emit(new TurnBegan(2, P1));
        game.Emit(new StepBegan(Step.Main1, P1));
        Ready(game, P1, Color.Blue);
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == spell), P1);
        Ready(game, P0, Color.Blue);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == response), P0);
        Settle(game);
        Assert.Equal(ends, game.State.Object(spell).Zone);
    }

    /// <summary>"Reveal two cards from your hand that share a color: draw a card": only with two that do.</summary>
    [Theory]
    [InlineData("{U}", "{1}{U}", true)]
    [InlineData("{U}", "{G}", false)]
    public void Illuminated_folio_wants_two_cards_of_a_color(string one, string other, bool payable)
    {
        var game = Start();
        var folio = Put(game, Cards.Named("Illuminated Folio"), 0);
        Put(game, Creature("One", one), 0, Zone.Hand);
        Put(game, Creature("Other", other), 0, Zone.Hand);
        Put(game, Cards.Basic("Forest"), 0, Zone.Hand);
        Ready(game, P0, Color.Blue);
        Assert.Equal(payable, Activatable(game, folio));
        if (!payable)
            return;
        Activate(game, folio);
        Assert.Equal(4, game.State.Player(P0).Hand.Count);
    }

    /// <summary>"Return target card from your graveyard to your hand if it shares a card type with the card exiled this way".</summary>
    [Theory]
    [InlineData(true, Zone.Hand)]
    [InlineData(false, Zone.Graveyard)]
    public void Holistic_wisdom_returns_what_shares_a_type(bool creature, Zone ends)
    {
        var game = Start();
        var wisdom = Put(game, Cards.Named("Holistic Wisdom"), 0);
        var dead = Put(game, Creature("Dead", "{G}"), 0, Zone.Graveyard);
        var paid = Put(game, creature ? Creature("Paid", "{U}") : Cards.Named("Divination"), 0, Zone.Hand);
        Ready(game, P0, Color.Green);
        Activate(game, wisdom);
        Assert.Equal((Zone.Exile, ends), (game.State.Object(paid).Zone, game.State.Object(dead).Zone));
    }

    /// <summary>"Choose a permanent you control. Prevent all combat damage target creature would deal this turn if it shares a color with that permanent".</summary>
    [Theory]
    [InlineData("{W}", 20)]
    [InlineData("{U}", 18)]
    public void Guard_dogs_stop_a_creature_of_a_color(string cost, int life)
    {
        var game = Start();
        var dogs = Put(game, Cards.Named("Guard Dogs"), 0);
        game.Emit(new SummoningSicknessCleared(P0));
        var attacker = Put(game, Creature("Raider", cost), 1);
        Ready(game, P0, Color.White);
        _mine.Wanted.Add(TargetRef.Of(attacker));
        Activate(game, dogs);
        game.DealDamage(attacker, TargetRef.Of(P0), 2, combat: true);
        Assert.Equal(life, game.State.Player(P0).Life);
    }

    /// <summary>"Discards all nonland cards with the same name as another card in their hand".</summary>
    [Fact]
    public void Hint_of_insanity_leaves_what_there_is_one_of()
    {
        var game = Start();
        foreach (var card in game.State.Player(P1).Hand.ToList())
            game.MoveToZone(card, Zone.Library);
        var twins = new[] { Put(game, Creature("Twin", "{G}"), 1, Zone.Hand), Put(game, Creature("Twin", "{G}"), 1, Zone.Hand) };
        var single = Put(game, Creature("Single", "{G}"), 1, Zone.Hand);
        _mine.Wanted.Add(TargetRef.Of(P1));
        var hint = Put(game, Cards.Named("Hint of Insanity"), 0, Zone.Hand);
        Ready(game, P0, Color.Black);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == hint), P0);
        Settle(game);
        Assert.All(twins, x => Assert.Equal(Zone.Graveyard, game.State.Object(x).Zone));
        Assert.Equal(Zone.Hand, game.State.Object(single).Zone);
    }

    /// <summary>"Return two target creature cards that share a creature type from your graveyard to your hand", the only mode left to it here.</summary>
    [Theory]
    [InlineData("Elf", true)]
    [InlineData("Bear", false)]
    public void Raise_the_draugr_wants_two_of_a_type(string type, bool castable)
    {
        var game = Start();
        var dead = new[] { Put(game, Creature("One", "{G}", "Elf"), 0, Zone.Graveyard), Put(game, Creature("Other", "{G}", type), 0, Zone.Graveyard) };
        var draugr = Cards.Named("Raise the Draugr");
        // (Of the two modes, the one that takes two.)
        var both = draugr.Abilities.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).OfType<MTGRulesIR.Model.ChangeZone>().Last();
        var raise = Put(game, draugr with { Abilities = [new MTGRulesIR.Model.SpellAbility(both)] }, 0, Zone.Hand);
        Ready(game, P0, Color.Black);
        Assert.Equal(castable, game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == raise));
        if (!castable)
            return;
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == raise), P0);
        Settle(game);
        Assert.All(dead, x => Assert.Equal(Zone.Hand, game.State.Object(x).Zone));
    }

    /// <summary>"Spells you cast that share a card type with the exiled card cost {2} less to cast".</summary>
    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void Semblance_anvil_makes_spells_like_its_card_cheaper(bool creature, bool castable)
    {
        var game = Start();
        Put(game, creature ? Creature("Imprinted", "{G}") : Cards.Named("Divination"), 0, Zone.Hand);
        Put(game, Cards.Named("Semblance Anvil"), 0);
        Settle(game);
        var spell = Put(game, Creature("Costly", "{2}{G}"), 0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Green, 1));
        game.Emit(new PriorityGiven(P0));
        Assert.Equal(castable, game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == spell));
    }
}
