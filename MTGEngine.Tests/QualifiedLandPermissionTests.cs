namespace MTGEngine.Tests;

public sealed class QualifiedLandPermissionTests
{
    static readonly PlayerId Player = new(0);

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 20)),
            Cards.DeckOf("B", (Cards.Basic("Plains"), 20)), handSize: 0);
        game.Emit(new StepBegan(Step.Main1, Player));
        return game;
    }

    static ObjectId Put(Game game, CardDefinition card, Zone zone)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, Player, Player, Zone.Hand)));
        game.MoveToZone(id, zone, Player, position: 0);
        return id;
    }

    [Theory]
    [InlineData("Hazezon, Shaper of Sand", Zone.Graveyard, "Desert")]
    [InlineData("Isu the Abominable", Zone.Library, "Snow-Covered Island")]
    [InlineData("Crystal Skull, Isu Spyglass", Zone.Library, "Darksteel Citadel")]
    public void OnlyMatchingLandsCanBePlayed(string source, Zone from, string matching)
    {
        var game = Started();
        Put(game, Cards.Named(source), Zone.Battlefield);
        var ordinary = Put(game, Cards.Basic("Island"), from);
        Assert.DoesNotContain(game.LegalActions(Player), a => a is PlayLand land && land.Card == ordinary);

        var allowed = Put(game, Cards.Named(matching), from);
        Assert.Contains(game.LegalActions(Player), a => a is PlayLand land && land.Card == allowed);
    }

    [Theory]
    [InlineData(Color.Green, 1)]
    [InlineData(Color.White, 1)]
    [InlineData(Color.Blue, 1)]
    [InlineData(Color.Red, 0)]
    public void IsuAcceptsOnlyTheThreeListedColors(Color color, int counters)
    {
        var game = Started();
        var isu = Put(game, Cards.Named("Isu the Abominable"), Zone.Battlefield);
        game.CheckStateAndTriggers();
        Assert.Empty(game.State.Stack);

        game.Emit(new ManaAdded(Player, color, 1));
        Put(game, Cards.Named("Wall of Shards"), Zone.Battlefield);
        game.CheckStateAndTriggers();
        Assert.Single(game.State.Stack);
        game.ResolveStack();

        Assert.Equal(counters, game.State.Object(isu).CountersOf("+1/+1"));
    }
}
