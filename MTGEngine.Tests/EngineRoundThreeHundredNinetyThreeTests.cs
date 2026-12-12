using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round three hundred and ninety-three (override batch 282): Reweave - the target's controller sacrifices it, then reveals until a
/// permanent card sharing a card type with it, puts that onto the battlefield, and shuffles.
/// </summary>
public sealed class EngineRoundThreeHundredNinetyThreeTests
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

    static Game CastAt(CardDefinition target, out ObjectId targetId, params CardDefinition[] library)
    {
        var game = Started();
        // (Library puts go on top: put the deepest first.)
        foreach (var card in library.Reverse())
            Put(game, card, 1, Zone.Library);
        targetId = Put(game, target, 1);
        var spell = Put(game, Cards.Named("Reweave"), 0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Blue, 6));
        Cast(game, spell);
        return game;
    }

    static List<GameObject> TheirBattlefield(Game game) => game.State.Battlefield.Where(x => x.Controller == P1).ToList();

    [Fact]
    public void ACreatureIsReplacedByTheNextCreatureCard()
    {
        var game = CastAt(Creature("Bear", "{1}{G}", 2, 2), out var bear, Cards.Named("Forest"), Cards.Named("Plains"), Creature("Ogre", "{2}{R}", 3, 3), Creature("Elf", "{G}", 1, 1));

        Assert.Equal(Zone.Graveyard, game.State.Object(bear).Zone);
        var now = Assert.Single(TheirBattlefield(game));
        Assert.Equal("Ogre", now.Card.Name);
        // (The 30 Plains of their deck, and the three cards that weren't put.)
        Assert.Equal(33, game.State.Player(P1).Library.Count);
    }

    [Fact]
    public void ALandIsReplacedByTheNextLandCard()
    {
        var game = CastAt(Cards.Named("Plains"), out var plains, Creature("Ogre", "{2}{R}", 3, 3), Cards.Named("Forest"));

        Assert.Equal(Zone.Graveyard, game.State.Object(plains).Zone);
        Assert.Equal("Forest", Assert.Single(TheirBattlefield(game)).Card.Name);
    }

    [Fact]
    public void WithNoMatchingCardNothingIsPut()
    {
        // (Their library is lands only.)
        var game = CastAt(Creature("Bear", "{1}{G}", 2, 2), out _, Cards.Named("Forest"));

        Assert.Empty(TheirBattlefield(game));
        Assert.Equal(31, game.State.Player(P1).Library.Count);
    }
}
