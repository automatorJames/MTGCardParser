namespace MTGEngine.Tests;

/// <summary>
/// Activated and loyalty abilities with a count, a condition or a chosen type (batch 1012): the Bobbleheads' "up to x target
/// creatures you control …, where x is the number of bobbleheads you control as you activate this ability", Jiang Yanggu's
/// "if you don't control a creature named mowu, create mowu", Kindred Boon's "target creature you control of the chosen type"
/// and Isolated Watchtower's "activate only if an opponent controls at least two more lands than you".
/// </summary>
public sealed class ActivatedCountedTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class Picker : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                YesNo => new DecisionResponse(Yes: true),
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Where(x => x.IsObject && state.Object(x.Object.Value) is { } o && o.Card.Types.Contains("Creature")).Take(targets.Max)),
                ChooseNumber asked => new DecisionResponse(Number: asked.Max),
                ChooseOne => new DecisionResponse(0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static Game Start()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new Picker(), new Picker(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static ObjectId Put(Game game, CardDefinition card, PlayerId? owner = null)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var who = owner ?? P0;
        game.Emit(new ObjectCreated(new GameObject(id, card, who, who, Zone.Hand)));
        game.MoveToZone(id, Zone.Battlefield, who);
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

    static IEnumerable<ActivateAbility> Activations(Game game, ObjectId source) => game.LegalActions(P0).OfType<ActivateAbility>().Where(x => x.Source == source);

    static void Activate(Game game, ObjectId source, string containing)
    {
        game.Take(Activations(game, source).First(x => x.Text.Contains(containing, StringComparison.OrdinalIgnoreCase)), P0);
        Settle(game);
    }

    static bool Has(Game game, ObjectId id, string keyword) => Characteristics.Of(game.State, game.State.Object(id)).HasKeyword(keyword);

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    public void Endurance_bobblehead_targets_as_many_creatures_as_you_have_bobbleheads(int bobbleheads, int helped)
    {
        var game = Start();
        for (var i = 0; i < 3; i++)
            Put(game, Cards.Basic("Forest"));
        var bobble = Put(game, Cards.Named("Endurance Bobblehead"));
        for (var i = 1; i < bobbleheads; i++)
            Put(game, Cards.Named("Agility Bobblehead"));
        var creatures = Enumerable.Range(0, 3).Select(_ => Put(game, Cards.Named("Grizzly Bears"))).ToList();

        Activate(game, bobble, "up to x");

        // Negative case: with one bobblehead, one creature.
        Assert.Equal(helped, creatures.Count(x => Has(game, x, "Indestructible")));
        Assert.Equal(helped, creatures.Count(x => Characteristics.Of(game.State, game.State.Object(x)).Power == 3));
    }

    [Fact]
    public void Agility_bobblehead_gives_haste_to_up_to_x_creatures()
    {
        var game = Start();
        for (var i = 0; i < 3; i++)
            Put(game, Cards.Basic("Forest"));
        var bobble = Put(game, Cards.Named("Agility Bobblehead"));
        var creatures = Enumerable.Range(0, 2).Select(_ => Put(game, Cards.Named("Grizzly Bears"))).ToList();

        Activate(game, bobble, "up to x");

        // Negative case: one bobblehead, so one of the two.
        Assert.Equal(1, creatures.Count(x => Has(game, x, "Haste")));
    }

    [Fact]
    public void Jiang_yanggu_makes_mowu_only_while_you_dont_control_one()
    {
        var game = Start();
        var jiang = Put(game, Cards.Named("Jiang Yanggu"));
        int Dogs() => game.State.Battlefield.Count(x => x.Controller == P0 && Characteristics.Of(game.State, x).Subtypes.Contains("Dog"));

        Activate(game, jiang, "mowu");
        Assert.Equal(1, Dogs());
        var mowu = game.State.Battlefield.First(x => Characteristics.Of(game.State, x).Subtypes.Contains("Dog"));
        Assert.Equal(3, Characteristics.Of(game.State, mowu).Power);

        game.Emit(new TurnBegan(3, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        Activate(game, jiang, "mowu");

        // Negative case: with Mowu already out, no second one.
        Assert.Equal(1, Dogs());
    }

    [Theory]
    [InlineData("Bear", 1)]
    [InlineData("Elf", 0)]
    public void Kindred_boon_puts_a_divinity_counter_on_a_creature_of_the_chosen_type(string chosen, int counters)
    {
        var game = Start();
        Put(game, Cards.Basic("Plains"));
        Put(game, Cards.Basic("Plains"));
        var boon = Put(game, Cards.Named("Kindred Boon"));
        game.Emit(new ChoiceRecorded(boon, "CreatureType", chosen));
        var bear = Put(game, Cards.Named("Grizzly Bears"));

        var can = Activations(game, boon).Any();
        if (can)
            Activate(game, boon, "divinity");

        // Negative case: a creature not of the chosen type can't be targeted.
        Assert.Equal(counters > 0, can);
        Assert.Equal(counters, game.State.Object(bear).Counters?.GetValueOrDefault("divinity") ?? 0);
        Assert.Equal(counters > 0, Has(game, bear, "Indestructible"));
    }

    [Theory]
    [InlineData(5, true)]
    [InlineData(4, false)]
    public void Isolated_watchtower_works_only_when_an_opponent_has_two_more_lands(int theirLands, bool can)
    {
        var game = Start();
        Put(game, Cards.Basic("Forest"));
        Put(game, Cards.Basic("Forest"));
        var tower = Put(game, Cards.Named("Isolated Watchtower"));
        for (var i = 0; i < theirLands; i++)
            Put(game, Cards.Basic("Plains"), P1);

        // Three lands against five: two more. Negative case: against four, it can't be activated.
        Assert.Equal(can, Activations(game, tower).Any(x => x.Text.Contains("scry", StringComparison.OrdinalIgnoreCase)));
    }
}
