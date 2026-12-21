using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// One-off timing lines written in the shapes of working cards (overrides 981): Arden Angel's graveyard upkeep roll, Phantasmal
/// Form's lasting 3/3 flying blue illusions, Innocuous Researcher's untap that bars spells until your next turn, Headliner Scarlett's
/// face-down impulse draw, Staff of Eden's legendary reanimation, and Herald of the Forgotten's cycling-card return.
/// </summary>
public sealed class OnsetWrittenLinesTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class EagerAgent(bool yes = true) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Min > 0 ? targets.Min : targets.Max)),
                YesNo => new DecisionResponse(Yes: yes),
                ChooseNumber asked => new DecisionResponse(Number: asked.Max),
                ChooseOne => new DecisionResponse(0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone == Zone.Library)
            game.MoveToZone(id, zone, owner, position: 0);
        else if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static Game Started(bool yes = true, int seed = 0)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new EagerAgent(yes), new PassiveAgent(), seed);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static void Lands(Game game, string name, int count)
    {
        for (var i = 0; i < count; i++)
            Put(game, Cards.Basic(name), 0);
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

    static bool CanCast(Game game, ObjectId card) => game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card);

    static Zone Where(Game game, ObjectId id) => game.State.Object(id).Zone;

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Arden_angel_returns_from_the_graveyard_on_a_roll_of_one_only(int seed)
    {
        var game = Started(seed: seed);
        var angel = Put(game, Cards.Named("Arden Angel"), 0, Zone.Graveyard);
        for (var upkeep = 0; upkeep < 80 && Where(game, angel) == Zone.Graveyard; upkeep++)
        {
            game.Emit(new StepBegan(Step.Upkeep, P0));
            Settle(game);
            Assert.InRange(game.LastDieRoll, 1, 4);
            Assert.Equal(game.LastDieRoll == 1, Where(game, angel) == Zone.Battlefield);
        }
        Assert.Equal(Zone.Battlefield, Where(game, angel));
    }

    [Fact]
    public void Arden_angel_on_the_battlefield_doesnt_roll()
    {
        var game = Started();
        Put(game, Cards.Named("Arden Angel"), 0);
        game.LastDieRoll = 0;

        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);

        Assert.Equal(0, game.LastDieRoll);
    }

    [Fact]
    public void Phantasmal_form_makes_a_creature_a_3_3_flying_blue_illusion_until_end_of_turn()
    {
        var game = Started();
        Lands(game, "Island", 3);
        var bears = Put(game, Cards.Named("Grizzly Bears"), 0);
        var form = Put(game, Cards.Named("Phantasmal Form"), 0, Zone.Hand);

        Cast(game, form);

        var now = Characteristics.Of(game.State, game.State.Object(bears));
        Assert.Equal((3, 3), (now.Power, now.Toughness));
        Assert.True(now.HasKeyword("Flying"));
        Assert.Contains("Illusion", now.Subtypes);
        Assert.Contains("Bear", now.Subtypes);
        Assert.Contains(Color.Blue, now.Colors);
        Assert.Contains(Color.Green, now.Colors);

        game.Emit(new StepBegan(Step.Cleanup, P0));
        game.Emit(new TemporaryEffectsExpired(game.State.Turn));
        var later = Characteristics.Of(game.State, game.State.Object(bears));
        Assert.Equal((2, 2), (later.Power, later.Toughness));
        Assert.False(later.HasKeyword("Flying"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Innocuous_researcher_untapping_its_lands_bars_spells_until_your_next_turn(bool untap)
    {
        var game = Started(untap);
        Put(game, Cards.Named("Innocuous Researcher"), 0);
        Lands(game, "Island", 3);
        foreach (var land in game.State.Battlefield.Where(x => x.Card.Name == "Island").ToList())
            game.Emit(new Tapped(land.Id));
        var spell = Put(game, Cards.Named("Divination"), 0, Zone.Hand);

        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);

        Assert.Equal(untap, game.State.Battlefield.Where(x => x.Card.Name == "Island").All(x => !x.Tapped));
        // Back in a main phase with untapped lands: a sorcery is castable only if the lands weren't untapped this way.
        foreach (var land in game.State.Battlefield.Where(x => x.Card.Name == "Island"))
            game.Emit(new Untapped(land.Id));
        game.Emit(new StepBegan(Step.Main1, P0));
        Assert.Equal(!untap, CanCast(game, spell));
    }

    [Fact]
    public void Headliner_scarlett_exiles_the_top_card_face_down_and_lets_you_play_it_this_turn()
    {
        var game = Started();
        Put(game, Cards.Named("Headliner Scarlett"), 0);
        Lands(game, "Island", 3);
        var top = Put(game, Cards.Named("Divination"), 0, Zone.Library);

        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);

        Assert.True(game.State.Object(top) is { Zone: Zone.Exile, FaceDown: true });
        game.Emit(new StepBegan(Step.Main1, P0));
        Assert.True(CanCast(game, top));
    }

    [Fact]
    public void Staff_of_eden_reanimates_a_legendary_permanent_card_but_not_one_named_staff_of_eden()
    {
        var game = Started();
        var otherStaff = Put(game, Cards.Named("Staff of Eden, Vault's Key"), 0, Zone.Graveyard);
        var gandalf = Put(game, Cards.Named("Gandalf the White"), 1, Zone.Graveyard);
        var bears = Put(game, Cards.Named("Grizzly Bears"), 1, Zone.Graveyard);

        Put(game, Cards.Named("Staff of Eden, Vault's Key"), 0);
        Settle(game);

        Assert.True(game.State.Object(gandalf) is { Zone: Zone.Battlefield } back && back.Controller == P0);
        Assert.Equal(Zone.Graveyard, Where(game, otherStaff));
        Assert.Equal(Zone.Graveyard, Where(game, bears));
    }

    [Fact]
    public void Herald_of_the_forgotten_cast_returns_permanent_cards_with_cycling_or_typecycling()
    {
        var game = Started();
        Lands(game, "Plains", 8);
        var monitor = Put(game, Cards.Named("Shefet Monitor"), 0, Zone.Graveyard);
        var abomination = Put(game, Cards.Named("Twisted Abomination"), 0, Zone.Graveyard);
        var bears = Put(game, Cards.Named("Grizzly Bears"), 0, Zone.Graveyard);
        var herald = Put(game, Cards.Named("Herald of the Forgotten"), 0, Zone.Hand);

        Cast(game, herald);

        Assert.Equal(Zone.Battlefield, Where(game, herald));
        Assert.Equal(Zone.Battlefield, Where(game, monitor));
        Assert.Equal(Zone.Battlefield, Where(game, abomination));
        Assert.Equal(Zone.Graveyard, Where(game, bears));
    }

    [Fact]
    public void Herald_of_the_forgotten_put_onto_the_battlefield_returns_nothing()
    {
        var game = Started();
        var monitor = Put(game, Cards.Named("Shefet Monitor"), 0, Zone.Graveyard);

        Put(game, Cards.Named("Herald of the Forgotten"), 0);
        Settle(game);

        Assert.Equal(Zone.Graveyard, Where(game, monitor));
    }
}
