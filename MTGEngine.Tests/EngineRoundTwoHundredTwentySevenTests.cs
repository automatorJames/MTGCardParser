using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and twenty-seven: creatures with no abilities, different kinds of counters, and what a search found (override batch 122).
/// </summary>
public sealed class EngineRoundTwoHundredTwentySevenTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>Takes every target offered, the other player's first; answers yes, the largest number, the first option; passes priority.</summary>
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
            game.Emit(new ManaAdded(new PlayerId(player), color, 4));
    }

    static ObjectId CastOnly(Game game, CardDefinition card)
    {
        var spell = Put(game, card, 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        return spell;
    }

    static bool CanCast(Game game, ObjectId card) => game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card);

    static CardDefinition Bear(string name = "Bear") => Cards.Vanilla(name, "{1}{G}", 2, 2);

    static Zone Where(Game game, ObjectId id) => game.State.Object(id).Zone;

    static int Hand(Game game, PlayerId player) => game.State.Player(player).Hand.Count;

    static int OnBattlefield(Game game, string name) => game.State.Battlefield.Count(x => x.Card.Name == name || x.Card.Subtypes.Contains(name));

    static Characteristics Traits(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id));

    [Fact]
    public void MuragandaPetroglyphsPumpsOnlyCreaturesWithNoAbilities()
    {
        var game = Started();
        var bear = Put(game, Bear(), 0);
        var crow = Put(game, Cards.Named("Storm Crow"), 1);
        Put(game, Cards.Named("Muraganda Petroglyphs"), 0);
        Settle(game);

        Assert.Equal(4, Traits(game, bear).Power);
        Assert.Equal(4, Traits(game, bear).Toughness);
        Assert.Equal(1, Traits(game, crow).Power);
    }

    [Fact]
    public void HundredBattleVeteranNeedsThreeKindsOfCountersAmongYourCreatures()
    {
        var game = Started();
        var veteran = Put(game, Cards.Named("Hundred-Battle Veteran"), 0);
        var bear = Put(game, Bear(), 0);
        var theirs = Put(game, Bear(), 1);
        Settle(game);
        var power = Traits(game, veteran).Power;

        game.Emit(new CountersChanged(bear, "+1/+1", 1));
        game.Emit(new CountersChanged(veteran, "shield", 1));
        game.Emit(new CountersChanged(theirs, "stun", 1));
        Settle(game);
        Assert.Equal(power, Traits(game, veteran).Power);

        game.Emit(new CountersChanged(bear, "stun", 1));
        Settle(game);
        Assert.Equal(power + 2, Traits(game, veteran).Power);
    }

    [Fact]
    public void FangDruidSummonerFindsACreatureWithNoAbilitiesInTheGraveyard()
    {
        var game = Started();
        var bear = Put(game, Bear(), 0, Zone.Graveyard);
        Put(game, Cards.Named("Storm Crow"), 0, Zone.Graveyard);
        var summoner = Put(game, Cards.Named("Fang-Druid Summoner"), 0, Zone.Hand);
        game.MoveToZone(summoner, Zone.Battlefield, P0);
        Settle(game);

        Assert.Equal(Zone.Hand, game.State.Object(bear).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(summoner).Zone);
    }

    [Fact]
    public void AjanisAidPutsTheFoundCardIntoHandAndStaysOnTheBattlefield()
    {
        // Found on the way: "reveal it, and put it into your hand" after "you may search" moved the enchantment itself.
        var game = Started();
        var ajani = Put(game, Cards.Named("Ajani, Valiant Protector"), 0, Zone.Library);
        var aid = Put(game, Cards.Named("Ajani's Aid"), 0, Zone.Hand);
        game.MoveToZone(aid, Zone.Battlefield, P0);
        Settle(game);

        Assert.Equal(Zone.Hand, game.State.Object(ajani).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(aid).Zone);
    }

    [Fact]
    public void DeliveryMoogleStaysOnTheBattlefieldAfterItsSearch()
    {
        var game = Started();
        var moogle = Put(game, Cards.Named("Delivery Moogle"), 0, Zone.Hand);
        game.MoveToZone(moogle, Zone.Battlefield, P0);
        Settle(game);

        Assert.Equal(Zone.Battlefield, game.State.Object(moogle).Zone);
    }

    [Fact]
    public void SilverDeputyPutsTheFoundLandOnTopAndStays()
    {
        var game = Started();
        var deputy = Put(game, Cards.Named("Silver Deputy"), 0, Zone.Hand);
        var hand = game.State.Player(P0).Hand.Count;
        game.MoveToZone(deputy, Zone.Battlefield, P0);
        Settle(game);

        Assert.Equal(Zone.Battlefield, game.State.Object(deputy).Zone);
        Assert.Equal(hand - 1, game.State.Player(P0).Hand.Count);
        Assert.True(game.State.Object(game.State.Player(P0).Library[0]).Card.IsLand);
    }
}
