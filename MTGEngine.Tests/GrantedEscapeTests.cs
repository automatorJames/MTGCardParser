namespace MTGEngine.Tests;

public sealed class GrantedEscapeTests
{
    static readonly PlayerId Player = new(0);

    static ObjectId Put(Game game, CardDefinition card, Zone zone = Zone.Graveyard)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, Player, Player, Zone.Hand)));
        game.MoveToZone(id, zone, Player);
        return id;
    }

    static Game Started(CardDefinition grant, out ObjectId source)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 20)),
            Cards.DeckOf("B", (Cards.Basic("Plains"), 20)), handSize: 0);
        game.Emit(new StepBegan(Step.Main1, Player));
        source = Put(game, grant, Zone.Battlefield);
        Settle(game);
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

    static IEnumerable<CastSpell> Casts(Game game, ObjectId card) =>
        game.LegalActions(Player).OfType<CastSpell>().Where(a => a.Card == card);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void StandingGrantRequiresMatchingTypeManaAndThreeOtherCards(bool dinosaurs)
    {
        var game = Started(dinosaurs ? Cards.Named("Welcome to . . . // Jurassic Park").Back : Cards.Named("The Master of Keys"), out _);
        var creature = Cards.Vanilla("Bear", "{W}", 2, 2);
        var card = Put(game, dinosaurs ? creature with { Subtypes = ["Dinosaur"] } : creature with { Types = ["Enchantment", "Creature"] });
        var other = Put(game, creature);
        var first = Put(game, Cards.Basic("Island"));
        game.Emit(new ManaAdded(Player, Color.White, 1));
        Assert.Empty(Casts(game, card));
        game.Emit(new PoolEmptied(Player));
        game.Emit(new ManaAdded(Player, Color.Green, 1));
        var second = Put(game, Cards.Basic("Island"));
        Assert.Empty(Casts(game, card));
        game.Emit(new ManaAdded(Player, Color.White, 1));
        Assert.Empty(Casts(game, other));
        game.Take(Assert.Single(Casts(game, card)), Player);
        Settle(game);
        Assert.Equal(Zone.Battlefield, game.State.Object(card).Zone);
        Assert.All(new[] { first, second, other }, id => Assert.Equal(Zone.Exile, game.State.Object(id).Zone));
    }

    [Theory]
    [InlineData(false, 3, true)]
    [InlineData(true, 4, true)]
    [InlineData(false, 4, false)]
    public void DesdemonaGrantsEscapeToOneArtifactOrCheapCreature(bool artifact, int value, bool eligible)
    {
        var game = Started(Cards.Named("Desdemona, Freedom's Edge"), out var source);
        var creature = Cards.Vanilla("Golem", "{" + value + "}", 2, 2);
        var card = Put(game, artifact ? creature with { Types = ["Artifact", "Creature"] } : creature);
        Put(game, Cards.Basic("Island"));
        game.Emit(new AttackersDeclared(Player, [source]));
        Settle(game);
        game.Emit(new StepBegan(Step.Main2, Player));
        game.Emit(new ManaAdded(Player, Color.White, value));
        Assert.Empty(Casts(game, card));
        Put(game, Cards.Basic("Island"));
        Assert.Equal(eligible, Casts(game, card).Any());
    }

    [Fact]
    public void DialGivesEscapeOnlyToTheLegendaryTarget()
    {
        var game = Started(Cards.Named("Confession Dial"), out var source);
        var creature = Cards.Vanilla("Knight", "{W}", 2, 2);
        var ordinary = Put(game, creature);
        var legend = Put(game, creature with { Supertypes = ["Legendary"] });
        Put(game, Cards.Basic("Island"));
        Put(game, Cards.Basic("Island"));
        game.Emit(new ManaAdded(Player, Color.White, 1));
        Assert.Empty(Casts(game, legend));
        game.Take(Assert.Single(game.LegalActions(Player).OfType<ActivateAbility>(), a => a.Source == source), Player);
        Settle(game);
        Assert.Single(Casts(game, legend));
        Assert.Empty(Casts(game, ordinary));
    }
}
