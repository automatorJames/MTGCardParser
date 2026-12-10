using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and eighty-five: pure engine-tail mechanisms (no override batch) —
/// <c>LookAt + MayPlayFrom</c> folding for exiled-with cards (Colfenor's Plans),
/// color-as-color <c>SpendManaAsThough</c> via hybrid substitution (Sunglasses of Urza),
/// <c>LetVariable(ManaValue, AlternativeCostOffer)</c> for Samurai spells (Kentaro, the Smiling Cat),
/// <c>ForEachOf(Equip(PayLife))</c> folding (Hand of Vecna), and <c>MayPlayFrom(OutsideTheGame)</c> (Wish).
/// </summary>
public sealed class EngineRoundTwoHundredEightyFiveTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class EagerAgent(bool yes = true) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => x.IsAbility ? 0 : x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                    .Take(targets.Min > 0 ? targets.Min : targets.Max)),
                YesNo => new DecisionResponse(Yes: yes),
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

    static Game Started(IDecisionMaker first = null, IDecisionMaker second = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), first ?? new EagerAgent(), second ?? new EagerAgent(false), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        game.ResolveStack();
        game.CheckStateAndTriggers();
    }

    static void Flush(Game game, int player = 0)
    {
        foreach (var color in Enum.GetValues<Color>())
            game.Emit(new ManaAdded(new PlayerId(player), color, 8));
    }

    // ---- 1. Colfenor's Plans: LookAt + MayPlayFrom exiled with this ----

    [Fact]
    public void ColfenorsPlansExilesSevenFaceDownAndAllowsCastingFromAmongThem()
    {
        var game = Started();
        Flush(game);
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Library);
        var plans = Put(game, Cards.Named("Colfenor's Plans"), 0, Zone.Hand);

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == plans), P0);
        Settle(game);

        Assert.Equal(Zone.Exile, game.State.Object(bolt).Zone);
        Assert.True(game.State.Object(bolt).FaceDown);

        // Next turn (since Colfenor's Plans limits you to 1 spell per turn), cast the exiled Lightning Bolt.
        game.Emit(new TurnBegan(2, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        Flush(game);
        var castBolt = game.LegalActions(P0).OfType<CastSpell>().FirstOrDefault(x => x.Card == bolt);
        Assert.NotNull(castBolt);
        game.Take(castBolt, P0);
        Settle(game);

        Assert.Equal(17, game.State.Player(P1).Life);
    }

    // ---- 2. Sunglasses of Urza: spend white mana as though it were red mana ----

    [Fact]
    public void SunglassesOfUrzaLetsWhiteManaCastRedSpellButNotGreenMana()
    {
        var game = Started();
        Put(game, Cards.Named("Sunglasses of Urza"), 0);
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Hand);

        // With only {G}: cannot cast Lightning Bolt.
        game.Emit(new ManaAdded(P0, Color.Green, 1));
        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == bolt);

        // With {W}: can cast Lightning Bolt as though it were {R}!
        game.Emit(new PoolEmptied(P0));
        game.Emit(new ManaAdded(P0, Color.White, 1));
        var castBolt = game.LegalActions(P0).OfType<CastSpell>().FirstOrDefault(x => x.Card == bolt);
        Assert.NotNull(castBolt);
        game.Take(castBolt, P0);
        Settle(game);

        Assert.Equal(17, game.State.Player(P1).Life);
    }

    // ---- 3. Kentaro, the Smiling Cat: pay {X} (mana value) for Samurai spells ----

    [Fact]
    public void KentaroLetsSamuraiSpellBeCastWithGenericManaEqualToManaValue()
    {
        var game = Started();
        Put(game, Cards.Named("Kentaro, the Smiling Cat"), 0);
        // A non-legendary Samurai (costs {1}{W}, MV 2) cast using only {G}{G}.
        var samuraiCard = Cards.Vanilla("Bushi", "{1}{W}", 2, 2) with { Subtypes = ["Human", "Samurai"] };
        var samurai = Put(game, samuraiCard, 0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Green, 2));

        var altCast = game.LegalActions(P0).OfType<CastSpell>().FirstOrDefault(x => x.Card == samurai && x.Alternative >= 1000);
        Assert.NotNull(altCast);
        game.Take(altCast, P0);
        Settle(game);

        Assert.Equal(Zone.Battlefield, game.State.Object(samurai).Zone);
    }

    // ---- 4. Hand of Vecna: equip—pay 1 life for each card in your hand ----

    [Fact]
    public void HandOfVecnaEquipsByPayingLifeEqualToHandSize()
    {
        var game = Started();
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 0);
        var handOfVecna = Put(game, Cards.Named("Hand of Vecna"), 0);
        var handCount = game.State.Player(P0).Hand.Count;
        // Put 3 cards in hand if hand is empty.
        while (handCount < 3)
        {
            Put(game, Cards.Basic("Swamp"), 0, Zone.Hand);
            handCount++;
        }

        // No mana in pool, so only the life-payment equip is legal!
        var equip = game.LegalActions(P0).OfType<ActivateAbility>().FirstOrDefault(x => x.Source == handOfVecna);
        Assert.NotNull(equip);
        game.Take(equip, P0);
        Settle(game);

        Assert.Equal(bear, game.State.Object(handOfVecna).AttachedTo);
        Assert.Equal(20 - handCount, game.State.Player(P0).Life);
    }

    // ---- 5. Wish: MayPlayFrom(OutsideTheGame) resolves cleanly ----

    [Fact]
    public void WishResolvesCleanlyWithEmptySideboard()
    {
        var game = Started();
        Flush(game);
        var wish = Put(game, Cards.Named("Wish"), 0, Zone.Hand);

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == wish), P0);
        Settle(game);

        Assert.Equal(Zone.Graveyard, game.State.Object(wish).Zone);
    }
}
