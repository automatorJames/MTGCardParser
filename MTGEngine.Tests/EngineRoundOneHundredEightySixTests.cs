using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round one hundred and eighty-six: override batch 89 — noncombat damage, counted and watched for — and "noncombat"
/// kept in four cards already counted executable.
/// </summary>
public sealed class EngineRoundOneHundredEightySixTests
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

    [Theory]
    [InlineData(2, false)]
    [InlineData(3, true)]
    public void ChandrasIncineratorCostsLessByTheNoncombatDamageDealtToOpponentsThisTurn(int red, bool castable)
    {
        // {5}{R}, less 3 for the noncombat damage; the 2 combat damage doesn't count.
        var game = Started();
        game.DealDamage(null, TargetRef.Of(P1), 3, combat: false);
        game.DealDamage(null, TargetRef.Of(P1), 2, combat: true);
        var incinerator = Put(game, Cards.Named("Chandra's Incinerator"), 0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Red, red));

        Assert.Equal(castable, CanCast(game, incinerator));
    }

    [Theory]
    [InlineData(false, Zone.Graveyard)]
    [InlineData(true, Zone.Battlefield)]
    public void ChandrasIncineratorAnswersOnlyNoncombatDamageToAnOpponent(bool combat, Zone giantEndsIn)
    {
        var game = Started();
        Put(game, Cards.Named("Chandra's Incinerator"), 0);
        var bear = Put(game, Cards.Named("Grizzly Bears"), 0);
        var giant = Put(game, Cards.Named("Hill Giant"), 1);

        game.DealDamage(bear, TargetRef.Of(P1), 3, combat);
        Settle(game);

        Assert.Equal(giantEndsIn, Where(game, giant));
    }

    [Theory]
    [InlineData(false, 2)]
    [InlineData(true, 0)]
    public void NivMizzetVisionaryDrawsOnlyForNoncombatDamageToAnOpponent(bool combat, int drawn)
    {
        // Found on the way: "deals noncombat damage to an opponent" triggered on combat damage too.
        var game = Started();
        Put(game, Cards.Named("Niv-Mizzet, Visionary"), 0);
        var bear = Put(game, Cards.Named("Grizzly Bears"), 0);
        var before = Hand(game, P0);

        game.DealDamage(bear, TargetRef.Of(P1), 2, combat);
        Settle(game);

        Assert.Equal(before + drawn, Hand(game, P0));
    }

    [Theory]
    [InlineData(false, 23)]
    [InlineData(true, 21)]
    public void GrislySigilHitsHarderOnlyIfTheCreatureWasDealtNoncombatDamage(bool combat, int life)
    {
        // Found on the way: any damage this turn counted.
        var game = Started();
        var giant = Put(game, Cards.Named("Hill Giant"), 1);
        game.DealDamage(null, TargetRef.Of(giant), 1, combat);
        Flush(game);

        CastOnly(game, Cards.Named("Grisly Sigil"));
        Settle(game);

        Assert.Equal(life, game.State.Player(P0).Life);
    }
}
