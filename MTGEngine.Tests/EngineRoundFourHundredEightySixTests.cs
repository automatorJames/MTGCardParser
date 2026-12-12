using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round four hundred and eighty-six (override batch 375): Meeting of the Five - exile the top ten; cast spells with exactly three
/// colors from among them this turn; add {W}{W}{U}{U}{B}{B}{R}{R}{G}{G} to spend only on spells with exactly three colors (ColorCount ExactlyThree).
/// </summary>
public sealed class EngineRoundFourHundredEightySixTests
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

    static Game Meet(params (CardDefinition Card, Zone Zone)[] extra)
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        foreach (var land in new[] { "Plains", "Island", "Swamp", "Mountain", "Forest", "Forest", "Forest", "Forest" })
            Put(game, Cards.Basic(land), 0);
        foreach (var (card, zone) in extra)
            Put(game, card, 0, zone);
        Settle(game);
        Cast(game, Put(game, Cards.Named("Meeting of the Five"), 0, Zone.Hand));
        return game;
    }

    static CardDefinition Tri => Creature("Tri", "{W}{U}{B}", 3, 3, "Beast");
    static CardDefinition Duo => Creature("Duo", "{W}{U}", 2, 2, "Beast");

    static bool Castable(Game game, string name) =>
        game.LegalActions(P0).OfType<CastSpell>().Any(c => game.State.Object(c.Card)?.Card.Name == name);

    [Fact]
    public void AThreeColorSpellFromAmongThem()
    {
        var game = Meet((Tri, Zone.Library));
        var tri = game.State.Objects.Values.Single(x => x.Card.Name == "Tri");
        Assert.Equal(Zone.Exile, tri.Zone);

        Cast(game, tri.Id);

        Assert.Equal(Zone.Battlefield, game.State.Object(tri.Id).Zone);
    }

    [Fact]
    public void NotATwoColorOne()
    {
        var game = Meet((Duo, Zone.Library));

        Assert.Equal(Zone.Exile, game.State.Objects.Values.Single(x => x.Card.Name == "Duo").Zone);
        Assert.False(Castable(game, "Duo"));
    }

    [Fact]
    public void TheManaOnlyForThreeColors()
    {
        var game = Meet((Duo, Zone.Hand), (Tri, Zone.Hand));

        Assert.False(Castable(game, "Duo"));
        Assert.True(Castable(game, "Tri"));
    }
}
