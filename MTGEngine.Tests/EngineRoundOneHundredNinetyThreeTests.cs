using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and ninety-three: lands that do more than tap for mana, cycle by cycle.
/// </summary>
public sealed class EngineRoundOneHundredNinetyThreeTests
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

    static ManaPool Pool(Game game) => game.State.Player(P0).Pool;

    static Game ByHand()
    {
        var game = Started();
        game.TapsForManaByHand = [P0];
        return game;
    }

    [Theory]
    [InlineData(Color.White, 19)]
    [InlineData(null, 20)]
    public void AdarkarWastesDealsOneDamageForColoredMana(Color? color, int life)
    {
        var game = ByHand();
        var wastes = Put(game, Cards.Named("Adarkar Wastes"), 0);

        game.Take(game.LegalActions(P0).OfType<TapForMana>().First(x => x.Source == wastes && x.Color == color), P0);

        Assert.Equal(life, game.State.Player(P0).Life);
        Assert.Equal(1, Pool(game).Total);
    }

    [Fact]
    public void CityOfBrassDealsOneDamageWhenTapped()
    {
        var game = ByHand();
        var city = Put(game, Cards.Named("City of Brass"), 0);

        game.Take(game.LegalActions(P0).OfType<TapForMana>().First(x => x.Source == city && x.Color == Color.Red), P0);
        Settle(game);

        Assert.Equal(19, game.State.Player(P0).Life);
        Assert.Equal(1, Pool(game).Of(Color.Red));
    }

    [Fact]
    public void AncientTombAddsTwoColorlessAndDealsTwoDamage()
    {
        var game = ByHand();
        var tomb = Put(game, Cards.Named("Ancient Tomb"), 0);

        game.Take(game.LegalActions(P0).OfType<TapForMana>().First(x => x.Source == tomb), P0);

        Assert.Equal(18, game.State.Player(P0).Life);
        Assert.Equal(2, Pool(game).Colorless);
    }

    [Fact]
    public void FloodedStrandFetchesAPlainsOrIslandForOneLife()
    {
        var game = Started();
        var strand = Put(game, Cards.Named("Flooded Strand"), 0);
        var island = Put(game, Cards.Named("Island"), 0, Zone.Library);

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().Single(x => x.Source == strand), P0);
        Settle(game);

        Assert.Equal(Zone.Graveyard, Where(game, strand));
        Assert.Equal(Zone.Battlefield, Where(game, island));
        Assert.Equal(19, game.State.Player(P0).Life);
    }

    [Fact]
    public void AzoriusChanceryReturnsALandAndAddsTwoMana()
    {
        var game = ByHand();
        var plains = Put(game, Cards.Named("Plains"), 0);
        var chancery = Put(game, Cards.Named("Azorius Chancery"), 0, Zone.Hand);

        game.MoveToZone(chancery, Zone.Battlefield, P0);
        Settle(game);

        Assert.True(game.State.Object(chancery).Tapped);
        Assert.Equal(Zone.Hand, Where(game, plains));
        game.Emit(new Untapped(chancery));
        game.Take(game.LegalActions(P0).OfType<TapForMana>().First(x => x.Source == chancery), P0);
        Assert.Equal(2, Pool(game).Total);
    }

    [Fact]
    public void GemstoneMineSpendsItsLastCounterAndIsSacrificed()
    {
        var game = ByHand();
        var mine = Put(game, Cards.Named("Gemstone Mine"), 0, Zone.Hand);
        game.MoveToZone(mine, Zone.Battlefield, P0);
        Assert.Equal(3, game.State.Object(mine).CountersOf("mining"));
        game.Emit(new CountersChanged(mine, "mining", -2));

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().Single(x => x.Source == mine), P0);
        Settle(game);

        Assert.Equal(Zone.Graveyard, Where(game, mine));
        Assert.Equal(1, Pool(game).Total);
    }

    [Fact]
    public void TreetopVillageBecomesATrampleApeUntilEndOfTurn()
    {
        var game = Started();
        var village = Put(game, Cards.Named("Treetop Village"), 0);
        Flush(game);

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().Single(x => x.Source == village), P0);
        Settle(game);

        var traits = Characteristics.Of(game.State, game.State.Object(village));
        Assert.True(traits.IsCreature);
        Assert.Equal((3, 3), (traits.Power, traits.Toughness));
        Assert.True(traits.HasKeyword("Trample"));
        Assert.Contains("Ape", traits.Subtypes);
    }

    [Fact]
    public void GemstoneMinesManaPaysForASpellOnceMade()
    {
        // Its mana made by hand pays. (Since engine round 903 payment also spends it, last, so the spell is castable before.)
        var game = Started();
        var mine = Put(game, Cards.Named("Gemstone Mine"), 0, Zone.Hand);
        game.MoveToZone(mine, Zone.Battlefield, P0);
        var ring = Put(game, Cards.Named("Sol Ring"), 0, Zone.Hand);
        Assert.True(CanCast(game, ring));

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().Single(x => x.Source == mine), P0);
        Assert.Equal(1, Pool(game).Total);
        Assert.True(CanCast(game, ring));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == ring), P0);
        Settle(game);

        Assert.Equal(Zone.Battlefield, Where(game, ring));
        Assert.Equal(2, game.State.Object(mine).CountersOf("mining"));
    }

    [Fact]
    public void APainLandActivatedByHandIsAManaAbility()
    {
        // Found on the way: "add {w} or {u}. this land deals 1 damage to you" went on the stack when activated directly.
        var game = Started();
        var wastes = Put(game, Cards.Named("Adarkar Wastes"), 0);

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().Where(x => x.Source == wastes).MaxBy(x => x.Index), P0);

        Assert.Empty(game.State.Stack);
        Assert.Equal(1, Pool(game).Total);
        Assert.Equal(19, game.State.Player(P0).Life);
    }
}
