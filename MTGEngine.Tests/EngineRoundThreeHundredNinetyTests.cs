using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round three hundred and ninety (override batch 279): Auratouched Mage - search for an aura that could enchant it, attached to it
/// if it's still on the battlefield, else revealed and put into hand; then shuffle.
/// </summary>
public sealed class EngineRoundThreeHundredNinetyTests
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

    [Fact]
    public void TheAuraFoundIsAttachedToIt()
    {
        var game = Started();
        Put(game, Cards.Named("Fertile Ground"), 0, Zone.Library);
        var aura = Put(game, Cards.Named("Snowblind"), 0, Zone.Library);
        var mage = Put(game, Cards.Named("Auratouched Mage"), 0);
        Settle(game);

        Assert.Equal(Zone.Battlefield, game.State.Object(aura).Zone);
        Assert.Equal(mage, game.State.Object(aura).AttachedTo);
        Assert.Equal(P0, game.State.Object(aura).Controller);
    }

    [Fact]
    public void AnAuraThatCouldNotEnchantItIsNotFound()
    {
        var game = Started();
        var land = Put(game, Cards.Named("Fertile Ground"), 0, Zone.Library);
        Put(game, Cards.Named("Auratouched Mage"), 0);
        Settle(game);

        Assert.Equal(Zone.Library, game.State.Object(land).Zone);
    }

    [Fact]
    public void GoneBeforeItResolvesTheAuraGoesToHand()
    {
        var game = Started();
        var aura = Put(game, Cards.Named("Snowblind"), 0, Zone.Library);
        var mage = Put(game, Cards.Named("Auratouched Mage"), 0);
        game.CheckStateAndTriggers();
        game.Emit(new ZoneMoved(mage, Zone.Battlefield, Zone.Graveyard, P0));
        Settle(game);

        Assert.Equal(Zone.Hand, game.State.Object(aura).Zone);
        Assert.Contains(game.Log, e => e is Revealed { Objects: var shown } && shown.Contains(aura));
    }
}
