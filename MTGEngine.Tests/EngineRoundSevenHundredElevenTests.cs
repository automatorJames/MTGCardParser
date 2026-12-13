using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred and eleven (override batch 597): Urgent Necropsy - as an additional cost, collect evidence X, where X is the
/// total mana value of the permanents it targets (Game.EvidenceOfTargets: settled once the targets are chosen).
/// </summary>
public sealed class EngineRoundSevenHundredElevenTests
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

    static (Game Game, ObjectId Necropsy, ObjectId Ogre) Setup(int graveyard, bool ogre = true)
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        foreach (var land in new[] { "Swamp", "Swamp", "Forest", "Forest" })
            Put(game, Cards.Basic(land), 0);
        var target = ogre ? Put(game, Creature("Ogre", "{2}{R}", 3, 3, "Ogre"), 1) : default;
        for (var i = 0; i < graveyard; i++)
            Put(game, Creature("Bear", "{1}{G}", 2, 2, "Bear"), 0, Zone.Graveyard);
        var necropsy = Put(game, Cards.Named("Urgent Necropsy"), 0, Zone.Hand);
        Settle(game);
        return (game, necropsy, target);
    }

    [Fact]
    public void TheTargetsManaValueIsCollected()
    {
        var (game, necropsy, ogre) = Setup(graveyard: 2);

        Cast(game, necropsy);

        Assert.Equal(Zone.Graveyard, game.State.Object(ogre).Zone);
        // Two bears (4) cover the ogre's 3.
        Assert.Equal(2, game.State.Objects.Values.Count(x => x.Card.Name == "Bear" && x.Zone == Zone.Exile));
    }

    [Fact]
    public void TargetsTheGraveyardCantCoverAreLetGo()
    {
        var (game, necropsy, ogre) = Setup(graveyard: 1);

        Cast(game, necropsy);

        Assert.Equal(Zone.Battlefield, game.State.Object(ogre).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(necropsy).Zone);
        Assert.Equal(0, game.State.Objects.Values.Count(x => x.Card.Name == "Bear" && x.Zone == Zone.Exile));
    }

    [Fact]
    public void NoTargetsNoEvidence()
    {
        var (game, necropsy, _) = Setup(graveyard: 1, ogre: false);

        Cast(game, necropsy);

        Assert.Equal(Zone.Graveyard, game.State.Object(necropsy).Zone);
        Assert.Equal(0, game.State.Objects.Values.Count(x => x.Card.Name == "Bear" && x.Zone == Zone.Exile));
    }
}
