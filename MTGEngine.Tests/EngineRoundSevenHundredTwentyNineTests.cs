using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred and twenty-nine (override batch 615): Ob Nixilis, the Adversary - casualty X, X chosen as it's cast; the copy
/// isn't legendary and has starting loyalty X (CasualtyCopy, SpellKeywords).
/// </summary>
public sealed class EngineRoundSevenHundredTwentyNineTests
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

    static (Game Game, ObjectId Ox) Cast(bool casualty, int x)
    {
        var game = Started(new EagerAgent(yesNo: _ => casualty, pickNumber: _ => x), new PassiveAgent());
        foreach (var land in new[] { "Swamp", "Mountain", "Swamp" })
            Put(game, Cards.Basic(land), 0);
        var ox = Put(game, Creature("Ox", "{2}{W}", 3, 3, "Ox"), 0);
        var ob = Put(game, Cards.Named("Ob Nixilis, the Adversary"), 0, Zone.Hand);
        Settle(game);
        Cast(game, ob);
        return (game, ox);
    }

    static List<GameObject> Obs(Game game) => game.State.Battlefield.Where(x => x.Card.Name == "Ob Nixilis, the Adversary").ToList();

    [Fact]
    public void TheCopyIsANonlegendaryTokenWithLoyaltyX()
    {
        var (game, ox) = Cast(casualty: true, x: 2);

        Assert.Equal(Zone.Graveyard, game.State.Object(ox).Zone);
        var obs = Obs(game);
        Assert.Equal(2, obs.Count);
        var copy = Assert.Single(obs, x => x.IsToken);
        var original = Assert.Single(obs, x => !x.IsToken);
        Assert.DoesNotContain("Legendary", Characteristics.Of(game.State, copy).Supertypes);
        Assert.Contains("Legendary", Characteristics.Of(game.State, original).Supertypes);
        Assert.Equal(2, copy.CountersOf("loyalty"));
        Assert.Equal(3, original.CountersOf("loyalty"));
    }

    [Fact]
    public void DecliningCasualtyMakesNoCopy()
    {
        var (game, ox) = Cast(casualty: false, x: 2);

        Assert.Equal(Zone.Battlefield, game.State.Object(ox).Zone);
        Assert.Single(Obs(game));
    }
}
