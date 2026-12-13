using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round six hundred and sixty-eight (override batch 556): Mystic Reflection - the next time creatures or planeswalkers enter this
/// turn, they enter as copies of the chosen nonlegendary creature (a spell-held next-time entry replacement, its reference to the chosen
/// creature pinned as the spell resolves: PinnedObjects).
/// </summary>
public sealed class EngineRoundSixHundredSixtyEightTests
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

    // Targets the other player's creatures, recording what it was offered.
    sealed class AtThem(PlayerId me) : IDecisionMaker
    {
        public List<ObjectId> Offered { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            switch (decision)
            {
                case ChooseTargets t:
                    Offered.AddRange(t.Candidates.Where(x => x.IsObject).Select(x => x.Object.Value));
                    return DecisionResponse.Of(t.Candidates.Where(x => x.IsObject && state.Object(x.Object.Value)?.Controller != me).Take(Math.Max(1, t.Min)));
                case YesNo:
                    return new DecisionResponse(Yes: true);
                case ChooseAction:
                    return DecisionResponse.Pass;
                default:
                    return new DecisionResponse();
            }
        }
    }

    static (Game Game, AtThem You, ObjectId Brute, ObjectId Hero) Reflected()
    {
        var you = new AtThem(P0);
        var game = Started(you, new PassiveAgent());
        Put(game, Cards.Basic("Island"), 0);
        Put(game, Cards.Basic("Island"), 0);
        var spell = Put(game, Cards.Named("Mystic Reflection"), 0, Zone.Hand);
        var brute = Put(game, Creature("Brute", "{3}{R}", 4, 4), 1);
        var hero = Put(game, new CardDefinition("Hero", ManaCost.Parse("{1}{R}"), ["Legendary"], ["Creature"], [], 3, 3, null, [], [], [Color.Red]), 1);
        Settle(game);
        game.Emit(new StepBegan(Step.Main1, P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        Settle(game);
        return (game, you, brute, hero);
    }

    [Fact]
    public void TheNextCreatureEntersAsACopy()
    {
        var (game, _, _, _) = Reflected();

        var bear = Put(game, Creature("Bear", "{1}{G}", 2, 2), 0);
        Settle(game);

        Assert.Equal("Brute", game.State.Object(bear).Card.Name);
        Assert.Equal(4, Characteristics.Of(game.State, game.State.Object(bear)).Power);
    }

    [Fact]
    public void OnlyTheNextTime()
    {
        var (game, _, _, _) = Reflected();
        Put(game, Creature("Bear", "{1}{G}", 2, 2), 0);
        Settle(game);

        var second = Put(game, Creature("Elk", "{1}{G}", 2, 2), 0);
        Settle(game);

        Assert.Equal("Elk", game.State.Object(second).Card.Name);
    }

    [Fact]
    public void ALegendaryCreatureCantBeChosen()
    {
        var (_, you, brute, hero) = Reflected();

        Assert.Contains(brute, you.Offered);
        Assert.DoesNotContain(hero, you.Offered);
    }
}
