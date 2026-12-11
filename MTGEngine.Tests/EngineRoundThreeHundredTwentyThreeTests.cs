using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round three hundred and twenty-three (override batch 212): a play permission that costs more, PlayCard.Extra
/// ("a spell cast this way costs {2} more to cast") on PlayPermission.Extra. Elite Spellbinder and Invasion of Gobakhan.
/// </summary>
public sealed class EngineRoundThreeHundredTwentyThreeTests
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

    static (Game Game, ObjectId Taken) Spellbound(string card)
    {
        var game = Started();
        var taken = Put(game, Creature("Squire", "{1}{W}", 2, 2, "Human"), 1, Zone.Hand);
        Put(game, Cards.Named(card), 0);
        Settle(game);
        return (game, taken);
    }

    static bool Castable(Game game, PlayerId player, ObjectId card) =>
        game.LegalActions(player).OfType<CastSpell>().Any(c => c.Card == card);

    [Theory]
    [InlineData("Elite Spellbinder")]
    [InlineData("Invasion of Gobakhan // Lightshield Array")]
    public void TheExiledCardCostsItsOwnerTwoMore(string card)
    {
        var (game, taken) = Spellbound(card);
        Assert.Equal(Zone.Exile, game.State.Object(taken).Zone);

        // On the owner's own turn, a turn later: the permission lasts while the card stays exiled.
        game.Emit(new TurnBegan(game.State.Turn + 1, P1));
        game.Emit(new StepBegan(Step.Main1, P1));
        game.Emit(new ManaAdded(P1, Color.White, 2));
        Assert.False(Castable(game, P1, taken));

        game.Emit(new ManaAdded(P1, Color.White, 2));
        Assert.True(Castable(game, P1, taken));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(c => c.Card == taken), P1);
        Settle(game);

        Assert.Equal(Zone.Battlefield, game.State.Object(taken).Zone);
        Assert.Equal(0, game.State.Player(P1).Pool.Total);
    }

    [Fact]
    public void OnlyTheOwnerMayCastTheExiledCard()
    {
        var (game, taken) = Spellbound("Elite Spellbinder");
        game.Emit(new ManaAdded(P0, Color.White, 6));

        Assert.False(Castable(game, P0, taken));
    }
}
