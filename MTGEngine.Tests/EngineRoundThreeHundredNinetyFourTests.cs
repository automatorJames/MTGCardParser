using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round three hundred and ninety-four (override batch 283): Burning-Rune Demon - may search for two cards with different names
/// not named it; an opponent chooses the one put into your hand, the other goes to your graveyard.
/// </summary>
public sealed class EngineRoundThreeHundredNinetyFourTests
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

    /// <summary>Records who chose among the revealed cards.</summary>
    sealed class Watcher(bool search) : IDecisionMaker
    {
        public List<PlayerId> Choosers { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is ChooseTargets { Candidates.Count: 2 } picking && picking.Max == 1)
                Choosers.Add(picking.Player);
            return new EagerAgent(yesNo: _ => search).Decide(state, decision);
        }
    }

    static (Game Game, List<ObjectId> Moved, Watcher Them) Enter(bool search)
    {
        var them = new Watcher(search);
        var game = Started(new Watcher(search), them);
        foreach (var name in new[] { "Burning-Rune Demon", "Ogre", "Elf" })
            Put(game, name == "Burning-Rune Demon" ? Cards.Named(name) : Creature(name, "{2}", 2, 2), 0, Zone.Library);
        var before = game.State.Player(P0).Library.ToHashSet();
        Put(game, Cards.Named("Burning-Rune Demon"), 0);
        Settle(game);
        var moved = before.Where(id => game.State.Object(id).Zone != Zone.Library).ToList();
        return (game, moved, them);
    }

    [Fact]
    public void TheOpponentsChoiceGoesToHandAndTheOtherToTheGraveyard()
    {
        var (game, moved, them) = Enter(search: true);

        Assert.Equal(2, moved.Count);
        var cards = moved.Select(game.State.Object).ToList();
        Assert.Single(cards, c => c.Zone == Zone.Hand);
        Assert.Single(cards, c => c.Zone == Zone.Graveyard);
        Assert.NotEqual(cards[0].Card.Name, cards[1].Card.Name);
        Assert.DoesNotContain(cards, c => c.Card.Name == "Burning-Rune Demon");
        Assert.Equal([P1], them.Choosers);
    }

    [Fact]
    public void DecliningMovesNothing()
    {
        var (_, moved, _) = Enter(search: false);

        Assert.Empty(moved);
    }
}
