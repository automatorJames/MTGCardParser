using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round four hundred and sixty-five (override batch 354): Niv-Mizzet, Supreme - instant and sorcery cards in your graveyard that
/// are exactly two colors have jump-start (a keyword given in the graveyard now counts for jump-start).
/// </summary>
public sealed class EngineRoundFourHundredSixtyFiveTests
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

    static bool JumpStarts(Game game, ObjectId card) =>
        game.LegalActions(P0).Any(x => x is CastSpell cast && cast.Card == card && cast.Alternative != 0);

    static Game Board(bool niv)
    {
        var game = Started();
        if (niv)
            Put(game, Cards.Named("Niv-Mizzet, Supreme"), 0);
        Put(game, Cards.Basic("Mountain"), 0);
        Put(game, Cards.Basic("Plains"), 0);
        Put(game, Cards.Basic("Mountain"), 0);
        Put(game, Cards.Basic("Island"), 1, Zone.Hand);
        Put(game, Cards.Basic("Island"), 0, Zone.Hand);
        Settle(game);
        return game;
    }

    [Fact]
    public void ATwoColoredInstantCanJumpStart()
    {
        var game = Board(niv: true);
        var helix = Put(game, Cards.Named("Lightning Helix"), 0, Zone.Graveyard);

        Assert.True(JumpStarts(game, helix));
    }

    [Fact]
    public void JumpStartingItDiscardsAndExiles()
    {
        var game = Board(niv: true);
        var helix = Put(game, Cards.Named("Lightning Helix"), 0, Zone.Graveyard);
        var hand = game.State.Player(P0).Hand.Count;

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == helix && x.Alternative != 0), P0);
        Settle(game);

        Assert.Equal(hand - 1, game.State.Player(P0).Hand.Count);
        Assert.Equal(Zone.Exile, game.State.Object(helix).Zone);
        // It resolved: you gained 3 life (wherever its 3 damage went).
        Assert.Contains(game.State.ThisTurnEventList.OfType<LifeChanged>(), x => x.Player == P0 && x.Delta == 3);
    }

    [Fact]
    public void AMonocoloredInstantCannot()
    {
        var game = Board(niv: true);
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Graveyard);

        Assert.False(JumpStarts(game, bolt));
    }

    [Fact]
    public void NotWithoutNiv()
    {
        var game = Board(niv: false);
        var helix = Put(game, Cards.Named("Lightning Helix"), 0, Zone.Graveyard);

        Assert.False(JumpStarts(game, helix));
    }
}
