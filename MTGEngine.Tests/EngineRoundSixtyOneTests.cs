using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>The sixty-first engine round: training, amplify, mayhem, escalate, barred outcomes, standing enters-with rules, from your library to your graveyard, "that color", outlaws.</summary>
public sealed class EngineRoundSixtyOneTests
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
    public void TrainingGrowsWhenAttackingWithSomethingBigger()
    {
        var game = Started("Plains");
        var rider = Put(game, Cards.Named("Gryff Rider"), 0);
        var ogre = Put(game, Cards.Vanilla("Ogre", "{2}{R}", 3, 3), 0);

        // Alone: no bigger companion.
        game.Emit(new AttackersDeclared(new PlayerId(0), [rider]));
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(0, game.State.Object(rider).CountersOf("+1/+1"));

        game.Emit(new TurnBegan(game.State.Turn + 1, new PlayerId(0)));
        game.Emit(new AttackersDeclared(new PlayerId(0), [rider, ogre]));
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(1, game.State.Object(rider).CountersOf("+1/+1"));
    }

    [Fact]
    public void AmplifyCountsTheCardsSharingATypeInHand()
    {
        var game = Started("Plains");
        Put(game, Cards.Vanilla("Hawk", "{W}", 1, 1, "Bird"), 0, Zone.Hand);
        Put(game, Cards.Vanilla("Guard", "{W}", 1, 1, "Soldier"), 0, Zone.Hand);
        Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2, "Bear"), 0, Zone.Hand);

        // "As this creature enters, put a +1/+1 counter on it for each bird and/or soldier card you reveal in your hand."
        var warhawk = Put(game, Cards.Named("Aven Warhawk"), 0);
        Assert.Equal(2, game.State.Object(warhawk).CountersOf("+1/+1"));
    }

    [Fact]
    public void MayhemCastsFromTheGraveyardTheTurnItWasDiscarded()
    {
        var game = Started("Mountain");
        var bolt = Put(game, Cards.Named("Electro's Bolt"), 0, Zone.Hand);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 1);

        game.Discard(new PlayerId(0), bolt);
        var cast = Assert.Single(game.LegalActions(new PlayerId(0)).OfType<CastSpell>(), x => x.Card == bolt);
        Assert.Equal(Game.MayhemCast, cast.Alternative);
        game.Take(cast, new PlayerId(0));
        game.ResolveStack();
        game.CheckStateAndTriggers();
        Assert.Equal(Zone.Graveyard, game.State.Object(bear).Zone);
        Assert.Equal(2, game.Log.OfType<TappedForMana>().Count());
    }

    [Fact]
    public void EscalateChargesForEachModeBeyondTheFirst()
    {
        var game = Started("Plains", lands: 6);
        Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 1);
        var alliance = Put(game, Cards.Named("Blessed Alliance"), 0, Zone.Hand);

        // The greedy player keeps choosing modes: all three, for {1}{W} plus {2} twice.
        game.Take(Assert.Single(game.LegalActions(new PlayerId(0)).OfType<CastSpell>(), x => x.Card == alliance), new PlayerId(0));
        game.ResolveStack();
        Assert.Equal(6, game.Log.OfType<TappedForMana>().Count());
        Assert.Equal(44, game.P0().Life + game.P1().Life);
    }

    [Fact]
    public void PlatinumAngelKeepsYouInTheGame()
    {
        var game = Started("Plains");
        var angel = Put(game, Cards.Named("Platinum Angel"), 0);

        game.DealDamage(null, TargetRef.Of(new PlayerId(0)), 25, combat: false);
        game.CheckStateAndTriggers();
        Assert.False(game.P0().Lost);

        game.MoveToZone(angel, Zone.Graveyard);
        game.CheckStateAndTriggers();
        Assert.True(game.P0().Lost);
    }

    [Fact]
    public void MasterBiomancerGrowsEachOtherCreatureAsItEnters()
    {
        var game = Started("Forest");
        Put(game, Cards.Named("Master Biomancer"), 0);

        // "Each other creature you control enters with a number of additional +1/+1 counters on it equal to this creature's power and as a mutant in addition to its other types."
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2, "Bear"), 0);
        Assert.Equal(2, game.State.Object(bear).CountersOf("+1/+1"));
        Assert.Contains("Mutant", Characteristics.Of(game.State, game.State.Object(bear)).Subtypes);
        var theirs = Put(game, Cards.Vanilla("Other Bear", "{1}{G}", 2, 2, "Bear"), 1);
        Assert.Equal(0, game.State.Object(theirs).CountersOf("+1/+1"));
    }

    [Fact]
    public void NarcomoebaComesBackFromAMill()
    {
        var game = Started("Island");
        var narcomoeba = Put(game, Cards.Named("Narcomoeba"), 0, Zone.Library);

        // "When this card is put into your graveyard from your library, you may put it onto the battlefield."
        game.MoveToZone(narcomoeba, Zone.Graveyard);
        game.CheckStateAndTriggers();
        game.ResolveStack();
        Assert.Equal(Zone.Battlefield, game.State.Object(narcomoeba).Zone);
    }

    [Fact]
    public void AstralCornucopiaAddsTheChosenColorPerCharge()
    {
        var game = Started("Island");
        var cornucopia = Put(game, Cards.Named("Astral Cornucopia"), 0);
        game.Emit(new CountersChanged(cornucopia, "charge", 2));

        // "{T}: choose a color. Add one mana of that color for each charge counter on this artifact." The greedy player takes the first color, white.
        game.Take(Assert.Single(game.LegalActions(new PlayerId(0)).OfType<ActivateAbility>(), x => x.Source == cornucopia), new PlayerId(0));
        game.ResolveStack();
        Assert.Equal(2, game.P0().Pool.Of(Color.White));
    }

    [Fact]
    public void OtherOutlawsHaveHaste()
    {
        var game = Started("Mountain");
        Put(game, Cards.Named("Hellspur Posse Boss"), 0);
        var pirate = Put(game, Cards.Vanilla("Pirate", "{1}{R}", 2, 2, "Human", "Pirate"), 0);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2, "Bear"), 0);

        Assert.True(Characteristics.Of(game.State, game.State.Object(pirate)).HasKeyword("Haste"));
        Assert.False(Characteristics.Of(game.State, game.State.Object(bear)).HasKeyword("Haste"));
    }
}
