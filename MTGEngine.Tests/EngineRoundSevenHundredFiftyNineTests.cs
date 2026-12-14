using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred and fifty-nine: an activated ability's "pay {e}{e}…" (an action cost paying energy symbols: Gonti's Aether
/// Heart, Aether Hub and 30 more) is checked and paid as the energy it is (Game.Flatten unwraps it into the cost's symbols); before, the
/// ability was offered with too little energy and resolved without spending any.
/// </summary>
public sealed class EngineRoundSevenHundredFiftyNineTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class EagerAgent(Func<YesNo, bool> yesNo = null, Func<ChooseNumber, int> pickNumber = null) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Min > 0 ? targets.Min : targets.Max)),
                YesNo q when yesNo is not null => new DecisionResponse(Yes: yesNo(q)),
                YesNo => new DecisionResponse(Yes: true),
                ChooseNumber asked when pickNumber is not null => new DecisionResponse(Number: pickNumber(asked)),
                ChooseNumber asked => new DecisionResponse(Number: asked.Max),
                ChooseOne => new DecisionResponse(0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield, bool sick = false)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone == Zone.Library)
            game.MoveToZone(id, zone, owner, position: 0);
        else if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        if (!sick)
            game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static CardDefinition Creature(string name, string cost, int power, int toughness, params string[] subtypes)
    {
        var mana = ManaCost.Parse(cost);
        return new(name, mana, [], ["Creature"], [.. subtypes], power, toughness, null, [], [], [.. mana.Colored.Keys]);
    }

    static Game Started(IDecisionMaker first = null, IDecisionMaker second = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), first ?? new EagerAgent(), second ?? new EagerAgent(_ => false), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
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

    static void Cast(Game game, ObjectId card)
    {
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(c => c.Card == card), P0);
        Settle(game);
    }

    static (int Power, int Toughness) Stats(Game game, ObjectId id)
    {
        var traits = Characteristics.Of(game.State, game.State.Object(id));
        return (traits.Power, traits.Toughness);
    }

    static Game WithEnergy(int energy, string card, out ObjectId source)
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        source = Put(game, Cards.Named(card), 0);
        Settle(game);
        var has = game.State.Player(P0).Energy;
        game.Emit(new EnergyChanged(P0, energy - has));
        return game;
    }

    static ActivateAbility Offer(Game game, ObjectId source) =>
        game.LegalActions(P0).OfType<ActivateAbility>().FirstOrDefault(x => x.Source == source);

    [Fact]
    public void GontisAetherHeartSpendsEightEnergyForTheTurn()
    {
        var game = WithEnergy(9, "Gonti's Aether Heart", out var heart);

        game.Take(Offer(game, heart), P0);
        Settle(game);

        Assert.Equal(1, game.State.Player(P0).Energy);
        Assert.Equal(Zone.Exile, game.State.Object(heart).Zone);
        Assert.Single(game.ExtraTurns);
    }

    [Fact]
    public void GontisAetherHeartWantsAllEight()
    {
        var game = WithEnergy(7, "Gonti's Aether Heart", out var heart);

        Assert.Null(Offer(game, heart));
        Assert.Equal("cost: PayMana", game.WhyNotActivatable(heart, game.State.Object(heart).Card.Abilities.ToList().FindIndex(x => x is ActivatedAbility), P0));
    }

    [Fact]
    public void AetherHubSpendsAnEnergyForMana()
    {
        var game = WithEnergy(1, "Aether Hub", out var hub);

        game.Take(Offer(game, hub), P0);
        Settle(game);

        Assert.Equal(0, game.State.Player(P0).Energy);
        Assert.Equal(1, game.State.Player(P0).Pool.Total);
    }

    [Fact]
    public void AetherHubWithNoEnergyMakesNoColoredMana()
    {
        var game = WithEnergy(0, "Aether Hub", out var hub);

        Assert.Null(Offer(game, hub));
    }
}
