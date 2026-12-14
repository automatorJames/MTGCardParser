using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred and forty-one (override batch 627): Psychic Battle - whenever a spell or ability with targets is put onto the
/// stack (PlayerEvent "ChoosesOneOrMoreTargets"), each player reveals their top card and the one with the greatest mana value may change
/// its targets; a tie leaves them (RevealContestChangesTargets).
/// </summary>
public sealed class EngineRoundSevenHundredFortyOneTests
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

    /// <summary>Passes, and chooses the last target offered.</summary>
    sealed class LastTarget : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets when targets.Candidates.Count > 0 => DecisionResponse.Of([targets.Candidates[^1]]),
                ChooseAction => DecisionResponse.Pass,
                YesNo => new DecisionResponse(Yes: true),
                _ => new DecisionResponse(),
            };
    }

    static (int, int, int) Ping(int mine, int theirs, bool battle = true)
    {
        var game = Started(new EagerAgent(yesNo: _ => true), new LastTarget());
        if (battle)
            Put(game, Cards.Named("Psychic Battle"), 1);
        var pinger = Put(game, Creature("Pinger", "{2}{U}", 1, 100, "Wizard") with { Abilities = Cards.Named("Prodigal Sorcerer").Abilities }, 0);
        Put(game, Creature("Mine", "{" + mine + "}", 1, 1), 0, Zone.Library);
        Put(game, Creature("Theirs", "{" + theirs + "}", 1, 1), 1, Zone.Library);
        Settle(game);

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == pinger), P0);
        Settle(game);

        return (20 - game.State.Player(P0).Life, 20 - game.State.Player(P1).Life, game.State.Object(pinger).Damage);
    }

    [Fact]
    public void TheGreaterRevealChangesTheTarget()
    {
        Assert.NotEqual(Ping(1, 5, battle: false), Ping(1, 5));
    }

    [Fact]
    public void ATieLeavesIt()
    {
        Assert.Equal(Ping(3, 3, battle: false), Ping(3, 3));
    }

    [Fact]
    public void TheCasterWinningKeepsItsChoice()
    {
        Assert.Equal(Ping(5, 1, battle: false), Ping(5, 1));
    }
}
