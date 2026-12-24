using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round six hundred and forty-one (override batch 529): craft with a count ("two creatures") or with no type ("one or more");
/// Sunbird Effigy's power, toughness and mana are the colors among the cards used to craft it.
/// </summary>
public sealed class EngineRoundSixHundredFortyOneTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class EagerAgent(Func<YesNo, bool> yesNo = null, Func<ChooseNumber, int> pickNumber = null) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                // ("One or more" is the player's choice: all of them here.)
                ChooseTargets { Slot: null, Prompt: "Choose" } many => DecisionResponse.Of(many.Candidates.Take(many.Max)),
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

    [Theory]
    [InlineData(2, true)]
    [InlineData(1, false)]
    public void VisageCraftsWithTwoCreatures(int creatures, bool crafts)
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        for (var i = 0; i < 6; i++)
            Put(game, Cards.Basic("Swamp"), 0);
        var visage = Put(game, Cards.Named("Visage of Dread // Dread Osseosaur"), 0);
        var dead = Enumerable.Range(0, creatures).Select(i => Put(game, Creature($"Corpse{i}", "{1}", 1, 1), 0, Zone.Graveyard)).ToList();
        Settle(game);
        game.Emit(new StepBegan(Step.Main1, P0));

        var craft = game.LegalActions(P0).OfType<ActivateAbility>().FirstOrDefault(x => x.Source == visage);
        Assert.Equal(crafts, craft is not null);
        if (craft is null)
            return;
        game.Take(craft, P0);
        Settle(game);

        var osseosaur = game.State.Battlefield.Single(x => x.Owner == P0 && x.Transformed);
        Assert.Equal(visage, osseosaur.Id);
        Assert.All(dead, x => Assert.Equal(Zone.Exile, game.State.Object(x).Zone));
    }

    [Fact]
    public void EffigyIsItsMaterialsColors()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        for (var i = 0; i < 5; i++)
            Put(game, Cards.Basic("Plains"), 0);
        var standard = Put(game, Cards.Named("Sunbird Standard // Sunbird Effigy"), 0);
        Put(game, Creature("Goblin", "{R}", 1, 1), 0, Zone.Graveyard);
        Put(game, Creature("Elf", "{G}", 1, 1), 0, Zone.Graveyard);
        Settle(game);
        game.Emit(new StepBegan(Step.Main1, P0));

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == standard), P0);
        Settle(game);

        var effigy = game.State.Battlefield.Single(x => x.Owner == P0 && x.Transformed);
        Assert.Equal((2, 2), (Characteristics.Of(game.State, effigy).Power, Characteristics.Of(game.State, effigy).Toughness));
        game.Emit(new Untapped(effigy.Id));
        game.Emit(new TurnBegan(game.State.Turn + 2, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        var before = game.Log.Count;
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == effigy.Id), P0);
        Assert.Equal([Color.Red, Color.Green], game.Log.Skip(before).OfType<ManaAdded>().Select(x => x.Color!.Value).Order());
    }
}
