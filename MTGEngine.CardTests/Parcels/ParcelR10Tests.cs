using System.Collections.Immutable;
using MTGEngine.Agents;
using MTGEngine.Agents.Heuristics;
using MTGEngine.Agents.Search;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of two rules that more than one parcel left: what is paid before a step comes (Nafs Asp, Quenchable Fire), and the bands attackers form (702.22).</summary>
public sealed class ParcelR10Tests : CardPlay
{
    /// <summary>Answers each question for a band with the next of these ("Hero|Ox", "" for none), else as another does; keeps what it was asked.</summary>
    sealed class Mind(Do rest, params string[] bands) : IDecisionMaker
    {
        readonly Queue<string> _bands = new(bands);

        public readonly List<Decision> Asked = [];

        /// <summary>The planeswalker these attack.</summary>
        public (ObjectId Walker, ObjectId[] By)? Raid;

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Asked.Add(decision);
            if (decision is ChooseTargets band && band.Prompt.StartsWith(Game.BandPrompt, StringComparison.Ordinal) && _bands.TryDequeue(out var names))
                return DecisionResponse.Of(band.Candidates.Where(x => names.Split('|').Contains(state.Object(x.Object.Value).Card.Name)));
            if (decision is ChooseAttackers && Raid is { } raid && rest.Attacking is { } all)
                return new DecisionResponse(Attacks: [.. all.Select(x => (x, TargetRef.Of(raid.Walker)) is var at && raid.By.Contains(x) ? at : (x, TargetRef.Of(P1)))]);
            return rest.Decide(state, decision);
        }
    }

    static (Game Game, Mind Mine, Mind Theirs) Table(params string[] bands)
    {
        var (me, them) = (new Do("P1"), new Do("P0"));
        var (mine, theirs) = (new Mind(me, bands), new Mind(them));
        var game = Start(mine, theirs);
        _agents.AddOrUpdate(game, [me, them]);
        return (game, mine, theirs);
    }

    static ObjectId Mine(Game game, string name, int power, int toughness, params string[] keywords) => Put(game, Creature(name, power, toughness) with { Keywords = [.. keywords] }, P0);

    static ObjectId Foe(Game game, string name, int power, int toughness) => Put(game, Creature(name, power, toughness), P1);

    static List<PayBeforehand> Payable(Game game, string mana = "", PlayerId? by = null)
    {
        Pool(game, mana, by ?? P1);
        game.Emit(new PriorityGiven(by ?? P1));
        return [.. game.LegalActions(by ?? P1).OfType<PayBeforehand>()];
    }

    /// <summary>A step begun as the engine does, what triggers left on the stack.</summary>
    static void Starts(Game game, Step step, PlayerId whose)
    {
        game.Emit(new StepBegan(step, whose));
        game.CheckStateAndTriggers();
    }

    static (int Life, int Poison) Hurt(Game game) => (Life(game, P1), game.P1().Poison);

    // ---- "Unless they pay … before that step" ----

    [Theory]
    [InlineData("Nafs Asp", "{1}", Step.Draw, 1, 0, 0)]
    [InlineData("Glass Asp", "{2}", Step.Draw, 2, 0, 0)]
    [InlineData("Sabertooth Cobra", "{2}", Step.Upkeep, 0, 1, 1)]
    public void What_an_asp_or_a_cobra_did_is_paid_off_once_at_any_priority_before_the_step(string card, string cost, Step step, int loss, int first, int more)
    {
        foreach (var pays in new[] { true, false })
        {
            var (game, _, them) = Table();
            var it = Put(game, card);
            Hit(game, it, P1, 1);
            Assert.Equal((19, first), Hurt(game));
            Assert.Empty(Payable(game));
            Assert.Empty(Payable(game, cost == "{1}" ? "" : "{1}"));
            Assert.Empty(Payable(game, cost, P0));
            // In answer to a spell, and that goes on waiting: nothing but the payment happens.
            var bolt = Cast(game, "Lightning Bolt", settle: false);
            var offer = Assert.Single(Payable(game, cost));
            Assert.Equal((cost, (ObjectId?)it), (offer.Cost, offer.Source));
            if (pays)
            {
                game.Take(offer, P1);
                Assert.Equal((0, Zone.Stack, 1), (game.P1().Pool.Total, In(game, bolt), game.State.Stack.Count));
                Assert.Empty(Payable(game, cost));
            }
            Settle(game);
            Assert.Equal((16, first), Hurt(game));
            Next(game, P1, Step.Untap);
            if (step == Step.Draw) Begin(game, Step.Upkeep, P1);
            Assert.Equal(pays ? 0 : 1, Payable(game, cost).Count);
            Starts(game, step, P1);
            // Too late, and nobody asks any more.
            Assert.Equal((pays ? 0 : 1, 0), (game.State.Stack.Count, Payable(game, cost).Count));
            Mana(game, 4, P1);
            Settle(game);
            Assert.Equal(pays ? (16, first) : (16 - loss, first + more), Hurt(game));
            Assert.DoesNotContain(them.Asked, x => x is YesNo);
            Next(game, P1, step);
            Assert.Equal(pays ? (16, first) : (16 - loss, first + more), Hurt(game));
        }
    }

    [Theory]
    [InlineData(0, 16)]
    [InlineData(1, 17)]
    [InlineData(2, 18)]
    public void Nafs_Asp_that_hurt_them_twice_is_paid_off_twice(int times, int life)
    {
        var (game, _, _) = Table();
        var it = Put(game, "Nafs Asp");
        Hit(game, it, P1, 1);
        Hit(game, it, P1, 1);
        Assert.Equal(2, Payable(game, "{1}").Count);
        for (var i = 0; i < times; i++) game.Take(Payable(game, "{1}")[0], P1);
        Assert.Equal(2 - times, Payable(game, "{1}").Count);
        Dies(game, it);
        Next(game, P1, Step.Draw);
        Assert.Equal(life, Life(game, P1));
    }

    [Fact]
    public void Nafs_Asp_asks_its_own_controller_where_it_hurt_them()
    {
        var (game, _, _) = Table();
        Hit(game, Put(game, "Nafs Asp"), P0, 1);
        Assert.Empty(Payable(game, "{1}"));
        game.Take(Assert.Single(Payable(game, "{1}", P0)), P0);
        Next(game, P0, Step.Draw);
        Assert.Equal((19, 20), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData("stays", 1, 0)]
    [InlineData("stolen", 0, 1)]
    [InlineData("gone", 0, 0)]
    public void Quenchable_Fire_on_a_planeswalker_asks_whoever_controls_it(string then, int them, int you)
    {
        var (me, other) = (new Do("Walker"), new Do());
        var game = Start(me, other);
        var walker = Put(game, Thing("Walker", "{3}", "Planeswalker") with { Loyalty = 7 }, P1);
        Cast(game, "Quenchable Fire");
        Assert.Equal(4, Counters(game, walker, "loyalty"));
        if (then == "stolen") game.Emit(new ControlChanged(walker, P0));
        if (then == "gone") Dies(game, walker);
        Assert.Equal((them, you), (Payable(game, "{U}").Count, Payable(game, "{U}", P0).Count));
        Next(game, P0, Step.Upkeep);
        Assert.Equal((20, 20), (Life(game), Life(game, P1)));
        if (then != "gone") Assert.Equal(1, Counters(game, walker, "loyalty"));
    }

    static IDecisionMaker Bot(string kind) => kind switch
    {
        "heuristic" => new HeuristicAgent(1),
        "restrained" => new HeuristicAgent(1, restrain: true),
        "tree" => new TreeSearchAgent(new HeuristicAgent(1), new TreeSearchOptions(Iterations: 16, Horizon: 1, Seed: 1)),
        _ => new SearchAgent(new HeuristicAgent(1, restrain: true), new SearchOptions(Rollouts: 8, Horizon: 1, Seed: 1, Parallelism: 1, RolloutPolicy: s => new HeuristicAgent(s))),
    };

    /// <summary>The step in which the computer opponent paid, and whose turn that was; null where it didn't.</summary>
    static string Paid(Game game)
    {
        var at = game.Log.ToList().FindIndex(x => x is UnlessPaidDecided { Paid: true });
        return at < 0 ? null : game.Log.Take(at).OfType<StepBegan>().Last() is var step ? $"{step.Step} of P{step.Player.Value}" : null;
    }

    [Theory]
    [InlineData("heuristic", "Nafs Asp", 1, 19, 0, "Upkeep of P1")]
    [InlineData("heuristic", "Nafs Asp", 0, 18, 0, null)]
    [InlineData("heuristic", "Sabertooth Cobra", 2, 19, 1, "End of P0")]
    [InlineData("heuristic", "Sabertooth Cobra", 1, 19, 2, null)]
    [InlineData("restrained", "Glass Asp", 2, 19, 0, "Upkeep of P1")]
    [InlineData("search", "Glass Asp", 2, 19, 0, "Upkeep of P1")]
    [InlineData("search", "Sabertooth Cobra", 2, 19, 1, "End of P0")]
    [InlineData("tree", "Nafs Asp", 1, 19, 0, "Upkeep of P1")]
    public void The_computer_pays_for_it_at_the_last_moment_when_it_can(string bot, string card, int lands, int life, int poison, string paid)
    {
        var game = Start(new PassiveAgent(), Bot(bot));
        for (var i = 0; i < lands; i++) Put(game, "Plains", P1);
        Next(game, P0, Step.Untap);
        Hit(game, Put(game, Creature("Ox"), P0), P1, 0);
        var it = Put(game, card);
        game.PlayTurn(P0);
        Assert.Null(Paid(game));
        Hit(game, it, P1, 1);
        game.Emit(new StepBegan(Step.Main2, P0));
        foreach (var (step, whose) in new[] { (Step.End, P0), (Step.Cleanup, P0) }) Combat(game, step, []);
        game.PlayTurn(P1);
        Assert.Equal((life, poison, paid), (Life(game, P1), game.P1().Poison, Paid(game)));
    }

    [Theory]
    [InlineData("heuristic", 20, "End of P1", 17)]
    [InlineData("search", 20, "End of P1", 17)]
    [InlineData("heuristic", 6, "Upkeep of P1", 3)]
    public void The_computer_quenches_the_fire_by_its_own_end_step_and_at_once_where_it_would_die(string bot, int life, string paid, int left)
    {
        var game = Start(new Do("P1"), Bot(bot));
        Put(game, "Island", P1);
        game.ChangeLife(P1, life - 20, "test");
        Cast(game, "Quenchable Fire");
        game.Emit(new PoolEmptied(P0));
        game.PlayTurn(P1);
        Assert.Equal(paid, Paid(game));
        Next(game, P0, Step.Upkeep);
        Assert.Equal(left, Life(game, P1));
    }

    // ---- Bands ----

    /// <summary>The bands now, each in the order of its names.</summary>
    static string Bands(Game game) => string.Join(" / ", game.State.BandList.Select(x => string.Join("+", x.Select(y => game.State.Object(y).Card.Name).Order())));

    static List<ChooseTargets> Questions(Mind mind) => [.. mind.Asked.OfType<ChooseTargets>().Where(x => x.Prompt.StartsWith(Game.BandPrompt, StringComparison.Ordinal))];

    static string Names(Game game, ImmutableList<TargetRef> these) => string.Join("+", these.Select(x => game.State.Object(x.Object.Value).Card.Name).Order());

    static void Attack(Game game, ObjectId[] with)
    {
        Combat(game, Step.BeginCombat, with);
        Combat(game, Step.DeclareAttackers, with);
    }

    [Fact]
    public void Two_bands_are_formed_blocked_and_struck_each_on_its_own()
    {
        var (game, me, them) = Table("Hero|Giant", "Pikeman|Ox");
        ObjectId[] all = [Mine(game, "Hero", 1, 1, "Banding"), Mine(game, "Pikeman", 1, 1, "Banding"), Mine(game, "Giant", 5, 5), Mine(game, "Ox", 2, 4), Mine(game, "Alone", 3, 3)];
        var (ogre, wall) = (Foe(game, "Ogre", 4, 6), Foe(game, "Wall", 3, 9));
        Attack(game, all);
        Assert.Equal("Giant+Hero / Ox+Pikeman", Bands(game));
        Assert.Equal(["Alone+Giant+Hero+Ox+Pikeman", "Alone+Ox+Pikeman"], Questions(me).Select(x => Names(game, x.Candidates)));
        // Each band is blocked whole by what blocks one of it, and the other isn't.
        Combat(game, Step.DeclareBlockers, all, (ogre, all[0]), (wall, all[3]));
        Assert.Equal("Giant+Hero,Ox+Pikeman", string.Join(",", new[] { ogre, wall }.Select(x => string.Join("+", game.State.Object(x).BlockingAll.Select(y => game.State.Object(y).Card.Name).Order()))));
        Combat(game, Step.CombatDamage, all);
        // The attacker divides what is dealt to either band: 4 to the Giant that bears it, 3 to the Ox.
        Assert.Equal([ogre, wall], me.Asked.OfType<DivideDamage>().Select(x => x.From).OrderBy(x => x.Value));
        Assert.DoesNotContain(them.Asked, x => x is DivideDamage divided && (divided.From == ogre || divided.From == wall));
        Assert.Equal((4, 3, 0, 0), (game.State.Object(all[2]).Damage, game.State.Object(all[3]).Damage, game.State.Object(all[0]).Damage, game.State.Object(all[1]).Damage));
        Assert.Equal((Zone.Graveyard, 3, 17), (In(game, ogre), game.State.Object(wall).Damage, Life(game, P1)));
    }

    [Theory]
    [InlineData("Hero|Pikeman|Ox", "Hero+Ox+Pikeman", 1)]
    [InlineData("Hero|Pikeman", "Hero+Pikeman", 1)]
    [InlineData("Hero|Ox", "Hero+Ox", 2)]
    [InlineData("Hero|Ox|Giant", "Giant+Hero", 2)]
    [InlineData("Ox|Giant", "", 1)]
    [InlineData("Hero", "", 1)]
    [InlineData("", "", 1)]
    public void A_band_has_any_number_with_banding_and_one_without_at_most(string picked, string band, int asked)
    {
        var (game, me, _) = Table(picked, "");
        Attack(game, [Mine(game, "Hero", 1, 1, "Banding"), Mine(game, "Pikeman", 1, 1, "Banding"), Mine(game, "Ox", 2, 4), Mine(game, "Giant", 5, 5)]);
        Assert.Equal((band, asked), (Bands(game), Questions(me).Count));
    }

    [Fact]
    public void Legends_form_a_band_beside_one_with_banding_and_nobody_else_is_offered()
    {
        const string citadel = "BandsWithOtherLegendaryCreatures";
        foreach (var hero in new[] { true, false })
        {
            var (game, me, _) = Table(hero ? ["Hero|Ox", "Lord|Lady"] : ["Lord|Lady|Ox"]);
            ObjectId Legend(string name, params string[] keywords) => Put(game, Creature(name) with { Supertypes = ["Legendary"], Keywords = [.. keywords] }, P0);
            List<ObjectId> all = [Legend("Lord", citadel), Legend("Lady"), Mine(game, "Ox", 2, 4)];
            if (hero) all.Add(Mine(game, "Hero", 1, 1, "Banding"));
            Attack(game, [.. all]);
            Assert.Equal(hero ? "Hero+Ox / Lady+Lord" : "Lady+Lord", Bands(game));
            Assert.Equal(hero ? ["Hero+Lady+Lord+Ox", "Lady+Lord"] : ["Lady+Lord"], Questions(me).Select(x => Names(game, x.Candidates)));
        }
    }

    [Fact]
    public void Only_creatures_that_attack_the_same_are_offered_for_a_band()
    {
        var (game, me, _) = Table("Hero|Giant", "Pikeman|Ox");
        var walker = Put(game, Thing("Walker", "{3}", "Planeswalker") with { Loyalty = 9 }, P1);
        ObjectId[] all = [Mine(game, "Hero", 1, 1, "Banding"), Mine(game, "Pikeman", 1, 1, "Banding"), Mine(game, "Giant", 5, 5), Mine(game, "Ox", 2, 4)];
        me.Raid = (walker, [all[1], all[3]]);
        Attack(game, all);
        Assert.Equal("Giant+Hero / Ox+Pikeman", Bands(game));
        Assert.Equal(["Giant+Hero", "Ox+Pikeman"], Questions(me).Select(x => Names(game, x.Candidates)));
        Assert.Equal([false, true], Questions(me).Select(x => x.Prompt.EndsWith("(attacking Walker)", StringComparison.Ordinal)));
    }

    [Theory]
    [InlineData("heuristic")]
    [InlineData("search")]
    public void The_computer_bands_all_it_can_with_its_strongest(string bot)
    {
        var agent = Bot(bot);
        var game = Start(agent);
        ObjectId[] all = [Mine(game, "Hero", 1, 1, "Banding"), Mine(game, "Pikeman", 1, 1, "Banding"), Mine(game, "Ox", 2, 4), Mine(game, "Giant", 5, 5)];
        var asked = new ChooseTargets(P0, Game.BandPrompt, [.. all.Select(TargetRef.Of)], 0, 4) { Suggested = [.. new[] { all[0], all[1], all[3] }.Select(TargetRef.Of)] };
        Assert.Equal(asked.Suggested, agent.Decide(game.State, asked).Targets);
        game.PlayTurn(P0);
        Assert.Equal(4, Assert.Single(game.Log.OfType<AttackersDeclared>()).Attackers.Count);
        Assert.Equal([all[0], all[1], all[3]], Assert.Single(game.Log.OfType<BandFormed>()).Members.OrderBy(x => x.Value));
    }
}
