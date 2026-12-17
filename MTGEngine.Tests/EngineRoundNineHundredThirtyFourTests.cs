using MTGEngine.Agents.Heuristics;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round nine hundred and thirty-four, from harness playtests: Doomsday put its five cards into the hand and
/// exiled nothing; Brain Freeze's storm made no copies once Brain Freeze was countered; Lion's Eye Diamond discarded the
/// spell it paid for; and bot misplays: Diabolic Edict at a player with no creatures, Chain of Vapor copied with nothing
/// to bounce, Wirewood Symbiote returning its most valuable elf as its cost.
/// </summary>
public sealed class EngineRoundNineHundredThirtyFourTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class Agent : IDecisionMaker
    {
        public Func<TargetRef, bool> Aim = _ => true;

        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets when targets.Candidates.Where(Aim).ToList() is { Count: > 0 } aimed => DecisionResponse.Of(aimed.Take(Math.Max(1, targets.Max))),
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(1, targets.Min))),
            YesNo => new DecisionResponse(Yes: true),
            ChooseOne => new DecisionResponse(0),
            ChooseAction => DecisionResponse.Pass,
            _ => new DecisionResponse(),
        };
    }

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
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
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), first ?? new Agent(), second ?? new Agent(), 0);
        foreach (var p in new[] { P0, P1 })
            foreach (var id in game.State.Player(p).Hand.ToList())
                game.MoveToZone(id, Zone.Library);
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

    static void Lands(Game game, PlayerId player, string land, int count)
    {
        for (var i = 0; i < count; i++)
            Put(game, Cards.Basic(land), player);
    }

    [Fact]
    public void Doomsday_leaves_five_cards_on_top_of_the_library_and_exiles_the_rest()
    {
        var game = Started();
        Lands(game, P0, "Swamp", 3);
        var dead = new[] { Put(game, Creature("Old", "{1}", 1, 1), P0, Zone.Graveyard), Put(game, Creature("Older", "{1}", 1, 1), P0, Zone.Graveyard) };
        var library = game.State.Player(P0).Library.Count;
        var doomsday = Put(game, Cards.Named("Doomsday"), P0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == doomsday), P0);
        Settle(game);
        Assert.Equal(5, game.State.Player(P0).Library.Count);
        Assert.Empty(game.State.Player(P0).Hand);
        Assert.Equal([doomsday], game.State.Player(P0).Graveyard);
        Assert.Equal(library + dead.Length - 5, game.State.InZone(Zone.Exile, P0).Count());
        Assert.Equal(10, game.State.Player(P0).Life);
    }

    [Fact]
    public void Brain_freeze_storm_copies_it_even_when_it_was_countered()
    {
        var you = new Agent();
        var them = new Agent();
        var game = Started(you, them);
        Lands(game, P0, "Island", 4);
        Lands(game, P1, "Island", 2);
        you.Aim = x => x.Player == P1;
        var first = Put(game, Cards.Named("Brain Freeze"), P0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == first), P0);
        Settle(game);
        var second = Put(game, Cards.Named("Brain Freeze"), P0, Zone.Hand);
        var library = game.State.Player(P1).Library.Count;
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == second), P0);
        game.CheckStateAndTriggers();
        Assert.Equal(2, game.State.Stack.Count);
        them.Aim = x => x.Object == second;
        var counter = Put(game, Cards.Named("Counterspell"), P1, Zone.Hand);
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == counter), P1);
        game.ResolveStack();
        Assert.Equal(Zone.Graveyard, game.State.Object(second).Zone);
        Settle(game);
        Assert.Equal(library - 3, game.State.Player(P1).Library.Count);
    }

    [Fact]
    public void Lions_eye_diamond_doesnt_discard_the_spell_it_pays_for()
    {
        var game = Started();
        Put(game, Cards.Named("Lion's Eye Diamond"), P0);
        var spell = Put(game, Creature("Spell", "{B}", 1, 1), P0, Zone.Hand);
        var other = Put(game, Cards.Basic("Swamp"), P0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        Assert.DoesNotContain(game.Log.OfType<Discarded>(), x => x.Card == spell);
        Assert.Contains(game.Log.OfType<Discarded>(), x => x.Card == other);
        Assert.Equal(Zone.Stack, game.State.Object(spell).Zone);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Diabolic_edict_finds_nothing_without_an_opposing_creature(bool theirs, bool nothing)
    {
        var game = Started();
        Lands(game, P0, "Swamp", 2);
        Put(game, Creature("Mine", "{1}", 1, 1), P0);
        if (theirs)
            Put(game, Creature("Theirs", "{1}", 1, 1), P1);
        var edict = Put(game, Cards.Named("Diabolic Edict"), P0, Zone.Hand);
        Assert.Equal(nothing, Restraint.FindsNothing(game.State, P0, game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == edict)));
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 1)]
    public void Chain_of_vapor_is_copied_only_with_something_left_to_bounce(bool another, int sacrificed)
    {
        var them = new Agent();
        var game = Started(new HeuristicAgent(1, yesChance: 1), them);
        Lands(game, P0, "Island", 3);
        Lands(game, P1, "Island", 1);
        var bounced = Put(game, Creature("Mine", "{1}", 1, 1), P0);
        if (another)
            Put(game, Creature("Theirs", "{1}", 1, 1), P1);
        them.Aim = x => x.Object == bounced;
        var chain = Put(game, Cards.Named("Chain of Vapor"), P1, Zone.Hand);
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == chain), P1);
        game.ResolveStack();
        Assert.Equal(Zone.Hand, game.State.Object(bounced).Zone);
        Assert.Equal(3 - sacrificed, game.State.Battlefield.Count(x => x.Controller == P0 && x.Card.IsLand));
    }

    [Fact]
    public void Wirewood_symbiote_returns_its_least_valuable_elf()
    {
        var game = Started(new HeuristicAgent(1, yesChance: 1));
        var symbiote = Put(game, Cards.Named("Wirewood Symbiote"), P0);
        var big = Put(game, Creature("Big Elf", "{4}{G}", 5, 5, "Elf"), P0);
        var small = Put(game, Creature("Small Elf", "{G}", 1, 1, "Elf"), P0);
        game.Emit(new Tapped(big));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == symbiote), P0);
        Settle(game);
        Assert.Equal(Zone.Battlefield, game.State.Object(big).Zone);
        Assert.Equal(Zone.Hand, game.State.Object(small).Zone);
    }
}
