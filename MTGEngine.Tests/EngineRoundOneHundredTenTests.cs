namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and ten: who is offered "you may pay", a trigger's targets judged with what set it off
/// ("target card in that player's graveyard", "up to that many target permanents"), "they" as the player an ability
/// is about, and damage "to this creature".
/// </summary>
public sealed class EngineRoundOneHundredTenTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>Takes as much as it may: every target offered (the other player's first), yes to every question; passes priority.</summary>
    sealed class EagerAgent : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                    .Take(targets.Max)),
                YesNo => new DecisionResponse(Yes: true),
                ChooseNumber number => new DecisionResponse(Number: number.Max),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new EagerAgent(), new EagerAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        game.ResolveStack();
    }

    [Fact]
    public void MindsEyeOffersThePaymentToItsController()
    {
        // "Whenever an opponent draws a card, you may pay {1}. If you do, draw a card."
        var game = Started();
        Put(game, Cards.Named("Mind's Eye"), 0);
        Put(game, Cards.Basic("Forest"), 0);
        var hand = game.P0().Hand.Count;
        var from = game.Log.Count;
        game.Draw(P1, 1);
        Settle(game);
        Assert.Contains(game.Log.Skip(from).OfType<MTGEngine.Core.ChoiceMade>(), x => x.Prompt == "may" && x.Player == P0);
        Assert.DoesNotContain(game.Log.Skip(from).OfType<MTGEngine.Core.ChoiceMade>(), x => x.Prompt == "may" && x.Player == P1);
        Assert.Equal(hand + 1, game.P0().Hand.Count);
    }

    [Fact]
    public void CrosisIsPaidForByItsControllerNotThePlayerItHit()
    {
        // "Whenever this creature deals combat damage to a player, you may pay {2}{b}. If you do, choose a color, then that player reveals their hand and discards all cards of that color."
        var game = Started();
        var crosis = Put(game, Cards.Named("Crosis, the Purger"), 0);
        var lands = Enumerable.Range(0, 3).Select(_ => Put(game, Cards.Basic("Swamp"), 0)).ToList();
        var from = game.Log.Count;
        game.DealDamage(crosis, TargetRef.Of(P1), 6, combat: true);
        Settle(game);
        Assert.Contains(game.Log.Skip(from).OfType<MTGEngine.Core.ChoiceMade>(), x => x.Prompt == "may" && x.Player == P0);
        Assert.All(lands, id => Assert.True(game.State.Object(id).Tapped));
    }

    [Fact]
    public void MtendaLionAsksTheDefendingPlayerToPay()
    {
        // "Whenever this creature attacks, defending player may pay {u}. If that player does, prevent all combat damage that would be dealt by this creature this turn."
        var game = Started();
        var lion = Put(game, Cards.Named("Mtenda Lion"), 0);
        // (An Island to pay {u} with: a player who can't pay isn't asked, round 946.)
        Put(game, Cards.Basic("Island"), 1);
        var from = game.Log.Count;
        game.Emit(new AttackersDeclared(P0, [lion]));
        Settle(game);
        Assert.Contains(game.Log.Skip(from).OfType<MTGEngine.Core.ChoiceMade>(), x => x.Prompt == "may" && x.Player == P1);
        Assert.DoesNotContain(game.Log.Skip(from).OfType<MTGEngine.Core.ChoiceMade>(), x => x.Prompt == "may" && x.Player == P0);
    }

    [Fact]
    public void UnstoppableSlasherTakesHalfTheLifeOfThePlayerItHit()
    {
        // "Whenever this creature deals combat damage to a player, they lose half their life, rounded up."
        var game = Started();
        var slasher = Put(game, Cards.Named("Unstoppable Slasher"), 0);
        var mine = game.P0().Life;
        var theirs = game.P1().Life;
        game.DealDamage(slasher, TargetRef.Of(P1), 2, combat: true);
        Settle(game);
        Assert.Equal(theirs - 2 - (theirs - 2 + 1) / 2, game.P1().Life);
        Assert.Equal(mine, game.P0().Life);
    }

    [Fact]
    public void CephalidConstableReturnsAsManyOfThatPlayersPermanentsAsItDealtDamage()
    {
        // "Whenever this creature deals combat damage to a player, return up to that many target permanents that player controls to their owner's hand."
        var game = Started();
        var constable = Put(game, Cards.Named("Cephalid Constable"), 0);
        var mine = Enumerable.Range(0, 3).Select(_ => Put(game, Cards.Basic("Forest"), 0)).ToList();
        var theirs = Enumerable.Range(0, 3).Select(_ => Put(game, Cards.Basic("Plains"), 1)).ToList();
        game.DealDamage(constable, TargetRef.Of(P1), 2, combat: true);
        Settle(game);
        Assert.Equal(2, theirs.Count(id => game.State.Object(id).Zone == Zone.Hand));
        Assert.All(mine, id => Assert.Equal(Zone.Battlefield, game.State.Object(id).Zone));
    }

    [Fact]
    public void SkullsnatcherExilesCardsFromTheGraveyardOfThePlayerItHit()
    {
        // "Whenever this creature deals combat damage to a player, exile up to two target cards from that player's graveyard."
        var game = Started();
        var snatcher = Put(game, Cards.Named("Skullsnatcher"), 0);
        var mine = Enumerable.Range(0, 2).Select(_ => Put(game, Cards.Basic("Forest"), 0, Zone.Graveyard)).ToList();
        var theirs = Enumerable.Range(0, 3).Select(_ => Put(game, Cards.Basic("Plains"), 1, Zone.Graveyard)).ToList();
        game.DealDamage(snatcher, TargetRef.Of(P1), 1, combat: true);
        Settle(game);
        Assert.Equal(2, theirs.Count(id => game.State.Object(id).Zone == Zone.Exile));
        Assert.All(mine, id => Assert.Equal(Zone.Graveyard, game.State.Object(id).Zone));
    }

    [Fact]
    public void BelltowerSphinxMillsOnlyForDamageDealtToIt()
    {
        // "Whenever a source deals damage to this creature, that source's controller mills that many cards."
        var game = Started();
        var sphinx = Put(game, Cards.Named("Belltower Sphinx"), 0);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 1);
        var library = game.P1().Library.Count;

        // Damage to something else isn't damage to the sphinx.
        game.DealDamage(bear, TargetRef.Of(P0), 2, combat: true);
        Settle(game);
        Assert.Equal(library, game.P1().Library.Count);

        game.DealDamage(bear, TargetRef.Of(sphinx), 2, combat: true);
        Settle(game);
        Assert.Equal(library - 2, game.P1().Library.Count);
    }

    [Fact]
    public void TheRoundsCardsHaveNoBlockers()
    {
        var report = new InterpretReport();
        foreach (var name in new[] { "Mind's Eye", "Crosis, the Purger", "Unstoppable Slasher", "Cephalid Constable", "Skullsnatcher", "Belltower Sphinx", "Mtenda Lion" })
            report.Add(Cards.Rules(name));

        Assert.Empty(report.Blocked);
    }
}
