using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round four hundred and seventy-one (override batch 360): Master of Predicaments - on combat damage to a player, they guess whether
/// the card you chose from your hand has mana value greater than 4 (the new GuessWhether); guessed wrong, you may cast it free.
/// </summary>
public sealed class EngineRoundFourHundredSeventyOneTests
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

    sealed class Chooser : IDecisionMaker
    {
        public ObjectId Card;

        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets when targets.Candidates.Contains(TargetRef.Of(Card)) => DecisionResponse.Of([TargetRef.Of(Card)]),
            YesNo => new DecisionResponse(Yes: true),
            ChooseAction => DecisionResponse.Pass,
            _ => new DecisionResponse(),
        };
    }

    sealed class Guesser(bool says) : IDecisionMaker
    {
        public int Asked;

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is YesNo)
            {
                Asked++;
                return new DecisionResponse(Yes: says);
            }
            return decision is ChooseAction ? DecisionResponse.Pass : new DecisionResponse();
        }
    }

    static (Game Game, ObjectId Card, Guesser Them) Hit(string cost, bool theySayGreater)
    {
        var you = new Chooser();
        var them = new Guesser(theySayGreater);
        var game = Started(you, them);
        var master = Put(game, Cards.Named("Master of Predicaments"), 0);
        you.Card = Put(game, Creature("Beast", cost, 3, 3), 0, Zone.Hand);
        Settle(game);
        game.DealDamage(master, TargetRef.Of(P1), 4, true);
        Settle(game);
        return (game, you.Card, them);
    }

    [Fact]
    public void AWrongLowGuessLetsYouCastItFree()
    {
        var (game, beast, them) = Hit("{5}{G}", theySayGreater: false);

        Assert.Equal(1, them.Asked);
        Assert.Equal(Zone.Battlefield, game.State.Object(beast).Zone);
    }

    [Fact]
    public void AWrongHighGuessToo()
    {
        var (game, beast, _) = Hit("{1}{G}", theySayGreater: true);

        Assert.Equal(Zone.Battlefield, game.State.Object(beast).Zone);
    }

    [Fact]
    public void ARightGuessKeepsItInHand()
    {
        var (game, beast, _) = Hit("{5}{G}", theySayGreater: true);

        Assert.Equal(Zone.Hand, game.State.Object(beast).Zone);
    }

    // Exactly 4 isn't greater than 4.
    [Fact]
    public void FourIsNotGreater()
    {
        var (game, beast, _) = Hit("{3}{G}", theySayGreater: false);

        Assert.Equal(Zone.Hand, game.State.Object(beast).Zone);
    }
}
