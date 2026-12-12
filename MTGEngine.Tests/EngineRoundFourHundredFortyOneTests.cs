using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round four hundred and forty-one (override batch 330): Chandra, Fire of Kaladesh - her ping transforms her once she has
/// dealt 3 or more damage this turn; Chandra, Roaring Flame's -7 leaves each opponent an emblem that burns them each upkeep.
/// </summary>
public sealed class EngineRoundFourHundredFortyOneTests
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

    // Activates Chandra's ability whose text starts as given, once; aims at the opponent.
    sealed class Activator : IDecisionMaker
    {
        public ObjectId Chandra;
        public string Ability;
        bool _done;

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            switch (decision)
            {
                case ChooseAction choose when !_done && choose.Options.OfType<ActivateAbility>().FirstOrDefault(x => x.Source == Chandra && x.Text.Contains(Ability)) is { } act:
                    _done = true;
                    return DecisionResponse.Choose(choose.Options.IndexOf(act));
                case ChooseTargets targets when targets.Candidates.Contains(TargetRef.Of(P1)):
                    return DecisionResponse.Of([TargetRef.Of(P1)]);
                case ChooseTargets targets:
                    return DecisionResponse.Of(targets.Candidates.Take(Math.Max(1, targets.Min)));
                case ChooseAction:
                    return DecisionResponse.Pass;
                default:
                    return new DecisionResponse();
            }
        }
    }

    static (Game Game, ObjectId Chandra) Pinged(int dealtBefore)
    {
        var you = new Activator { Ability = "{t}" };
        var game = Started(you, new PassiveAgent());
        var chandra = Put(game, Cards.Named("Chandra, Fire of Kaladesh // Chandra, Roaring Flame"), 0);
        you.Chandra = chandra;
        if (dealtBefore > 0)
            game.Emit(new DamageDealt(chandra, TargetRef.Of(P1), dealtBefore, false));
        Settle(game);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == chandra), P0);
        Settle(game);
        return (game, chandra);
    }

    [Fact]
    public void HerThirdDamageThisTurnTransformsHer()
    {
        var (game, chandra) = Pinged(dealtBefore: 2);

        Assert.Equal(Zone.Battlefield, game.State.Object(chandra).Zone);
        Assert.True(game.State.Object(chandra).Transformed);
    }

    [Fact]
    public void NotBeforeThree()
    {
        var (game, chandra) = Pinged(dealtBefore: 0);

        Assert.Equal(19, game.State.Player(P1).Life);
        Assert.False(game.State.Object(chandra).Transformed);
    }

    [Fact]
    public void RoaringFlamesUltimateLeavesThemABurningEmblem()
    {
        var you = new Activator { Ability = "7" };
        var game = Started(you, new PassiveAgent());
        var chandra = Put(game, Cards.Named("Chandra, Fire of Kaladesh // Chandra, Roaring Flame"), 0);
        you.Chandra = chandra;
        game.Emit(new Transformed(chandra));
        game.Emit(new CountersChanged(chandra, "loyalty", 7));
        Settle(game);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == chandra && x.Text.Contains('7')), P0);
        Settle(game);

        Assert.Equal(14, game.State.Player(P1).Life);
        Assert.Single(game.State.Emblems, x => x.Owner == P1);
        Assert.DoesNotContain(game.State.Emblems, x => x.Owner == P0);
        game.PlayTurn(P1);
        Assert.Equal(11, game.State.Player(P1).Life);
    }
}
