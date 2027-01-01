using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred and fifty-three (override batch 639): Word of Command - you choose a card from the opponent's hand and, in
/// control of them (PlayerControl "WhileResolving", State.DecidingFor), they play it if able: a land if they could play one, a spell paid
/// only with their lands' mana (Game.OnlyLandMana, ManaPayment.OnlyFrom), controlled again as it resolves (Game.CommandedBy).
/// </summary>
public sealed class EngineRoundSevenHundredFiftyThreeTests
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

    sealed class Commander : IDecisionMaker
    {
        public readonly List<Decision> ForThem = [];
        readonly EagerAgent _inner = new();

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision.Player == P1)
                ForThem.Add(decision);
            return _inner.Decide(state, decision);
        }
    }

    static (Game Game, Commander You, ObjectId Card) Word(CardDefinition chosen, bool mountain = true, bool floating = false, bool theirTurn = false)
    {
        var you = new Commander();
        var game = Started(you, new PassiveAgent());
        var word = Put(game, Cards.Named("Word of Command"), 0, Zone.Hand);
        Put(game, Cards.Basic("Swamp"), 0);
        Put(game, Cards.Basic("Swamp"), 0);
        var card = Put(game, chosen, 1, Zone.Hand);
        if (mountain)
            Put(game, Cards.Basic("Mountain"), 1);
        if (floating)
            game.Emit(new ManaAdded(P1, Color.Red, 1));
        Settle(game);
        if (theirTurn)
            game.Emit(new TurnBegan(game.State.Turn + 1, P1));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == word), P0);
        Settle(game);
        return (game, you, card);
    }

    [Fact]
    public void TheyCastItWithTheirLandsAndYouDecide()
    {
        var (game, you, bolt) = Word(Cards.Named("Lightning Bolt"));

        Assert.Equal(Zone.Graveyard, game.State.Object(bolt).Zone);
        Assert.Equal(P1, game.Log.OfType<SpellCast>().Last().Item.Controller);
        Assert.True(game.State.Battlefield.Single(x => x.Card.Name == "Mountain").Tapped);
        Assert.Contains(you.ForThem, x => x is ChooseTargets);
        Assert.Empty(game.State.PlayerControlList);
    }

    [Fact]
    public void OnlyLandsManaPaysForIt()
    {
        var (game, _, bolt) = Word(Cards.Named("Lightning Bolt"), mountain: false, floating: true);

        Assert.Equal(Zone.Hand, game.State.Object(bolt).Zone);
        Assert.Equal(1, game.State.Player(P1).Pool.Of(Color.Red));
    }

    [Theory]
    [InlineData(true, Zone.Battlefield)]
    // (Never in another player's turn, whatever an effect says: 305.3.)
    [InlineData(false, Zone.Hand)]
    public void ALandIsPlayedInTheirTurn(bool theirTurn, Zone zone)
    {
        var (game, _, forest) = Word(Cards.Basic("Forest"), mountain: false, theirTurn: theirTurn);

        Assert.Equal(zone, game.State.Object(forest).Zone);
        Assert.Equal(P1, game.State.Object(forest).Controller);
    }
}
