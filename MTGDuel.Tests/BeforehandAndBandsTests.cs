using System.Collections.Immutable;
using MTGDuel.Server.Play;
using MTGDuel.Server.Views;
using MTGEngine.Agents;
using MTGEngine.Core;
using MTGRulesIR.Model;
using Xunit;
using Zone = MTGEngine.Core.Zone;

namespace MTGDuel.Tests;

/// <summary>What is paid before a step comes (Nafs Asp), as a button and a stop; and the members of a band, picked among the attackers.</summary>
public sealed class BeforehandAndBandsTests(Corpus corpus) : IClassFixture<Corpus>
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>At a step, P0 with a Mountain and one of these waiting for them.</summary>
    Game Waiting(Step at, PlayerId active, string step, Effect otherwise, string cost = "{1}", bool mine = true, TargetRef? about = null)
    {
        var mountain = corpus.Catalog.Definition("Mountain");
        var deck = new Deck("A", Enumerable.Repeat(mountain, 30).ToImmutableList());
        var game = Game.Start([deck, deck], [new PassiveAgent(), new PassiveAgent()], 3);
        foreach (var dealt in game.State.Player(P0).Hand.ToList())
            game.MoveToZone(dealt, Zone.Library);
        Put(game, mountain, P0);
        var bears = Put(game, corpus.Catalog.Definition("Grizzly Bears"), P1);
        game.Emit(new TurnBegan(2, active));
        game.Emit(new StepBegan(at, active));
        game.Emit(new PriorityGiven(P0));
        var me = new PinnedTargets([TargetRef.Of(P0)]);
        game.Emit(new DelayedTriggerCreated(new DelayedTrigger(1, new PhaseEvent(new PhaseRef(step, "Beginning", mine ? me : new PlayerSelector(PlayerKind.You), true)),
            new UnlessPaid(otherwise, new PayCost(new PayMana([cost]), me), true), P1, bears, about ?? TargetRef.Of(P0), null)));
        return game;
    }

    static ObjectId Put(Game game, CardDefinition card, PlayerId player)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, player, player, Zone.Hand)));
        game.MoveToZone(id, Zone.Battlefield, player);
        return id;
    }

    static readonly Selector Me = new PinnedTargets([TargetRef.Of(P0)]);

    static ChooseAction Asked(Game game) => new(P0, game.LegalActions(P0));

    static string Button(Game game) => Assert.Single(Prompts.ToPrompt(1, game.State, Asked(game)).Actions, x => x.Text.StartsWith("Pay", StringComparison.Ordinal)).Text;

    [Fact]
    public void The_button_says_what_is_paid_for_what_and_what_comes_otherwise()
    {
        Assert.Equal("Pay {1} for Grizzly Bears (else you lose 1 life at your next draw step)", Button(Waiting(Step.Main1, P0, "DrawStep", new LoseLife(Me, new Fixed(1)))));
        Assert.Equal("Pay {1} for Grizzly Bears (else you get a poison counter at your next upkeep)", Button(Waiting(Step.Main1, P0, "Upkeep", new PutCounters(Me, new CounterSpec("poison", new Fixed(1))))));
        Assert.Equal("Pay {R} for Grizzly Bears (else 3 damage to you at your opponent's next upkeep)", Button(Waiting(Step.Main1, P0, "Upkeep", new DealDamage(new Self(), [new DamagePortion(new Fixed(3), Me)]), "{R}", mine: false)));
        Assert.DoesNotContain(Waiting(Step.Main1, P0, "DrawStep", new LoseLife(Me, new Fixed(1)), "{2}").LegalActions(P0), x => x is PayBeforehand);
    }

    [Theory]
    [InlineData("DrawStep", true, Step.Upkeep, true, true)]
    [InlineData("DrawStep", true, Step.End, false, false)]
    [InlineData("Upkeep", true, Step.End, false, true)]
    [InlineData("Upkeep", true, Step.Upkeep, false, false)]
    [InlineData("Upkeep", false, Step.End, true, true)]
    [InlineData("Upkeep", false, Step.Upkeep, true, false)]
    public void It_stops_for_it_at_the_last_moment_alone_however_far_the_player_passes(string step, bool mine, Step at, bool myTurn, bool stops)
    {
        var game = Waiting(at, myTurn ? P0 : P1, step, new LoseLife(Me, new Fixed(1)), mine: mine);
        var policy = new StopPolicy { Settings = new StopSettings([nameof(Step.Main1)], [], FastMode: true) };
        Assert.Equal(!stops, policy.AutoPass(game.State, Asked(game)));
        policy.SetMode(PassMode.PassTurn, game.State.Turn);
        Assert.Equal(!stops, policy.AutoPass(game.State, Asked(game)));
        game.Take(game.LegalActions(P0).OfType<PayBeforehand>().Single(), P0);
        Assert.True(policy.AutoPass(game.State, Asked(game)));
    }

    [Fact]
    public void Leonin_Arbiter_s_price_is_a_button_and_nothing_to_stop_for()
    {
        var game = Waiting(Step.Main1, P0, "DrawStep", new LoseLife(Me, new Fixed(1)), "{5}");
        Put(game, corpus.Catalog.Definition("Mountain"), P0);
        var policy = new StopPolicy { Settings = new StopSettings([nameof(Step.Main1)], [], SkipWhenNothingToDo: true) };
        Assert.True(policy.AutoPass(game.State, Asked(game)));
        Put(game, corpus.Catalog.Definition("Leonin Arbiter"), P1);
        game.Emit(new PriorityGiven(P0));
        Assert.Equal("Pay {2} to ignore Leonin Arbiter until end of turn", Button(game));
        Assert.True(policy.AutoPass(game.State, Asked(game)));
    }

    [Fact]
    public void A_band_is_picked_among_the_attackers_and_one_that_cant_be_is_refused_with_the_reason()
    {
        var game = Waiting(Step.DeclareAttackers, P0, "Upkeep", new LoseLife(Me, new Fixed(1)));
        var bears = corpus.Catalog.Definition("Grizzly Bears");
        ObjectId[] all = [Put(game, bears with { Keywords = ["Banding"] }, P0), Put(game, bears, P0), Put(game, bears, P0)];
        var refs = all.Select(TargetRef.Of).ToImmutableList();
        var asked = new ChooseTargets(P0, $"{Game.BandPrompt}any number of creatures with banding and up to one without", refs, 0, 3) { Suggested = [refs[0], refs[1]] };
        var prompt = Prompts.ToPrompt(1, game.State, asked);
        Assert.Equal(("targets", asked.Prompt, 3, 0, 3), (prompt.Kind, prompt.Text, prompt.Candidates.Count, prompt.Min, prompt.Max));
        Assert.False(TargetWording.AutoPick(game.State, asked));
        string Refused(params int[] picked) => TargetWording.Refused(game.State, asked, [.. picked.Select(x => refs[x])]);
        Assert.Equal([null, null, null], new[] { Refused(), Refused(0, 1), Refused(0, 2) });
        Assert.Equal(("no more than one without banding", "these don't band with each other", "a band is two creatures or more"), (Refused(0, 1, 2), Refused(1, 2), Refused(0)));
    }
}
