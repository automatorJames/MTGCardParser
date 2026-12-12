using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round four hundred and sixty-seven (override batch 356): Desperate Gambit - choose a source you control, then flip a coin: won,
/// its next damage this turn is doubled; lost, its next damage this turn is prevented.
/// </summary>
public sealed class EngineRoundFourHundredSixtySevenTests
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

    sealed class Picker : IDecisionMaker
    {
        public ObjectId Source;

        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets when targets.Candidates.Contains(TargetRef.Of(Source)) => DecisionResponse.Of([TargetRef.Of(Source)]),
            ChooseAction => DecisionResponse.Pass,
            _ => new DecisionResponse(),
        };
    }

    /// <summary>The gambit on an ogre, then the ogre's 3 damage twice and another source's 3 once: what each did, and the flip.</summary>
    static (bool Won, int First, int Second, int Other) Gamble(int offset)
    {
        var you = new Picker();
        var game = Started(you, new PassiveAgent());
        Put(game, Cards.Basic("Mountain"), 0);
        you.Source = Put(game, Creature("Ogre", "{2}{R}", 3, 3), 0);
        var goblin = Put(game, Creature("Goblin", "{R}", 1, 1), 0);
        var gambit = Put(game, Cards.Named("Desperate Gambit"), 0, Zone.Hand);
        Settle(game);
        for (var i = 0; i < offset; i++)
            game.Rng.Next(2);

        Cast(game, gambit);
        var won = game.Log.OfType<MTGEngine.Core.ChoiceMade>().Last(x => x.Prompt == "flip").Choice == "won";

        int Hit(ObjectId source)
        {
            var before = game.State.Player(P1).Life;
            game.DealDamage(source, TargetRef.Of(P1), 3, false);
            Settle(game);
            return before - game.State.Player(P1).Life;
        }
        var other = Hit(goblin);
        var first = Hit(you.Source);
        var second = Hit(you.Source);
        return (won, first, second, other);
    }

    [Fact]
    public void WonDoublesItsNextDamageOnly()
    {
        var (won, first, second, other) = Enumerable.Range(0, 16).Select(Gamble).First(x => x.Won);

        Assert.True(won);
        Assert.Equal(3, other);
        Assert.Equal(6, first);
        Assert.Equal(3, second);
    }

    [Fact]
    public void LostPreventsItsNextDamageOnly()
    {
        var (won, first, second, other) = Enumerable.Range(0, 16).Select(Gamble).First(x => !x.Won);

        Assert.False(won);
        Assert.Equal(3, other);
        Assert.Equal(0, first);
        Assert.Equal(3, second);
    }
}
