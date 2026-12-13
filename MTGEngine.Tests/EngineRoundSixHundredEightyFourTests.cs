using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round six hundred and eighty-four (override batch 571): Portent of Calamity - reveal the top X, exile one card per card type
/// (Distinct EachCardType), the rest to the graveyard; with four or more exiled, one may be cast free; the rest of the exiled go to hand.
/// </summary>
public sealed class EngineRoundSixHundredEightyFourTests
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

    // X as told; takes every card offered, Bear where it may; says yes.
    sealed class Caster(int x) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseNumber => new DecisionResponse(Number: x),
            ChooseTargets targets when targets.Max == 1 && targets.Candidates.FirstOrDefault(c => c.IsObject && state.Object(c.Object.Value)?.Card.Name == "Bear") is { IsObject: true } bear => DecisionResponse.Of([bear]),
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Max)),
            YesNo => new DecisionResponse(Yes: true),
            ChooseAction => DecisionResponse.Pass,
            _ => new DecisionResponse(),
        };
    }

    static CardDefinition Spell(string name, string type) => new(name, ManaCost.Parse("{1}{R}"), [], [type], [], null, null, null, [], [], [Color.Red]);

    static (Game Game, Dictionary<string, ObjectId> Ids) Cast(int x, params CardDefinition[] top)
    {
        var game = Started(new Caster(x), new PassiveAgent());
        foreach (var seeded in game.State.Player(P0).Library.ToList())
            game.MoveToZone(seeded, Zone.Exile, P0);
        var ids = new Dictionary<string, ObjectId>();
        foreach (var card in top.Reverse())
            ids[card.Name] = Put(game, card, 0, Zone.Library);
        for (var i = 0; i < x + 1; i++)
            Put(game, Cards.Basic("Island"), 0);
        var portent = Put(game, Cards.Named("Portent of Calamity"), 0, Zone.Hand);
        Settle(game);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(c => c.Card == portent), P0);
        Settle(game);
        return (game, ids);
    }

    [Fact]
    public void FourTypesExiledOneCastFreeTheRestToHand()
    {
        var (game, ids) = Cast(5, Creature("Bear", "{1}{G}", 2, 2), Creature("Ogre", "{2}{R}", 3, 3), Cards.Basic("Forest"), Spell("Bolt", "Instant"), Spell("Blast", "Sorcery"));

        Assert.Equal(Zone.Battlefield, game.State.Object(ids["Bear"]).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(ids["Ogre"]).Zone);
        Assert.Equal(Zone.Hand, game.State.Object(ids["Forest"]).Zone);
        Assert.Equal(Zone.Hand, game.State.Object(ids["Bolt"]).Zone);
        Assert.Equal(Zone.Hand, game.State.Object(ids["Blast"]).Zone);
    }

    [Fact]
    public void ThreeExiledNothingIsCastAndTheyGoToHand()
    {
        var (game, ids) = Cast(4, Creature("Bear", "{1}{G}", 2, 2), Creature("Ogre", "{2}{R}", 3, 3), Cards.Basic("Forest"), Spell("Bolt", "Instant"));

        Assert.Equal(Zone.Hand, game.State.Object(ids["Bear"]).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(ids["Ogre"]).Zone);
        Assert.Equal(Zone.Hand, game.State.Object(ids["Forest"]).Zone);
        Assert.Equal(Zone.Hand, game.State.Object(ids["Bolt"]).Zone);
    }
}
