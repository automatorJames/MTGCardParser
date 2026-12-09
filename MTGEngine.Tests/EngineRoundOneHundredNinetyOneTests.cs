using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and ninety-one: override batch 92 — a size chosen as it enters or is turned face up, and a reveal or
/// enter tapped — and the reveal lands, which never entered tapped.
/// </summary>
public sealed class EngineRoundOneHundredNinetyOneTests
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
    static (int, int) Size(Game game, ObjectId id)
    {
        var traits = Characteristics.Of(game.State, game.State.Object(id));
        return (traits.Power, traits.Toughness);
    }

    [Fact]
    public void AquamorphEntityBecomesFiveOneOrOneFiveAsItEnters()
    {
        var game = Started();
        var entity = Put(game, Cards.Named("Aquamorph Entity"), 0, Zone.Hand);

        game.MoveToZone(entity, Zone.Battlefield, P0);

        Assert.Contains(Size(game, entity), new[] { (5, 1), (1, 5) });
    }

    [Fact]
    public void AquamorphEntityChoosesItsSizeAsItIsTurnedFaceUp()
    {
        var game = Started();
        Flush(game);
        var entity = Put(game, Cards.Named("Aquamorph Entity"), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == entity && x.Alternative != -1), P0);
        Settle(game);
        Assert.True(game.State.Object(entity).FaceDown);
        Assert.Equal((2, 2), Size(game, entity));

        Flush(game);
        game.Take(game.LegalActions(P0).OfType<TurnFaceUp>().First(x => x.Permanent == entity), P0);
        Settle(game);

        Assert.False(game.State.Object(entity).FaceDown);
        Assert.Contains(Size(game, entity), new[] { (5, 1), (1, 5) });
    }

    [Theory]
    [InlineData(true, true, false)]
    [InlineData(false, true, true)]
    [InlineData(true, false, true)]
    public void GiltLeafPalaceEntersUntappedOnlyIfAnElfIsRevealed(bool reveal, bool elfInHand, bool tapped)
    {
        // Found on the way: a reveal land never entered tapped, as "if you don't" was judged before the reveal was offered.
        var game = Started(new EagerAgent(reveal));
        if (elfInHand)
            Put(game, Cards.Named("Llanowar Elves"), 0, Zone.Hand);
        var palace = Put(game, Cards.Named("Gilt-Leaf Palace"), 0, Zone.Hand);

        game.MoveToZone(palace, Zone.Battlefield, P0);
        Settle(game);

        Assert.Equal(tapped, game.State.Object(palace).Tapped);
    }

    [Theory]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, true)]
    public void TempleOfTheDragonQueenEntersTappedUnlessADragonIsRevealedOrControlled(bool dragonInHand, bool dragonInPlay, bool tapped)
    {
        var game = Started();
        if (dragonInHand)
            Put(game, Cards.Named("Shivan Dragon"), 0, Zone.Hand);
        if (dragonInPlay)
            Put(game, Cards.Named("Shivan Dragon"), 0);
        var temple = Put(game, Cards.Named("Temple of the Dragon Queen"), 0, Zone.Hand);

        game.MoveToZone(temple, Zone.Battlefield, P0);

        Assert.Equal(tapped, game.State.Object(temple).Tapped);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void ShineshadowSnarlEntersUntappedOnlyIfAPlainsOrSwampIsRevealed(bool plainsInHand, bool tapped)
    {
        var game = Started();
        if (plainsInHand)
            Put(game, Cards.Named("Plains"), 0, Zone.Hand);
        var snarl = Put(game, Cards.Named("Shineshadow Snarl"), 0, Zone.Hand);

        game.MoveToZone(snarl, Zone.Battlefield, P0);

        Assert.Equal(tapped, game.State.Object(snarl).Tapped);
    }
}
