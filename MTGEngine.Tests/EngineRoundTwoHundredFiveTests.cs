using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and five: override batch 101, lists the parse cut short (names, creature types, card types).
/// </summary>
public sealed class EngineRoundTwoHundredFiveTests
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

    /// <summary>The filter of the first selector in a card's abilities that offers a choice of qualifiers.</summary>
    static ObjectFilter ListedFilter(CardDefinition card) =>
        card.Abilities.SelectMany(x => MTGRulesIR.Lowering.NodeWalker.Nodes(x)).OfType<ObjectSelector>()
            .First(x => x.Filter?.With?.Any(w => w is QualifierChoice) == true).Filter;

    static bool Fits(Game game, ObjectFilter filter, ObjectId card) => Filters.Matches(game.State, filter with { Zone = null }, game.State.Object(card), P0, null);

    [Fact]
    public void ShieldOfKaldraMakesEachOfTheThreeIndestructibleButNotOtherEquipment()
    {
        var game = Started();
        var shield = Put(game, Cards.Named("Shield of Kaldra"), 0);
        var sword = Put(game, Cards.Named("Sword of Kaldra"), 0);
        var helm = Put(game, Cards.Named("Helm of Kaldra"), 0);
        var other = Put(game, Cards.Named("Bonesplitter"), 0);

        bool Indestructible(ObjectId id) => Characteristics.Of(game.State, game.State.Object(id)).HasKeyword("Indestructible");
        Assert.True(Indestructible(shield));
        Assert.True(Indestructible(sword));
        Assert.True(Indestructible(helm));
        Assert.False(Indestructible(other));
    }

    [Fact]
    public void TazriRevealsAnyOfItsFiveCreatureTypes()
    {
        var game = Started();
        var listed = ListedFilter(Cards.Named("Tazri, Beacon of Unity"));
        var filter = listed with { With = listed.With.OfType<QualifierChoice>().ToList<Predicate>() };
        var cleric = Put(game, Cards.Vanilla("Cleric", "{1}{W}", 2, 2) with { Subtypes = ["Human", "Cleric"] }, 0, Zone.Library);
        var bear = Put(game, Bear(), 0, Zone.Library);

        Assert.True(Fits(game, filter, cleric));
        Assert.False(Fits(game, filter, bear));
    }

    [Fact]
    public void RestorativeBurstReturnsLandsAsWellAsCreaturesAndPlaneswalkers()
    {
        var game = Started();
        var filter = ListedFilter(Cards.Named("Pestilent Cauldron // Restorative Burst").Back);
        var land = Put(game, Cards.Basic("Forest"), 0, Zone.Graveyard);
        var bear = Put(game, Bear(), 0, Zone.Graveyard);
        var sorcery = Put(game, Cards.Named("Divination"), 0, Zone.Graveyard);

        Assert.True(Fits(game, filter, land));
        Assert.True(Fits(game, filter, bear));
        Assert.False(Fits(game, filter, sorcery));
    }

    [Fact]
    public void BrightglassGearhulkFindsArtifactsAndCreaturesOfManaValueOneOrLess()
    {
        var game = Started();
        var thopter = Put(game, Cards.Named("Ornithopter"), 0, Zone.Library);
        var small = Put(game, Cards.Vanilla("Small", "{G}", 1, 1), 0, Zone.Library);
        var bear = Put(game, Bear(), 0, Zone.Library);
        Put(game, Cards.Named("Brightglass Gearhulk"), 0);
        Settle(game);

        Assert.Equal((Zone.Hand, Zone.Hand, Zone.Library), (game.State.Object(thopter).Zone, game.State.Object(small).Zone, game.State.Object(bear).Zone));
    }
}
