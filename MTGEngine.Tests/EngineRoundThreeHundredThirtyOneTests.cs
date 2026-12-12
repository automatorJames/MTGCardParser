using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round three hundred and thirty-one (override batch 220): Etrata, the Silencer - a loss for three hit cards in exile and
/// Etrata shuffled away - and Cache Grab's food for a squirrel controlled or returned this way.
/// </summary>
public sealed class EngineRoundThreeHundredThirtyOneTests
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

    static bool CanCast(Game game, ObjectId card) => game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card);

    static CardDefinition Bear(string name = "Bear") => Cards.Vanilla(name, "{1}{G}", 2, 2);

    static Zone Where(Game game, ObjectId id) => game.State.Object(id).Zone;

    static int Life(Game game, PlayerId player) => game.State.Player(player).Life;

    /// <summary>
    /// Plays a turn as scripted: uses one card or permanent's ability once, aims at the objects named first, attacks with
    /// the creatures named, blocks as told, and answers "you may" as told.
    /// </summary>
    sealed class Script : IDecisionMaker
    {
        bool _used;

        public ObjectId? Use { get; set; }

        public bool Yes { get; set; } = true;

        public List<ObjectId> Aim { get; } = [];

        public List<ObjectId> Attack { get; } = [];

        public List<(ObjectId Blocker, ObjectId Attacker)> Blocks { get; } = [];

        public ImmutableList<(ObjectId Blocker, ObjectId Attacker)> Legal { get; private set; }

        public int? LibraryAtAttack { get; private set; }

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            switch (decision)
            {
                case ChooseAction act when !_used && Use is { } use
                    && act.Options.FindIndex(x => x is ActivateAbility a && a.Source == use || x is CastSpell c && c.Card == use) is var i and >= 0:
                    _used = true;
                    return DecisionResponse.Choose(i);
                case ChooseAction:
                    return DecisionResponse.Pass;
                case ChooseTargets targets:
                    return DecisionResponse.Of(targets.Candidates
                        .OrderBy(x => x.IsObject && Aim.Contains(x.Object.Value) ? Aim.IndexOf(x.Object.Value) - 100
                            : x.IsAbility ? 0 : x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                        .Take(Aim.Count > 0 ? Math.Max(targets.Min, Math.Min(targets.Max, targets.Candidates.Count(x => x.IsObject && Aim.Contains(x.Object.Value)))) : targets.Max));
                case YesNo:
                    return new DecisionResponse(Yes: Yes);
                case ChooseNumber asked:
                    return new DecisionResponse(Number: asked.Max);
                case ChooseOne:
                    return new DecisionResponse(0);
                case ChooseAttackers attackers:
                    LibraryAtAttack = state.Player(attackers.Player).Library.Count;
                    return DecisionResponse.Of(attackers.Candidates.Where(Attack.Contains));
                case ChooseBlockers blockers:
                    Legal = blockers.LegalBlocks;
                    return new DecisionResponse(Blocks: Blocks.Where(blockers.LegalBlocks.Contains).ToImmutableList());
                default:
                    return new DecisionResponse();
            }
        }
    }

    static (Game Game, Script Us, Script Them) Scripted()
    {
        var us = new Script();
        var them = new Script { Yes = false };
        var game = Started(us, them);
        foreach (var land in new[] { "Forest", "Forest", "Swamp", "Swamp", "Plains", "Mountain" })
            Put(game, Cards.Basic(land), 0);
        return (game, us, them);
    }

    static ObjectId HitCard(Game game)
    {
        var card = Put(game, Bear("Victim"), 1, Zone.Exile);
        game.Emit(new CountersChanged(card, "hit", 1));
        return card;
    }

    static (Game Game, ObjectId Etrata, ObjectId Exiled) Silenced(int alreadyHit)
    {
        var (game, us, _) = Scripted();
        var etrata = Put(game, Cards.Named("Etrata, the Silencer"), 0);
        var victim = Put(game, Bear("Victim"), 1);
        for (var i = 0; i < alreadyHit; i++)
            HitCard(game);
        us.Aim.Add(victim);
        us.Attack.Add(etrata);
        game.PlayTurn(P0);
        return (game, etrata, victim);
    }

    [Fact]
    public void EtrataExilesWithAHitCounterAndShufflesAway()
    {
        var (game, etrata, victim) = Silenced(0);

        Assert.Equal(Zone.Exile, Where(game, victim));
        Assert.Equal(1, game.State.Object(victim).CountersOf("hit"));
        Assert.Equal(Zone.Library, Where(game, etrata));
        Assert.False(game.State.Player(P1).Lost);
    }

    [Fact]
    public void TheThirdHitCardLosesTheGame()
    {
        var (game, _, _) = Silenced(2);

        Assert.True(game.State.Player(P1).Lost);
    }

    // Cache Grab: "mill four cards. you may put a permanent card from among the cards milled this way into your hand. if you
    // control a squirrel or returned a squirrel card to your hand this way, create a food token."
    static (Game Game, ObjectId Squirrel) Grabbed(bool controlSquirrel, bool millSquirrel, bool take)
    {
        var (game, us, _) = Scripted();
        us.Yes = take;
        for (var i = 0; i < 3; i++)
            Put(game, Bear("Filler"), 0, Zone.Library);
        var squirrel = Put(game, millSquirrel ? Cards.Vanilla("Nut Hoarder", "{G}", 1, 1) with { Subtypes = ["Squirrel"] } : Bear("Filler"), 0, Zone.Library);
        if (controlSquirrel)
            Put(game, Cards.Vanilla("Scout", "{G}", 1, 1) with { Subtypes = ["Squirrel"] }, 0);
        var grab = Put(game, Cards.Named("Cache Grab"), 0, Zone.Hand);
        us.Use = grab;
        us.Aim.Add(squirrel);
        game.Emit(new ManaAdded(P0, Color.Green, 2));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(c => c.Card == grab), P0);
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }
        return (game, squirrel);
    }

    static int Foods(Game game) => game.State.Battlefield.Count(x => x.Controller == P0 && x.Card.Subtypes.Contains("Food"));

    [Fact]
    public void ReturningASquirrelCardMakesFood()
    {
        var (game, squirrel) = Grabbed(controlSquirrel: false, millSquirrel: true, take: true);

        Assert.Equal(Zone.Hand, Where(game, squirrel));
        Assert.Equal(1, Foods(game));
    }

    [Fact]
    public void ASquirrelOnlyMilledMakesNoFood()
    {
        var (game, squirrel) = Grabbed(controlSquirrel: false, millSquirrel: true, take: false);

        Assert.Equal(Zone.Graveyard, Where(game, squirrel));
        Assert.Equal(0, Foods(game));
    }

    [Fact]
    public void ControllingASquirrelMakesFood()
    {
        var (game, _) = Grabbed(controlSquirrel: true, millSquirrel: false, take: false);

        Assert.Equal(1, Foods(game));
    }
}
