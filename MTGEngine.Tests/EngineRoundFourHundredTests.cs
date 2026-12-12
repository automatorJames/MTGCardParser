using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round four hundred (override batch 289): Taii Wakeen, Perfect Shot - noncombat damage from a source you control exactly equal
/// to a creature's toughness draws a card.
/// </summary>
public sealed class EngineRoundFourHundredTests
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

    static int DrawsAfter(int amount, bool combat = false, int dealer = 0)
    {
        var game = Started();
        Put(game, Cards.Named("Taii Wakeen, Perfect Shot"), 0);
        var shooter = Put(game, Creature("Shooter", "{1}{R}", 1, 1), dealer);
        var ogre = Put(game, Creature("Ogre", "{2}{R}", 3, 3), 1 - dealer);
        Settle(game);
        var hand = game.State.Player(P0).Hand.Count;
        game.DealDamage(shooter, TargetRef.Of(ogre), amount, combat);
        game.CheckStateAndTriggers();
        Settle(game);
        return game.State.Player(P0).Hand.Count - hand;
    }

    [Fact]
    public void DamageEqualToToughnessDraws() => Assert.Equal(1, DrawsAfter(3));

    [Fact]
    public void LessDamageDoesNot() => Assert.Equal(0, DrawsAfter(2));

    [Fact]
    public void MoreDamageDoesNot() => Assert.Equal(0, DrawsAfter(4));

    [Fact]
    public void CombatDamageDoesNot() => Assert.Equal(0, DrawsAfter(3, combat: true));

    [Fact]
    public void AnOpponentsSourceDoesNot() => Assert.Equal(0, DrawsAfter(3, dealer: 1));
}
