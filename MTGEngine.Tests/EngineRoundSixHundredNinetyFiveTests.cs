using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round six hundred and ninety-five (override batch 582): False Dawn - until end of turn the colored mana you add is white
/// (ManaPayment.AddedInstead, a held production change with no permanent tapped), and white may be spent as any color (held in
/// Game.ColorSubstitutions).
/// </summary>
public sealed class EngineRoundSixHundredNinetyFiveTests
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

    static (Game Game, ObjectId Mountain) Dawn()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        // Three Plains, so False Dawn is paid with two and both colors are left (round 889: with two, the even spend takes the Mountain).
        Put(game, Cards.Basic("Plains"), 0);
        Put(game, Cards.Basic("Plains"), 0);
        Put(game, Cards.Basic("Plains"), 0);
        var mountain = Put(game, Cards.Basic("Mountain"), 0);
        var dawn = Put(game, Cards.Named("False Dawn"), 0, Zone.Hand);
        Settle(game);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == dawn), P0);
        Settle(game);
        return (game, mountain);
    }

    [Fact]
    public void RedComesOutWhite()
    {
        var (game, mountain) = Dawn();

        game.Take(new TapForMana(mountain, Color.Red), P0);

        Assert.Equal(1, game.State.Player(P0).Pool.Of(Color.White));
        Assert.Equal(0, game.State.Player(P0).Pool.Of(Color.Red));
    }

    [Fact]
    public void TheWhitePaysForARedSpell()
    {
        var (game, mountain) = Dawn();
        var spike = Put(game, Cards.Named("Lava Spike"), 0, Zone.Hand);

        game.Take(new TapForMana(mountain, Color.Red), P0);
        var cast = game.LegalActions(P0).OfType<CastSpell>().FirstOrDefault(x => x.Card == spike);

        Assert.NotNull(cast);
        game.Take(cast, P0);
        Settle(game);
        Assert.Equal(37, game.State.Player(P0).Life + game.State.Player(P1).Life);
    }

    [Fact]
    public void NextTurnRedIsRedAgain()
    {
        var (game, mountain) = Dawn();
        game.Emit(new TemporaryEffectsExpired(game.State.Turn));
        game.Emit(new TurnBegan(game.State.Turn + 1, P1));
        game.Emit(new Untapped(mountain));

        game.Take(new TapForMana(mountain, Color.Red), P0);

        Assert.Equal(1, game.State.Player(P0).Pool.Of(Color.Red));
    }
}
