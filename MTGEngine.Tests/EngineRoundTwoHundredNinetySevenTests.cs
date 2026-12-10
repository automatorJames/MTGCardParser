using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and ninety-seven (override batch 186):
/// Glittering Lion; Glittering Lynx; Steamcore Scholar;
/// Talion, the Kindly Lord; Cemetery Illuminator; and Falco Spara, Pactweaver.
/// </summary>
public sealed class EngineRoundTwoHundredNinetySevenTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class EagerAgent(bool yes = true, int number = 2, Func<ChooseOne, int> pick = null) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => x.IsAbility ? 0 : x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                    .Take(targets.Min > 0 ? targets.Min : targets.Max)),
                YesNo => new DecisionResponse(Yes: yes),
                ChooseNumber asked => new DecisionResponse(Number: Math.Clamp(number, asked.Min, asked.Max)),
                ChooseOne one => new DecisionResponse(pick is not null ? pick(one) : 0),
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
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }
    }

    static void Flush(Game game, int player = 0)
    {
        foreach (var color in Enum.GetValues<Color>())
            game.Emit(new ManaAdded(new PlayerId(player), color, 10));
    }

    // ---- 1. Glittering Lion ----

    [Fact]
    public void GlitteringLionAnyPlayerCanRemoveDamagePrevention()
    {
        var game = Started();
        Flush(game, 0);
        Flush(game, 1);
        var lion = Put(game, Cards.Named("Glittering Lion"), 0);

        // Opponent (P1) activates Glittering Lion's {3} ability.
        var strip = game.LegalActions(P1).OfType<ActivateAbility>().First(x => x.Source == lion);
        game.Take(strip, P1);
        Settle(game);

        // Now damage is no longer prevented: Lightning Bolt kills the 2/2 Lion.
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 1, Zone.Hand);
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == bolt), P1);
        Settle(game);

        Assert.Equal(Zone.Graveyard, game.State.Object(lion).Zone);
    }

    // ---- 2. Glittering Lynx ----

    [Fact]
    public void GlitteringLynxPreventsDamageUntilActivated()
    {
        var game = Started();
        Flush(game, 0);
        Flush(game, 1);
        var lynx = Put(game, Cards.Named("Glittering Lynx"), 0);

        // Before activation, Lightning Bolt's damage is prevented.
        var bolt1 = Put(game, Cards.Named("Lightning Bolt"), 1, Zone.Hand);
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == bolt1), P1);
        Settle(game);
        Assert.Equal(Zone.Battlefield, game.State.Object(lynx).Zone);

        // After P1 pays {2}, Lightning Bolt kills the 1/1 Lynx.
        var strip = game.LegalActions(P1).OfType<ActivateAbility>().First(x => x.Source == lynx);
        game.Take(strip, P1);
        Settle(game);

        var bolt2 = Put(game, Cards.Named("Lightning Bolt"), 1, Zone.Hand);
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == bolt2), P1);
        Settle(game);
        Assert.Equal(Zone.Graveyard, game.State.Object(lynx).Zone);
    }

    // ---- 3. Steamcore Scholar ----

    [Fact]
    public void SteamcoreScholarDiscardsOneInstantInsteadOfTwoCards()
    {
        var game = Started(new EagerAgent(yes: true));
        Flush(game);
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Hand);
        var scholar = Put(game, Cards.Named("Steamcore Scholar"), 0, Zone.Hand);
        var handBefore = game.State.Player(P0).Hand.Count;

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == scholar), P0);
        Settle(game);

        // Cast Scholar (-1), drew 2 (+2), discarded Lightning Bolt (-1) => net 0 change, Bolt in graveyard.
        Assert.Equal(Zone.Graveyard, game.State.Object(bolt).Zone);
        Assert.Equal(handBefore, game.State.Player(P0).Hand.Count);
    }

    // ---- 4. Talion, the Kindly Lord ----

    [Fact]
    public void TalionTheKindlyLordTriggersOnOpponentSpellMatchingChosenNumber()
    {
        var game = Started(new EagerAgent(yes: true, number: 2), new EagerAgent(yes: true));
        Flush(game, 0);
        Flush(game, 1);
        var talion = Put(game, Cards.Named("Talion, the Kindly Lord"), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == talion), P0);
        Settle(game);

        game.Emit(new TurnBegan(game.State.Turn + 1, P1));
        game.Emit(new StepBegan(Step.Main1, P1));
        var p1LifeBefore = game.State.Player(P1).Life;
        var p0HandBefore = game.State.Player(P0).Hand.Count;

        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), 1, Zone.Hand);
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == bear), P1);
        Settle(game);

        Assert.Equal(p1LifeBefore - 2, game.State.Player(P1).Life);
        Assert.Equal(p0HandBefore + 1, game.State.Player(P0).Hand.Count);
    }

    // ---- 5. Cemetery Illuminator ----

    [Fact]
    public void CemeteryIlluminatorCastsTopCardSharingCardTypeWithExiledCard()
    {
        var game = Started();
        Flush(game);
        Put(game, Cards.Vanilla("Dead Bear", "{1}{G}", 2, 2), 0, Zone.Graveyard);
        var illuminator = Put(game, Cards.Named("Cemetery Illuminator"), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == illuminator), P0);
        Settle(game);

        var topBear = Put(game, Cards.Vanilla("Top Bear", "{1}{G}", 2, 2), 0, Zone.Library);
        var cast = game.LegalActions(P0).OfType<CastSpell>().FirstOrDefault(x => x.Card == topBear);
        Assert.NotNull(cast);
        game.Take(cast, P0);
        Settle(game);

        Assert.Equal(Zone.Battlefield, game.State.Object(topBear).Zone);
    }

    // ---- 6. Falco Spara, Pactweaver ----

    [Fact]
    public void FalcoSparaCastsTopCardByRemovingCounterFromCreature()
    {
        var game = Started();
        Flush(game);
        var falco = Put(game, Cards.Named("Falco Spara, Pactweaver"), 0);
        var topBear = Put(game, Cards.Vanilla("Top Bear", "{1}{G}", 2, 2), 0, Zone.Library);

        var cast = game.LegalActions(P0).OfType<CastSpell>().FirstOrDefault(x => x.Card == topBear);
        Assert.NotNull(cast);
        game.Take(cast, P0);
        Settle(game);

        Assert.Equal(Zone.Battlefield, game.State.Object(topBear).Zone);
        Assert.Equal(0, game.State.Object(falco).CountersOf("shield"));
    }
}
