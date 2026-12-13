using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred and twenty (override batch 606): Drought - spells and activated abilities cost an additional "sacrifice a
/// Swamp" for each black mana symbol in their costs (Game.StandingSacrifices, Game.ActivationExtraCosts).
/// </summary>
public sealed class EngineRoundSevenHundredTwentyTests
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

    static Game Setup(int swamps, int mountains = 0, bool drought = true)
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        if (drought)
            Put(game, Cards.Named("Drought"), 1);
        for (var i = 0; i < swamps; i++)
            Put(game, Cards.Basic("Swamp"), 0);
        for (var i = 0; i < mountains; i++)
            Put(game, Cards.Basic("Mountain"), 0);
        return game;
    }

    static int Swamps(Game game) => game.State.Battlefield.Count(x => x.Card.Name == "Swamp");

    [Fact]
    public void TwoBlackSymbolsTakeTwoSwamps()
    {
        var game = Setup(swamps: 4);
        var shade = Put(game, Creature("Shade", "{B}{B}", 2, 2, "Shade"), 0, Zone.Hand);
        Settle(game);

        Cast(game, shade);

        Assert.Equal(Zone.Battlefield, game.State.Object(shade).Zone);
        Assert.Equal(2, Swamps(game));
    }

    [Fact]
    public void WithoutSwampsABlackSymbolCantBePaidFor()
    {
        var game = Setup(swamps: 0, mountains: 2);
        var imp = Put(game, Creature("Imp", "{2/B}", 1, 1, "Imp"), 0, Zone.Hand);
        Settle(game);

        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == imp);
    }

    [Fact]
    public void OtherSpellsAreUntouched()
    {
        var game = Setup(swamps: 2, mountains: 2);
        var ogre = Put(game, Creature("Ogre", "{1}{R}", 2, 2, "Ogre"), 0, Zone.Hand);
        Settle(game);

        Cast(game, ogre);

        Assert.Equal(Zone.Battlefield, game.State.Object(ogre).Zone);
        Assert.Equal(2, Swamps(game));
    }

    [Fact]
    public void AnAbilityWithABlackSymbolTakesASwamp()
    {
        var game = Setup(swamps: 3);
        var shade = Put(game, Cards.Named("Frozen Shade"), 0);
        Settle(game);

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == shade), P0);
        Settle(game);

        Assert.Equal(2, Swamps(game));
        Assert.Equal(1, Characteristics.Of(game.State, game.State.Object(shade)).Power);
    }

    [Fact]
    public void WithoutDroughtNothingExtra()
    {
        var game = Setup(swamps: 4, drought: false);
        var shade = Put(game, Creature("Shade", "{B}{B}", 2, 2, "Shade"), 0, Zone.Hand);
        Settle(game);

        Cast(game, shade);

        Assert.Equal(4, Swamps(game));
    }
}
