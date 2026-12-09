using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and ninety-eight: cards exiled face down, known only to whoever exiled them.
/// </summary>
public sealed class EngineRoundOneHundredNinetyEightTests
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

    static (Game Game, ObjectId Found) Broodlord()
    {
        var game = Started();
        foreach (var id in game.State.Player(P0).Library.Concat(game.State.Player(P0).Hand).ToList())
            game.MoveToZone(id, Zone.Graveyard);
        Put(game, Bear("Found"), 0, Zone.Library);
        for (var i = 0; i < 6; i++)
            Put(game, Bear("Other"), 0, i < 3 ? Zone.Library : Zone.Hand);
        var broodlord = Put(game, Cards.Named("Hoarding Broodlord"), 0, Zone.Hand);
        game.MoveToZone(broodlord, Zone.Battlefield, P0);
        Settle(game);
        return (game, game.State.Player(P0).Exile.Single());
    }

    [Fact]
    public void ACardExiledFaceDownIsKnownOnlyToWhoeverExiledIt()
    {
        var (game, found) = Broodlord();
        Flush(game);

        var card = game.State.Object(found);
        Assert.Equal(Zone.Exile, card.Zone);
        Assert.True(card.FaceDown);
        Assert.True(card.IsKnownTo(P0));
        Assert.False(card.IsKnownTo(P1));
        // Still playable under the permission it was exiled with, and face up once cast.
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == found), P0);
        Settle(game);
        Assert.Equal(Zone.Battlefield, Where(game, found));
        Assert.False(game.State.Object(found).FaceDown);
    }

    [Fact]
    public void LookaheadDealsAnUnknownFaceDownExiledCardWithItsOwnersHiddenCards()
    {
        var (game, found) = Broodlord();

        var seenByOpponent = Enumerable.Range(0, 40).Select(seed => HiddenInformation.Redeal(game.State, P1, new Random(seed)).Object(found).Card.Name).ToHashSet();
        var seenByOwner = Enumerable.Range(0, 40).Select(seed => HiddenInformation.Redeal(game.State, P0, new Random(seed)).Object(found).Card.Name).ToHashSet();

        Assert.True(seenByOpponent.Count > 1);
        Assert.Single(seenByOwner);
        Assert.Contains(game.State.Object(found).Card.Name, seenByOwner);
    }
}
