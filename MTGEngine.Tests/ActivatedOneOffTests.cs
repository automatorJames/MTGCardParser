namespace MTGEngine.Tests;

/// <summary>
/// One-off activated abilities written in shapes that work elsewhere (batch 1011): Paladin Danse's "each creature you control
/// that's an artifact or human", Hemlock Vial's "each equipped creature and equipment you control", Djinn of Infinite Deceits'
/// "you can't activate this ability during combat", Plagon's toughness-for-damage on a target, Gríma Wormtongue's "if the
/// sacrificed creature was legendary, amass orcs 2", Feral Appetite's "if a creature card is exiled this way", Kwain's "each
/// player may draw a card, then each player who drew a card this way gains 1 life" and Grenzo, Dungeon Warden's bottom card.
/// </summary>
public sealed class ActivatedOneOffTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class Picker(bool yes = true) : IDecisionMaker
    {
        public List<ObjectId> Pick = [];

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                YesNo => new DecisionResponse(Yes: yes),
                ChooseTargets targets when Pick.Count > 0 => DecisionResponse.Of(targets.Candidates.Where(x => x.IsObject && Pick.Contains(x.Object.Value)).Take(Math.Max(targets.Max, 1))),
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Min > 0 ? targets.Min : targets.Max)),
                ChooseOne => new DecisionResponse(0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static Game Start(Picker us, Picker them = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), us, them ?? new Picker(false), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static ObjectId Put(Game game, CardDefinition card, Zone zone = Zone.Battlefield, PlayerId? owner = null, int position = -1)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var who = owner ?? P0;
        game.Emit(new ObjectCreated(new GameObject(id, card, who, who, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, who, position: position);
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

    static void Activate(Game game, ObjectId source)
    {
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == source), P0);
        Settle(game);
    }

    static bool Has(Game game, ObjectId id, string keyword) => Characteristics.Of(game.State, game.State.Object(id)).HasKeyword(keyword);

    [Fact]
    public void Paladin_danse_makes_artifact_and_human_creatures_indestructible()
    {
        var game = Start(new Picker());
        var danse = Put(game, Cards.Named("Paladin Danse, Steel Maverick"));
        var thopter = Put(game, Cards.Named("Ornithopter"));
        var human = Put(game, Cards.Named("Elite Vanguard"));
        var bear = Put(game, Cards.Named("Grizzly Bears"));

        Activate(game, danse);

        Assert.Equal(Zone.Exile, game.State.Object(danse).Zone);
        Assert.True(Has(game, thopter, "Indestructible"));
        Assert.True(Has(game, human, "Indestructible"));
        // Negative case: a creature that's neither.
        Assert.False(Has(game, bear, "Indestructible"));
    }

    [Fact]
    public void Hemlock_vial_gives_equipped_creatures_and_equipment_deathtouch()
    {
        var game = Start(new Picker());
        Put(game, Cards.Basic("Swamp"));
        var vial = Put(game, Cards.Named("Hemlock Vial"));
        var equipped = Put(game, Cards.Named("Grizzly Bears"));
        var bare = Put(game, Cards.Named("Elite Vanguard"));
        var splitter = Put(game, Cards.Named("Bonesplitter"));
        game.Emit(new Attached(splitter, equipped));

        Activate(game, vial);

        Assert.Equal(Zone.Graveyard, game.State.Object(vial).Zone);
        Assert.True(Has(game, equipped, "Deathtouch"));
        Assert.True(Has(game, splitter, "Deathtouch"));
        // Negative case: a creature with no equipment.
        Assert.False(Has(game, bare, "Deathtouch"));
    }

    [Theory]
    [InlineData(Step.Main1, true)]
    [InlineData(Step.DeclareAttackers, false)]
    public void Djinn_of_infinite_deceits_exchanges_control_only_outside_combat(Step step, bool can)
    {
        var us = new Picker();
        var game = Start(us);
        var djinn = Put(game, Cards.Named("Djinn of Infinite Deceits"));
        var mine = Put(game, Cards.Named("Grizzly Bears"));
        var theirs = Put(game, Cards.Named("Elite Vanguard"), owner: P1);
        us.Pick = [mine, theirs];
        game.Emit(new StepBegan(step, P0));

        // Negative case: during combat it can't be activated.
        Assert.Equal(can, game.LegalActions(P0).OfType<ActivateAbility>().Any(x => x.Source == djinn));
        if (!can)
            return;
        Activate(game, djinn);
        Assert.Equal(P1, game.State.Object(mine).Controller);
        Assert.Equal(P0, game.State.Object(theirs).Controller);
    }

    [Fact]
    public void Plagon_makes_a_target_creature_assign_damage_by_toughness_this_turn()
    {
        var us = new Picker();
        var game = Start(us);
        Put(game, Cards.Basic("Plains"));
        var plagon = Put(game, Cards.Named("Plagon, Lord of the Beach"));
        var wall = Put(game, Cards.Vanilla("Test Wall", "{1}", 0, 4, "Wall"));
        var other = Put(game, Cards.Named("Grizzly Bears"));
        us.Pick = [wall];

        Activate(game, plagon);

        Assert.True(Characteristics.Of(game.State, game.State.Object(wall)).Has("AssignsDamageByToughness"));
        // Negative case: the creature it didn't target.
        Assert.False(Characteristics.Of(game.State, game.State.Object(other)).Has("AssignsDamageByToughness"));
    }

    [Theory]
    [InlineData("Isamaru, Hound of Konda", 2)]
    [InlineData("Grizzly Bears", 0)]
    public void Grima_amasses_orcs_when_the_sacrificed_creature_was_legendary(string fodder, int counters)
    {
        var us = new Picker();
        var game = Start(us);
        var grima = Put(game, Cards.Named("Gríma Wormtongue"));
        var victim = Put(game, Cards.Named(fodder));
        us.Pick = [victim];
        var life = game.State.Player(P1).Life;

        Activate(game, grima);

        Assert.Equal(Zone.Graveyard, game.State.Object(victim).Zone);
        var army = game.State.Battlefield.FirstOrDefault(x => x.Controller == P0 && Characteristics.Of(game.State, x).Subtypes.Contains("Army"));
        // Negative case: a nonlegendary creature makes no army.
        Assert.Equal(counters, army?.Counters?.GetValueOrDefault("+1/+1") ?? 0);
        if (army is not null)
            Assert.Contains("Orc", Characteristics.Of(game.State, army).Subtypes);
    }

    [Theory]
    [InlineData("Grizzly Bears", 1)]
    [InlineData("Shock", 0)]
    public void Feral_appetite_makes_a_pest_for_a_creature_card_it_exiles(string card, int pests)
    {
        var game = Start(new Picker());
        Put(game, Cards.Basic("Forest"));
        Put(game, Cards.Basic("Forest"));
        var appetite = Put(game, Cards.Named("Feral Appetite"));
        var dead = Put(game, Cards.Named(card), Zone.Graveyard, P1);

        Activate(game, appetite);

        Assert.Equal(Zone.Exile, game.State.Object(dead).Zone);
        // Negative case: a noncreature card makes none.
        Assert.Equal(pests, game.State.Battlefield.Count(x => Characteristics.Of(game.State, x).Subtypes.Contains("Pest")));
    }

    [Fact]
    public void Kwain_lets_each_player_draw_and_gain_life()
    {
        var game = Start(new Picker(), new Picker(false));
        var kwain = Put(game, Cards.Named("Kwain, Itinerant Meddler"));
        int Hand(PlayerId p) => game.State.Objects.Values.Count(x => x.Zone == Zone.Hand && x.Owner == p);
        var (ours, theirs) = (Hand(P0), Hand(P1));
        var (ourLife, theirLife) = (game.State.Player(P0).Life, game.State.Player(P1).Life);

        Activate(game, kwain);

        Assert.Equal(ours + 1, Hand(P0));
        Assert.Equal(ourLife + 1, game.State.Player(P0).Life);
        // Negative case: the player who declined neither draws nor gains life.
        Assert.Equal(theirs, Hand(P1));
        Assert.Equal(theirLife, game.State.Player(P1).Life);
    }

    [Theory]
    [InlineData(2, Zone.Battlefield)]
    [InlineData(5, Zone.Graveyard)]
    public void Grenzo_puts_the_bottom_card_onto_the_battlefield_if_its_power_is_no_greater(int power, Zone ends)
    {
        var game = Start(new Picker());
        Put(game, Cards.Basic("Forest"));
        Put(game, Cards.Basic("Forest"));
        var grenzo = Put(game, Cards.Named("Grenzo, Dungeon Warden"));
        var bottom = Put(game, Cards.Vanilla("Test Beast", "{3}", power, power, "Beast"), Zone.Library, position: int.MaxValue);

        Activate(game, grenzo);

        // Negative case: a creature with greater power than Grenzo's 2 stays in the graveyard.
        Assert.Equal(ends, game.State.Object(bottom).Zone);
    }
}
