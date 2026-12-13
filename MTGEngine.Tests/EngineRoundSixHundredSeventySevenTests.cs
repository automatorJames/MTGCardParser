using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round six hundred and seventy-seven (override batch 564): Glyph of Reincarnation - after combat, destroy the creatures the target
/// wall blocked this turn, then return that many creature cards from the attacking player's graveyard under their owners' control.
/// </summary>
public sealed class EngineRoundSixHundredSeventySevenTests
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

    // Picks the card named Dragon where offered, else the first candidate; records each choice's candidates.
    sealed class Picker : IDecisionMaker
    {
        public List<List<TargetRef>> Offered { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            switch (decision)
            {
                case ChooseTargets targets:
                    Offered.Add([.. targets.Candidates]);
                    var dragon = targets.Candidates.Where(x => x.IsObject && state.Object(x.Object.Value)?.Card.Name == "Dragon").ToList();
                    return DecisionResponse.Of((dragon.Count > 0 ? dragon : [.. targets.Candidates]).Take(Math.Max(1, targets.Min)));
                case ChooseAction:
                    return DecisionResponse.Pass;
                default:
                    return new DecisionResponse();
            }
        }
    }

    static (Game Game, ObjectId Glyph, ObjectId Ogre, ObjectId Bear, ObjectId Dragon, Picker Picker) Ready()
    {
        var picker = new Picker();
        var game = Started(picker, new PassiveAgent());
        Put(game, Cards.Basic("Forest"), 0);
        var glyph = Put(game, Cards.Named("Glyph of Reincarnation"), 0, Zone.Hand);
        var wall = Put(game, Creature("Stone Wall", "{1}{W}", 0, 4, "Wall"), 0);
        var ogre = Put(game, Creature("Ogre", "{2}{R}", 3, 3), 1);
        var bear = Put(game, Creature("Bear", "{1}{G}", 2, 2), 1);
        var dragon = Put(game, Creature("Dragon", "{4}{R}{R}", 5, 5), 1, Zone.Graveyard);
        Settle(game);
        game.Emit(new TurnBegan(game.State.Turn + 1, P1));
        game.Emit(new StepBegan(Step.DeclareAttackers, P1));
        game.Emit(new AttackersDeclared(P1, [ogre, bear]));
        game.Emit(new BlockersDeclared(P0, [(wall, ogre)]));
        return (game, glyph, ogre, bear, dragon, picker);
    }

    [Fact]
    public void AfterCombatTheBlockedDieAndADragonReturnsToItsOwner()
    {
        var (game, glyph, ogre, bear, dragon, _) = Ready();
        game.Emit(new StepBegan(Step.Main2, P1));

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == glyph), P0);
        Settle(game);

        Assert.Equal(Zone.Graveyard, game.State.Object(ogre).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(bear).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(dragon).Zone);
        Assert.Equal(P1, game.State.Object(dragon).Controller);
    }

    [Fact]
    public void NotDuringCombat()
    {
        var (game, glyph, _, _, _, _) = Ready();

        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == glyph);
    }
}
