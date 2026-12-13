using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round five hundred and ninety (override batch 478): three back faces - Wildsong Howler's look at the top six, Marchesa,
/// Resolute Monarch's upkeep draw, and Brigid, Doun's Mind's x mana.
/// </summary>
public sealed class EngineRoundFiveHundredNinetyTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class EagerAgent(Func<YesNo, bool> yesNo = null, Func<ChooseNumber, int> pickNumber = null) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Min > 0 ? targets.Min : targets.Max)),
                YesNo q when yesNo is not null => new DecisionResponse(Yes: yesNo(q)),
                YesNo => new DecisionResponse(Yes: true),
                ChooseNumber asked when pickNumber is not null => new DecisionResponse(Number: pickNumber(asked)),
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

    static CardDefinition Creature(string name, string cost, int power, int toughness, params string[] subtypes)
    {
        var mana = ManaCost.Parse(cost);
        return new(name, mana, [], ["Creature"], [.. subtypes], power, toughness, null, [], [], [.. mana.Colored.Keys]);
    }

    static Game Started(IDecisionMaker first = null, IDecisionMaker second = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), first ?? new EagerAgent(), second ?? new EagerAgent(_ => false), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }
    }

    static void Cast(Game game, ObjectId card)
    {
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(c => c.Card == card), P0);
        Settle(game);
    }

    static (int Power, int Toughness) Stats(Game game, ObjectId id)
    {
        var traits = Characteristics.Of(game.State, game.State.Object(id));
        return (traits.Power, traits.Toughness);
    }

    static List<GameObject> Tokens(Game game, PlayerId player, string subtype) =>
        game.State.Battlefield.Where(x => x.Controller == player && x.IsToken && x.Card.Subtypes.Contains(subtype)).ToList();

    sealed class Agent : IDecisionMaker
    {
        public ImmutableList<ObjectId> Attack = [];

        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            YesNo => new DecisionResponse(Yes: true),
            ChooseAttackers attackers => DecisionResponse.Of(attackers.Candidates.Where(Attack.Contains)),
            ChooseBlockers => new DecisionResponse(Blocks: []),
            ChooseAction => DecisionResponse.Pass,
            _ => new EagerAgent().Decide(state, decision),
        };
    }

    [Fact]
    public void TheHowlerFindsACreature()
    {
        var game = Started(new Agent(), new PassiveAgent());
        var piper = Put(game, Cards.Named("Howlpack Piper // Wildsong Howler"), 0);
        var bear = Put(game, Creature("Bear", "{1}{G}", 2, 2, "Bear"), 0, Zone.Library);
        Settle(game);
        Assert.Contains(bear, game.State.Player(P0).Library.Take(6));
        var library = game.State.Player(P0).Library.Count;
        game.Transform(piper, toBack: true);
        Settle(game);

        Assert.Equal(Zone.Hand, game.State.Object(bear).Zone);
        Assert.Equal(library - 1, game.State.Player(P0).Library.Count);
    }

    static Game Marchesa(bool hit)
    {
        var you = new Agent();
        var them = new Agent();
        var game = Started(you, them);
        var invasion = Put(game, Cards.Named("Invasion of Fiora // Marchesa, Resolute Monarch"), 0);
        Settle(game);
        game.Transform(invasion, toBack: true);
        Settle(game);
        // (After the invasion's own entering, which can destroy it.)
        var ogre = Put(game, Creature("Ogre", "{2}{R}", 3, 3, "Ogre"), 1);
        Settle(game);
        game.PlayTurn(P0);
        if (hit)
            them.Attack = [ogre];
        game.PlayTurn(P1);
        game.PlayTurn(P0);
        return game;
    }

    [Fact]
    public void UntouchedMarchesaDraws()
    {
        var game = Marchesa(hit: false);

        // A card and a life each upkeep: both of its upkeeps.
        Assert.Equal(18, game.State.Player(P0).Life);
    }

    [Fact]
    public void HitMarchesaDoesnt()
    {
        var game = Marchesa(hit: true);

        // The first upkeep's life, the ogre's 3, and no second.
        Assert.Equal(16, game.State.Player(P0).Life);
    }

    [Fact]
    public void BrigidAddsOneForEachOther()
    {
        var game = Started(new Agent(), new PassiveAgent());
        var brigid = Put(game, Cards.Named("Brigid, Clachan's Heart // Brigid, Doun's Mind"), 0);
        Put(game, Creature("Bear", "{1}{G}", 2, 2, "Bear"), 0);
        Put(game, Creature("Elk", "{3}{G}", 3, 3, "Elk"), 0);
        Put(game, Creature("Ogre", "{2}{R}", 3, 3, "Ogre"), 1);
        Settle(game);
        game.Transform(brigid, toBack: true);
        Settle(game);
        game.Emit(new TurnBegan(game.State.Turn + 1, P0));
        game.Emit(new TurnBeganWith([.. game.State.Battlefield.Select(x => new PermanentAtTurnStart(x.Id, x.Controller, x.Tapped, x.ZoneChangeCount))]));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == brigid), P0);
        Settle(game);

        // The bear, the elk and the front face's kithkin token, not Brigid nor the opponent's ogre.
        Assert.Equal(3, game.State.Player(P0).Pool.Total);
    }
}
