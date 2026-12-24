using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round six hundred and fifty-four (override batch 542): A Killer Among Us - three 1/1 tokens, then a choice among their creature
/// types kept as the enchantment's chosen type, which its sacrifice ability reads.
/// </summary>
public sealed class EngineRoundSixHundredFiftyFourTests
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

    sealed class Picker(int option) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                // (Any of the three tokens may be the target; the one of the chosen type, which came in the same order as the choices.)
                ChooseTargets t => DecisionResponse.Of(t.Candidates.Skip(Math.Min(option, t.Candidates.Count - 1)).Take(t.Min > 0 ? t.Min : t.Max)),
                ChooseOne => new DecisionResponse(option),
                YesNo => new DecisionResponse(Yes: true),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    [Theory]
    [InlineData(0, "Human")]
    [InlineData(1, "Merfolk")]
    [InlineData(2, "Goblin")]
    public void TheChosenTypeGetsTheCounters(int option, string type)
    {
        var game = Started(new Picker(option), new PassiveAgent());
        var killer = Put(game, Cards.Named("A Killer Among Us"), 0);
        Settle(game);
        var tokens = game.State.Battlefield.Where(x => x.IsToken && x.Controller == P0).ToList();
        Assert.Equal(3, tokens.Count);
        Assert.Equal(type, game.State.Object(killer).Chosen("CreatureType"));

        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new AttackersDeclared(P0, [.. tokens.Select(x => x.Id)]));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == killer), P0);
        Settle(game);

        foreach (var token in tokens)
        {
            var chosen = token.Card.Subtypes.Contains(type);
            Assert.Equal(chosen ? 3 : 0, game.State.Object(token.Id).CountersOf("+1/+1"));
            Assert.Equal(chosen, Characteristics.Of(game.State, game.State.Object(token.Id)).HasKeyword("Deathtouch"));
        }
    }
}
