using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>The sixtieth engine round: afterlife, provoke, increment, "no more than twice each turn", discards caused by an opponent, blocking by either of two kinds, countering a targeting ability, "the difference".</summary>
public sealed class EngineRoundSixtyTests
{
    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield, ObjectId? attachTo = null)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner, attachTo: attachTo);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static Game Started(string land, IDecisionMaker first = null, IDecisionMaker second = null, int lands = 4)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic(land), 20)), Cards.DeckOf("B", (Cards.Basic("Plains"), 20)), first ?? new GreedyAgent(attacks: false), second ?? new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, new PlayerId(0)));
        for (var i = 0; i < lands; i++)
            Put(game, Cards.Basic(land), 0);
        return game;
    }

    [Fact]
    public void AfterlifeLeavesASpirit()
    {
        var game = Started("Plains");
        var messenger = Put(game, Cards.Named("Syndicate Messenger"), 0);
        game.MoveToZone(messenger, Zone.Graveyard);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        var spirit = Assert.Single(game.BattlefieldOf(0), x => x.IsToken);
        Assert.Contains("Spirit", spirit.Card.Subtypes);
        Assert.True(Characteristics.Of(game.State, spirit).HasKeyword("Flying"));
    }

    [Fact]
    public void ProvokeUntapsTheTargetAndMakesItBlock()
    {
        var game = Started("Forest");
        var bronto = Put(game, Cards.Named("Brontotherium"), 0);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 1);
        game.Emit(new Tapped(bear));

        game.Emit(new AttackersDeclared(new PlayerId(0), [bronto]));
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.False(game.State.Object(bear).Tapped);
        Assert.Contains(game.Log, x => x is BlockRequired required && required.Requirement.Blocker == bear && required.Requirement.Attacker == bronto);
    }

    [Fact]
    public void IncrementGrowsWhenMoreManaWasSpentThanItsPowerOrToughness()
    {
        var game = Started("Forest", lands: 6);
        var colony = Put(game, Cards.Named("Cuboid Colony"), 0);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0, Zone.Hand);
        var elf = Put(game, Cards.Vanilla("Elf", "{G}", 1, 1), 0, Zone.Hand);

        // Two mana spent on the bear beats a 1/1; one mana on the elf does not beat a 2/2.
        game.Take(Assert.Single(game.LegalActions(new PlayerId(0)).OfType<CastSpell>(), x => x.Card == bear), new PlayerId(0));
        game.ResolveStack();
        Assert.Equal(1, game.State.Object(colony).CountersOf("+1/+1"));
        game.Take(Assert.Single(game.LegalActions(new PlayerId(0)).OfType<CastSpell>(), x => x.Card == elf), new PlayerId(0));
        game.ResolveStack();
        Assert.Equal(1, game.State.Object(colony).CountersOf("+1/+1"));
    }

    [Fact]
    public void NoMoreThanTwiceEachTurn()
    {
        var game = Started("Mountain");
        var changeling = Put(game, Cards.Named("Fire-Belly Changeling"), 0);

        for (var i = 0; i < 2; i++)
        {
            game.Take(Assert.Single(game.LegalActions(new PlayerId(0)).OfType<ActivateAbility>(), x => x.Source == changeling), new PlayerId(0));
            game.ResolveStack();
        }
        Assert.Equal(3, Characteristics.Of(game.State, game.State.Object(changeling)).Power);
        Assert.DoesNotContain(game.LegalActions(new PlayerId(0)).OfType<ActivateAbility>(), x => x.Source == changeling);
    }

    [Fact]
    public void GuerrillaTacticsPunishesAnOpponentsDiscard()
    {
        var game = Started("Mountain");
        var tactics = Put(game, Cards.Named("Guerrilla Tactics"), 0, Zone.Hand);
        var again = Put(game, Cards.Named("Guerrilla Tactics"), 0, Zone.Hand);

        // Your own discard is quiet; one an opponent caused deals 4 to any target (the greedy player aims at the opponent).
        game.Discard(new PlayerId(0), tactics, causedBy: new PlayerId(0));
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(20, game.P1().Life);

        game.Discard(new PlayerId(0), again, causedBy: new PlayerId(1));
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(16, game.P1().Life);
    }

    /// <summary>Attacks with everything and otherwise does nothing (the greedy agent would fire the torch's own ability first).</summary>
    sealed class AttackOnlyAgent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseAction => DecisionResponse.Pass,
                ChooseAttackers attackers => DecisionResponse.Of(attackers.Candidates),
                _ => new DecisionResponse(),
            };
    }

    sealed class BlockRecorder : IDecisionMaker
    {
        public ImmutableList<(ObjectId Blocker, ObjectId Attacker)> Legal { get; private set; }

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is ChooseBlockers blockers)
                Legal = blockers.LegalBlocks;
            return new DecisionResponse(Blocks: []);
        }
    }

    [Fact]
    public void BlazingTorchKeepsVampiresAndZombiesFromBlocking()
    {
        var recorder = new BlockRecorder();
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Mountain"), 20)), Cards.DeckOf("B", (Cards.Basic("Plains"), 20)), new AttackOnlyAgent(), recorder, 0);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0);
        Put(game, Cards.Named("Blazing Torch"), 0, attachTo: bear);
        var vampire = Put(game, Cards.Vanilla("Vampire", "{1}{B}", 2, 2, "Vampire"), 1);
        var zombie = Put(game, Cards.Vanilla("Zombie", "{1}{B}", 2, 2, "Zombie"), 1);
        var wall = Put(game, Cards.Vanilla("Wall", "{1}{W}", 0, 4, "Wall"), 1);

        game.PlayTurn(new PlayerId(0));
        Assert.NotNull(recorder.Legal);
        Assert.Contains(recorder.Legal, x => x.Blocker == wall && x.Attacker == bear);
        Assert.DoesNotContain(recorder.Legal, x => x.Blocker == vampire);
        Assert.DoesNotContain(recorder.Legal, x => x.Blocker == zombie);
    }

    [Fact]
    public void FrostTitanCountersATargetingAbilityUnlessItsControllerPays()
    {
        var game = Started("Island", new GreedyAgent(attacks: false), new PassiveAgent());
        var titan = Put(game, Cards.Named("Frost Titan"), 0);
        for (var i = 0; i < 2; i++)
            Put(game, Cards.Basic("Island"), 1);
        var needle = Put(game, Cards.Named("Lodestone Needle // Guidestone Compass"), 1, Zone.Hand);

        // The opponent's needle enters and its ability targets the titan: "counter that spell or ability unless its controller pays {2}". A passive opponent with no mana left does not pay.
        game.Take(Assert.Single(game.LegalActions(new PlayerId(1)).OfType<CastSpell>(), x => x.Card == needle), new PlayerId(1));
        game.ResolveStack();
        game.CheckStateAndTriggers();
        game.ResolveStack();
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(0, game.State.Object(titan).CountersOf("stun"));
        Assert.False(game.State.Object(titan).Tapped);
    }

    [Fact]
    public void BalanceOfPowerDrawsTheDifference()
    {
        var game = Started("Island", lands: 5);
        for (var i = 0; i < 4; i++)
            Put(game, Cards.Basic("Plains"), 1, Zone.Hand);
        var balance = Put(game, Cards.Named("Balance of Power"), 0, Zone.Hand);

        // The opponent holds four cards; after casting you hold none: "draw cards equal to the difference", four.
        game.Take(Assert.Single(game.LegalActions(new PlayerId(0)).OfType<CastSpell>(), x => x.Card == balance), new PlayerId(0));
        game.ResolveStack();
        Assert.Equal(4, game.P0().Hand.Count);
    }
}
