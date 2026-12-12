using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round four hundred and thirty-eight (override batch 327): Roar of Jukai - splice onto arcane with an opponent gaining 5 life;
/// and splice costs that aren't mana (Hundred-Talon Strike's tap of a white creature) are paid as the arcane spell is cast.
/// </summary>
public sealed class EngineRoundFourHundredThirtyEightTests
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

    sealed class Splicer(bool splice) : IDecisionMaker
    {
        public ObjectId Target;

        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            YesNo => new DecisionResponse(Yes: splice),
            ChooseTargets targets when targets.Candidates.Any(x => x.IsObject && x.Object == Target) => DecisionResponse.Of([TargetRef.Of(Target)]),
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(1, targets.Min))),
            ChooseAction => DecisionResponse.Pass,
            _ => new DecisionResponse(),
        };
    }

    // An arcane spell (Hundred-Talon Strike, {W}) cast at a creature, with the splice card in hand.
    static (Game Game, ObjectId Spliced, ObjectId Knight) CastArcane(bool splice, string splicing)
    {
        var you = new Splicer(splice);
        var game = Started(you, new Splicer(false));
        var knight = Put(game, Creature("Knight", "{W}", 2, 2), 0);
        // (A spell's object targets are kept distinct here, so the spliced effect targets another creature.)
        Put(game, Creature("Bear", "{1}{G}", 2, 2), 1);
        you.Target = knight;
        Put(game, Cards.Basic("Plains"), 0);
        var strike = Put(game, Cards.Named("Hundred-Talon Strike"), 0, Zone.Hand);
        var spliced = Put(game, Cards.Named(splicing), 0, Zone.Hand);
        Cast(game, strike);
        return (game, spliced, knight);
    }

    [Fact]
    public void RoarOfJukaiSplicesForTheirFiveLife()
    {
        var (game, spliced, _) = CastArcane(splice: true, "Roar of Jukai");

        Assert.Equal(25, game.State.Player(P1).Life);
        Assert.Equal(Zone.Hand, game.State.Object(spliced).Zone);
    }

    [Fact]
    public void NotSplicedNoLife()
    {
        var (game, _, _) = CastArcane(splice: false, "Roar of Jukai");

        Assert.Equal(20, game.State.Player(P1).Life);
    }

    [Fact]
    public void HundredTalonStrikeSplicesByTappingAWhiteCreature()
    {
        var (game, _, knight) = CastArcane(splice: true, "Hundred-Talon Strike");

        Assert.True(game.State.Object(knight).Tapped);
        Assert.Equal(3, Stats(game, knight).Power);
        Assert.Equal(3, Stats(game, game.State.Battlefield.First(x => x.Card.Name == "Bear").Id).Power);
    }
}
