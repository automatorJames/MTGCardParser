using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred: override batch 97, a prevention that does more and a class that lets you play what it exiled.
/// </summary>
public sealed class EngineRoundTwoHundredTests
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
    public void SekkiTradesDamageForCountersAndSpirits()
    {
        var game = Started();
        var sekki = Put(game, Cards.Named("Sekki, Seasons' Guide"), 1);
        game.Emit(new CountersChanged(sekki, "+1/+1", 5 - game.State.Object(sekki).CountersOf("+1/+1")));
        Flush(game);

        CastOnly(game, Cards.Named("Shock"));
        Settle(game);

        Assert.Equal(Zone.Battlefield, Where(game, sekki));
        Assert.Equal(0, game.State.Object(sekki).Damage);
        Assert.Equal(3, game.State.Object(sekki).CountersOf("+1/+1"));
        Assert.Equal(2, game.State.Battlefield.Count(x => x.Controller == P1 && x.Card.IsToken && x.Card.Subtypes.Contains("Spirit")));
    }

    [Fact]
    public void RogueClassAtLevelThreeLetsYouCastWhatItExiledFaceDownWithAnyColorOfMana()
    {
        var game = Started(new EagerAgent(false));
        var rogue = Put(game, Cards.Named("Rogue Class"), 0);
        for (var level = 2; level <= 3; level++)
        {
            Flush(game);
            game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == rogue), P0);
            Settle(game);
        }
        var bear = Put(game, Bear(), 1, Zone.Exile);
        game.Emit(new ExiledWith(new ExileLink(rogue, game.State.Object(rogue).ZoneChangeCount, bear, game.State.Object(bear).ZoneChangeCount)));
        game.Emit(new TurnedFace(bear, true, P0));
        foreach (var color in Enum.GetValues<Color>())
            game.Emit(new ManaAdded(P0, color, -game.State.Player(P0).Pool.Of(color)));
        game.Emit(new ManaAdded(P0, Color.Black, 2));

        Assert.Contains(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == bear);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == bear), P0);
        Settle(game);

        Assert.Equal(Zone.Battlefield, Where(game, bear));
        Assert.Equal(P0, game.State.Object(bear).Controller);
    }
}
