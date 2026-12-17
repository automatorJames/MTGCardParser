namespace MTGEngine.Tests;

/// <summary>
/// Engine round nine hundred and thirty-nine, from subagent playtests: a permanent's "if no spells were cast last turn"
/// counted every spell but its own (Village Ironsmith, the only spell cast last turn, transformed anyway).
/// </summary>
public sealed class EngineRoundNineHundredThirtyNineTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        if (game.State.Object(id) is { Zone: Zone.Battlefield, Tapped: true })
            game.Emit(new Untapped(id));
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Mountain"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        foreach (var p in new[] { P0, P1 })
            foreach (var id in game.State.Player(p).Hand.ToList())
                game.MoveToZone(id, Zone.Library);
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

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void A_werewolf_cast_last_turn_counts_as_a_spell_cast_last_turn(bool cast, bool transforms)
    {
        var game = Started();
        ObjectId ironsmith;
        if (cast)
        {
            Put(game, Cards.Basic("Mountain"), P0);
            Put(game, Cards.Basic("Mountain"), P0);
            ironsmith = Put(game, Cards.Named("Village Ironsmith // Ironfang"), P0, Zone.Hand);
            game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == ironsmith), P0);
            Settle(game);
            Assert.Equal(Zone.Battlefield, game.State.Object(ironsmith).Zone);
        }
        else
            ironsmith = Put(game, Cards.Named("Village Ironsmith // Ironfang"), P0);
        game.PlayTurn(P1);
        Assert.Equal(transforms, game.State.Object(ironsmith).Transformed);
    }

    // Ironfang's "if a player cast two or more spells last turn" is an intervening "if": with one spell cast it doesn't
    // trigger at all (603.4), rather than going on the stack to do nothing.
    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    public void Ironfang_triggers_only_after_a_player_cast_two_spells(int spells, bool triggers)
    {
        var game = Started();
        var ironfang = Put(game, Cards.Named("Village Ironsmith // Ironfang"), P1);
        game.Emit(new Transformed(ironfang));
        Assert.True(game.State.Object(ironfang).Transformed);
        for (var i = 0; i < spells; i++)
        {
            Put(game, Cards.Basic("Mountain"), P0);
            var bolt = Put(game, Cards.Named("Lightning Bolt"), P0, Zone.Hand);
            game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == bolt), P0);
            Settle(game);
        }
        var before = game.Log.Count;
        game.PlayTurn(P1);
        Assert.Equal(triggers, game.Log.Skip(before).OfType<Triggered>().Any(x => x.Item.Source == ironfang));
    }
}
