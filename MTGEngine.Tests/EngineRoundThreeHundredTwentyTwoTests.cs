using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round three hundred and twenty-two (override batch 211): what a spell says its X is, a static
/// <c>LetVariable(X, Bound(…))</c> that casting reads (Game.XRule). Spoils of War ("x is the number of …", exactly that,
/// the opponent's graveyard under the two-player assumption) and Open the Way ("x can't be greater than the number of players").
/// </summary>
public sealed class EngineRoundThreeHundredTwentyTwoTests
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

    static CardDefinition Relic(string name) => new(name, ManaCost.Parse("{2}"), [], ["Artifact"], [], null, null, null, [], [], []);

    static void Graveyard(Game game, int player, int creatures, int artifacts, int lands)
    {
        for (var i = 0; i < creatures; i++)
            Put(game, Creature($"Corpse {player}.{i}", "{1}{B}", 2, 2, "Zombie"), player, Zone.Graveyard);
        for (var i = 0; i < artifacts; i++)
            Put(game, Relic($"Scrap {player}.{i}"), player, Zone.Graveyard);
        for (var i = 0; i < lands; i++)
            Put(game, Cards.Basic("Swamp"), player, Zone.Graveyard);
    }

    [Fact]
    public void SpoilsOfWarIsCastForTheArtifactsAndCreaturesInTheOpponentsGraveyard()
    {
        var game = Started();
        Graveyard(game, 1, creatures: 2, artifacts: 1, lands: 2);
        Graveyard(game, 0, creatures: 3, artifacts: 0, lands: 0);
        var bear = Put(game, Creature("Bear", "{1}{G}", 2, 2, "Bear"), 0);
        var spoils = Put(game, Cards.Named("Spoils of War"), 0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Black, 6));

        var cast = game.LegalActions(P0).OfType<CastSpell>().First(c => c.Card == spoils);
        Assert.Equal(3, cast.MaxX);
        game.Take(cast, P0);
        Settle(game);

        Assert.Equal(3, game.State.Object(bear).CounterMap.GetValueOrDefault("+1/+1"));
        Assert.Equal(2, game.State.Player(P0).Pool.Total);
    }

    [Fact]
    public void SpoilsOfWarIsNotOfferedWhenItsXCantBePaid()
    {
        var game = Started();
        Graveyard(game, 1, creatures: 3, artifacts: 0, lands: 0);
        Put(game, Creature("Bear", "{1}{G}", 2, 2, "Bear"), 0);
        var spoils = Put(game, Cards.Named("Spoils of War"), 0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Black, 3));

        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), c => c.Card == spoils);
    }

    [Fact]
    public void OpenTheWaysXIsAtMostTheNumberOfPlayers()
    {
        var game = Started();
        var way = Put(game, Cards.Named("Open the Way"), 0, Zone.Hand);
        game.Emit(new ManaAdded(P0, Color.Green, 8));
        var lands = game.State.Battlefield.Count(x => x.Controller == P0 && x.Card.IsLand);

        var cast = game.LegalActions(P0).OfType<CastSpell>().First(c => c.Card == way);
        Assert.Equal(2, cast.MaxX);
        game.Take(cast, P0);
        Settle(game);

        Assert.Equal(lands + 2, game.State.Battlefield.Count(x => x.Controller == P0 && x.Card.IsLand));
    }
}
