using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round four hundred and forty-nine (override batch 338): Firesong and Sunspeaker - whenever a white instant or sorcery spell
/// causes you to gain life (its own gain or its lifelink), 3 damage to a creature or player.
/// </summary>
public sealed class EngineRoundFourHundredFortyNineTests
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

    sealed class Aimer : IDecisionMaker
    {
        public List<TargetRef> Want = [];

        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets => DecisionResponse.Of([.. Want.Where(targets.Candidates.Contains).Append(targets.Candidates[0]).Take(1)]),
            ChooseAction => DecisionResponse.Pass,
            _ => new DecisionResponse(),
        };
    }

    static (Game Game, Aimer You) Board()
    {
        var you = new Aimer();
        var game = Started(you, new PassiveAgent());
        Put(game, Cards.Named("Firesong and Sunspeaker"), 0);
        Put(game, Cards.Basic("Mountain"), 0);
        Put(game, Cards.Basic("Plains"), 0);
        Settle(game);
        return (game, you);
    }

    // Lightning Helix is red (lifelink) and white: its lifelink gain and its own gain each set off 3 more.
    [Fact]
    public void HelixTriggersTwice()
    {
        var (game, you) = Board();
        you.Want = [TargetRef.Of(P1)];

        Cast(game, Put(game, Cards.Named("Lightning Helix"), 0, Zone.Hand));

        Assert.Equal(26, game.State.Player(P0).Life);
        Assert.Equal(11, game.State.Player(P1).Life);
    }

    // A red-only spell's lifelink gains life, but it isn't white.
    [Fact]
    public void RedBoltGainsButDoesNotTrigger()
    {
        var (game, you) = Board();
        you.Want = [TargetRef.Of(P1)];

        Cast(game, Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Hand));

        Assert.Equal(23, game.State.Player(P0).Life);
        Assert.Equal(17, game.State.Player(P1).Life);
    }

    [Fact]
    public void SalveTriggersOnAWhiteGain()
    {
        var (game, you) = Board();
        var bear = Put(game, Creature("Bear", "{1}{G}", 2, 2), 1);
        Settle(game);
        // The salve can only target a player; the trigger takes the bear.
        you.Want = [TargetRef.Of(bear), TargetRef.Of(P0)];

        Cast(game, Put(game, Cards.Named("Healing Salve"), 0, Zone.Hand));

        Assert.Equal(23, game.State.Player(P0).Life);
        Assert.Equal(Zone.Graveyard, game.State.Object(bear).Zone);
    }

    // The opponent's white gain isn't "you".
    [Fact]
    public void OpponentsGainDoesNotTrigger()
    {
        var (game, you) = Board();
        you.Want = [TargetRef.Of(P1)];

        Cast(game, Put(game, Cards.Named("Healing Salve"), 0, Zone.Hand));

        Assert.Equal(23, game.State.Player(P1).Life);
        Assert.Equal(20, game.State.Player(P0).Life);
    }
}
