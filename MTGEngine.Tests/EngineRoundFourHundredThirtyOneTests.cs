using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round four hundred and thirty-one (override batch 320): Robber of the Rich - attacking while the defender has more cards in
/// hand exiles their top card, which you may cast, mana spent as any color, during any turn you attacked with a rogue. And a mill's count
/// is read for the player milling.
/// </summary>
public sealed class EngineRoundFourHundredThirtyOneTests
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

    sealed class Raid : IDecisionMaker
    {
        public ImmutableList<ObjectId> Attack = [];
        public ObjectId Watch;
        public readonly HashSet<int> OfferedOnTurn = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is ChooseAction { Player.Value: 0 } choose && choose.Options.OfType<CastSpell>().Any(x => x.Card == Watch))
                OfferedOnTurn.Add(state.Turn);
            return decision switch
            {
                ChooseAttackers attackers => DecisionResponse.Of(attackers.Candidates.Where(Attack.Contains)),
                ChooseBlockers => new DecisionResponse(Blocks: []),
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(1, targets.Min))),
                YesNo => new DecisionResponse(Yes: true),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
        }
    }

    static (Game Game, Raid Raid, ObjectId Bolt) Robbed(int theirHand)
    {
        var raid = new Raid();
        var game = Started(raid, raid);
        var robber = Put(game, Cards.Named("Robber of the Rich"), 0);
        // Only green mana: the bolt is paid for as though it were red.
        Put(game, Cards.Basic("Forest"), 0);
        for (var i = 0; i < theirHand; i++)
            Put(game, Creature("Squire", "{W}", 1, 2), 1, Zone.Hand);
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 1, Zone.Library);
        raid.Attack = [robber];
        raid.Watch = bolt;
        Settle(game);
        game.PlayTurn(P0);
        return (game, raid, bolt);
    }

    [Fact]
    public void TheirTopCardIsExiledAndCastableThatTurn()
    {
        var (game, raid, bolt) = Robbed(theirHand: 5);

        Assert.Equal(Zone.Exile, game.State.Object(bolt).Zone);
        Assert.NotEmpty(raid.OfferedOnTurn);
    }

    [Fact]
    public void NotDuringATurnYouDidntAttackWithARogue()
    {
        var (game, raid, bolt) = Robbed(theirHand: 5);
        raid.OfferedOnTurn.Clear();

        game.PlayTurn(P1);

        Assert.Equal(Zone.Exile, game.State.Object(bolt).Zone);
        Assert.Empty(raid.OfferedOnTurn);
    }

    [Fact]
    public void NothingWhenTheyDontHaveMoreCards()
    {
        var (game, _, bolt) = Robbed(theirHand: 0);

        Assert.Equal(Zone.Library, game.State.Object(bolt).Zone);
    }

    // "Defending player mills half their library": counted from the milling player's library (Lord Xander counted the attacker's).
    [Fact]
    public void LordXanderMillsHalfTheDefendersLibrary()
    {
        var raid = new Raid();
        var game = Started(raid, raid);
        var xander = Put(game, Cards.Named("Lord Xander, the Collector"), 0);
        for (var i = 0; i < 10; i++)
            Put(game, Cards.Basic("Plains"), 0, Zone.Library);
        raid.Attack = [xander];
        Settle(game);
        var theirs = game.State.Player(P1).Library.Count;
        game.PlayTurn(P0);

        Assert.Equal(theirs - theirs / 2, game.State.Player(P1).Library.Count);
    }
}
