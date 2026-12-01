using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>The fifty-fifth engine round: blight, keyword actions as events, "if you attacked / played a land / haven't cast a spell from your hand this turn", and standing step skips.</summary>
public sealed class EngineRoundFiftyFiveTests
{
    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 20)), Cards.DeckOf("B", (Cards.Basic("Plains"), 20)), new GreedyAgent(attacks: false), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, new PlayerId(0)));
        for (var i = 0; i < 4; i++)
            Put(game, Cards.Basic("Island"), 0);
        return game;
    }

    [Fact]
    public void ShadowUrchinBlightsAsItAttacks()
    {
        var game = Started();
        var urchin = Put(game, Cards.Named("Shadow Urchin"), 0);

        // "Whenever this creature attacks, blight 1." The urchin is the only creature you control.
        game.Emit(new AttackersDeclared(new PlayerId(0), [urchin]));
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(1, game.State.Object(urchin).CountersOf("-1/-1"));
        Assert.Contains(game.Log, x => x is KeywordActionTaken { Keyword: "Blight" });
    }

    [Fact]
    public void LurkingChupacabraSeesACreatureExplore()
    {
        var game = Started();
        Put(game, Cards.Named("Lurking Chupacabra"), 0);
        var scout = Put(game, Cards.Vanilla("Scout", "{1}{G}", 2, 2), 0);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 1);

        // The scout explores (the top card is a land, so it goes to hand); "whenever a creature you control explores, target creature an opponent controls gets -2/-2 until end of turn."
        KeywordActions.Execute(new KeywordAction([new KeywordInstance("Explore")]), new EffectContext(game, new PlayerId(0), scout, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance)));
        game.CheckStateAndTriggers();
        game.ResolveStack();
        game.CheckStateAndTriggers();
        Assert.Equal(Zone.Graveyard, game.State.Object(bear).Zone);
    }

    [Fact]
    public void RuinRaiderRewardsAnAttackAtTheEndStep()
    {
        var game = Started();
        var raider = Put(game, Cards.Named("Ruin Raider"), 0);
        var hand = game.P0().Hand.Count;

        // No attack this turn: "if you attacked this turn" fails.
        game.Emit(new StepBegan(Step.End, new PlayerId(0)));
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(hand, game.P0().Hand.Count);

        game.Emit(new AttackersDeclared(new PlayerId(0), [raider]));
        game.Emit(new StepBegan(Step.End, new PlayerId(0)));
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(hand + 1, game.P0().Hand.Count);
    }

    [Fact]
    public void JemLightfooteDrawsWhenNoSpellWasCastFromHand()
    {
        var game = Started();
        Put(game, Cards.Named("Jem Lightfoote, Sky Explorer"), 0);
        var hand = game.P0().Hand.Count;

        // "At the beginning of your end step, if you haven't cast a spell from your hand this turn, draw a card."
        game.Emit(new StepBegan(Step.End, new PlayerId(0)));
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(hand + 1, game.P0().Hand.Count);

        // A new turn with a spell cast from hand: no draw.
        game.Emit(new TurnBegan(game.State.Turn + 1, new PlayerId(0)));
        game.Emit(new StepBegan(Step.Main1, new PlayerId(0)));
        var needle = Put(game, Cards.Named("Lodestone Needle // Guidestone Compass"), 0, Zone.Hand);
        hand = game.P0().Hand.Count;
        game.Take(Assert.Single(game.LegalActions(new PlayerId(0)).OfType<CastSpell>(), x => x.Card == needle), new PlayerId(0));
        game.ResolveStack();
        game.Emit(new StepBegan(Step.End, new PlayerId(0)));
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(hand - 1, game.P0().Hand.Count);
    }

    [Fact]
    public void NecropotenceSkipsYourDrawStepAndEonHubEveryUpkeep()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 20)), Cards.DeckOf("B", (Cards.Basic("Plains"), 20)), new PassiveAgent(), new PassiveAgent(), 0);
        Put(game, Cards.Named("Necropotence"), 0);
        Put(game, Cards.Named("Eon Hub"), 0);

        var before = game.Log.Count;
        game.PlayTurn(new PlayerId(0));
        var turn = game.Log.Skip(before).ToList();
        Assert.Contains(turn, x => x is StepSkipped { Step: Step.Draw } skipped && skipped.Player == new PlayerId(0));
        Assert.Contains(turn, x => x is StepSkipped { Step: Step.Upkeep });
        Assert.DoesNotContain(turn, x => x is Drew drew && drew.Player == new PlayerId(0));

        before = game.Log.Count;
        game.PlayTurn(new PlayerId(1));
        turn = game.Log.Skip(before).ToList();
        Assert.Contains(turn, x => x is StepSkipped { Step: Step.Upkeep } skipped && skipped.Player == new PlayerId(1));
        Assert.DoesNotContain(turn, x => x is StepSkipped { Step: Step.Draw });
        Assert.Contains(turn, x => x is Drew drew && drew.Player == new PlayerId(1));
    }
}
