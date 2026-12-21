namespace MTGEngine.Tests;

/// <summary>
/// More one-off activated abilities in working shapes (batch 1016): Cliffside Rescuer's protection from each of your
/// opponents, The Master, Mesmerist's skulk and goad, Dungeoneer's Pack, Magus of the Order's Natural Order, Katsumasa's
/// animation (base 1/1 unless it's a vehicle), Arwen's counters, Yggdrasil's return, Bronzebeak Foragers' "target card with
/// mana value x exiled with this creature", Urza's free play, Bilbo's 111 life, Obeka's end of the turn and Progenitor's
/// Icon's flash for the chosen type.
/// </summary>
public sealed class ActivatedMoreOneOffTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class Picker(bool yes = true) : IDecisionMaker
    {
        public ObjectId? Pick;

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                YesNo => new DecisionResponse(Yes: yes),
                ChooseTargets targets when Pick is { } pick && targets.Candidates.Any(x => x.IsObject && x.Object == pick) => DecisionResponse.Of(targets.Candidates.Where(x => x.IsObject && x.Object == pick)),
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(targets.Min, 1))),
                ChooseNumber asked => new DecisionResponse(Number: asked.Max),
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

    static void Lands(Game game, string name, int count)
    {
        for (var i = 0; i < count; i++)
            Put(game, Cards.Basic(name));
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

    static bool CanActivate(Game game, ObjectId source) => game.LegalActions(P0).OfType<ActivateAbility>().Any(x => x.Source == source);

    static void Activate(Game game, ObjectId source, string containing = "")
    {
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == source && x.Text.Contains(containing, StringComparison.OrdinalIgnoreCase)), P0);
        Settle(game);
    }

    static Characteristics Of(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id));

    [Fact]
    public void Cliffside_rescuer_protects_a_permanent_from_the_opponent()
    {
        var us = new Picker();
        var game = Start(us);
        var rescuer = Put(game, Cards.Named("Cliffside Rescuer"));
        var bear = Put(game, Cards.Named("Grizzly Bears"));
        var other = Put(game, Cards.Named("Elite Vanguard"));
        us.Pick = bear;

        Activate(game, rescuer);

        Assert.Equal(Zone.Graveyard, game.State.Object(rescuer).Zone);
        Assert.Contains(Of(game, bear).Keywords, x => x.StartsWith("Protection", StringComparison.Ordinal));
        // Negative case: the permanent it didn't target.
        Assert.DoesNotContain(Of(game, other).Keywords, x => x.StartsWith("Protection", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(2, true)]
    [InlineData(5, false)]
    public void The_master_gives_skulk_and_goads_a_creature_no_stronger(int power, bool can)
    {
        var us = new Picker();
        var game = Start(us);
        var master = Put(game, Cards.Named("The Master, Mesmerist"));
        var theirs = Put(game, Cards.Vanilla("Test Beast", "{2}", power, power, "Beast"), owner: P1);
        us.Pick = theirs;

        // Negative case: a creature with greater power can't be the target.
        Assert.Equal(can, CanActivate(game, master));
        if (!can)
            return;
        Activate(game, master);
        Assert.True(Of(game, theirs).HasKeyword("Skulk"));
    }

    [Fact]
    public void Dungeoneers_pack_gives_life_a_card_a_treasure_and_the_initiative()
    {
        var game = Start(new Picker());
        Lands(game, "Forest", 2);
        var pack = Put(game, Cards.Named("Dungeoneer's Pack"));
        game.Emit(new Untapped(pack));
        var life = game.State.Player(P0).Life;
        int Hand() => game.State.Objects.Values.Count(x => x.Zone == Zone.Hand && x.Owner == P0);
        var hand = Hand();

        Activate(game, pack);

        Assert.Equal(life + 3, game.State.Player(P0).Life);
        // A card, and the Undercity's first room's basic land.
        Assert.Equal(hand + 2, Hand());
        Assert.Contains(game.State.Battlefield, x => x.Controller == P0 && Characteristics.Of(game.State, x).Subtypes.Contains("Treasure"));
    }

    [Fact]
    public void Magus_of_the_order_trades_two_green_creatures_for_one_from_the_library()
    {
        var us = new Picker();
        var game = Start(us);
        Lands(game, "Forest", 1);
        var magus = Put(game, Cards.Named("Magus of the Order"));
        var elves = Put(game, Cards.Named("Llanowar Elves"));
        var found = Put(game, Cards.Named("Grizzly Bears"), Zone.Library);
        us.Pick = elves;

        Activate(game, magus);

        Assert.Equal(Zone.Graveyard, game.State.Object(magus).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(elves).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(found).Zone);
    }

    [Fact]
    public void Katsumasa_animates_a_noncreature_artifact_as_a_1_1_flyer()
    {
        var us = new Picker();
        var game = Start(us);
        Lands(game, "Island", 3);
        var katsumasa = Put(game, Cards.Named("Katsumasa, the Animator"));
        var stone = Put(game, Cards.Named("Mind Stone"));
        us.Pick = stone;

        Activate(game, katsumasa, "{2}{u}");

        var traits = Of(game, stone);
        Assert.Contains("Creature", traits.Types);
        Assert.True(traits.HasKeyword("Flying"));
        Assert.Equal(1, traits.Power);
        Assert.Equal(1, traits.Toughness);
    }

    [Fact]
    public void Arwen_shares_counters_with_the_creature_she_protects()
    {
        var us = new Picker();
        var game = Start(us);
        Lands(game, "Forest", 1);
        var arwen = Put(game, Cards.Named("Arwen, Mortal Queen"));
        Assert.Equal(1, game.State.Object(arwen).Counters?.GetValueOrDefault("indestructible") ?? 0);
        var bear = Put(game, Cards.Named("Grizzly Bears"));
        us.Pick = bear;

        Activate(game, arwen);

        Assert.True(Of(game, bear).HasKeyword("Indestructible"));
        Assert.True(Of(game, bear).HasKeyword("Lifelink"));
        Assert.Equal(1, game.State.Object(bear).Counters?.GetValueOrDefault("+1/+1") ?? 0);
        Assert.Equal(1, game.State.Object(arwen).Counters?.GetValueOrDefault("lifelink") ?? 0);
        // Negative case: the cost took Arwen's own indestructible counter.
        Assert.Equal(0, game.State.Object(arwen).Counters?.GetValueOrDefault("indestructible") ?? 0);
    }

    [Fact]
    public void Yggdrasil_returns_a_creature_card_it_exiled_with_haste()
    {
        var game = Start(new Picker());
        Lands(game, "Forest", 4);
        var tree = Put(game, Cards.Named("Yggdrasil, Rebirth Engine"));
        var bear = Put(game, Cards.Named("Grizzly Bears"), Zone.Exile, P1);
        game.Emit(new ExiledWith(new ExileLink(tree, game.State.Object(tree).ZoneChangeCount, bear, game.State.Object(bear).ZoneChangeCount)));
        var other = Put(game, Cards.Named("Elite Vanguard"), Zone.Exile, P1);

        Activate(game, tree, "{4}");

        Assert.Equal(Zone.Battlefield, game.State.Object(bear).Zone);
        Assert.Equal(P0, game.State.Object(bear).Controller);
        Assert.True(Of(game, bear).HasKeyword("Haste"));
        // Negative case: a card exiled some other way stays.
        Assert.Equal(Zone.Exile, game.State.Object(other).Zone);
    }

    [Fact]
    public void Bronzebeak_foragers_bins_a_card_it_exiled_for_x_life()
    {
        var us = new Picker();
        var game = Start(us);
        Lands(game, "Plains", 3);
        var foragers = Put(game, Cards.Named("Bronzebeak Foragers"));
        var bear = Put(game, Cards.Named("Grizzly Bears"), Zone.Exile, P1);
        game.Emit(new ExiledWith(new ExileLink(foragers, game.State.Object(foragers).ZoneChangeCount, bear, game.State.Object(bear).ZoneChangeCount)));
        us.Pick = bear;
        var life = game.State.Player(P0).Life;

        Activate(game, foragers, "{x}");

        Assert.Equal(Zone.Graveyard, game.State.Object(bear).Zone);
        Assert.Equal(life + 2, game.State.Player(P0).Life);
    }

    [Fact]
    public void Urza_exiles_the_top_card_and_lets_you_cast_it_free()
    {
        var game = Start(new Picker());
        var urza = Put(game, Cards.Named("Urza, Lord High Artificer"));
        game.Emit(new ManaAdded(P0, null, 5));
        foreach (var card in game.State.Objects.Values.Where(x => x.Zone == Zone.Library && x.Owner == P0).ToList())
            game.MoveToZone(card.Id, Zone.Graveyard);
        var bear = Put(game, Cards.Named("Grizzly Bears"), Zone.Library);

        Activate(game, urza, "{5}");

        Assert.Equal(Zone.Exile, game.State.Object(bear).Zone);
        // With no mana left, it's cast free.
        Assert.Contains(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == bear);
    }

    [Theory]
    [InlineData(111, true)]
    [InlineData(110, false)]
    public void Bilbo_searches_only_with_111_life(int life, bool can)
    {
        var game = Start(new Picker());
        Lands(game, "Forest", 5);
        var bilbo = Put(game, Cards.Named("Bilbo, Birthday Celebrant"));
        game.Emit(new ManaAdded(P0, Color.White, 1));
        game.Emit(new ManaAdded(P0, Color.Black, 1));
        game.Emit(new LifeChanged(P0, life - game.State.Player(P0).Life, "test"));

        Assert.Equal(can, CanActivate(game, bilbo));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Obeka_lets_the_active_player_end_the_turn(bool yes)
    {
        var game = Start(new Picker(yes));
        var obeka = Put(game, Cards.Named("Obeka, Brute Chronologist"));
        var bear = Put(game, Cards.Named("Grizzly Bears"), Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Green, 2));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == bear), P0);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == obeka), P0);

        game.ResolveStack();

        // Ending the turn exiles the spell still on the stack. Negative case: the active player declines, and it resolves.
        Settle(game);
        Assert.Equal(yes ? Zone.Exile : Zone.Battlefield, game.State.Object(bear).Zone);
    }

    [Theory]
    [InlineData("Bear", true)]
    [InlineData("Elf", false)]
    public void Progenitors_icon_lets_a_spell_of_the_chosen_type_be_cast_as_though_it_had_flash(string chosen, bool can)
    {
        var game = Start(new Picker());
        var icon = Put(game, Cards.Named("Progenitor's Icon"));
        game.Emit(new ChoiceRecorded(icon, "CreatureType", chosen));
        var bear = Put(game, Cards.Named("Grizzly Bears"), Zone.Hand);

        Activate(game, icon, "flash");
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new ManaAdded(P0, Color.Green, 2));

        // Negative case: a spell not of the chosen type waits for the main phase.
        Assert.Equal(can, game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == bear));
    }
}
