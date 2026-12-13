using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round six hundred and eight (override batch 496): Soul Immolation - blight X, X at most the greatest toughness among your
/// creatures. A spell whose X is only in an additional cost that isn't mana ("exile X cards from your graveyard", "pay X life") now has
/// X chosen as it's cast, up to what can be paid; it was always 0.
/// </summary>
public sealed class EngineRoundSixHundredEightTests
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

    static CastSpell CastOf(Game game, ObjectId card) => game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card);

    static void Lands(Game game, string name, int count)
    {
        for (var i = 0; i < count; i++)
            Put(game, Cards.Basic(name), 0);
    }

    [Fact]
    public void SoulImmolationBlightsUpToTheGreatestToughness()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        var wall = Put(game, Creature("Wall", "{2}", 0, 3), 0);
        var bear = Put(game, Creature("Bear", "{2}", 2, 2), 0);
        var theirs = Put(game, Creature("Ogre", "{3}", 3, 3), 1);
        var immolation = Put(game, Cards.Named("Soul Immolation"), 0, Zone.Hand);
        Lands(game, "Mountain", 5);
        Settle(game);
        game.Emit(new StepBegan(Step.Main1, P0));
        var life = game.State.Player(P1).Life;

        var cast = CastOf(game, immolation);
        Assert.Equal(3, cast.MaxX);
        game.Take(cast, P0);
        Settle(game);

        Assert.Equal(life - 3, game.State.Player(P1).Life);
        Assert.NotEqual(Zone.Battlefield, game.State.Object(theirs).Zone);
        // Three -1/-1 counters on one of them: whichever it was is gone, the other untouched.
        Assert.Single(new[] { wall, bear }, id => game.State.Object(id).Zone == Zone.Battlefield);
    }

    [Fact]
    public void HarvestPyreDealsWhatTheGraveyardPaid()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        var theirs = Put(game, Creature("Giant", "{5}", 5, 5), 1);
        for (var i = 0; i < 3; i++)
            Put(game, Cards.Basic("Forest"), 0, Zone.Graveyard);
        var pyre = Put(game, Cards.Named("Harvest Pyre"), 0, Zone.Hand);
        Lands(game, "Mountain", 2);
        Settle(game);
        game.Emit(new StepBegan(Step.Main1, P0));

        var cast = CastOf(game, pyre);
        Assert.Equal(3, cast.MaxX);
        game.Take(cast, P0);
        Settle(game);

        Assert.Equal(3, game.State.Object(theirs).Damage);
        Assert.DoesNotContain(game.State.Player(P0).Graveyard, id => game.State.Object(id).Card.Name == "Forest");
    }

    [Fact]
    public void LifeForXLeavesOne()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        var rivalry = Put(game, Cards.Named("Vicious Rivalry"), 0, Zone.Hand);
        Lands(game, "Swamp", 2);
        Lands(game, "Forest", 2);
        Settle(game);
        game.Emit(new StepBegan(Step.Main1, P0));
        game.Emit(new LifeChanged(P0, 5 - game.State.Player(P0).Life, "test"));

        Assert.Equal(4, CastOf(game, rivalry).MaxX);
    }

    [Fact]
    public void TheyAreTheOpponentsNotYou()
    {
        // "Each opponent and each creature they control" in a spell: "they" was no one, and no creature was dealt damage.
        var game = Started(new EagerAgent(), new PassiveAgent());
        var theirs = Put(game, Creature("Ogre", "{3}", 3, 3), 1);
        var immolation = Put(game, Cards.Named("Soul Immolation"), 0, Zone.Hand);
        var wall = Put(game, Creature("Wall", "{2}", 0, 3), 0);
        Lands(game, "Mountain", 5);
        Settle(game);
        game.Emit(new StepBegan(Step.Main1, P0));

        game.Take(new CastSpell(immolation, 2), P0);
        Settle(game);

        Assert.Equal(2, game.State.Object(theirs).Damage);
        Assert.Equal(0, game.State.Object(wall).Damage);
        Assert.Equal(2, game.State.Object(wall).CountersOf("-1/-1"));
    }
}
