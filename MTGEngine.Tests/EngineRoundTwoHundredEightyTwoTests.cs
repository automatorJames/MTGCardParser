using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and eighty-two: pure engine-tail mechanisms (no override batch) —
/// <c>DamageOrLifeTotal.LifeLostThisWay</c> (Blood Tyrant), <c>SearchLibrary.LibraryGraveyardAndOrOutsideTheGame</c>
/// (Invasion of Arcavios // Invocation of the Founders), conditional enters-as-copy (Protean Raider), optional
/// <c>AsEventHappens</c> on entry (Arsenal Thresher), and <c>Exile.Until</c> linked to a targeted permanent
/// (Calix, Destiny's Hand).
/// </summary>
public sealed class EngineRoundTwoHundredEightyTwoTests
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
                    .Take(targets.Max)),
                YesNo => new DecisionResponse(Yes: yes),
                ChooseNumber asked => new DecisionResponse(Number: asked.Max),
                ChooseOne => new DecisionResponse(0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    sealed class ScriptAgent : IDecisionMaker
    {
        public Func<GameState, ChooseTargets, DecisionResponse> OnTargets { get; set; }
        public bool Yes { get; set; } = true;

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets when OnTargets is not null => OnTargets(state, targets),
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Min)),
                YesNo => new DecisionResponse(Yes: Yes),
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
            game.Emit(new ManaAdded(new PlayerId(player), color, 6));
    }

    static CardDefinition Bear(string name = "Bear", int power = 2, int toughness = 2) => Cards.Vanilla(name, "{1}{G}", power, toughness);

    // ---- 1. Blood Tyrant: DamageOrLifeTotal.LifeLostThisWay ----

    [Fact]
    public void BloodTyrantGetsCounterForEachLifeLostOnUpkeep()
    {
        var game = Started();
        var tyrant = Put(game, Cards.Named("Blood Tyrant"), 0);

        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);

        Assert.Equal(19, game.State.Player(P0).Life);
        Assert.Equal(19, game.State.Player(P1).Life);
        Assert.Equal(2, game.State.Object(tyrant).CountersOf("+1/+1"));
    }

    // ---- 2. Invasion of Arcavios: SearchLibrary.LibraryGraveyardAndOrOutsideTheGame ----

    [Fact]
    public void InvasionOfArcaviosFindsInstantInGraveyardAndEntersWithSevenDefense()
    {
        var game = Started();
        Flush(game);
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Graveyard);
        var invasion = Put(game, Cards.Named("Invasion of Arcavios // Invocation of the Founders"), 0, Zone.Hand);

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == invasion), P0);
        Settle(game);

        Assert.Equal(7, game.State.Object(invasion).CountersOf(Game.DefenseCounter));
        Assert.Equal(Zone.Hand, game.State.Object(bolt).Zone);
    }

    // ---- 3. Protean Raider: conditional enters-as-copy ----

    [Fact]
    public void ProteanRaiderCopiesCreatureOnlyIfYouAttackedThisTurn()
    {
        var big = Bear("Colossus", 6, 6);
        var p0 = new ScriptAgent
        {
            Yes = true,
            OnTargets = (s, t) => DecisionResponse.Of(t.Candidates.Where(c => c.IsObject && s.Object(c.Object.Value)?.Card.Name == "Colossus").Take(1)),
        };
        var game = Started(p0);
        Flush(game);
        Put(game, big, 1);

        // Without attacking this turn: does NOT copy.
        var raider1 = Put(game, Cards.Named("Protean Raider"), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == raider1), P0);
        Settle(game);
        Assert.Equal("Protean Raider", game.State.Object(raider1).Card.Name);

        // After attacking this turn: copies Colossus.
        var attacker = Put(game, Bear("Attacker"), 0);
        game.Emit(new AttackersDeclared(P0, [attacker], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(attacker, TargetRef.Of(P1))));
        var raider2 = Put(game, Cards.Named("Protean Raider"), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == raider2), P0);
        Settle(game);
        Assert.Equal("Colossus", game.State.Object(raider2).Card.Name);
    }

    // ---- 4. Arsenal Thresher: optional AsEventHappens reveal + counters ----

    [Fact]
    public void ArsenalThresherEntersWithCountersForEachArtifactRevealedFromHand()
    {
        var game = Started(new EagerAgent(yes: true));
        Flush(game);
        Put(game, Cards.Named("Short Sword"), 0, Zone.Hand);
        Put(game, Cards.Named("Short Sword"), 0, Zone.Hand);
        var thresher = Put(game, Cards.Named("Arsenal Thresher"), 0, Zone.Hand);

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == thresher), P0);
        Settle(game);

        Assert.Equal(2, game.State.Object(thresher).CountersOf("+1/+1"));
    }

    // ---- 5. Calix, Destiny's Hand: Exile.Until targeting another permanent ----

    [Fact]
    public void CalixExilesOpponentsCreatureUntilTargetEnchantmentYouControlLeaves()
    {
        var game = Started(new EagerAgent(yes: true));
        var calix = Put(game, Cards.Named("Calix, Destiny's Hand"), 0);
        var myEnchantment = Put(game, Cards.Named("Blind Obedience"), 0);
        var theirBear = Put(game, Bear("Prisoner"), 1);

        // Activate Calix's -3 loyalty ability (index 1).
        var minus3 = game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == calix && x.Index == 1);
        game.Take(minus3, P0);
        Settle(game);

        Assert.Equal(Zone.Exile, game.State.Object(theirBear).Zone);

        // When myEnchantment leaves the battlefield, theirBear returns!
        game.Destroy(myEnchantment);
        Settle(game);

        Assert.Equal(Zone.Battlefield, game.State.Object(theirBear).Zone);
    }
}
