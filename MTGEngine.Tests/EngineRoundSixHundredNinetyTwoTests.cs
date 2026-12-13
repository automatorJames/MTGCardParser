using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round six hundred and ninety-two (override batch 579): Torrent of Lava - a spell's "as long as this is on the stack, each creature
/// has '…'" grant (Characteristics: stack statics), the granted shield naming the spell (#granter) as the source it stops.
/// </summary>
public sealed class EngineRoundSixHundredNinetyTwoTests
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

    // Casts with X = 2 and passes.
    sealed class Caster : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseNumber => new DecisionResponse(Number: 2),
            ChooseAction => DecisionResponse.Pass,
            _ => new DecisionResponse(),
        };
    }

    static (Game Game, ObjectId Bear) Pour(bool shield)
    {
        var game = Started(new Caster(), new PassiveAgent());
        for (var i = 0; i < 4; i++)
            Put(game, Cards.Basic("Mountain"), 0);
        var torrent = Put(game, Cards.Named("Torrent of Lava"), 0, Zone.Hand);
        var bear = Put(game, Creature("Bear", "{1}{G}", 2, 2, "Bear"), 1);
        Settle(game);
        Assert.DoesNotContain(game.LegalActions(P1).OfType<ActivateAbility>(), x => x.Source == bear);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == torrent), P0);
        var offered = game.LegalActions(P1).OfType<ActivateAbility>().Where(x => x.Source == bear).ToList();
        Assert.Single(offered);
        if (shield)
            game.Take(offered[0], P1);
        Settle(game);
        return (game, bear);
    }

    [Fact]
    public void TappingWhileItsOnTheStackSavesOneDamage()
    {
        var (game, bear) = Pour(shield: true);

        Assert.Equal(Zone.Battlefield, game.State.Object(bear).Zone);
        Assert.True(game.State.Object(bear).Tapped);
    }

    [Fact]
    public void WithoutTheShieldItDies()
    {
        var (game, bear) = Pour(shield: false);

        Assert.Equal(Zone.Graveyard, game.State.Object(bear).Zone);
    }

    [Fact]
    public void GoneFromTheStackTheAbilityIsToo()
    {
        var (game, bear) = Pour(shield: true);

        Assert.DoesNotContain(game.LegalActions(P1).OfType<ActivateAbility>(), x => x.Source == bear);
    }
}
