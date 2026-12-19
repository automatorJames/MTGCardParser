
namespace MTGEngine.Tests;

public sealed class EngineRoundNineHundredEightyEightTests
{
    static readonly PlayerId P0 = new(0), P1 = new(1);

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        return id;
    }

    static Game Start(IDecisionMaker agent = null)
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Forest"), 30));
        var game = GameExtensions.Started(deck, deck, agent ?? new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    [Fact]
    public void Enduring_Innocence_returns_as_an_enchantment_that_isnt_a_creature()
    {
        var game = Start();
        var sheep = Put(game, Cards.Named("Enduring Innocence"), P0, Zone.Battlefield);
        game.Destroy(sheep);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        var back = game.State.Object(sheep);
        Assert.Equal(Zone.Battlefield, back.Zone);
        var traits = Characteristics.Of(game.State, back);
        Assert.False(traits.IsCreature);
        Assert.Contains("Enchantment", traits.Types);

        // Negative case: an enchantment that isn't a creature dies no more, and isn't returned when it goes.
        game.Destroy(sheep);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(Zone.Graveyard, game.State.Object(sheep).Zone);
    }

    sealed class Taking(int? most = null) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(targets.Min, most ?? targets.Max))),
            YesNo => new DecisionResponse(Yes: true),
            ChooseAction => DecisionResponse.Pass,
            _ => new DecisionResponse(),
        };
    }

    [Fact]
    public void Steadfast_Armasaur_can_aim_at_the_creature_it_blocks()
    {
        static bool Offered(bool blocking)
        {
            var game = Start();
            var armasaur = Put(game, Cards.Named("Steadfast Armasaur"), P0, Zone.Battlefield);
            var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), P1, Zone.Battlefield);
            game.Emit(new Untapped(armasaur));
            game.Emit(new StepBegan(Step.DeclareBlockers, P1));
            game.Emit(new AttackersDeclared(P1, [bear]));
            if (blocking)
                game.Emit(new BlockersDeclared(P0, [(armasaur, bear)]));
            game.Emit(new ManaAdded(P0, Color.White, 2));
            game.Emit(new SummoningSicknessCleared(P0));
            return game.LegalActions(P0).OfType<ActivateAbility>().Any(a => a.Source == armasaur);
        }
        Assert.True(Offered(blocking: true));
        // Negative case: out of combat there's no creature blocking or blocked by it to aim at.
        Assert.False(Offered(blocking: false));
    }

    [Fact]
    public void Spinewoods_Armadillo_finds_one_basic_land_or_Desert()
    {
        var game = Start(new Taking());
        var armadillo = Put(game, Cards.Named("Spinewoods Armadillo"), P0, Zone.Hand);
        var forest = Put(game, Cards.Basic("Forest"), P0, Zone.Library);
        var desert = Put(game, Cards.Named("Sunscorched Desert"), P0, Zone.Library);
        var cliffs = Put(game, Cards.Named("Swiftwater Cliffs"), P0, Zone.Library);
        game.Emit(new ManaAdded(P0, Color.Green, 2));
        var before = game.State.Player(P0).Hand.Count;
        game.Take(Assert.Single(game.LegalActions(P0).OfType<ActivateAbility>(), a => a.Source == armadillo), P0);
        game.ResolveStack();
        // The Armadillo was discarded and one land card came: a Forest (the deck's or this one) or the Desert.
        Assert.Equal(before, game.State.Player(P0).Hand.Count);
        Assert.All(game.State.Player(P0).Hand, x => Assert.True(game.State.Object(x).Card.Name is "Forest" or "Sunscorched Desert"));
        // Negative case: a land neither basic nor a Desert isn't among what it may find.
        Assert.Equal(Zone.Library, game.State.Object(cliffs).Zone);
    }

    [Fact]
    public void Emergent_Ultimatum_casts_the_cards_the_opponent_didnt_choose()
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Forest"), 30));
        var game = GameExtensions.Started(deck, deck, new Taking(), new Taking(1), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        var ultimatum = Put(game, Cards.Named("Emergent Ultimatum"), P0, Zone.Hand);
        var found = new[] { Cards.Vanilla("Bear", "{1}{G}", 2, 2), Cards.Vanilla("Merfolk", "{U}", 1, 1), Cards.Vanilla("Zombie", "{1}{B}", 2, 2) }
            .Select(card => Put(game, card, P0, Zone.Library)).ToList();
        foreach (var (color, amount) in new[] { (Color.Black, 2), (Color.Green, 3), (Color.Blue, 2) })
            game.Emit(new ManaAdded(P0, color, amount));
        game.Take(Assert.Single(game.LegalActions(P0).OfType<CastSpell>(), a => a.Card == ultimatum), P0);
        game.ResolveStack();
        // One went back into the library (the opponent's pick); the other two were cast and resolved.
        Assert.Single(found, x => game.State.Object(x).Zone == Zone.Library);
        Assert.Equal(2, found.Count(x => game.State.Object(x).Zone == Zone.Battlefield));
    }

    [Fact]
    public void Heartless_Acts_counter_mode_is_dead_with_no_counters_on_any_creature()
    {
        var game = Start();
        var bird = Put(game, Cards.Vanilla("Bird", "{1}{W}", 1, 1, "Bird"), P0, Zone.Battlefield);
        var mode = Cards.Named("Heartless Act").Abilities.OfType<MTGRulesIR.Model.SpellAbility>()
            .SelectMany(x => MTGRulesIR.Lowering.NodeWalker.Nodes(x.Effect)).OfType<MTGRulesIR.Model.RemoveCounters>().First();
        Assert.True(MTGEngine.Agents.Heuristics.Restraint.DeadMode(game.State, P0, mode, null));

        // Negative case: a creature with a counter on it gives the mode something to do.
        game.Emit(new CountersChanged(bird, "+1/+1", 1));
        Assert.False(MTGEngine.Agents.Heuristics.Restraint.DeadMode(game.State, P0, mode, null));
    }
}
