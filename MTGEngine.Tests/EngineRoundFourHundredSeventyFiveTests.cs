using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round four hundred and seventy-five (override batch 364): Titania's Song - noncreature artifacts become creatures with power and
/// toughness equal to their mana value, and the effect outlasts the enchantment until end of turn (the new LingersUntilEndOfTurn).
/// </summary>
public sealed class EngineRoundFourHundredSeventyFiveTests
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

    static CardDefinition Artifact(string name, string cost)
    {
        var mana = ManaCost.Parse(cost);
        return new(name, mana, [], ["Artifact"], [], null, null, null, [], [], []);
    }

    static bool IsCreature(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id)).IsCreature;

    static (Game Game, ObjectId Song, ObjectId Relic) Sung()
    {
        var game = Started();
        var relic = Put(game, Artifact("Relic", "{3}"), 1);
        var song = Put(game, Cards.Named("Titania's Song"), 0);
        Settle(game);
        return (game, song, relic);
    }

    [Fact]
    public void ArtifactsBecomeCreaturesSizedByManaValue()
    {
        var (game, _, relic) = Sung();

        Assert.True(IsCreature(game, relic));
        Assert.Equal((3, 3), Stats(game, relic));
    }

    [Fact]
    public void TheEffectOutlastsTheSongThisTurn()
    {
        var (game, song, relic) = Sung();

        game.MoveToZone(song, Zone.Graveyard);
        Settle(game);

        Assert.True(IsCreature(game, relic));
        Assert.Equal((3, 3), Stats(game, relic));
    }

    [Fact]
    public void ButNotPastTheTurnsEnd()
    {
        var (game, song, relic) = Sung();
        game.MoveToZone(song, Zone.Graveyard);
        Settle(game);

        game.Emit(new TemporaryEffectsExpired(game.State.Turn));
        Settle(game);

        Assert.False(IsCreature(game, relic));
        Assert.DoesNotContain(game.State.Objects.Values, x => x.Zone == Zone.Command);
    }

    // The same per-object mana value, fixed with it: March of the Machines' artifacts were 0/0 and died.
    [Fact]
    public void MarchOfTheMachinesSizesEachArtifact()
    {
        var game = Started();
        var relic = Put(game, Artifact("Relic", "{3}"), 1);
        var trinket = Put(game, Artifact("Trinket", "{1}"), 0);
        Put(game, Cards.Named("March of the Machines"), 0);
        Settle(game);

        Assert.Equal((3, 3), Stats(game, relic));
        Assert.Equal((1, 1), Stats(game, trinket));
        Assert.Equal(Zone.Battlefield, game.State.Object(trinket).Zone);
    }
}
