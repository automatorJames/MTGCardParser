
namespace MTGEngine.Tests;

public sealed class EngineRoundNineHundredNinetyFiveTests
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

    // Batch 994: Summoner's Pact's upkeep payment, {2}{g}{g}, was judged unpayable without asking: two Forests and Nykthos
    // made three, and the rest needed Heritage Druid's "tap three untapped elves", which automatic payment never spends.
    // The player lost the game. 605.3a: they may activate mana abilities as they pay.
    // (Since round 1007 payment taps the elves for Heritage Druid itself, so passing the window pays too; one elf short, it can't.)
    [Theory]
    [InlineData(true, true)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void Summoners_Pacts_upkeep_payment_lets_the_player_activate_mana_abilities(bool activate, bool enoughElves)
    {
        var agent = new ScriptedAgent().Then((_, d) => d is ChooseAction { Paying: not null } paying
            ? DecisionResponse.Choose(activate ? paying.Options.FindIndex(x => x is ActivateAbility) : paying.Options.FindIndex(x => x is PassPriority))
            : null);
        var game = Start(agent);
        var pact = Cards.Named("Summoner's Pact");
        var held = Put(game, pact, P0, Zone.Graveyard);
        Put(game, Cards.Basic("Forest"), P0, Zone.Battlefield);
        Put(game, Cards.Named("Heritage Druid"), P0, Zone.Battlefield);
        Put(game, Cards.Vanilla("Elf A", "{G}", 1, 1, "Elf"), P0, Zone.Battlefield);
        if (enoughElves)
            Put(game, Cards.Vanilla("Elf B", "{G}", 1, 1, "Elf"), P0, Zone.Battlefield);
        var trigger = MTGRulesIR.Lowering.NodeWalker.Nodes(pact.Abilities.First()).Concat(pact.Abilities.Skip(1).SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes)).OfType<MTGRulesIR.Model.Delayed>().First();
        Interpreter.Execute(trigger.Effect, new EffectContext(game, P0, held, new Dictionary<MTGRulesIR.Model.IrNode, System.Collections.Immutable.ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance)));
        // Paid: still in the game. Negative case: with too few elves nothing pays, and the Pact's player loses.
        Assert.Equal(enoughElves, !game.State.Player(P0).Lost);
    }

    // Batch 994: Search, at 2 life, cast Sign in Blood ("target player draws two cards and loses 2 life") at itself and died.
    [Theory]
    [InlineData(2, false)]
    [InlineData(20, true)]
    public void The_bot_never_aims_lethal_life_loss_at_itself(int life, bool mayAimAtSelf)
    {
        var game = Start();
        game.Emit(new LifeChanged(P0, life - game.State.Player(P0).Life, "test", null));
        var sign = Put(game, Cards.Named("Sign in Blood"), P0, Zone.Stack);
        var slot = Cards.Named("Sign in Blood").Abilities.SelectMany(MTGRulesIR.Lowering.NodeWalker.Nodes).OfType<MTGRulesIR.Model.PlayerSelector>().First();
        var choose = new ChooseTargets(P0, "Choose a target", [TargetRef.Of(P0), TargetRef.Of(P1)], 1, 1, sign, slot);
        var picks = Enumerable.Range(1, 10).Select(seed => new MTGEngine.Agents.Heuristics.HeuristicAgent(seed).Decide(game.State, choose).Targets.Single()).ToList();
        if (!mayAimAtSelf)
            Assert.All(picks, x => Assert.Equal(P1, x.Player));
        // Negative case: with life to spare, drawing two at oneself is a fair choice.
        else
            Assert.Contains(picks, x => x.Player == P0);
    }

    // Batch 994: Search, at 1 life, paid {r}{r} with two Shivan Reefs (each "deals 1 damage to you") to copy Chain Lightning.
    [Theory]
    [InlineData(1, false)]
    [InlineData(5, true)]
    public void Payment_doesnt_use_a_painland_whose_pain_would_kill(int life, bool payable)
    {
        var game = Start();
        game.Emit(new LifeChanged(P0, life - game.State.Player(P0).Life, "test", null));
        Put(game, Cards.Named("Shivan Reef"), P0, Zone.Battlefield);
        Put(game, Cards.Named("Shivan Reef"), P0, Zone.Battlefield);
        Assert.Equal(payable, ManaPayment.CanPay(game.State, P0, ManaCost.Parse("{R}{R}")));
        // Its colorless is painless either way.
        Assert.True(ManaPayment.CanPay(game.State, P0, ManaCost.Parse("{2}")));
    }
}
