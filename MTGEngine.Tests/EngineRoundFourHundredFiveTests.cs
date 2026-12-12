using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round four hundred and five (override batch 294): Karn's Sylex - players can't pay life to cast spells or to activate abilities
/// that aren't mana abilities.
/// </summary>
public sealed class EngineRoundFourHundredFiveTests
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

    static (Game Game, ObjectId Source) With(string card, bool sylex, int player = 0)
    {
        var game = Started();
        if (sylex)
            Put(game, Cards.Named("Karn's Sylex"), 0);
        for (var i = 0; i < 3; i++)
            Put(game, Cards.Basic("Swamp"), player);
        var source = Put(game, Cards.Named(card), player);
        Settle(game);
        return (game, source);
    }

    static IEnumerable<ActivateAbility> Activations(Game game, ObjectId source, int player = 0) =>
        game.LegalActions(new PlayerId(player)).OfType<ActivateAbility>().Where(a => a.Source == source);

    [Fact]
    public void ANonManaAbilityCantBePaidForWithLife()
    {
        var (game, erebos) = With("Erebos, God of the Dead", sylex: true);

        Assert.Empty(Activations(game, erebos));
    }

    [Fact]
    public void WithoutItTheAbilityIsThere()
    {
        var (game, erebos) = With("Erebos, God of the Dead", sylex: false);

        Assert.NotEmpty(Activations(game, erebos));
    }

    [Fact]
    public void ItBindsTheOpponentToo()
    {
        var (game, erebos) = With("Erebos, God of the Dead", sylex: true, player: 1);
        game.Emit(new StepBegan(Step.Main1, P1));

        Assert.Empty(Activations(game, erebos, player: 1));
    }

    [Fact]
    public void AManaAbilityStillCanBe()
    {
        var (game, town) = With("Starting Town", sylex: true);
        var (bare, bareTown) = With("Starting Town", sylex: false);

        Assert.Equal(Activations(bare, bareTown).Count(), Activations(game, town).Count());
        Assert.True(game.LegalActions(P0).OfType<TapForMana>().Count(t => t.Source == town) == bare.LegalActions(P0).OfType<TapForMana>().Count(t => t.Source == bareTown));
    }
}
