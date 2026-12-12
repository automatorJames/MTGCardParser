using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round four hundred and fifty-five (override batch 344): Uba Mask - each player may play the cards they exiled with it this
/// turn - and Breaking Wave flipping every creature's tapped state at once (ToggleTapped, as it had tapped them all).
/// </summary>
public sealed class EngineRoundFourHundredFiftyFiveTests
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

    /// <summary>Records, at its first main phase of <see cref="Turn"/>, which exiled cards it could play as lands.</summary>
    sealed class Watcher : IDecisionMaker
    {
        public int Turn = -1;
        public HashSet<ObjectId> Playable;

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is ChooseAction choose && state.Turn == Turn && state.Step == Step.Main1 && Playable is null)
                Playable = choose.Options.OfType<PlayLand>().Select(x => x.Card).Where(x => state.Object(x).Zone == Zone.Exile).ToHashSet();
            return decision is ChooseAction ? DecisionResponse.Pass : new DecisionResponse();
        }
    }

    [Fact]
    public void ADrawnCardIsExiledAndPlayableThisTurn()
    {
        var game = Started(new PassiveAgent(), new PassiveAgent());
        Put(game, Cards.Named("Uba Mask"), 0);
        Settle(game);
        var top = game.State.Player(P0).Library[0];

        game.Draw(P0, 1);

        Assert.Equal(Zone.Exile, game.State.Object(top).Zone);
        Assert.Contains(game.LegalActions(P0), x => x is PlayLand land && land.Card == top);

        // The opponent's card, exiled this turn too: theirs, not yours.
        var theirs = game.State.Player(P1).Library[0];
        game.Draw(P1, 1);
        Assert.Equal(Zone.Exile, game.State.Object(theirs).Zone);
        Assert.DoesNotContain(game.LegalActions(P0), x => x is PlayLand land && land.Card == theirs);
    }

    [Fact]
    public void OnlyThisTurnsAndOnlyYourOwn()
    {
        var you = new Watcher();
        var game = Started(you, new PassiveAgent());
        Put(game, Cards.Named("Uba Mask"), 0);
        Settle(game);
        // Turn 1 (no draw); turn 2, yours: your draw is exiled; turn 3, theirs: theirs is.
        game.PlayTurn(P1);
        var old = game.State.Player(P0).Library[0];
        game.PlayTurn(P0);
        var theirs = game.State.Player(P1).Library[0];
        game.PlayTurn(P1);
        Assert.Equal(Zone.Exile, game.State.Object(old).Zone);
        Assert.Equal(Zone.Exile, game.State.Object(theirs).Zone);
        var drawn = game.State.Player(P0).Library[0];
        you.Turn = game.State.Turn + 1;

        game.PlayTurn(P0);

        Assert.NotNull(you.Playable);
        Assert.Contains(drawn, you.Playable);
        Assert.DoesNotContain(old, you.Playable);
        Assert.DoesNotContain(theirs, you.Playable);
    }

    [Fact]
    public void BreakingWaveFlipsEachCreature()
    {
        var game = Started(new PassiveAgent(), new PassiveAgent());
        for (var i = 0; i < 4; i++)
            Put(game, Cards.Basic("Island"), 0);
        var tapped = Put(game, Creature("Bear", "{1}{G}", 2, 2), 0);
        var untapped = Put(game, Creature("Ogre", "{2}{R}", 3, 3), 1);
        game.Emit(new Tapped(tapped));
        Settle(game);

        Cast(game, Put(game, Cards.Named("Breaking Wave"), 0, Zone.Hand));

        Assert.False(game.State.Object(tapped).Tapped);
        Assert.True(game.State.Object(untapped).Tapped);
    }
}
