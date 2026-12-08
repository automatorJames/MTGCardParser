using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and seventy: damage to an enchanted creature dealt to its controller, and a permanent
/// destroyed by a spell or ability an opponent controls — as it happens, and as something that happened this turn.
/// </summary>
public sealed class EngineRoundOneHundredSeventyTests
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

    /// <summary>The second player casts Disenchant at the first player's enchantment.</summary>
    static void TheyDisenchant(Game game)
    {
        Flush(game, 1);
        var disenchant = Put(game, Cards.Named("Disenchant"), 1, Zone.Hand);
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == disenchant), P1);
        Settle(game);
    }

    [Fact]
    public void TreacherousLinkDealsTheEnchantedCreaturesDamageToItsController()
    {
        var game = Started();
        var bear = Put(game, Cards.Named("Grizzly Bears"), 1);
        var link = Put(game, Cards.Named("Treacherous Link"), 0, Zone.Hand);
        game.MoveToZone(link, Zone.Battlefield, P0, attachTo: bear);
        var giant = Put(game, Cards.Named("Hill Giant"), 0);

        game.DealDamage(giant, TargetRef.Of(bear), 3, combat: false);
        Settle(game);

        Assert.Equal(17, game.State.Player(P1).Life);
        Assert.Equal(Zone.Battlefield, Where(game, bear));
    }

    [Fact]
    public void KarmicJusticeDestroysAPermanentOfTheOpponentWhoDestroyedYours()
    {
        var game = Started();
        var justice = Put(game, Cards.Named("Karmic Justice"), 0);
        var bear = Put(game, Cards.Named("Grizzly Bears"), 1);

        TheyDisenchant(game);

        Assert.Equal(Zone.Graveyard, Where(game, justice));
        Assert.Equal(Zone.Graveyard, Where(game, bear));
    }

    [Fact]
    public void KarmicJusticeIgnoresYourOwnDestruction()
    {
        var game = Started();
        Put(game, Cards.Named("Glorious Anthem"), 0);
        Put(game, Cards.Named("Karmic Justice"), 0);
        var bear = Put(game, Cards.Named("Grizzly Bears"), 1);
        Flush(game);

        var disenchant = Put(game, Cards.Named("Disenchant"), 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == disenchant), P0);
        Settle(game);

        Assert.Equal(Zone.Battlefield, Where(game, bear));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CobraTrapCostsGreenAfterAnOpponentDestroyedYourNoncreaturePermanent(bool destroyed)
    {
        var game = Started();
        Put(game, Cards.Named("Glorious Anthem"), 0);
        if (destroyed)
            TheyDisenchant(game);
        game.Emit(new PoolEmptied(P0));
        game.Emit(new ManaAdded(P0, Color.Green, 1));

        var trap = Put(game, Cards.Named("Cobra Trap"), 0, Zone.Hand);

        Assert.Equal(destroyed, CanCast(game, trap));
    }
}
