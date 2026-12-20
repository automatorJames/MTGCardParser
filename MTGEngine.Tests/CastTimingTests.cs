using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Cast and activation timings with more than one part: "cast this spell only during the declare attackers step and only if you've
/// been attacked this step" (the Portal fogs, both parts must hold), and "activate only if this land entered this turn or if you
/// control a basic land" (either part).
/// </summary>
public sealed class CastTimingTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class EagerAgent(Func<YesNo, bool> yesNo = null, Func<ChooseNumber, int> pickNumber = null) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Min > 0 ? targets.Min : targets.Max)),
                YesNo q when yesNo is not null => new DecisionResponse(Yes: yesNo(q)),
                YesNo => new DecisionResponse(Yes: true),
                ChooseNumber asked when pickNumber is not null => new DecisionResponse(Number: pickNumber(asked)),
                ChooseNumber asked => new DecisionResponse(Number: asked.Max),
                ChooseOne => new DecisionResponse(0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield, bool sick = false)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone == Zone.Library)
            game.MoveToZone(id, zone, owner, position: 0);
        else if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        if (!sick)
            game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static CardDefinition Creature(string name, string cost, int power, int toughness, params string[] subtypes)
    {
        var mana = ManaCost.Parse(cost);
        return new(name, mana, [], ["Creature"], [.. subtypes], power, toughness, null, [], [], [.. mana.Colored.Keys]);
    }

    static Game Started(IDecisionMaker first = null, IDecisionMaker second = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), first ?? new EagerAgent(), second ?? new EagerAgent(_ => false), 0);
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

    static void Cast(Game game, ObjectId card)
    {
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(c => c.Card == card), P0);
        Settle(game);
    }

    static void Lands(Game game, params string[] names)
    {
        foreach (var name in names)
            Put(game, Cards.Basic(name), 0);
    }

    static bool CanCast(Game game, ObjectId card) => game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card);

    [Fact]
    public void Kess_casts_one_instant_from_the_graveyard_a_turn_and_exiles_it()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        Lands(game, "Mountain", "Mountain");
        Put(game, Cards.Named("Kess, Dissident Mage"), 0);
        var first = Put(game, Cards.Named("Shock"), 0, Zone.Graveyard);
        var second = Put(game, Cards.Named("Shock"), 0, Zone.Graveyard);
        Assert.True(CanCast(game, first));

        Cast(game, first);

        Assert.Equal(Zone.Exile, game.State.Object(first).Zone);
        Assert.False(CanCast(game, second));
    }

    [Theory]
    [InlineData(Zone.Graveyard, 3)]
    [InlineData(Zone.Hand, 1)]
    public void Alex_wilder_gets_two_power_when_cast_from_anywhere_but_your_hand(Zone from, int power)
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        Lands(game, "Mountain", "Mountain", "Mountain");
        var alex = Put(game, Cards.Named("Alex Wilder, Runaway"), 0, from);
        foreach (var _ in Enumerable.Range(0, 3))
            Put(game, Cards.Basic("Forest"), 0, Zone.Graveyard);

        Cast(game, alex);

        Assert.Equal(Zone.Battlefield, game.State.Object(alex).Zone);
        Assert.Equal(power, Characteristics.Of(game.State, game.State.Object(alex)).Power);
    }

    [Theory]
    [InlineData(3, true)]
    [InlineData(1, false)]
    public void Abaddon_gives_cascade_up_to_the_life_opponents_lost_this_turn(int lost, bool cascades)
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        Lands(game, "Forest", "Forest");
        Put(game, Cards.Named("Abaddon the Despoiler"), 0);
        var elves = Put(game, Cards.Named("Llanowar Elves"), 0, Zone.Library);
        var bears = Put(game, Cards.Named("Grizzly Bears"), 0, Zone.Hand);
        game.Emit(new LifeChanged(P1, -lost, "test"));

        Cast(game, bears);

        Assert.Equal(cascades ? Zone.Battlefield : Zone.Library, game.State.Object(elves).Zone);
    }

    [Theory]
    [InlineData(Step.End, true)]
    [InlineData(Step.Upkeep, false)]
    public void Final_word_phantom_gives_flash_in_an_opponents_end_step(Step step, bool castable)
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        Lands(game, "Forest", "Forest");
        Put(game, Cards.Named("Final-Word Phantom"), 0);
        var bears = Put(game, Cards.Named("Grizzly Bears"), 0, Zone.Hand);
        game.Emit(new TurnBegan(2, P1));
        game.Emit(new StepBegan(step, P0));

        Assert.Equal(castable, CanCast(game, bears));
    }

    [Theory]
    [InlineData(Step.Main1, true)]
    [InlineData(Step.DeclareAttackers, false)]
    public void Basandra_stops_spells_during_combat(Step step, bool castable)
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        Lands(game, "Forest");
        Put(game, Cards.Named("Basandra, Battle Seraph"), 1);
        var growth = Put(game, Cards.Named("Giant Growth"), 0, Zone.Hand);
        Put(game, Cards.Basic("Forest") with { Name = "Bear", Types = ["Creature"], Power = 2, Toughness = 2 }, 0);
        game.Emit(new StepBegan(step, P0));

        Assert.Equal(castable, CanCast(game, growth));
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void A_portal_fog_is_cast_only_while_you_are_being_attacked(bool attacked, bool castable)
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        Lands(game, "Forest", "Forest");
        var fog = Put(game, Cards.Named("Heavy Fog"), 0, Zone.Hand);
        var raider = Put(game, Cards.Basic("Forest") with { Name = "Raider", Types = ["Creature"], Power = 3, Toughness = 3 }, 1);
        game.Emit(new StepBegan(Step.DeclareAttackers, P1));
        if (attacked)
            game.Emit(new AttackersDeclared(P1, [raider], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(raider, TargetRef.Of(P0))));
        Settle(game);

        Assert.Equal(castable, CanCast(game, fog));
    }

    [Fact]
    public void A_portal_fog_isnt_cast_in_your_own_main_phase()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        Lands(game, "Forest", "Forest");
        var fog = Put(game, Cards.Named("Heavy Fog"), 0, Zone.Hand);
        Settle(game);

        Assert.False(CanCast(game, fog));
    }

    // It used to need both: the land had just entered *and* you controlled a basic land.
    [Fact]
    public void Either_condition_lets_the_land_tap_for_mana()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        Put(game, Cards.Named("Gleaming Bastion"), 0);
        var squire = Put(game, Creature("Squire", "{W}", 1, 2, "Human"), 0, Zone.Hand);
        Settle(game);

        Assert.True(CanCast(game, squire));
    }
}
