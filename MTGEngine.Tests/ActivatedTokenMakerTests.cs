namespace MTGEngine.Tests;

/// <summary>
/// Activated token makers (batch 1013): Cleaver Skaab's "create two tokens that are copies of the sacrificed creature", Dino
/// DNA's "create a token that's a copy of target creature card exiled with this artifact, except it's a 6/6 green dinosaur
/// creature with trample" and Acorn Catapult's "that permanent's controller or that player creates a 1/1 green squirrel
/// creature token".
/// </summary>
public sealed class ActivatedTokenMakerTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class Picker : IDecisionMaker
    {
        public TargetRef? Pick;

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                YesNo => new DecisionResponse(Yes: true),
                ChooseTargets targets when Pick is { } pick && targets.Candidates.Contains(pick) => DecisionResponse.Of([pick]),
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(targets.Min, 1))),
                ChooseOne => new DecisionResponse(0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static Game Start(Picker us)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), us, new Picker(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static ObjectId Put(Game game, CardDefinition card, Zone zone = Zone.Battlefield, PlayerId? owner = null)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var who = owner ?? P0;
        game.Emit(new ObjectCreated(new GameObject(id, card, who, who, Zone.Hand)));
        game.MoveToZone(id, zone, who);
        game.Emit(new SummoningSicknessCleared(who));
        return id;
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

    static void Lands(Game game, int count)
    {
        for (var i = 0; i < count; i++)
            Put(game, Cards.Basic("Forest"));
    }

    static List<GameObject> Tokens(Game game, PlayerId controller) => game.State.Battlefield.Where(x => x.Controller == controller && x.IsToken).ToList();

    [Fact]
    public void Cleaver_skaab_makes_two_copies_of_the_sacrificed_zombie()
    {
        var game = Start(new Picker());
        Lands(game, 3);
        var skaab = Put(game, Cards.Named("Cleaver Skaab"));
        var zombie = Put(game, Cards.Vanilla("Test Zombie", "{1}{B}", 3, 1, "Zombie"));
        var bear = Put(game, Cards.Named("Grizzly Bears"));

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == skaab), P0);
        Settle(game);

        Assert.Equal(Zone.Graveyard, game.State.Object(zombie).Zone);
        var tokens = Tokens(game, P0);
        Assert.Equal(2, tokens.Count);
        Assert.All(tokens, x => Assert.Equal(3, Characteristics.Of(game.State, x).Power));
        // Negative case: a non-zombie isn't the cost.
        Assert.Equal(Zone.Battlefield, game.State.Object(bear).Zone);
    }

    [Fact]
    public void Dino_dna_makes_a_6_6_green_dinosaur_copy_of_a_card_it_exiled()
    {
        var us = new Picker();
        var game = Start(us);
        Lands(game, 6);
        var dna = Put(game, Cards.Named("Dino DNA"));
        var card = Put(game, Cards.Named("Elite Vanguard"), Zone.Exile);
        game.Emit(new ExiledWith(new ExileLink(dna, game.State.Object(dna).ZoneChangeCount, card, game.State.Object(card).ZoneChangeCount)));
        us.Pick = TargetRef.Of(card);

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == dna && x.Text.Contains("{6}")), P0);
        Settle(game);

        var token = Assert.Single(Tokens(game, P0));
        var traits = Characteristics.Of(game.State, token);
        Assert.Equal(6, traits.Power);
        Assert.Equal(6, traits.Toughness);
        Assert.True(traits.HasKeyword("Trample"));
        Assert.Contains("Dinosaur", traits.Subtypes);
        // Negative case: the copy's own creature types are replaced.
        Assert.DoesNotContain("Human", traits.Subtypes);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Acorn_catapult_gives_the_squirrel_to_whoever_it_hit(bool creature)
    {
        var us = new Picker();
        var game = Start(us);
        Lands(game, 1);
        var catapult = Put(game, Cards.Named("Acorn Catapult"));
        var victim = Put(game, Cards.Vanilla("Test Wall", "{1}", 0, 4, "Wall"), owner: P1);
        us.Pick = creature ? TargetRef.Of(victim) : TargetRef.Of(P1);
        var life = game.State.Player(P1).Life;

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == catapult), P0);
        Settle(game);

        Assert.Equal(creature ? life : life - 1, game.State.Player(P1).Life);
        Assert.Single(Tokens(game, P1));
        // Negative case: the catapult's controller gets none.
        Assert.Empty(Tokens(game, P0));
    }
}
