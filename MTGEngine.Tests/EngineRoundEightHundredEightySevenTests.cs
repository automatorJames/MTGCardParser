using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round eight hundred and eighty-seven, from a playtest finding: the duel server refused Under the Skin. It judged
/// a card playable by its own reading of the lines, which took a sorcery's bare "manifest dread" for an unsupported
/// keyword; the engine reads it as the keyword action. The server now asks <see cref="InterpretReport.BlockersOf"/>, the
/// lowering report's judgment (226 more cards playable; a transforming card without its back face, no longer offered).
/// These tests play the card through: manifest dread, then the optional return of one permanent card.
/// </summary>
public sealed class EngineRoundEightHundredEightySevenTests
{
    static readonly PlayerId P0 = new(0);

    sealed class Agent(bool yes) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(targets.Min, Math.Min(1, targets.Max)))),
                YesNo => new DecisionResponse(Yes: yes),
                ChooseOne => new DecisionResponse(0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static ObjectId Put(Game game, CardDefinition card, Zone zone)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, P0, P0, Zone.Hand)));
        if (zone == Zone.Library)
            game.MoveToZone(id, zone, P0, position: 0);
        else if (zone != Zone.Hand)
            game.MoveToZone(id, zone, P0);
        return id;
    }

    static Game Cast(bool yes, out ObjectId bears, out ObjectId bolt, out ObjectId forest)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new Agent(yes), new Agent(false), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        bears = Put(game, Cards.Named("Grizzly Bears"), Zone.Graveyard);
        forest = Put(game, Cards.Basic("Forest"), Zone.Graveyard);
        bolt = Put(game, Cards.Named("Lightning Bolt"), Zone.Graveyard);
        var spell = Put(game, Cards.Named("Under the Skin"), Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Green, 3));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(c => c.Card == spell), P0);
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }
        return game;
    }

    [Fact]
    public void It_manifests_dread_and_returns_one_permanent_card()
    {
        var game = Cast(yes: true, out var bears, out var bolt, out var forest);
        Assert.Single(game.State.Battlefield, x => x.FaceDown && x.Controller == P0);
        // One permanent card back (the first offered: the land manifest dread put there); the instant isn't offered.
        var returned = game.Log.OfType<ZoneMoved>().Where(x => x.From == Zone.Graveyard && x.To == Zone.Hand).ToList();
        var card = Assert.Single(returned).Object;
        Assert.Contains("Land", game.State.Object(card).Card.Types);
        Assert.Equal(Zone.Graveyard, game.State.Object(bolt).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(bears).Zone);
    }

    [Fact]
    public void Declining_returns_nothing()
    {
        var game = Cast(yes: false, out var bears, out _, out var forest);
        Assert.Single(game.State.Battlefield, x => x.FaceDown && x.Controller == P0);
        Assert.Equal(Zone.Graveyard, game.State.Object(bears).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(forest).Zone);
    }

    [Fact]
    public void The_report_finds_nothing_blocking_it()
    {
        Assert.Empty(InterpretReport.BlockersOf(Cards.Rules("Under the Skin")));
    }
}
