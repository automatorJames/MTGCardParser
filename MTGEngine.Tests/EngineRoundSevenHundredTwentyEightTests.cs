using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred and twenty-eight (override batch 614): Olag, Ludevic's Hubris - as Ludevic transforms into Olag, it becomes a
/// copy of a creature card exiled with it, except it keeps Olag's name and is a 4/4 legendary blue and black zombie in addition, with a
/// +1/+1 counter for each creature card exiled with it (AsThisTransforms, run by Game.Transform).
/// </summary>
public sealed class EngineRoundSevenHundredTwentyEightTests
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

    static (Game Game, ObjectId Ludevic) Transformed(int x)
    {
        var game = Started(new EagerAgent(pickNumber: _ => x), new PassiveAgent());
        var ludevic = Put(game, Cards.Named("Ludevic, Necrogenius // Olag, Ludevic's Hubris"), 0);
        foreach (var land in new[] { "Island", "Island", "Island", "Swamp", "Swamp", "Swamp" })
            Put(game, Cards.Basic(land), 0);
        Put(game, Cards.Named("Prodigal Sorcerer"), 0, Zone.Graveyard);
        Put(game, Creature("Ox", "{1}{W}", 1, 3, "Ox"), 0, Zone.Graveyard);
        Settle(game);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(a => a.Source == ludevic), P0);
        Settle(game);
        return (game, ludevic);
    }

    [Fact]
    public void OlagCopiesTheExiledCreature()
    {
        var (game, ludevic) = Transformed(1);

        var olag = game.State.Object(ludevic);
        Assert.True(olag.Transformed);
        var traits = Characteristics.Of(game.State, olag);
        Assert.Equal((5, 5), (traits.Power, traits.Toughness));
        Assert.Contains("Zombie", traits.Subtypes);
        Assert.Contains("Wizard", traits.Subtypes);
        Assert.Contains("Legendary", traits.Supertypes);
        Assert.Contains(Color.Black, traits.Colors);
        Assert.Contains(Color.Blue, traits.Colors);
        Assert.DoesNotContain("Trample", traits.Keywords);
        Assert.Equal("Olag, Ludevic's Hubris", olag.Card.Name);
    }

    [Fact]
    public void ACounterForEachExiledCreatureCard()
    {
        var (game, ludevic) = Transformed(2);

        var traits = Characteristics.Of(game.State, game.State.Object(ludevic));
        Assert.Equal((6, 6), (traits.Power, traits.Toughness));
    }
}
