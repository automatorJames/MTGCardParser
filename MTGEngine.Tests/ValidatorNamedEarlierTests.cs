using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>What a sentence names that an earlier one brought up: the land cards revealed, the creatures that attacked, each of two counters.</summary>
public sealed class ValidatorNamedEarlierTests
{
    static readonly PlayerId P0 = new(0), P1 = new(1);

    sealed class Eager : IDecisionMaker
    {
        readonly PassiveAgent _rest = new();

        public bool May { get; init; } = true;

        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Max)),
            YesNo => new DecisionResponse(Yes: May),
            _ => _rest.Decide(state, decision),
        };
    }

    static Game Start(bool may = true)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 40)), Cards.DeckOf("B", (Cards.Basic("Plains"), 40)), new Eager { May = may }, new Eager(), 0);
        game.Emit(new TurnBegan(1, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner, position: 0);
        return id;
    }

    static void Resolve(Game game)
    {
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }
    }

    static void Cast(Game game, string card)
    {
        var id = Put(game, Cards.Named(card), P0, Zone.Hand);
        foreach (var color in new[] { Color.White, Color.Blue, Color.Black, Color.Red, Color.Green })
            game.Emit(new ManaAdded(P0, color, 6));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == id), P0);
        Resolve(game);
    }

    static void Begin(Game game, Step step, PlayerId? whose = null)
    {
        game.Emit(new StepBegan(step, whose ?? P0));
        Resolve(game);
    }

    static Zone In(Game game, ObjectId id) => game.State.Object(id).Zone;

    [Fact]
    public void The_ring_goes_south_puts_the_land_cards_revealed()
    {
        var game = Start();
        Put(game, Cards.Named("Isamaru, Hound of Konda"), P0);
        Put(game, Cards.Named("Isamaru, Hound of Konda") with { Name = "Another Hound" }, P0);
        // From the top: a creature card, two lands, and a land that stays.
        var stays = Put(game, Cards.Basic("Island"), P0, Zone.Library);
        var second = Put(game, Cards.Basic("Swamp"), P0, Zone.Library);
        var first = Put(game, Cards.Basic("Mountain"), P0, Zone.Library);
        var bear = Put(game, Cards.Vanilla("Bear", "{G}{G}", 2, 2, "Bear"), P0, Zone.Library);
        Cast(game, "The Ring Goes South");
        Assert.Equal((Zone.Battlefield, Zone.Battlefield), (In(game, first), In(game, second)));
        Assert.True(game.State.Object(first).Tapped);
        Assert.Equal((Zone.Library, Zone.Library), (In(game, stays), In(game, bear)));
    }

    [Fact]
    public void Selvalas_stampede_puts_the_creature_cards_revealed()
    {
        var game = Start();
        var held = Put(game, Cards.Vanilla("Held", "{G}{G}", 2, 2, "Bear"), P0, Zone.Hand);
        var third = Put(game, Cards.Vanilla("Third", "{G}{G}", 2, 2, "Bear"), P0, Zone.Library);
        var second = Put(game, Cards.Vanilla("Second", "{G}{G}", 2, 2, "Bear"), P0, Zone.Library);
        Put(game, Cards.Basic("Island"), P0, Zone.Library);
        var first = Put(game, Cards.Vanilla("First", "{G}{G}", 2, 2, "Bear"), P0, Zone.Library);
        Cast(game, "Selvala's Stampede");
        // Each vote is for wild or free: a creature card from the library or a permanent card from the hand for each of the two.
        var fromLibrary = new[] { first, second, third }.Count(x => In(game, x) == Zone.Battlefield);
        // (Both vote for the first, wild.)
        Assert.Equal(2, fromLibrary);
        Assert.Equal(Zone.Library, In(game, third));
        Assert.Equal(Zone.Hand, In(game, held));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Gilraens_creature_comes_back_later_with_both_counters(bool atOnce)
    {
        var game = Start(atOnce);
        var gilraen = Put(game, Cards.Named("Gilraen, Dúnedain Protector"), P0);
        var bear = Put(game, Cards.Vanilla("Bear", "{G}{G}", 2, 2, "Bear"), P0);
        game.Emit(new SummoningSicknessCleared(P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        game.Emit(new ManaAdded(P0, Color.White, 2));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == gilraen), P0);
        Resolve(game);
        Assert.Equal(atOnce ? Zone.Battlefield : Zone.Exile, In(game, bear));
        Begin(game, Step.End, P0);
        Resolve(game);
        Assert.Equal(Zone.Battlefield, In(game, bear));
        var back = game.State.Object(bear);
        Assert.Equal(atOnce ? (0, 0) : (1, 1), (back.Counters?.GetValueOrDefault("vigilance") ?? 0, back.Counters?.GetValueOrDefault("lifelink") ?? 0));
    }

    [Theory]
    [InlineData("Risen Reef", true)]
    [InlineData("Risen Reef", false)]
    [InlineData("Fecund Greenshell", false)]
    [InlineData("Parcelbeast", true)]
    [InlineData("Parcelbeast", false)]
    [InlineData("Lantern of Revealing", false)]
    [InlineData("N'Yami-Class Mother Ship", false)]
    public void A_land_kept_off_the_battlefield_goes_where_the_card_says(string name, bool put)
    {
        var game = Start(put);
        var land = Put(game, Cards.Basic("Island"), P0, Zone.Library);
        var card = Put(game, Cards.Named(name), P0);
        Resolve(game);
        if (name is "Parcelbeast" or "Lantern of Revealing")
        {
            game.Emit(new SummoningSicknessCleared(P0));
            game.Emit(new ManaAdded(P0, Color.White, 4));
            game.Emit(new PriorityGiven(P0));
            game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == card), P0);
            Resolve(game);
        }
        if (name == "N'Yami-Class Mother Ship")
        {
            game.Emit(new DamageDealt(card, TargetRef.Of(P1), 3, true));
            Resolve(game);
        }
        // Lantern of Revealing asks once more, "you may put it on the bottom": declined too, it stays on top.
        Assert.Equal(put ? Zone.Battlefield : name == "Lantern of Revealing" ? Zone.Library : Zone.Hand, In(game, land));
    }

    [Fact]
    public void Cosmic_rebirth_returns_the_card_to_hand_when_it_isnt_put_onto_the_battlefield()
    {
        var game = Start(may: false);
        var bear = Put(game, Cards.Vanilla("Bear", "{G}{G}", 2, 2, "Bear"), P0, Zone.Graveyard);
        Cast(game, "Cosmic Rebirth");
        Assert.Equal(Zone.Hand, In(game, bear));
    }

    [Fact]
    public void Arbiter_of_the_ideal_changes_nothing_when_the_card_stays()
    {
        var game = Start(may: false);
        var bear = Put(game, Cards.Vanilla("Bear", "{G}{G}", 2, 2, "Bear"), P0, Zone.Library);
        var arbiter = Put(game, Cards.Named("Arbiter of the Ideal"), P0);
        game.Emit(new Tapped(arbiter));
        game.Emit(new Untapped(arbiter));
        Resolve(game);
        Assert.Equal(Zone.Library, In(game, bear));
        game.MoveToZone(bear, Zone.Battlefield, P0);
        Resolve(game);
        Assert.DoesNotContain("Enchantment", Characteristics.Of(game.State, game.State.Object(bear)).Types.Select(x => x.ToString()));
    }
}
