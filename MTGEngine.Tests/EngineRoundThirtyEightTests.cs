using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>The thirty-eighth engine round: "during your turn" statics, and mana that isn't lost as steps and phases end.</summary>
public sealed class EngineRoundThirtyEightTests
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

    static Game Started() =>
        GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 20)), Cards.DeckOf("B", (Cards.Basic("Plains"), 20)), new PassiveAgent(), new PassiveAgent(), 0);

    [Fact]
    public void PrickleboarIsBiggerOnlyDuringItsControllersTurn()
    {
        var card = Cards.Named("Prickleboar");
        var statics = Assert.Single(card.Abilities.OfType<StaticAbility>(), a => a.While is ItsPhase);

        var game = Started();
        var boar = Put(game, card, 0);
        var onMyTurn = Characteristics.Of(game.State, game.State.Object(boar));
        Assert.Equal(5, onMyTurn.Power);
        Assert.True(onMyTurn.HasKeyword("FirstStrike"));

        game.Emit(new TurnBegan(game.State.Turn + 1, new PlayerId(1)));
        var onTheirs = Characteristics.Of(game.State, game.State.Object(boar));
        Assert.Equal(3, onTheirs.Power);
        Assert.False(onTheirs.HasKeyword("FirstStrike"));
    }

    [Fact]
    public void NaiadMakesSpellsCheaperOnlyOnOtherPlayersTurns()
    {
        var game = Started();
        Put(game, Cards.Named("Naiad of Hidden Coves"), 0);
        var bear = Put(game, Cards.Vanilla("Bear", "{2}{G}", 2, 2), 0, Zone.Hand);

        Assert.Equal(3, game.CostToCast(game.State.Object(bear), new PlayerId(0), ManaCost.Parse("{2}{G}"), null).ManaValue);
        game.Emit(new TurnBegan(game.State.Turn + 1, new PlayerId(1)));
        Assert.Equal(2, game.CostToCast(game.State.Object(bear), new PlayerId(0), ManaCost.Parse("{2}{G}"), null).ManaValue);
    }

    [Fact]
    public void PersonalSanctuaryPreventsDamageToYouDuringYourTurn()
    {
        var game = Started();
        Put(game, Cards.Named("Personal Sanctuary"), 0);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 1);

        game.DealDamage(bear, TargetRef.Of(new PlayerId(0)), 2, combat: true);
        Assert.Equal(20, game.P0().Life);

        game.Emit(new TurnBegan(game.State.Turn + 1, new PlayerId(1)));
        game.DealDamage(bear, TargetRef.Of(new PlayerId(0)), 2, combat: true);
        Assert.Equal(18, game.P0().Life);
    }

    [Fact]
    public void ManaThatDoesntEmptyStaysInThePoolForTheTurn()
    {
        var game = Started();
        Put(game, Cards.Named("Sakura-Tribe Springcaller"), 0);

        // "At the beginning of your upkeep, add {g}. Until end of turn, you don't lose this mana as steps and phases end."
        game.PlayTurn(new PlayerId(0));
        var kept = Assert.Single(game.Log.OfType<ManaKept>());
        Assert.Equal(game.State.Turn, kept.UntilTurn);
        var since = game.Log.SkipWhile(x => x is not ManaKept).ToList();
        Assert.Contains(since, x => x is StepBegan { Step: Step.End });
        Assert.DoesNotContain(since.TakeWhile(x => x is not TemporaryEffectsExpired).OfType<PoolEmptied>(), x => x.Player == new PlayerId(0));

        // "Until end of turn" ends in the cleanup step (514.2), and the mana empties as that step does (500.5).
        Assert.Equal(0, game.P0().Pool.Total);
    }
}
