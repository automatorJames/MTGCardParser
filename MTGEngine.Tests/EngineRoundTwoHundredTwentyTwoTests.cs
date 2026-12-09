using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and twenty-two: a copy of a spell for each other target it could have (override batch 117).
/// </summary>
public sealed class EngineRoundTwoHundredTwentyTwoTests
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

    /// <summary>Aims each spell at the next of the given targets it can have; otherwise as the eager agent.</summary>
    sealed class AimingAgent : IDecisionMaker
    {
        readonly Queue<TargetRef> _aims = new();
        readonly EagerAgent _rest = new();

        public void Aim(params ObjectId[] targets)
        {
            foreach (var target in targets)
                _aims.Enqueue(TargetRef.Of(target));
        }

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is ChooseTargets targets && _aims.Count > 0 && targets.Candidates.Contains(_aims.Peek()))
                return DecisionResponse.Of([_aims.Dequeue()]);
            return _rest.Decide(state, decision);
        }
    }

    static void Lands(Game game, string name, int count)
    {
        for (var i = 0; i < count; i++)
            Put(game, Cards.Basic(name), 0);
    }

    static ObjectId Cast(Game game, ObjectId spell)
    {
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        return spell;
    }

    static int Power(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id)).Power;

    [Fact]
    public void ZadaCopiesASpellForEachOtherCreatureYouControl()
    {
        var agent = new AimingAgent();
        var game = Started(agent);
        var zada = Put(game, Cards.Named("Zada, Hedron Grinder"), 0);
        var first = Put(game, Bear("First"), 0);
        var second = Put(game, Bear("Second"), 0);
        var theirs = Put(game, Bear("Theirs"), 1);
        Lands(game, "Forest", 1);
        agent.Aim(zada);
        var growth = Put(game, Cards.Named("Giant Growth"), 0, Zone.Hand);

        Cast(game, growth);
        Settle(game);

        Assert.Equal(6, Power(game, zada));
        Assert.Equal(5, Power(game, first));
        Assert.Equal(5, Power(game, second));
        Assert.Equal(2, Power(game, theirs));
    }

    [Fact]
    public void ZadaDoesNothingForASpellAimedElsewhere()
    {
        var agent = new AimingAgent();
        var game = Started(agent);
        var zada = Put(game, Cards.Named("Zada, Hedron Grinder"), 0);
        var bear = Put(game, Bear(), 0);
        Lands(game, "Forest", 1);
        agent.Aim(bear);
        var growth = Put(game, Cards.Named("Giant Growth"), 0, Zone.Hand);

        Cast(game, growth);
        Settle(game);

        Assert.Equal(5, Power(game, bear));
        Assert.DoesNotContain(game.Log, x => x is SpellCopied);
    }

    [Fact]
    public void RadiateCopiesASpellForEveryOtherTargetItCouldHave()
    {
        var agent = new AimingAgent();
        var game = Started(agent);
        var first = Put(game, Bear("First"), 1);
        var second = Put(game, Bear("Second"), 1);
        var mine = Put(game, Bear("Mine"), 0);
        Lands(game, "Mountain", 6);
        var shock = Put(game, Cards.Named("Shock"), 0, Zone.Hand);
        var radiate = Put(game, Cards.Named("Radiate"), 0, Zone.Hand);
        agent.Aim(first, shock);

        Cast(game, shock);
        Cast(game, radiate);
        Settle(game);

        Assert.Equal(Zone.Graveyard, Where(game, first));
        Assert.Equal(Zone.Graveyard, Where(game, second));
        Assert.Equal(Zone.Graveyard, Where(game, mine));
        Assert.Equal(18, game.State.Player(P0).Life);
        Assert.Equal(18, game.State.Player(new PlayerId(1)).Life);
    }
}
