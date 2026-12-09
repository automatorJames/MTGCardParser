using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and four: override batch 100, card type lists the parse cut short.
/// </summary>
public sealed class EngineRoundTwoHundredFourTests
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

    [Fact]
    public void TemptingWurmLetsAnOpponentPutAnEnchantmentFromTheirHandOntoTheBattlefield()
    {
        var game = Started(second: new EagerAgent(true));
        var oath = Put(game, Cards.Named("Oath of Nissa"), 1, Zone.Hand);
        var bear = Put(game, Bear(), 1, Zone.Hand);
        var wurm = Put(game, Cards.Named("Tempting Wurm"), 0, Zone.Hand);

        game.MoveToZone(wurm, Zone.Battlefield, P0);
        Settle(game);

        Assert.Equal(Zone.Battlefield, Where(game, oath));
        Assert.Equal(Zone.Battlefield, Where(game, bear));
    }

    [Fact]
    public void TheTaleOfTamiyoTakesSorceriesAndTamiyoPlaneswalkersButNotOtherPlaneswalkers()
    {
        var game = Started();
        var tale = Cards.Named("The Tale of Tamiyo");
        var exile = (Exile)((Sequence)tale.Abilities.OfType<ChapterAbility>().Single(x => x.Chapters.Contains(4)).Effect).Steps[0];
        var filter = ((ObjectSelector)exile.Objects).Filter;
        var sorcery = Put(game, Cards.Named("Divination"), 0, Zone.Graveyard);
        var tamiyo = Put(game, Cards.Named("Tamiyo, the Moon Sage"), 0, Zone.Graveyard);
        var jace = Put(game, Cards.Named("Jace Beleren"), 0, Zone.Graveyard);

        Assert.True(Filters.Matches(game.State, filter, game.State.Object(sorcery), P0, null));
        Assert.True(Filters.Matches(game.State, filter, game.State.Object(tamiyo), P0, null));
        Assert.False(Filters.Matches(game.State, filter, game.State.Object(jace), P0, null));
    }
}
