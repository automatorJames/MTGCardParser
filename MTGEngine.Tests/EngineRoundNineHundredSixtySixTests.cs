namespace MTGEngine.Tests;

/// <summary>
/// Engine round nine hundred and sixty-six, from Sonnet subagent playtests.
/// </summary>
public sealed class EngineRoundNineHundredSixtySixTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    static ObjectId Put(Game game, CardDefinition card, PlayerId who, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, who, who, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, who);
        return id;
    }

    sealed class Picks(string color) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseOne one when one.Options.IndexOf(color) is >= 0 and var at => new DecisionResponse(Index: at),
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Min)),
            YesNo => new DecisionResponse(Yes: true),
            ChooseAction => DecisionResponse.Pass,
            _ => new DecisionResponse(),
        };
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    public void Greenbelt_rampager_goes_back_without_two_energy(int energy, bool stays)
    {
        // It stayed on the battlefield with 1 energy, and its controller got no {e}.
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new Picks("Green"), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        game.Emit(new EnergyChanged(P0, energy));
        var rampager = Put(game, Cards.Named("Greenbelt Rampager"), P0);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(stays ? Zone.Battlefield : Zone.Hand, game.State.Object(rampager)?.Zone ?? Zone.Hand);
        Assert.Equal(stays ? 0 : 2, game.State.Player(P0).Energy);
    }

    [Theory]
    [InlineData("Blue", 1)]
    [InlineData("Red", 0)]
    public void Nykthos_adds_the_devotion_to_the_chosen_color(string color, int added)
    {
        // Blue chosen with devotion to blue of 7: ManaAdded Blue amount 0.
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new Picks(color), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        for (var i = 0; i < 2; i++)
            Put(game, Cards.Basic("Island"), P0);
        Put(game, Cards.Named("Frost Augur"), P0);
        var nykthos = Put(game, Cards.Named("Nykthos, Shrine to Nyx"), P0);
        var devotion = game.LegalActions(P0).OfType<ActivateAbility>().Single(x => x.Source == nykthos && x.Text.StartsWith("{2}", StringComparison.Ordinal));
        game.Take(devotion, P0);
        game.ResolveStack();
        var made = game.Log.OfType<ManaAdded>().Where(x => x.Source == nykthos).ToList();
        Assert.Single(made);
        Assert.Equal(added, made[0].Amount);
    }

    [Fact]
    public void Thief_of_sanity_lets_its_controller_cast_the_exiled_card_not_the_milled_ones()
    {
        // The permission went to the two cards put into the graveyard; the exiled one was never castable.
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Swamp"), 30)), Cards.DeckOf("B", (Cards.Named("Grizzly Bears"), 30)), new Picks("-"), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        for (var i = 0; i < 2; i++)
            Put(game, Cards.Basic("Swamp"), P0);
        var thief = Put(game, Cards.Named("Thief of Sanity"), P0);
        game.DealDamage(thief, TargetRef.Of(P1), 2, combat: true);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        var exiled = game.State.Objects.Values.Where(x => x.Owner == P1 && x.Zone == Zone.Exile).Select(x => x.Id).ToList();
        var milled = game.State.Objects.Values.Where(x => x.Owner == P1 && x.Zone == Zone.Graveyard).Select(x => x.Id).ToList();
        Assert.Single(exiled);
        Assert.Equal(2, milled.Count);
        var casts = game.LegalActions(P0).OfType<CastSpell>().Select(x => x.Card).ToList();
        Assert.Contains(exiled[0], casts);
        Assert.DoesNotContain(casts, milled.Contains);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Showdown_of_the_skalds_chapter_two_counts_each_spell_that_turn(bool cast)
    {
        // Chapter II went on no stack, and the spells cast after it put no counters.
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new Picks("-"), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        Put(game, Cards.Basic("Forest"), P0);
        var bear = Put(game, Cards.Named("Grizzly Bears"), P0);
        var saga = Put(game, Cards.Named("Showdown of the Skalds"), P0);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        game.Emit(new CountersChanged(saga, "lore", 1));
        game.CheckStateAndTriggers();
        game.ResolveStack();
        if (cast)
        {
            var growth = Put(game, Cards.Named("Giant Growth"), P0, Zone.Hand);
            game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == growth), P0);
            game.ResolveStack();
        }
        Assert.Equal(cast ? 1 : 0, game.State.Object(bear).CountersOf("+1/+1"));
    }
}
