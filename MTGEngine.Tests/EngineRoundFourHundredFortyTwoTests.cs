using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round four hundred and forty-two (override batch 331): Fortune, Loyal Steed - attacking saddled, at end of combat it and up
/// to one creature that saddled it are exiled and returned.
/// </summary>
public sealed class EngineRoundFourHundredFortyTwoTests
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

    // Saddles Fortune with the given rider (when asked to), then attacks with Fortune.
    sealed class Rider : IDecisionMaker
    {
        public ObjectId Fortune, Bear;
        public bool Saddle;
        bool _saddled;

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            switch (decision)
            {
                case ChooseAction choose when Saddle && !_saddled && state.Step == Step.Main1 && choose.Options.OfType<ActivateAbility>().FirstOrDefault(x => x.Source == Fortune) is { } saddle:
                    _saddled = true;
                    return DecisionResponse.Choose(choose.Options.IndexOf(saddle));
                case ChooseTargets targets when targets.Candidates.Contains(TargetRef.Of(Bear)):
                    return DecisionResponse.Of([TargetRef.Of(Bear)]);
                case ChooseTargets targets:
                    return DecisionResponse.Of(targets.Candidates.Take(Math.Max(1, targets.Min)));
                case ChooseAttackers attackers:
                    return DecisionResponse.Of(attackers.Candidates.Where(x => x == Fortune));
                case ChooseBlockers:
                    return new DecisionResponse(Blocks: []);
                case YesNo:
                    return new DecisionResponse(Yes: true);
                case ChooseAction:
                    return DecisionResponse.Pass;
                default:
                    return new DecisionResponse();
            }
        }
    }

    static (Game Game, ObjectId Fortune, ObjectId Bear, int FortuneMoves, int BearMoves) Rode(bool saddle)
    {
        var you = new Rider { Saddle = saddle };
        var game = Started(you, new PassiveAgent());
        you.Fortune = Put(game, Cards.Named("Fortune, Loyal Steed"), 0);
        you.Bear = Put(game, Creature("Bear", "{1}{G}", 2, 2), 0);
        Settle(game);
        var (fortuneMoves, bearMoves) = (game.State.Object(you.Fortune).ZoneChangeCount, game.State.Object(you.Bear).ZoneChangeCount);
        game.PlayTurn(P0);
        return (game, you.Fortune, you.Bear, fortuneMoves, bearMoves);
    }

    [Fact]
    public void SaddledItAndItsRiderAreFlickeredAtEndOfCombat()
    {
        var (game, fortune, bear, fortuneMoves, bearMoves) = Rode(saddle: true);

        Assert.Equal(18, game.State.Player(P1).Life);
        Assert.Equal(Zone.Battlefield, game.State.Object(fortune).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(bear).Zone);
        Assert.Equal(fortuneMoves + 2, game.State.Object(fortune).ZoneChangeCount);
        Assert.Equal(bearMoves + 2, game.State.Object(bear).ZoneChangeCount);
        // Back untapped: the rider tapped to saddle it.
        Assert.False(game.State.Object(bear).Tapped);
    }

    [Fact]
    public void NotWhenUnsaddled()
    {
        var (game, fortune, bear, fortuneMoves, bearMoves) = Rode(saddle: false);

        Assert.Equal(18, game.State.Player(P1).Life);
        Assert.Equal(fortuneMoves, game.State.Object(fortune).ZoneChangeCount);
        Assert.Equal(bearMoves, game.State.Object(bear).ZoneChangeCount);
    }
}
