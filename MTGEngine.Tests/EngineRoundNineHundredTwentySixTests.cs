using MTGEngine.Agents;
using MTGEngine.Agents.Heuristics;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round nine hundred and twenty-six, from harness playtests: Wild Mongrel's +1/+1 never wore off (the "until end of
/// turn" said last covered only the color), Enlightened Tutor shuffled the card it put on top; and bot misplays: a last
/// Mountain held on two lands, Nomads en-Kor's free redirect activated forever, Apostle's Blessing giving protection from
/// artifacts against a white Swords to Plowshares.
/// </summary>
public sealed class EngineRoundNineHundredTwentySixTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class Agent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(1, targets.Min))),
            YesNo => new DecisionResponse(Yes: true),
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

    static Game Started(int seed = 0, params (CardDefinition Card, int Count)[] library)
    {
        var deck = library.Length == 0 ? Cards.DeckOf("A", (Cards.Basic("Island"), 30)) : Cards.DeckOf("A", library);
        var game = GameExtensions.Started(deck, Cards.DeckOf("B", (Cards.Basic("Island"), 30)), new Agent(), new Agent(), seed);
        foreach (var p in new[] { P0, P1 })
            foreach (var id in game.State.Player(p).Hand.ToList())
                game.MoveToZone(id, Zone.Library);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    [Fact]
    public void Wild_mongrels_pump_ends_with_the_turn()
    {
        var game = Started();
        var mongrel = Put(game, Cards.Named("Wild Mongrel"), P0);
        Put(game, Cards.Basic("Island"), P0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == mongrel), P0);
        game.ResolveStack();
        Assert.Equal(3, Characteristics.Of(game.State, game.State.Object(mongrel)).Power);
        game.Emit(new TemporaryEffectsExpired(game.State.Turn));
        Assert.Equal(2, Characteristics.Of(game.State, game.State.Object(mongrel)).Power);
    }

    [Fact]
    public void A_duration_said_last_covers_each_buff_before_it()
    {
        foreach (var name in new[] { "Wild Mongrel", "Viridescent Wisps" })
        {
            var steps = Cards.Named(name).Abilities.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).OfType<MTGRulesIR.Model.Sequence>().Single().Steps;
            Assert.All(steps, x => Assert.NotNull(x.GetType().GetProperty("Duration")!.GetValue(x)));
        }
        // A buff with a duration of its own beside one that lasts (Basking Rootwalla's) is untouched.
        Assert.Contains(Cards.Named("Basking Rootwalla").Abilities.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).OfType<MTGRulesIR.Model.Pump>(), x => x.Duration is not null);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Enlightened_tutor_puts_the_card_on_top_of_the_shuffled_library(int seed)
    {
        var game = Started(seed, (Cards.Basic("Island"), 29), (Cards.Named("Parallax Wave"), 1));
        var wave = game.State.Player(P0).Library.Single(x => game.State.Object(x)!.Card.Name == "Parallax Wave");
        var tutor = Put(game, Cards.Named("Enlightened Tutor"), P0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.White, 1));
        game.Take(new CastSpell(tutor), P0);
        game.ResolveStack();
        Assert.Equal(wave, game.State.Player(P0).Library[0]);
        Assert.Equal(30, game.State.Player(P0).Library.Count);
        Assert.Empty(game.State.Player(P0).Hand);
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(3, false)]
    [InlineData(4, true)]
    public void A_last_land_is_held_only_with_two_lands_to_spare(int lands, bool held)
    {
        var game = Started(0, (Cards.Basic("Mountain"), 20), (Cards.Vanilla("Bear", "{1}{R}", 2, 2), 10));
        foreach (var _ in Enumerable.Range(0, lands))
            Put(game, Cards.Basic("Mountain"), P0);
        Put(game, Cards.Basic("Mountain"), P0, Zone.Hand);
        Assert.Equal(held, Restraint.HoldLastLand(game.State, P0));
    }

    [Fact]
    public void A_last_land_is_played_for_a_flashback_in_the_graveyard()
    {
        var game = Started(0, (Cards.Basic("Mountain"), 20), (Cards.Vanilla("Bear", "{1}{R}", 2, 2), 10));
        foreach (var _ in Enumerable.Range(0, 4))
            Put(game, Cards.Basic("Mountain"), P0);
        Put(game, Cards.Basic("Mountain"), P0, Zone.Hand);
        Assert.True(Restraint.HoldLastLand(game.State, P0));
        Put(game, Cards.Named("Reckless Charge"), P0, Zone.Graveyard);
        Assert.False(Restraint.HoldLastLand(game.State, P0));
    }

    static ActivateAbility Redirect(Game game, ObjectId nomads, PlayerId who) =>
        game.LegalActions(who).OfType<ActivateAbility>().First(x => x.Source == nomads);

    [Fact]
    public void Nomads_en_kors_redirect_with_nothing_coming_is_pointless()
    {
        var game = Started();
        var nomads = Put(game, Cards.Named("Nomads en-Kor"), P0);
        Assert.True(Restraint.Pointless(game.State, P0, Redirect(game, nomads, P0)));
    }

    [Fact]
    public void Nomads_en_kors_redirect_against_a_bolt_is_wanted_once()
    {
        var game = Started();
        var nomads = Put(game, Cards.Named("Nomads en-Kor"), P0);
        Put(game, Cards.Vanilla("Bear", "{1}{W}", 2, 2), P0);
        var bolt = Put(game, Cards.Named("Lightning Bolt"), P1, Zone.Stack);
        game.Emit(new SpellCast(new StackItem(game.State.NextStackId, P1, bolt, StackKind.Spell,
            [.. game.State.Object(bolt).Card.SpellEffects], [TargetRef.Of(nomads)], Spell: bolt)));
        Assert.False(Restraint.Pointless(game.State, P0, Redirect(game, nomads, P0)));
        // One activation on the stack, then one resolved into a shield: another does nothing.
        game.Take(Redirect(game, nomads, P0), P0);
        Assert.True(Restraint.Pointless(game.State, P0, Redirect(game, nomads, P0)));
    }

    [Fact]
    public void Apostles_blessing_guards_against_the_color_of_the_spell_on_the_stack()
    {
        var game = Started();
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{R}", 2, 2), P0);
        var swords = Put(game, Cards.Named("Swords to Plowshares"), P1, Zone.Hand);
        game.Emit(new ManaAdded(P1, Color.White, 1));
        game.Take(new CastSpell(swords), P1);
        var options = System.Collections.Immutable.ImmutableList.Create("Red", "Blue", "White", "Black", "Green", "Artifacts");
        var choice = new HeuristicAgent(1).Decide(game.State, new ChooseOne(P0, "Choose what to have protection from", options));
        Assert.Equal("White", options[choice.Index]);
        Assert.Contains(game.State.Stack, x => x.Targets.Any(t => t.Object == bear));
    }

    [Fact]
    public void Apostles_blessing_with_nothing_on_the_stack_takes_the_first_option()
    {
        var game = Started();
        var options = System.Collections.Immutable.ImmutableList.Create("Green", "White", "Artifacts");
        var choice = new HeuristicAgent(1).Decide(game.State, new ChooseOne(P0, "Choose what to have protection from", options));
        Assert.Equal(0, choice.Index);
    }

    [Fact]
    public void Worthy_cause_sacrificing_an_unthreatened_creature_is_for_nothing()
    {
        var game = Started();
        Put(game, Cards.Named("Nomads en-Kor"), P0);
        var cause = Put(game, Cards.Named("Worthy Cause"), P0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.White, 1));
        Assert.True(Restraint.SacrificesForLife(game.State, P0, game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == cause)));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void The_bots_own_heuristic_holds_back_outside_the_searchs_stops(int seed)
    {
        // The draw step isn't a stop the search weighs: its heuristic decides, and with restraint it neither casts Worthy
        // Cause on an unthreatened creature nor activates Nomads en-Kor's redirect with nothing coming.
        var game = Started();
        Put(game, Cards.Named("Nomads en-Kor"), P0);
        Put(game, Cards.Named("Worthy Cause"), P0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.White, 1));
        game.Emit(new StepBegan(Step.Draw, P0));
        var options = game.LegalActions(P0);
        var agent = new HeuristicAgent(seed, instantChance: 1, abilityChance: 1, restrain: true);
        var chosen = options[agent.Decide(game.State, new ChooseAction(P0, options)).Index];
        Assert.IsType<PassPriority>(chosen);
    }

    [Fact]
    public void The_restrained_heuristic_still_plays_its_land()
    {
        var game = Started();
        Put(game, Cards.Named("Nomads en-Kor"), P0);
        Put(game, Cards.Basic("Plains"), P0, Zone.Hand);
        Put(game, Cards.Named("Worthy Cause"), P0, Zone.Hand);
        var options = game.LegalActions(P0);
        var chosen = options[new HeuristicAgent(1, restrain: true).Decide(game.State, new ChooseAction(P0, options)).Index];
        Assert.IsType<PlayLand>(chosen);
    }
}
