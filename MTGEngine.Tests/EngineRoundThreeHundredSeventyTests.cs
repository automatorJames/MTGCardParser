using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round three hundred and seventy (override batch 259): Psychic Rebuttal - with spell mastery, the spell it counters is
/// copied first (new targets allowed), then countered.
/// </summary>
public sealed class EngineRoundThreeHundredSeventyTests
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

    static (ObjectId Spike, ObjectId Rebuttal) SpikeAtMe(Game game, int sorceriesInGraveyard)
    {
        for (var i = 0; i < sorceriesInGraveyard; i++)
            Put(game, Cards.Named("Divination"), 0, Zone.Graveyard);
        var rebuttal = Put(game, Cards.Named("Psychic Rebuttal"), 0, Zone.Hand);
        var spike = Put(game, Cards.Named("Lightning Bolt"), 1, Zone.Hand);
        game.Emit(new ManaAdded(P1, Color.Red, 1));
        game.Emit(new ManaAdded(P0, Color.Blue, 2));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == spike), P1);
        return (spike, rebuttal);
    }

    static int Life(Game game, PlayerId player) => game.State.Player(player).Life;

    [Fact]
    public void WithSpellMasteryTheCounteredSpellIsCopied()
    {
        var game = Started();
        var (spike, rebuttal) = SpikeAtMe(game, 2);

        Cast(game, rebuttal);

        Assert.Equal(Zone.Graveyard, game.State.Object(spike).Zone);
        Assert.Single(game.Log.OfType<Countered>());
        Assert.Single(game.Log.OfType<SpellCopied>());
        // The original is countered; the copy, mine, deals its 3 damage to a player.
        Assert.Equal(37, Life(game, P0) + Life(game, P1));
    }

    [Fact]
    public void WithoutSpellMasteryItOnlyCounters()
    {
        var game = Started();
        var (spike, rebuttal) = SpikeAtMe(game, 1);

        Cast(game, rebuttal);

        Assert.Equal(Zone.Graveyard, game.State.Object(spike).Zone);
        Assert.Empty(game.Log.OfType<SpellCopied>());
        Assert.Equal(40, Life(game, P0) + Life(game, P1));
    }

    [Fact]
    public void DecliningTheCopyOnlyCounters()
    {
        var game = Started(new EagerAgent(yesNo: _ => false));
        var (spike, rebuttal) = SpikeAtMe(game, 2);

        Cast(game, rebuttal);

        Assert.Equal(Zone.Graveyard, game.State.Object(spike).Zone);
        Assert.Equal(40, Life(game, P0) + Life(game, P1));
    }
}
