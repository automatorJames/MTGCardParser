using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round five hundred and sixty-three (override batch 451): Brilliant Ultimatum - the opponent separates the top five into two
/// piles; you play one of them, its spells without paying their mana costs.
/// </summary>
public sealed class EngineRoundFiveHundredSixtyThreeTests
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

    // The separator: the first pile is the top two of the five (the last two put on top).
    sealed class SplitAgent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseTargets targets ? DecisionResponse.Of(targets.Candidates.Take(2)) : new PassiveAgent().Decide(state, decision);
    }

    static (Game Game, List<ObjectId> Ogres) Ultimatum(IDecisionMaker separator)
    {
        var game = Started(new EagerAgent(), separator);
        var ogres = Enumerable.Range(0, 5).Select(i => Put(game, Creature($"Ogre {i}", "{4}{R}", 3, 3, "Ogre"), 0, Zone.Library)).ToList();
        var spell = Put(game, Cards.Named("Brilliant Ultimatum"), 0, Zone.Exile);
        Settle(game);
        game.Emit(new PermissionGranted(new PlayPermission(spell, P0, game.State.Object(spell).ZoneChangeCount, game.State.Turn, Free: true)));
        game.Take(Assert.Single(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == spell), P0);
        Settle(game);
        for (var i = 0; i < 6; i++)
        {
            var cast = game.LegalActions(P0).OfType<CastSpell>().FirstOrDefault(x => ogres.Contains(x.Card));
            if (cast is null)
                break;
            game.Take(cast, P0);
            Settle(game);
        }
        return (game, ogres);
    }

    [Fact]
    public void ThePileIsFree()
    {
        var (game, ogres) = Ultimatum(new EagerAgent());

        Assert.All(ogres, x => Assert.Equal(Zone.Battlefield, game.State.Object(x).Zone));
    }

    [Fact]
    public void OnlyTheChosenPile()
    {
        var (game, ogres) = Ultimatum(new SplitAgent());

        Assert.Equal(2, ogres.Count(x => game.State.Object(x).Zone == Zone.Battlefield));
        Assert.Equal(3, ogres.Count(x => game.State.Object(x).Zone == Zone.Exile));
    }
}
