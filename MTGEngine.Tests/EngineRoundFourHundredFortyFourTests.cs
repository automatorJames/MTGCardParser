using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round four hundred and forty-four (override batch 333): White Tiger, Ava Ayala - its power-up puts a +1/+1 counter on it and
/// creates The Tiger God, once; Thanos, the Mad Titan's power-up is labeled again, so it too is once only.
/// </summary>
public sealed class EngineRoundFourHundredFortyFourTests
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

    static List<GameObject> Tokens(Game game, PlayerId player, string subtype) =>
        game.State.Battlefield.Where(x => x.Controller == player && x.IsToken && x.Card.Subtypes.Contains(subtype)).ToList();

    static (Game Game, ObjectId Tiger) Powered()
    {
        var game = Started(new PassiveAgent(), new PassiveAgent());
        var tiger = Put(game, Cards.Named("White Tiger, Ava Ayala"), 0);
        for (var i = 0; i < 12; i++)
            Put(game, Cards.Basic("Forest"), 0);
        Settle(game);
        return (game, tiger);
    }

    static ActivateAbility PowerUp(Game game, ObjectId tiger) =>
        game.LegalActions(P0).OfType<ActivateAbility>().FirstOrDefault(x => x.Source == tiger);

    [Fact]
    public void PoweringUpMakesTheTigerGod()
    {
        var (game, tiger) = Powered();

        game.Take(PowerUp(game, tiger), P0);
        Settle(game);

        Assert.Equal(1, game.State.Object(tiger).CountersOf("+1/+1"));
        var god = Assert.Single(game.State.Battlefield, x => x.IsToken);
        var traits = Characteristics.Of(game.State, god);
        Assert.Equal("The Tiger God", god.Card.Name);
        Assert.Equal((4, 4), (traits.Power, traits.Toughness));
        Assert.Contains("Legendary", god.Card.Supertypes);
    }

    [Fact]
    public void OnlyOnce()
    {
        var (game, tiger) = Powered();

        game.Take(PowerUp(game, tiger), P0);
        Settle(game);

        Assert.Null(PowerUp(game, tiger));
    }

    [Fact]
    public void ThanosPowersUpOnlyOnce()
    {
        var game = Started(new PassiveAgent(), new PassiveAgent());
        var thanos = Put(game, Cards.Named("Thanos, the Mad Titan"), 0);
        Put(game, Cards.Named("Mind Stone"), 0);
        foreach (var land in new[] { "Plains", "Island", "Swamp", "Mountain", "Forest" })
            for (var i = 0; i < 2; i++)
                Put(game, Cards.Basic(land), 0);
        Settle(game);

        var first = PowerUp(game, thanos);
        Assert.NotNull(first);
        game.Take(first, P0);
        Settle(game);

        Assert.Equal(2, game.State.Object(thanos).CountersOf("+1/+1"));
        Assert.Null(PowerUp(game, thanos));
    }
}
