using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred and seventy-two: probes of 400.7, an object that changes zones is a new object with no memory of
/// its previous existence - blinked, it comes back without counters, damage, pumps or attachments, under the control the returning
/// effect says, and what an earlier effect said about the old object (Sneak Attack's sacrifice, Threaten's control) doesn't follow it.
/// </summary>
public sealed class EngineRoundSevenHundredSeventyTwoTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class EagerAgent(Func<YesNo, bool> yesNo = null, Func<ChooseNumber, int> pickNumber = null) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Min > 0 ? targets.Min : targets.Max)),
                YesNo q when yesNo is not null => new DecisionResponse(Yes: yesNo(q)),
                YesNo => new DecisionResponse(Yes: true),
                ChooseNumber asked when pickNumber is not null => new DecisionResponse(Number: pickNumber(asked)),
                ChooseNumber asked => new DecisionResponse(Number: asked.Max),
                ChooseOne => new DecisionResponse(0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield, bool sick = false)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone == Zone.Library)
            game.MoveToZone(id, zone, owner, position: 0);
        else if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        if (!sick)
            game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static CardDefinition Creature(string name, string cost, int power, int toughness, params string[] subtypes)
    {
        var mana = ManaCost.Parse(cost);
        return new(name, mana, [], ["Creature"], [.. subtypes], power, toughness, null, [], [], [.. mana.Colored.Keys]);
    }

    static Game Started(IDecisionMaker first = null, IDecisionMaker second = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), first ?? new EagerAgent(), second ?? new EagerAgent(_ => false), 0);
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

    static void Cast(Game game, ObjectId card)
    {
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(c => c.Card == card), P0);
        Settle(game);
    }

    static (int Power, int Toughness) Stats(Game game, ObjectId id)
    {
        var traits = Characteristics.Of(game.State, game.State.Object(id));
        return (traits.Power, traits.Toughness);
    }

    static ObjectId Bear(Game game, int player) => Put(game, Creature("Bear", "{1}{G}", 2, 2, "Bear"), player);

    static void Lands(Game game, params string[] names)
    {
        foreach (var name in names)
            Put(game, Cards.Basic(name), 0);
    }

    static ObjectId OnBattlefield(Game game, string name) => game.State.Battlefield.Single(x => x.Card.Name == name).Id;

    [Fact]
    public void ABlinkedCreatureComesBackFresh()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        Lands(game, "Plains", "Plains", "Plains", "Forest", "Forest");
        var bear = Bear(game, 0);
        var splitter = Put(game, Cards.Named("Bonesplitter"), 0);
        var shift = Put(game, Cards.Named("Cloudshift"), 0, Zone.Hand);
        Settle(game);
        game.Emit(new Attached(splitter, bear));
        game.Emit(new CountersChanged(bear, "+1/+1", 1, P0));
        game.DealDamage(splitter, TargetRef.Of(bear), 1, false);
        Settle(game);

        Cast(game, shift);

        var back = OnBattlefield(game, "Bear");
        var obj = game.State.Object(back);
        Assert.Equal(0, obj.Damage);
        Assert.Equal(0, obj.Counters?.GetValueOrDefault("+1/+1") ?? 0);
        Assert.Null(game.State.Object(splitter).AttachedTo);
        Assert.Equal((2, 2), Stats(game, back));
    }

    [Fact]
    public void AnAuraOnABlinkedCreatureIsPutIntoTheGraveyard()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        Lands(game, "Plains");
        var bear = Bear(game, 0);
        var pacifism = Put(game, Cards.Named("Pacifism"), 1);
        var shift = Put(game, Cards.Named("Cloudshift"), 0, Zone.Hand);
        game.Emit(new Attached(pacifism, bear));
        Settle(game);

        Cast(game, shift);

        Assert.Equal(Zone.Graveyard, game.State.Object(pacifism).Zone);
    }

    [Fact]
    public void AStolenCreatureBlinkedStaysWithItsNewController()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        Lands(game, "Mountain", "Mountain", "Mountain", "Plains");
        Bear(game, 1);
        var threaten = Put(game, Cards.Named("Threaten"), 0, Zone.Hand);
        var shift = Put(game, Cards.Named("Cloudshift"), 0, Zone.Hand);
        Settle(game);
        Cast(game, threaten);
        Assert.Equal(P0, game.State.Object(OnBattlefield(game, "Bear")).Controller);

        Cast(game, shift);
        game.Emit(new TemporaryEffectsExpired(game.State.Turn));
        Settle(game);

        Assert.Equal(P0, game.State.Object(OnBattlefield(game, "Bear")).Controller);
    }

    [Fact]
    public void AStolenCreatureNotBlinkedGoesBackAtEndOfTurn()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        Lands(game, "Mountain", "Mountain", "Mountain");
        Bear(game, 1);
        var threaten = Put(game, Cards.Named("Threaten"), 0, Zone.Hand);
        Settle(game);
        Cast(game, threaten);

        game.Emit(new TemporaryEffectsExpired(game.State.Turn));
        Settle(game);

        Assert.Equal(P1, game.State.Object(OnBattlefield(game, "Bear")).Controller);
    }

    [Fact]
    public void SneakAttacksSacrificeMissesTheCreatureBlinkedSince()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        Lands(game, "Mountain", "Plains");
        var attack = Put(game, Cards.Named("Sneak Attack"), 0);
        Put(game, Creature("Bear", "{1}{G}", 2, 2, "Bear"), 0, Zone.Hand);
        var shift = Put(game, Cards.Named("Cloudshift"), 0, Zone.Hand);
        Settle(game);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == attack), P0);
        Settle(game);
        OnBattlefield(game, "Bear");

        Cast(game, shift);
        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);

        Assert.Contains(game.State.Battlefield, x => x.Card.Name == "Bear");
    }

    [Fact]
    public void SneakAttacksSacrificeHitsTheCreatureNotBlinked()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        Lands(game, "Mountain");
        var attack = Put(game, Cards.Named("Sneak Attack"), 0);
        Put(game, Creature("Bear", "{1}{G}", 2, 2, "Bear"), 0, Zone.Hand);
        Settle(game);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == attack), P0);
        Settle(game);

        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);

        Assert.DoesNotContain(game.State.Battlefield, x => x.Card.Name == "Bear");
    }

    [Fact]
    public void OblivionRingBouncedBeforeItsEntersTriggerExilesForGood()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        Lands(game, "Plains", "Plains", "Plains");
        var bear = Bear(game, 1);
        var ring = Put(game, Cards.Named("Oblivion Ring"), 0, Zone.Hand);
        Settle(game);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == ring), P0);
        game.ResolveStack(limit: 1);
        game.CheckStateAndTriggers();
        Assert.Single(game.State.Stack);

        game.MoveToZone(ring, Zone.Hand, P0);
        Settle(game);

        Assert.Equal(Zone.Exile, game.State.Object(bear).Zone);
    }

    [Fact]
    public void OblivionRingLeavingReturnsTheCard()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        Lands(game, "Plains", "Plains", "Plains");
        var bear = Bear(game, 1);
        var ring = Put(game, Cards.Named("Oblivion Ring"), 0, Zone.Hand);
        Settle(game);
        Cast(game, ring);
        Assert.Equal(Zone.Exile, game.State.Object(bear).Zone);

        game.MoveToZone(ring, Zone.Hand, P0);
        Settle(game);

        Assert.Equal(Zone.Battlefield, game.State.Object(bear).Zone);
        Assert.Equal(P1, game.State.Object(bear).Controller);
    }

    [Fact]
    public void FlickerwispReturnsTheCardAtTheEndStepUnderItsOwner()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        var bear = Bear(game, 1);
        game.Emit(new CountersChanged(bear, "+1/+1", 2, P1));
        Put(game, Cards.Named("Flickerwisp"), 0);
        Settle(game);
        Assert.Equal(Zone.Exile, game.State.Object(bear).Zone);

        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);

        var back = game.State.Object(bear);
        Assert.Equal(Zone.Battlefield, back.Zone);
        Assert.Equal(P1, back.Controller);
        Assert.Equal(0, back.Counters?.GetValueOrDefault("+1/+1") ?? 0);
    }

    [Fact]
    public void UndyingReturnsOnceThenStaysDead()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        var ghoul = Put(game, Cards.Named("Butcher Ghoul"), 0);
        Settle(game);

        game.MoveToZone(ghoul, Zone.Graveyard, P0);
        Settle(game);
        var back = game.State.Object(ghoul);
        Assert.Equal(Zone.Battlefield, back.Zone);
        Assert.Equal(1, back.Counters?.GetValueOrDefault("+1/+1") ?? 0);

        game.MoveToZone(ghoul, Zone.Graveyard, P0);
        Settle(game);
        Assert.Equal(Zone.Graveyard, game.State.Object(ghoul).Zone);
    }
}
