namespace MTGEngine.Tests;

public sealed class SecondCardAndSpellTests
{
    static readonly PlayerId You = new(0);
    static readonly PlayerId Opponent = new(1);

    static ObjectId Put(Game game, CardDefinition card, PlayerId player, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, player, player, Zone.Hand)));
        game.MoveToZone(id, zone, player);
        return id;
    }

    static Game Started(string name, PlayerId active)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 20)),
            Cards.DeckOf("B", (Cards.Basic("Forest"), 20)), handSize: 0);
        game.Emit(new TurnBegan(1, active));
        game.Emit(new StepBegan(Step.Main1, active));
        Put(game, Cards.Named(name), You);
        return game;
    }

    [Theory]
    [InlineData("The Council of Four", true, true)]
    [InlineData("The Council of Four", false, false)]
    [InlineData("Trouble in Pairs", true, true)]
    [InlineData("Trouble in Pairs", false, true)]
    public void SecondDrawAndSpellCountPerPlayer(string name, bool opponentsTurn, bool fires)
    {
        var game = Started(name, opponentsTurn ? Opponent : You);
        for (var n = 1; n <= 3; n++)
        {
            game.Draw(Opponent, 1);
            game.CheckStateAndTriggers();
            Assert.Equal(fires && n == 2 ? 1 : 0, game.State.Stack.Count);
            game.ResolveStack();
        }
        Assert.Equal(fires ? 1 : 0, game.P0().Hand.Count);

        for (var n = 1; n <= 3; n++)
        {
            var id = Put(game, Cards.Vanilla("Bear", "{G}", 2, 2), Opponent, Zone.Stack);
            game.Emit(new SpellCast(new StackItem(game.State.NextStackId, Opponent, id, StackKind.Spell, [], [], Spell: id)));
            game.CheckStateAndTriggers();
            Assert.Equal(fires && n == 2 ? 2 : 1, game.State.Stack.Count);
            game.ResolveStack();
        }
        if (name == "The Council of Four")
            Assert.Equal(fires ? 1 : 0, game.BattlefieldOf(0).Count(o => o.IsToken && o.Card.Subtypes.Contains("Knight")));
        else
            Assert.Equal(2, game.P0().Hand.Count);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TroubleInPairsCountsOnlyCreaturesAttackingYou(bool both)
    {
        var game = Started("Trouble in Pairs", Opponent);
        var first = Put(game, Cards.Vanilla("Bear", "{G}", 2, 2), Opponent);
        var second = Put(game, Cards.Vanilla("Ox", "{W}", 2, 2), Opponent);
        var walker = Put(game, new CardDefinition("Walker", ManaCost.Parse("{3}"), [], ["Planeswalker"], [], null, null, 4, [], [], []), You);
        var targets = ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(first, TargetRef.Of(You))
            .Add(second, both ? TargetRef.Of(You) : TargetRef.Of(walker));
        game.Emit(new AttackersDeclared(Opponent, [first, second], targets));
        game.CheckStateAndTriggers();
        Assert.Equal(both ? 1 : 0, game.State.Stack.Count);
    }
}
