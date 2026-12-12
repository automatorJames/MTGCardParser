using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round four hundred and twenty-three (override batch 312): Merseine - paying the enchanted creature's mana cost removes a net
/// counter, and only that creature's controller may activate it.
/// </summary>
public sealed class EngineRoundFourHundredTwentyThreeTests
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

    static (Game Game, ObjectId Merseine) Netted(int theirMountains)
    {
        var game = Started();
        var merseine = Put(game, Cards.Named("Merseine"), 0);
        var ogre = Put(game, Creature("Ogre", "{2}{R}", 3, 3), 1);
        game.Emit(new Attached(merseine, ogre));
        if (game.State.Object(merseine).CountersOf("net") == 0)
            game.Emit(new CountersChanged(merseine, "net", 3));
        Put(game, Cards.Basic("Plains"), 1);
        Put(game, Cards.Basic("Plains"), 1);
        for (var i = 0; i < theirMountains; i++)
            Put(game, Cards.Basic("Mountain"), 1);
        // Its own controller has mana enough too.
        for (var i = 0; i < 4; i++)
            Put(game, Cards.Basic("Mountain"), 0);
        Settle(game);
        return (game, merseine);
    }

    static ActivateAbility[] Offered(Game game, PlayerId player, ObjectId merseine) =>
        game.LegalActions(player).OfType<ActivateAbility>().Where(a => a.Source == merseine).ToArray();

    [Fact]
    public void TheEnchantedCreaturesControllerPaysItsCostToRemoveACounter()
    {
        var (game, merseine) = Netted(theirMountains: 1);
        var before = game.State.Object(merseine).CountersOf("net");

        var activate = Assert.Single(Offered(game, P1, merseine));
        game.Take(activate, P1);
        Settle(game);

        Assert.Equal(before - 1, game.State.Object(merseine).CountersOf("net"));
        Assert.Equal(3, game.State.Battlefield.Count(x => x.Controller == P1 && x.Tapped));
    }

    [Fact]
    public void TheAurasControllerCant()
    {
        var (game, merseine) = Netted(theirMountains: 1);

        Assert.Empty(Offered(game, P0, merseine));
    }

    [Fact]
    public void NotWithoutTheCreaturesManaCost()
    {
        var (game, merseine) = Netted(theirMountains: 0);

        Assert.Empty(Offered(game, P1, merseine));
    }
}
