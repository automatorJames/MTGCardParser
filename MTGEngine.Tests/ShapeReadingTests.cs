namespace MTGEngine.Tests;

/// <summary>What a permanent is or becomes, read by the rules and not from overrides, and what it keeps of what it was.</summary>
public sealed class ShapeReadingTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class Eager : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Max)),
            YesNo => new DecisionResponse(Yes: true),
            ChooseAction => DecisionResponse.Pass,
            _ => new DecisionResponse(),
        };
    }

    static Game Start()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 40)), Cards.DeckOf("B", (Cards.Basic("Plains"), 40)), new Eager(), new Eager(), 0);
        game.Emit(new TurnBegan(1, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static ObjectId Put(Game game, CardDefinition card, int owner)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, new(owner), new(owner), Zone.Hand)));
        game.MoveToZone(id, Zone.Battlefield, new(owner), position: 0);
        Settle(game);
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

    static Characteristics Now(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id));

    static void Turn(Game game, PlayerId whose)
    {
        game.Emit(new TurnBegan(game.State.Turn + 1, whose));
        game.Emit(new StepBegan(Step.Main1, whose));
    }

    /// <summary>"During turns other than yours, this artifact is a 2/3 gargoyle artifact creature with flying".</summary>
    [Fact]
    public void Warden_of_the_wall_wakes_on_the_other_turn()
    {
        var game = Start();
        var warden = Put(game, Cards.Named("Warden of the Wall"), 0);
        Assert.False(Now(game, warden).IsCreature);
        Turn(game, P1);
        var now = Now(game, warden);
        Assert.Equal((true, 2, 3), (now.IsCreature, now.Power, now.Toughness));
        Assert.True(now.HasKeyword("Flying"));
    }

    /// <summary>"During your turn, as long as Kaito has one or more loyalty counters on him, he's a 3/4 ninja creature and has hexproof": and no planeswalker meanwhile.</summary>
    [Fact]
    public void Kaito_is_a_creature_and_no_planeswalker_on_his_turn()
    {
        var game = Start();
        var kaito = Put(game, Cards.Named("Kaito, Bane of Nightmares"), 0);
        var now = Now(game, kaito);
        Assert.Equal((true, 3, 4), (now.IsCreature, now.Power, now.Toughness));
        Assert.DoesNotContain("Planeswalker", now.Types);
        Assert.True(now.HasKeyword("Hexproof"));
        Turn(game, P1);
        now = Now(game, kaito);
        Assert.False(now.IsCreature);
        Assert.Contains("Planeswalker", now.Types);
    }

    /// <summary>"Metalcraft — this artifact is a 5/5 golem artifact creature as long as you control three or more artifacts".</summary>
    [Fact]
    public void Rusted_relic_needs_three_artifacts()
    {
        var game = Start();
        var relic = Put(game, Cards.Named("Rusted Relic"), 0);
        Put(game, Cards.Named("Bonesplitter"), 0);
        Assert.False(Now(game, relic).IsCreature);
        Put(game, Cards.Named("Bonesplitter"), 0);
        Assert.Equal((true, 5), (Now(game, relic).IsCreature, Now(game, relic).Power));
    }

    /// <summary>"Lands you control are 2/2 creatures with first strike. They're still lands."</summary>
    [Fact]
    public void Natural_emergence_leaves_them_lands()
    {
        var game = Start();
        var mine = Put(game, Cards.Basic("Forest"), 0);
        var theirs = Put(game, Cards.Basic("Plains"), 1);
        // (It returns a red or green enchantment as it enters: another one is there for that.)
        Put(game, Cards.Named("Natural Emergence"), 0);
        var emergence = game.State.Battlefield.Any(x => x.Card.Name == "Natural Emergence");
        if (!emergence)
            game.Emit(new ObjectCreated(new GameObject(new ObjectId(game.State.NextObjectId), Cards.Named("Natural Emergence"), P0, P0, Zone.Battlefield)));
        var now = Now(game, mine);
        Assert.Equal((true, 2, 2), (now.IsCreature, now.Power, now.Toughness));
        Assert.Contains("Land", now.Types);
        Assert.Contains("Forest", now.Subtypes);
        Assert.True(now.HasKeyword("FirstStrike"));
        Assert.False(Now(game, theirs).IsCreature);
    }

    /// <summary>"Each noncreature artifact is an artifact creature …": an artifact creature keeps its other card types and its subtypes (205.1b).</summary>
    [Fact]
    public void An_artifact_creature_keeps_what_it_was()
    {
        var game = Start();
        var splitter = Put(game, Cards.Named("Bonesplitter"), 0);
        var both = Put(game, Cards.Named("Bonesplitter") with { Types = ["Artifact", "Enchantment"] }, 0);
        Put(game, Cards.Named("March of the Machines"), 0);
        Assert.True(Now(game, splitter).IsCreature);
        Assert.Contains("Equipment", Now(game, splitter).Subtypes);
        Assert.Contains("Enchantment", Now(game, both).Types);
    }

    /// <summary>"Nontoken creatures you control are forest lands in addition to their other types".</summary>
    [Fact]
    public void Lands_that_are_forests_too()
    {
        var game = Start();
        Put(game, Cards.Basic("Forest"), 0);
        var bear = Put(game, Cards.Named("Grizzly Bears"), 0);
        Put(game, Cards.Named("Ashaya, Soul of the Wild"), 0);
        var now = Now(game, bear);
        Assert.Contains("Land", now.Types);
        Assert.Contains("Creature", now.Types);
        Assert.Contains("Forest", now.Subtypes);
        Assert.Contains("Bear", now.Subtypes);
    }

    /// <summary>"Whenever an opponent casts a creature spell, this creature isn't a creature until end of turn".</summary>
    [Fact]
    public void Weeping_angel_stands_still()
    {
        var game = Start();
        var angel = Put(game, Cards.Named("Weeping Angel"), 1);
        var bear = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(bear, Cards.Named("Grizzly Bears"), P0, P0, Zone.Hand)));
        game.Emit(new ManaAdded(P0, Color.Green, 2));
        game.Emit(new PriorityGiven(P0));
        Assert.True(Now(game, angel).IsCreature);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == bear), P0);
        Settle(game);
        Assert.False(Now(game, angel).IsCreature);
    }

    /// <summary>"During turns other than yours, creatures you control get +0/+2": and not during yours.</summary>
    [Fact]
    public void Turns_other_than_yours()
    {
        var game = Start();
        var lynx = Put(game, Cards.Named("Mesa Lynx"), 0);
        Assert.Equal(1, Now(game, lynx).Toughness);
        Turn(game, P1);
        Assert.Equal(3, Now(game, lynx).Toughness);
    }

    /// <summary>"Until your next turn, target legendary creature you control becomes a copy of target creature card in exile with a memory counter on it."</summary>
    [Fact]
    public void A_copy_until_your_next_turn()
    {
        var game = Start();
        var animus = Put(game, Cards.Named("The Animus"), 0);
        var hero = Put(game, Cards.Named("Isamaru, Hound of Konda"), 0);
        var memory = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(memory, Cards.Named("Serra Angel"), P0, P0, Zone.Exile)));
        game.Emit(new CountersChanged(memory, "memory", 1));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == animus), P0);
        Settle(game);
        Assert.Equal(4, Now(game, hero).Power);
        Turn(game, P1);
        Assert.Equal(4, Now(game, hero).Power);
        Turn(game, P0);
        Assert.Equal(2, Now(game, hero).Power);
    }
}
