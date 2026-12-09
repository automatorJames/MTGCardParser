using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and thirty: mana spent below a spell's mana value, and chroma among the cards in your graveyard (override batch 125).
/// </summary>
public sealed class EngineRoundTwoHundredThirtyTests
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

    static void Lands(Game game, string name, int count)
    {
        for (var i = 0; i < count; i++)
            Put(game, Cards.Basic(name), 0);
    }

    [Theory]
    [InlineData(false, 20)]
    [InlineData(true, 17)]
    public void TokkaAndRahzarPunishASpellCastForLessThanItsManaValue(bool reduced, int life)
    {
        var game = Started();
        Put(game, Cards.Named("Tokka & Rahzar, Terrible Twos"), 0);
        if (reduced)
            Put(game, Cards.Named("Baral, Chief of Compliance"), 0);
        Lands(game, "Forest", 6);
        var see = Put(game, Cards.Named("See the Unwritten"), 0, Zone.Hand);
        Settle(game);

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == see), P0);
        Settle(game);

        Assert.Equal(life, game.State.Player(P0).Life);
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 1)]
    public void UnravelDrawsWhenTheCounteredSpellCostLessThanItsManaValue(bool reduced, int drawn)
    {
        var game = Started();
        if (reduced)
            Put(game, Cards.Named("Baral, Chief of Compliance"), 0);
        Lands(game, "Forest", 6);
        Lands(game, "Island", 3);
        var see = Put(game, Cards.Named("See the Unwritten"), 0, Zone.Hand);
        var unravel = Put(game, Cards.Named("Unravel"), 0, Zone.Hand);
        Settle(game);

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == see), P0);
        var hand = game.State.Player(P0).Hand.Count;
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == unravel), P0);
        Settle(game);

        Assert.Equal(Zone.Graveyard, game.State.Object(see).Zone);
        Assert.Equal(hand - 1 + drawn, game.State.Player(P0).Hand.Count);
    }

    [Fact]
    public void UmbraStalkerCountsBlackSymbolsInYourGraveyard()
    {
        var game = Started();
        var stalker = Put(game, Cards.Named("Umbra Stalker"), 0);
        Put(game, Cards.Vanilla("Dark", "{1}{B}{B}", 2, 2), 0, Zone.Graveyard);
        Put(game, Cards.Vanilla("Darker", "{B}", 1, 1), 0, Zone.Graveyard);
        Put(game, Cards.Vanilla("Theirs", "{B}{B}{B}", 3, 3), 1, Zone.Graveyard);
        Settle(game);

        var traits = Characteristics.Of(game.State, game.State.Object(stalker));
        Assert.Equal(3, traits.Power);
        Assert.Equal(3, traits.Toughness);
    }

    [Fact]
    public void AyeshaTanakaCountersAnEquipAbilityItsControllerCantPayFor()
    {
        // Found on the way (a simulated game threw): "unless its controller pays" read a targeted ability as an object.
        var game = Started();
        var ayesha = Put(game, Cards.Named("Ayesha Tanaka"), 0);
        var bear = Put(game, Bear(), 0);
        var sword = Put(game, Cards.Named("Bonesplitter"), 0);
        Lands(game, "Forest", 1);
        Settle(game);

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == sword), P0);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == ayesha), P0);
        Settle(game);

        Assert.Null(game.State.Object(sword).AttachedTo);
        Assert.True(game.State.Object(ayesha).Tapped);
        Assert.Equal(Zone.Battlefield, game.State.Object(bear).Zone);
    }
}
