using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and eighty-one: casting a card by paying something else rather than its mana cost — {1}, or a discard.
/// </summary>
public sealed class EngineRoundOneHundredEightyOneTests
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
    public void JadziLetsYouCastTheRevealedCardForOneRatherThanItsManaCost()
    {
        var game = Started();
        Put(game, Cards.Named("Jadzi, Oracle of Arcavios // Journey to the Oracle"), 0);
        var giant = Put(game, Cards.Named("Hill Giant"), 0, Zone.Library);
        game.Emit(new LibraryShuffled(P0, [giant, .. game.State.Player(P0).Library.Where(x => x != giant)]));
        Flush(game);
        CastOnly(game, Cards.Named("Lightning Bolt"));
        Settle(game);
        Assert.Equal(Zone.Library, Where(game, giant));

        // One generic mana, and nothing else: Hill Giant's {3}{R} couldn't be paid, {1} can.
        game.Emit(new PoolEmptied(P0));
        game.Emit(new ManaAdded(P0, null, 1));
        game.Take(Assert.Single(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == giant), P0);
        Settle(game);

        Assert.Equal(Zone.Battlefield, Where(game, giant));
    }

    [Fact]
    public void TheInfamousCruelclawLetsYouCastTheCardItExilesByDiscardingACard()
    {
        var game = Started();
        var cruelclaw = Put(game, Cards.Named("The Infamous Cruelclaw"), 0);
        var giant = Put(game, Cards.Named("Hill Giant"), 0, Zone.Library);
        game.Emit(new LibraryShuffled(P0, [giant, .. game.State.Player(P0).Library.Where(x => x != giant)]));
        var discarded = Put(game, Cards.Named("Grizzly Bears"), 0, Zone.Hand);

        game.DealDamage(cruelclaw, TargetRef.Of(P1), 3, combat: true);
        Settle(game);
        Assert.Equal(Zone.Exile, Where(game, giant));

        game.Emit(new PoolEmptied(P0));
        game.Take(Assert.Single(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == giant), P0);
        Settle(game);

        Assert.Equal(Zone.Battlefield, Where(game, giant));
        Assert.Equal(Zone.Graveyard, Where(game, discarded));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void WandOfDenialMillsTheTopCardOnlyIfItsANonlandCard(bool nonland)
    {
        // Found on the way: "if it's a nonland card" (a kind left unnamed, only qualified) never held.
        var game = Started();
        var wand = Put(game, Cards.Named("Wand of Denial"), 0);
        var top = nonland ? Put(game, Cards.Named("Hill Giant"), 1, Zone.Library) : game.State.Player(P1).Library.First();
        game.Emit(new LibraryShuffled(P1, [top, .. game.State.Player(P1).Library.Where(x => x != top)]));
        var life = game.P0().Life;

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().Single(x => x.Source == wand), P0);
        Settle(game);

        Assert.Equal(nonland ? Zone.Graveyard : Zone.Library, Where(game, top));
        Assert.Equal(nonland ? life - 2 : life, game.P0().Life);
    }
}
