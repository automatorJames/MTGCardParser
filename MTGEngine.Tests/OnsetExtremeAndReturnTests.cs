using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Override 986: players picked by the fewest creatures or most lands (Gor Muldrak, Tectonic Hellion), Endurance's graveyard to the
/// bottom of its owner's library, and Fang's and Otherworldly Escort's one return as spirits.
/// </summary>
public sealed class OnsetExtremeAndReturnTests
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


    [Fact]
    public void Gor_muldrak_gives_a_salamander_to_the_player_with_fewer_creatures()
    {
        var game = Started();
        Put(game, Cards.Named("Gor Muldrak, Amphinologist"), 0);
        Put(game, Cards.Named("Grizzly Bears"), 0);
        Put(game, Cards.Named("Grizzly Bears"), 1);

        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);

        Assert.Single(game.State.Battlefield, x => x.IsToken && x.Controller == P1 && x.Card.Subtypes.Contains("Salamander"));
        Assert.DoesNotContain(game.State.Battlefield, x => x.IsToken && x.Controller == P0);
    }

    [Fact]
    public void Gor_muldrak_gives_both_players_a_salamander_when_tied()
    {
        var game = Started();
        Put(game, Cards.Named("Gor Muldrak, Amphinologist"), 0);
        Put(game, Cards.Named("Grizzly Bears"), 1);

        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);

        Assert.Single(game.State.Battlefield, x => x.IsToken && x.Controller == P0);
        Assert.Single(game.State.Battlefield, x => x.IsToken && x.Controller == P1);
    }

    [Fact]
    public void Tectonic_hellion_makes_the_player_with_the_most_lands_sacrifice_two()
    {
        var game = Started();
        var hellion = Put(game, Cards.Named("Tectonic Hellion"), 0);
        Lands(game, "Island", 2);
        for (var i = 0; i < 4; i++)
            Put(game, Cards.Basic("Plains"), 1);

        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new AttackersDeclared(P0, [hellion]));
        Settle(game);

        Assert.Equal(2, game.State.Battlefield.Count(x => x.Controller == P1 && x.Card.Name == "Plains"));
        Assert.Equal(2, game.State.Battlefield.Count(x => x.Controller == P0 && x.Card.Name == "Island"));
    }

    [Fact]
    public void Endurance_puts_a_graveyard_on_the_bottom_of_its_library()
    {
        var game = Started();
        var bears = Put(game, Cards.Named("Grizzly Bears"), 0, Zone.Graveyard);
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Graveyard);

        Put(game, Cards.Named("Endurance"), 0);
        Settle(game);

        Assert.Equal(Zone.Library, Where(game, bears));
        Assert.Equal(Zone.Library, Where(game, bolt));
        var library = game.State.Player(P0).Library;
        Assert.Contains(library.TakeLast(2), x => x == bears);
        Assert.Contains(library.TakeLast(2), x => x == bolt);
    }

    [Fact]
    public void Fang_returns_once_as_a_spirit()
    {
        var game = Started();
        var fang = Put(game, Cards.Named("Fang, Roku's Companion"), 0);
        Settle(game);

        game.MoveToZone(fang, Zone.Graveyard, P0);
        Settle(game);
        var back = game.State.Battlefield.Single(x => x.Card.Name == "Fang, Roku's Companion");
        Assert.Contains("Spirit", Characteristics.Of(game.State, back).Subtypes);

        game.MoveToZone(back.Id, Zone.Graveyard, P0);
        Settle(game);
        Assert.DoesNotContain(game.State.Battlefield, x => x.Card.Name == "Fang, Roku's Companion");
    }

    [Fact]
    public void Otherworldly_escort_returns_once_as_a_spirit_detective_with_charge_counters()
    {
        var game = Started();
        var escort = Put(game, Cards.Named("Otherworldly Escort"), 0);
        Settle(game);

        game.MoveToZone(escort, Zone.Graveyard, P0);
        Settle(game);
        var back = game.State.Battlefield.Single(x => x.Card.Name == "Otherworldly Escort");
        var traits = Characteristics.Of(game.State, back);
        Assert.True(traits.IsCreature);
        Assert.Contains("Spirit", traits.Subtypes);
        Assert.Contains("Detective", traits.Subtypes);
        Assert.DoesNotContain("Human", traits.Subtypes);
        Assert.Equal(4, back.CountersOf("charge"));

        game.MoveToZone(back.Id, Zone.Graveyard, P0);
        Settle(game);
        Assert.DoesNotContain(game.State.Battlefield, x => x.Card.Name == "Otherworldly Escort");
    }
}
