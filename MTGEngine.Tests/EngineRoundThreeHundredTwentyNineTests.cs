using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round three hundred and twenty-nine (override batch 218): Linvala, Shield of Sea Gate - a full party's lock on target
/// nonland permanent an opponent controls until your next turn, and "choose hexproof or indestructible" as a Pump.ChoiceOf.
/// </summary>
public sealed class EngineRoundThreeHundredTwentyNineTests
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

    /// <summary>Answers "choose one" with the option named, takes the first targets, and passes otherwise.</summary>
    sealed class Picker(int option) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseOne => new DecisionResponse(option),
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(1, targets.Min))),
                YesNo => new DecisionResponse(Yes: true),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static Characteristics Traits(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id));

    static (Game Game, ObjectId Theirs) Combat(bool fullParty)
    {
        var game = Started();
        Put(game, Cards.Named("Linvala, Shield of Sea Gate"), 0);
        Put(game, Creature("Cleric", "{W}", 1, 1, "Human", "Cleric"), 0);
        Put(game, Creature("Rogue", "{B}", 1, 1, "Human", "Rogue"), 0);
        if (fullParty)
            Put(game, Creature("Warrior", "{R}", 1, 1, "Human", "Warrior"), 0);
        var theirs = Put(game, Creature("Bear", "{1}{G}", 2, 2, "Bear"), 1);
        game.Emit(new StepBegan(Step.BeginCombat, P0));
        Settle(game);
        return (game, theirs);
    }

    [Fact]
    public void AFullPartyLocksDownTheOpponentsPermanent()
    {
        var (game, theirs) = Combat(fullParty: true);

        Assert.True(Traits(game, theirs).Cant("Attack"));
        Assert.True(Traits(game, theirs).Cant("Block"));

        // Until your next turn: through the opponent's.
        game.Emit(new TurnBegan(game.State.Turn + 1, P1));
        Assert.True(Traits(game, theirs).Cant("Attack"));
    }

    [Fact]
    public void WithoutAFullPartyNothingHappens()
    {
        var (game, theirs) = Combat(fullParty: false);

        Assert.False(Traits(game, theirs).Cant("Attack"));
        Assert.False(Traits(game, theirs).Cant("Block"));
    }

    [Theory]
    [InlineData(0, "Hexproof")]
    [InlineData(1, "Indestructible")]
    public void SacrificingLinvalaGivesTheChosenAbility(int option, string keyword)
    {
        var game = Started(new Picker(option));
        var linvala = Put(game, Cards.Named("Linvala, Shield of Sea Gate"), 0);
        var mine = Put(game, Creature("Bear", "{1}{G}", 2, 2, "Bear"), 0);
        var theirs = Put(game, Creature("Bear", "{1}{G}", 2, 2, "Bear"), 1);

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(a => a.Source == linvala), P0);
        Settle(game);

        Assert.Equal(Zone.Graveyard, game.State.Object(linvala).Zone);
        Assert.True(Traits(game, mine).HasKeyword(keyword));
        Assert.False(Traits(game, mine).HasKeyword(option == 0 ? "Indestructible" : "Hexproof"));
        Assert.False(Traits(game, theirs).HasKeyword(keyword));
    }
}
