using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred and forty-two (override batch 628): Bludgeon Brawl - each noncreature, non-equipment artifact is an
/// equipment with equip {x} (a new PayGenericMana cost, read as it's paid) and "equipped creature gets +x/+0", x its mana value.
/// </summary>
public sealed class EngineRoundSevenHundredFortyTwoTests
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

    static CardDefinition Artifact(string name, string cost, params string[] subtypes) =>
        new(name, ManaCost.Parse(cost), [], ["Artifact"], [.. subtypes], null, null, null, [], [], []);

    static (Game Game, ObjectId Bear) Setup(int forests)
    {
        var game = Started(new EagerAgent(yesNo: _ => true), new PassiveAgent());
        Put(game, Cards.Named("Bludgeon Brawl"), 1);
        var bear = Put(game, Creature("Bear", "{1}{G}", 2, 2, "Bear"), 0);
        for (var i = 0; i < forests; i++)
            Put(game, Cards.Basic("Forest"), 0);
        Settle(game);
        return (game, bear);
    }

    [Fact]
    public void AnArtifactEquipsForItsManaValueAndPumpsByIt()
    {
        var (game, bear) = Setup(3);
        var rock = Put(game, Artifact("Rock", "{3}"), 0);
        Settle(game);

        Assert.Contains("Equipment", Characteristics.Of(game.State, game.State.Object(rock)).Subtypes);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().Single(x => x.Source == rock), P0);
        Settle(game);

        Assert.Equal(bear, game.State.Object(rock).AttachedTo);
        Assert.Equal((5, 2), Stats(game, bear));
        Assert.True(game.State.Battlefield.Where(x => x.Card.IsLand).All(x => x.Tapped));
    }

    [Fact]
    public void NotWithoutEnoughMana()
    {
        var (game, _) = Setup(2);
        var rock = Put(game, Artifact("Rock", "{3}"), 0);
        Settle(game);

        Assert.DoesNotContain(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == rock);
    }

    [Fact]
    public void NotEquipmentOrArtifactCreatures()
    {
        var (game, _) = Setup(5);
        var sword = Put(game, Artifact("Plain Sword", "{1}", "Equipment"), 0);
        var golem = Put(game, new CardDefinition("Golem", ManaCost.Parse("{2}"), [], ["Artifact", "Creature"], ["Golem"], 2, 2, null, [], [], []), 0);
        Settle(game);

        Assert.DoesNotContain(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == sword || x.Source == golem);
    }
}
