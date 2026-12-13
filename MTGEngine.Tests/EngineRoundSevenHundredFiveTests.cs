using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred and five (override batch 592): Amazing Spider-Man - each legendary card in your hand that's one or more colors
/// has web-slinging {G}{W}{U} (Satoru Umezawa's hand grant; the web-slinging cast returns a tapped creature you control).
/// </summary>
public sealed class EngineRoundSevenHundredFiveTests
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

    const int WebSlingingCast = -34;

    static (Game Game, ObjectId Card, ObjectId Swinger) Swing(CardDefinition card)
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        foreach (var land in new[] { "Forest", "Plains", "Island" })
            Put(game, Cards.Basic(land), 0);
        var peter = Put(game, Cards.Named("Peter Parker // Amazing Spider-Man"), 0);
        Settle(game);
        game.Emit(new Transformed(peter));
        var swinger = Put(game, Creature("Swinger", "{1}{U}", 1, 1, "Human"), 0);
        game.Emit(new Tapped(swinger));
        var id = Put(game, card, 0, Zone.Hand);
        Settle(game);
        return (game, id, swinger);
    }

    static CastSpell WebOf(Game game, ObjectId card) =>
        game.LegalActions(P0).OfType<CastSpell>().FirstOrDefault(x => x.Card == card && x.Alternative == WebSlingingCast);

    static CardDefinition Legend(string cost) =>
        Creature("Hero", cost, 5, 5, "Human") with { Supertypes = ImmutableHashSet.Create("Legendary") };

    [Fact]
    public void AColoredLegendSwingsInReturningTheTappedCreature()
    {
        var (game, hero, swinger) = Swing(Legend("{3}{G}{G}"));

        game.Take(WebOf(game, hero), P0);
        Settle(game);

        Assert.Equal(Zone.Battlefield, game.State.Object(hero).Zone);
        Assert.Equal(Zone.Hand, game.State.Object(swinger).Zone);
    }

    [Fact]
    public void AColorlessLegendHasNoWebSlinging()
    {
        var (game, hero, _) = Swing(Legend("{5}"));

        Assert.Null(WebOf(game, hero));
    }

    [Fact]
    public void ANonlegendaryCardHasNoWebSlinging()
    {
        var (game, bear, _) = Swing(Creature("Bear", "{3}{G}{G}", 5, 5, "Bear"));

        Assert.Null(WebOf(game, bear));
    }
}
