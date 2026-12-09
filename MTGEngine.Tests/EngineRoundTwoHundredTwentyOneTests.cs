using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and twenty-one: casting this card from the graveyard with an additional cost (override batch 116).
/// </summary>
public sealed class EngineRoundTwoHundredTwentyOneTests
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

    static void Lands(Game game, params string[] names)
    {
        foreach (var name in names)
            Put(game, Cards.Basic(name), 0);
    }

    [Fact]
    public void RonaIsCastFromTheGraveyardByDiscardingTwoCards()
    {
        var game = Started();
        Lands(game, "Island", "Island", "Swamp", "Swamp");
        var rona = Put(game, Cards.Named("Rona, Sheoldred's Faithful"), 0, Zone.Graveyard);
        var first = Put(game, Bear("First"), 0, Zone.Hand);
        var second = Put(game, Bear("Second"), 0, Zone.Hand);

        Assert.True(CanCast(game, rona));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == rona), P0);
        Settle(game);

        Assert.Equal(Zone.Battlefield, Where(game, rona));
        Assert.Equal(Zone.Graveyard, Where(game, first));
        Assert.Equal(Zone.Graveyard, Where(game, second));
    }

    [Fact]
    public void RonaNeedsTwoCardsToDiscard()
    {
        var game = Started();
        Lands(game, "Island", "Island", "Swamp", "Swamp");
        var rona = Put(game, Cards.Named("Rona, Sheoldred's Faithful"), 0, Zone.Graveyard);
        Put(game, Bear("Only"), 0, Zone.Hand);

        Assert.False(CanCast(game, rona));
    }

    [Fact]
    public void WickerfolkCostsTwoLifeAndASacrifice()
    {
        var game = Started();
        Lands(game, "Swamp", "Swamp", "Swamp", "Swamp");
        var wickerfolk = Put(game, Cards.Named("Wickerfolk Indomitable"), 0, Zone.Graveyard);
        Assert.False(CanCast(game, wickerfolk));

        var fodder = Put(game, Bear("Fodder"), 0);
        Assert.True(CanCast(game, wickerfolk));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == wickerfolk), P0);
        Settle(game);

        Assert.Equal(Zone.Battlefield, Where(game, wickerfolk));
        Assert.Equal(Zone.Graveyard, Where(game, fodder));
        Assert.Equal(18, game.State.Player(P0).Life);
    }

    [Fact]
    public void DemilichExilesFourInstantsAndSorceriesFromTheGraveyard()
    {
        var game = Started();
        Lands(game, "Island", "Island", "Island", "Island");
        var demilich = Put(game, Cards.Named("Demilich"), 0, Zone.Graveyard);
        var spells = new[] { "Lightning Bolt", "Shock", "Divination" }.Select(x => Put(game, Cards.Named(x), 0, Zone.Graveyard)).ToList();
        Assert.False(CanCast(game, demilich));

        spells.Add(Put(game, Cards.Named("Giant Growth"), 0, Zone.Graveyard));
        Assert.True(CanCast(game, demilich));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == demilich), P0);
        Settle(game);

        Assert.Equal(Zone.Battlefield, Where(game, demilich));
        Assert.All(spells, x => Assert.Equal(Zone.Exile, Where(game, x)));
    }
}
