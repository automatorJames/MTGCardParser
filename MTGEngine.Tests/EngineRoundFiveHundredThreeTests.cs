using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round five hundred and three (override batch 391): Aurora Awakener - reveal until as many permanent cards as colors among your
/// permanents, put any number of them onto the battlefield, and the rest of the revealed cards (unchosen permanents too) on the bottom.
/// </summary>
public sealed class EngineRoundFiveHundredThreeTests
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

    /// <summary>Takes one where it may take any number.</summary>
    sealed class PickyAgent : IDecisionMaker
    {
        readonly EagerAgent eager = new();

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseTargets { Min: 0, Max: > 1 } targets ? DecisionResponse.Of(targets.Candidates.Take(1)) : eager.Decide(state, decision);
    }

    static (Game Game, ObjectId Bolt, ObjectId Bear, ObjectId Ogre, ObjectId Elk) Setup(IDecisionMaker agent)
    {
        var game = Started(agent, new PassiveAgent());
        for (var i = 0; i < 7; i++)
            Put(game, Cards.Basic("Forest"), 0);
        Put(game, Creature("Goblin", "{R}", 1, 1, "Goblin"), 0);
        var elk = Put(game, Creature("Elk", "{2}{G}", 3, 3, "Elk"), 0, Zone.Library);
        var ogre = Put(game, Creature("Ogre", "{2}{R}", 3, 3, "Ogre"), 0, Zone.Library);
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Library);
        var bear = Put(game, Creature("Bear", "{1}{G}", 2, 2, "Bear"), 0, Zone.Library);
        Settle(game);
        Cast(game, Put(game, Cards.Named("Aurora Awakener"), 0, Zone.Hand));
        return (game, bolt, bear, ogre, elk);
    }

    [Fact]
    public void TwoColorsRevealTwoPermanentCards()
    {
        var (game, bolt, bear, ogre, elk) = Setup(new EagerAgent());

        Assert.Equal(Zone.Battlefield, game.State.Object(bear).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(ogre).Zone);
        Assert.Equal(Zone.Library, game.State.Object(elk).Zone);
        Assert.Equal(elk, game.State.Player(P0).Library.First());
        Assert.Equal(bolt, game.State.Player(P0).Library.Last());
    }

    [Fact]
    public void AnUnchosenPermanentGoesToTheBottomToo()
    {
        var (game, bolt, bear, ogre, elk) = Setup(new PickyAgent());

        Assert.Equal(Zone.Battlefield, game.State.Object(bear).Zone);
        Assert.Equal(Zone.Library, game.State.Object(ogre).Zone);
        Assert.Equal(elk, game.State.Player(P0).Library.First());
        Assert.Contains(ogre, game.State.Player(P0).Library.TakeLast(2));
        Assert.Contains(bolt, game.State.Player(P0).Library.TakeLast(2));
    }

    // A count on the cards wanted had been read as one, and "those land cards" were the lands on the battlefield: Skyserpent Seeker
    // put no land in.
    [Fact]
    public void SkyserpentSeekerFindsTwoLands()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        var seeker = Put(game, Cards.Named("Skyserpent Seeker"), 0);
        for (var i = 0; i < 4; i++)
            Put(game, Cards.Basic("Island"), 0);
        var second = Put(game, Cards.Basic("Mountain"), 0, Zone.Library);
        var bear = Put(game, Creature("Bear", "{1}{G}", 2, 2, "Bear"), 0, Zone.Library);
        var first = Put(game, Cards.Basic("Swamp"), 0, Zone.Library);
        Settle(game);

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == seeker), P0);
        Settle(game);

        Assert.True(game.State.Object(first) is { Zone: Zone.Battlefield, Tapped: true });
        Assert.True(game.State.Object(second) is { Zone: Zone.Battlefield, Tapped: true });
        Assert.Equal(bear, game.State.Player(P0).Library.Last());
    }
}
