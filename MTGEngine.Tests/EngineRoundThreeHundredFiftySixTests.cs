using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round three hundred and fifty-six (override batch 245): Sakashima the Impostor - enters as a copy of a creature, keeping
/// its name, legendary, and with "{2}{U}{U}: return this to its owner's hand at the beginning of the next end step."
/// </summary>
public sealed class EngineRoundThreeHundredFiftySixTests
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

    /// <summary>Copies the creature named; says yes; passes otherwise.</summary>
    sealed class Copier(string model) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.OrderBy(x => x.IsObject && state.Object(x.Object.Value)?.Card.Name == model ? 0 : 1).Take(Math.Max(1, targets.Min))),
                YesNo => new DecisionResponse(Yes: true),
                ChooseOne => new DecisionResponse(0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static (Game Game, ObjectId Sakashima) Entered()
    {
        var game = Started(new Copier("Serra Angel"));
        Put(game, Cards.Named("Serra Angel"), 1);
        var sakashima = Put(game, Cards.Named("Sakashima the Impostor"), 0, Zone.Hand);
        game.MoveToZone(sakashima, Zone.Battlefield);
        Settle(game);
        return (game, sakashima);
    }

    [Fact]
    public void ItCopiesButKeepsItsNameAndIsLegendary()
    {
        var (game, sakashima) = Entered();
        var traits = Characteristics.Of(game.State, game.State.Object(sakashima));

        Assert.True(Filters.HasName(game.State.Object(sakashima), "Sakashima the Impostor"));
        Assert.False(Filters.HasName(game.State.Object(sakashima), "Serra Angel"));
        Assert.Equal(4, traits.Power);
        Assert.True(traits.HasKeyword("Flying"));
        Assert.Contains("Legendary", traits.Supertypes);
    }

    [Fact]
    public void ItsGrantedAbilityReturnsItAtTheNextEndStep()
    {
        var (game, sakashima) = Entered();
        game.Emit(new ManaAdded(P0, Color.Blue, 4));

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(a => a.Source == sakashima), P0);
        Settle(game);
        Assert.Equal(Zone.Battlefield, game.State.Object(sakashima).Zone);

        game.Emit(new StepBegan(Step.End, P0));
        game.CheckStateAndTriggers();
        Settle(game);
        Assert.Equal(Zone.Hand, game.State.Object(sakashima).Zone);
    }
}
