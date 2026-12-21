using System.Collections.Immutable;

namespace MTGEngine.Tests;

public sealed class EngineRoundOneThousandTwentySevenTests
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

    static Game Start(IDecisionMaker first = null)
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Mountain"), 30));
        var game = GameExtensions.Started(deck, deck, first ?? new PassiveAgent(), new PassiveAgent(), 0);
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

    sealed class Picks(Func<ChooseTargets, IEnumerable<TargetRef>> pick) : IDecisionMaker
    {
        public List<ChooseTargets> Asked { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is ChooseTargets targets)
            {
                Asked.Add(targets);
                return DecisionResponse.Of(pick(targets));
            }
            return DecisionResponse.Pass;
        }
    }

    // Open item (7477659e59): Experimental Augury proliferated the opponent's poison with no choice; proliferate chooses any
    // number of permanents and players (701.34a).
    [Fact]
    public void Proliferate_lets_its_controller_choose()
    {
        var chooser = new Picks(t => t.Candidates.Where(c => c.Player is not null));
        var game = Start(chooser);
        var mine = Put(game, Cards.Named("Grizzly Bears"), P0, Zone.Battlefield);
        var theirs = Put(game, Cards.Named("Grizzly Bears"), P1, Zone.Battlefield);
        game.Emit(new CountersChanged(mine, "+1/+1", 1));
        game.Emit(new CountersChanged(theirs, "+1/+1", 1));
        game.Emit(new PoisonChanged(P1, 2));

        Interpreter.Execute(new KeywordAction([new KeywordInstance("Proliferate")]), new EffectContext(game, P0, null, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance)));

        var asked = Assert.Single(chooser.Asked);
        Assert.Equal(3, asked.Candidates.Count);
        Assert.Equal(3, game.State.Player(P1).Poison);
        // Negative case: the creatures weren't chosen, so they keep one counter each.
        Assert.Equal(1, game.State.Object(mine).CountersOf("+1/+1"));
        Assert.Equal(1, game.State.Object(theirs).CountersOf("+1/+1"));
    }

    [Fact]
    public void Bot_proliferates_its_own_counters_and_the_opponents_poison()
    {
        var game = Start();
        var mine = Put(game, Cards.Named("Grizzly Bears"), P0, Zone.Battlefield);
        var theirs = Put(game, Cards.Named("Grizzly Bears"), P1, Zone.Battlefield);
        var shrunk = Put(game, Cards.Named("Grizzly Bears"), P1, Zone.Battlefield);
        game.Emit(new CountersChanged(mine, "+1/+1", 1));
        game.Emit(new CountersChanged(theirs, "+1/+1", 1));
        game.Emit(new CountersChanged(shrunk, "-1/-1", 1));
        game.Emit(new PoisonChanged(P1, 2));
        game.Emit(new PoisonChanged(P0, 1));

        var picks = KeywordActions.ProliferateDefault(game.State, P0, KeywordActions.ProliferateCandidates(game.State));

        Assert.Equal([TargetRef.Of(mine), TargetRef.Of(shrunk), TargetRef.Of(P1)], picks.OrderBy(x => x.Object?.Value ?? 1000 + x.Player!.Value.Value).ToList());
    }

    // Batch 1027: Glacial Dragonhunt, cast with harmonize, chose a target as it was cast (setting off Bonecrusher Giant), though
    // only its "when you discard a nonland card this way" trigger targets.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Glacial_dragonhunt_targets_nothing_as_its_cast(bool harmonize)
    {
        var game = Start();
        for (var n = 0; n < 3; n++)
        {
            Put(game, Cards.Basic("Island"), P0, Zone.Battlefield);
            Put(game, Cards.Basic("Mountain"), P0, Zone.Battlefield);
        }
        Put(game, Cards.Named("Bonecrusher Giant // Stomp"), P1, Zone.Battlefield);
        var hunt = Put(game, Cards.Named("Glacial Dragonhunt"), P0, harmonize ? Zone.Graveyard : Zone.Hand);
        var cast = game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == hunt);
        game.Take(cast, P0);

        var item = Assert.Single(game.State.Stack);
        Assert.Empty(item.Targets);
        Assert.Equal(20, game.State.Player(P0).Life);
    }

    // Batch 1027: a second ninjutsu activation from Moon-Circuit Hacker, already put onto the battlefield by the first, was
    // logged as "Engine skipped NinjutsuEnter: effect not interpreted".
    [Fact]
    public void An_empty_ninjutsu_says_the_card_left_its_hand()
    {
        var game = Start();
        var hacker = Put(game, Cards.Named("Moon-Circuit Hacker"), P0, Zone.Battlefield);
        var before = game.Log.Count;

        Interpreter.Execute(new NinjutsuEnter(), new EffectContext(game, P0, hacker, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance)));

        var events = game.Log.Skip(before).ToList();
        Assert.DoesNotContain(events, x => x is EffectSkipped);
        Assert.Contains(events, x => x is Note { Text: var text } && text.Contains("no longer in hand"));
    }

    [Fact]
    public void Bot_doesnt_ninjutsu_the_same_card_twice()
    {
        var game = Start();
        for (var n = 0; n < 3; n++)
            Put(game, Cards.Basic("Island"), P0, Zone.Battlefield);
        var first = Put(game, Cards.Named("Grizzly Bears"), P0, Zone.Battlefield);
        var second = Put(game, Cards.Named("Grizzly Bears"), P0, Zone.Battlefield);
        var hacker = Put(game, Cards.Named("Moon-Circuit Hacker"), P0, Zone.Hand);
        game.Emit(new SummoningSicknessCleared(P0));
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new AttackersDeclared(P0, [first, second], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(first, TargetRef.Of(P1)).Add(second, TargetRef.Of(P1))));
        game.Emit(new StepBegan(Step.DeclareBlockers, P0));
        game.Emit(new BlockersDeclared(P1, []));
        game.Emit(new PriorityGiven(P0));
        var ninjutsu = game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == hacker);
        Assert.False(MTGEngine.Agents.Heuristics.Restraint.Pointless(game.State, P0, ninjutsu));
        game.Take(ninjutsu, P0);

        var again = game.LegalActions(P0).OfType<ActivateAbility>().Where(x => x.Source == hacker).ToList();
        Assert.NotEmpty(again);
        Assert.All(again, x => Assert.True(MTGEngine.Agents.Heuristics.Restraint.Pointless(game.State, P0, x)));
    }

    // Batch 1027: Search cast Thoughtseize at itself, discarding its own Kalitas: "target player reveals their hand" had no
    // intent, though that player then discards.
    [Fact]
    public void Thoughtseize_is_aimed_at_the_opponent()
    {
        var chooser = new Picks(t => t.Candidates.Take(1));
        var game = Start(chooser);
        Put(game, Cards.Basic("Swamp"), P0, Zone.Battlefield);
        var seize = Put(game, Cards.Named("Thoughtseize"), P0, Zone.Hand);
        Put(game, Cards.Named("Kalitas, Traitor of Ghet"), P0, Zone.Hand);
        Put(game, Cards.Named("Lightning Bolt"), P1, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == seize), P0);

        var prompt = chooser.Asked.First();
        Assert.Equal(MTGEngine.Agents.Heuristics.Intent.Harm, MTGEngine.Agents.Heuristics.TargetIntent.Of(game.State, prompt).Intent);
        var ranked = MTGEngine.Agents.Heuristics.HeuristicAgent.Rank(game.State, prompt);
        Assert.Equal(TargetRef.Of(P1), ranked.OrderByDescending(x => x.Score).First().Target);
        Assert.True(ranked.Single(x => x.Target == TargetRef.Of(P0)).Score < 0);
    }

    // Batch 1027: Search's Snap untapped an untapped Island and one it had tapped, so one land it paid with stayed tapped.
    [Fact]
    public void Bot_snap_untaps_the_lands_it_tapped()
    {
        var game = Start(new MTGEngine.Agents.Heuristics.HeuristicAgent(0));
        var islands = Enumerable.Range(0, 4).Select(_ => Put(game, Cards.Basic("Island"), P0, Zone.Battlefield)).ToList();
        Put(game, Cards.Named("Grizzly Bears"), P1, Zone.Battlefield);
        var snap = Put(game, Cards.Named("Snap"), P0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == snap), P0);
        Assert.Equal(2, islands.Count(x => game.State.Object(x).Tapped));
        Settle(game);

        Assert.All(islands, x => Assert.False(game.State.Object(x).Tapped));
    }

    // Batch 1027: Search flashed in Spellstutter Sprite with only its own Brinebarrow Intruder on the stack, and countered it.
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Bot_doesnt_flash_spellstutter_over_its_own_spell(bool theirs, bool pointless)
    {
        var game = Start();
        for (var n = 0; n < 4; n++)
            Put(game, Cards.Basic("Island"), P0, Zone.Battlefield);
        var intruder = Put(game, Cards.Named("Brinebarrow Intruder"), P0, Zone.Hand);
        var sprite = Put(game, Cards.Named("Spellstutter Sprite"), P0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == intruder), P0);
        if (theirs)
        {
            var bolt = Put(game, Cards.Named("Lightning Bolt"), P1, Zone.Hand);
            Put(game, Cards.Basic("Mountain"), P1, Zone.Battlefield);
            game.Emit(new PriorityGiven(P1));
            game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == bolt), P1);
            game.Emit(new PriorityGiven(P0));
        }
        var cast = game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == sprite);

        Assert.Equal(pointless, MTGEngine.Agents.Heuristics.Restraint.CountersNothing(game.State, P0, cast));
    }

    // Batch 1027: at 11 life, Search's Vindicate destroyed Mox Emerald instead of the Griselbrand that had just hit it for 7.
    [Fact]
    public void Bot_vindicates_the_threat_not_the_mox()
    {
        var chooser = new Picks(t => t.Candidates.Take(1));
        var game = Start(chooser);
        foreach (var land in new[] { "Plains", "Swamp", "Swamp" })
            Put(game, Cards.Basic(land), P0, Zone.Battlefield);
        var vindicate = Put(game, Cards.Named("Vindicate"), P0, Zone.Hand);
        var griselbrand = Put(game, Cards.Named("Griselbrand"), P1, Zone.Battlefield);
        var mox = Put(game, Cards.Named("Mox Emerald"), P1, Zone.Battlefield);
        game.Emit(new LifeChanged(P0, -9, "test"));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == vindicate), P0);

        var prompt = chooser.Asked.First();
        var ranked = MTGEngine.Agents.Heuristics.HeuristicAgent.Rank(game.State, prompt);
        var tried = MTGEngine.Agents.Search.SearchAgent.FarBehind(game.State, prompt, ranked);

        Assert.Contains(tried, x => x.Target == TargetRef.Of(griselbrand));
        Assert.DoesNotContain(tried, x => x.Target == TargetRef.Of(mox));
    }
}
