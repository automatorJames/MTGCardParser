using System.Collections.Immutable;

namespace MTGEngine.Tests;

public sealed class EngineRoundOneThousandThirtyTwoTests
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

    // Open judgement call: Search cast Karn, the Great Creator and used none of its abilities: rollouts score a +1 with
    // nothing to target about level with passing, so with one to use, passing isn't a candidate.
    [Fact]
    public void Search_uses_karns_plus_one()
    {
        var game = Start();
        var karn = Put(game, Cards.Named("Karn, the Great Creator"), P0, Zone.Hand);
        game.MoveToZone(karn, Zone.Battlefield);
        game.Emit(new PriorityGiven(P0));
        var options = game.LegalActions(P0);
        var search = new MTGEngine.Agents.Search.SearchAgent(new MTGEngine.Agents.Heuristics.HeuristicAgent(0), new MTGEngine.Agents.Search.SearchOptions(Rollouts: 8, Seed: 1, Parallelism: 1));

        var candidates = search.Candidates(game.State, options);
        Assert.Contains(candidates, i => options[i] is ActivateAbility a && a.Source == karn);
        Assert.DoesNotContain(candidates, i => options[i] is PassPriority);
    }

    // Batch 1032: at -34 life under Phyrexian Unlife, Search lost as Angel's Grace ended, "for life": the loss was the draw
    // from its empty library that Angel's Grace had held off, and it is named so.
    [Fact]
    public void A_loss_under_phyrexian_unlife_names_the_empty_library()
    {
        var game = Start();
        Put(game, Cards.Named("Phyrexian Unlife"), P1, Zone.Battlefield);
        game.Emit(new LifeChanged(P1, -54, "test"));
        game.CheckStateAndTriggers();
        Assert.False(game.State.Player(P1).Lost);

        game.Emit(new Drew(P1, null));
        game.CheckStateAndTriggers();

        Assert.True(game.State.Player(P1).Lost);
        Assert.Contains(game.Log, x => x is PlayerLost { Reason: "empty library" } lost && lost.Player == P1);
    }

    // Batch 1032: with its library empty after Ad Nauseam, Search passed with Thassa's Oracle castable (a sure win), and
    // discarded both Oracles: WinsNow was tried only against an opponent on 10 life or less.
    [Fact]
    public void Search_casts_thassas_oracle_into_an_empty_library()
    {
        var search = new MTGEngine.Agents.Search.SearchAgent(new MTGEngine.Agents.Heuristics.HeuristicAgent(1), new MTGEngine.Agents.Search.SearchOptions(Rollouts: 4, Seed: 1, Parallelism: 1));
        var game = Start(search);
        foreach (var id in game.State.Player(P0).Library.ToList())
            game.MoveToZone(id, Zone.Exile);
        for (var n = 0; n < 2; n++)
            Put(game, Cards.Basic("Island"), P0, Zone.Battlefield);
        Put(game, Cards.Named("Thassa's Oracle"), P0, Zone.Hand);

        game.Run(maxTurns: 1);

        Assert.True(game.State.Player(P1).Lost);
        Assert.False(game.State.Player(P0).Lost);
    }

    // Batch 1032: in the opponent's first main phase Search cast Pull from Tomorrow with all five lands, held two Settle the
    // Wreckage, and took 11 from the attack.
    [Theory]
    [InlineData(5, true)]
    [InlineData(6, false)]
    public void Bot_keeps_mana_for_settle_the_wreckage_before_the_attack(int lands, bool held)
    {
        var game = Start();
        for (var n = 0; n < lands; n++)
            Put(game, Cards.Basic(n % 2 == 0 ? "Plains" : "Island"), P1, Zone.Battlefield);
        var pull = Put(game, Cards.Named("Pull from Tomorrow"), P1, Zone.Hand);
        Put(game, Cards.Named("Settle the Wreckage"), P1, Zone.Hand);
        for (var n = 0; n < 3; n++)
            Put(game, Cards.Named("Grizzly Bears"), P0, Zone.Battlefield);
        game.Emit(new LifeChanged(P1, -6, "test"));
        game.Emit(new PriorityGiven(P1));
        var cast = game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == pull);

        Assert.Equal(held, MTGEngine.Agents.Heuristics.Restraint.SpendsCombatAnswer(game.State, P1, cast));
    }

    // Batch 1032: at 7 life against five 2/2 fliers, every plan scoring a loss, Search cast a face-down morph and kept its
    // removal: with nothing that wins, it takes the plan that leaves the least of the next attack.
    [Fact]
    public void Search_facing_a_lethal_attack_still_removes_an_attacker()
    {
        var search = new MTGEngine.Agents.Search.SearchAgent(new MTGEngine.Agents.Heuristics.HeuristicAgent(1), new MTGEngine.Agents.Search.SearchOptions(Rollouts: 4, Seed: 1, Parallelism: 1));
        var game = Start(search);
        Put(game, Cards.Basic("Mountain"), P0, Zone.Battlefield);
        Put(game, Cards.Basic("Forest"), P0, Zone.Battlefield);
        var bolt = Put(game, Cards.Named("Lightning Bolt"), P0, Zone.Hand);
        Put(game, Cards.Named("Grizzly Bears"), P0, Zone.Hand);
        for (var n = 0; n < 5; n++)
            Put(game, Cards.Named("Wind Drake"), P1, Zone.Battlefield);
        game.Emit(new LifeChanged(P0, -18, "test"));

        game.Run(maxTurns: 1);

        Assert.Equal(Zone.Graveyard, game.State.Object(bolt).Zone);
        Assert.Equal(4, game.State.Battlefield.Count(x => x.Controller == P1 && x.Card.Name == "Wind Drake"));
    }

    // Batch 1032: the bot cast Seal Away ("when this enchantment enters, exile target tapped creature an opponent controls")
    // with no tapped creature of the opponent's: it sat on the battlefield having done nothing.
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Bot_doesnt_cast_seal_away_with_nothing_to_exile(bool tapped, bool nothing)
    {
        var game = Start();
        for (var n = 0; n < 2; n++)
            Put(game, Cards.Basic(n == 0 ? "Plains" : "Swamp"), P1, Zone.Battlefield);
        var seal = Put(game, Cards.Named("Seal Away"), P1, Zone.Hand);
        var bears = Put(game, Cards.Named("Grizzly Bears"), P0, Zone.Battlefield);
        if (tapped)
            game.Emit(new Tapped(bears));
        game.Emit(new PriorityGiven(P1));
        var cast = game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == seal);

        Assert.Equal(nothing, MTGEngine.Agents.Heuristics.Restraint.FindsNothing(game.State, P1, cast));
    }

    // Open item (6426ff5dfd): Zoraline, Cosmos Caller's "whenever Zoraline enters or attacks, you may pay {W}{B} and 2 life.
    // When you do, …" was offered in the ordering prompt as "(ability 3)": the reflexive "When you do" read as a second trigger.
    [Fact]
    public void Zoralines_enters_or_attacks_trigger_is_named_as_printed()
    {
        var zoraline = Cards.Named("Zoraline, Cosmos Caller");
        var labels = zoraline.Abilities.OfType<TriggeredAbility>()
            .Select(t => Interpreter.TriggerText.TryGetValue(t.Effect, out var text) ? text : null).ToList();

        Assert.Contains("Whenever Zoraline enters or attacks", labels);
    }
}
