using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round five hundred and eighty-two (override batch 470): reassigning a blocker (engine: RemoveFromCombat's Unblock, BecameUnblocked,
/// BlocksAttacker) - Balduvian Warlord and False Orders.
/// </summary>
public sealed class EngineRoundFiveHundredEightyTwoTests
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

    sealed class Picker : IDecisionMaker
    {
        public HashSet<ObjectId> Picks = [];

        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Where(x => x.IsObject && Picks.Contains(x.Object.Value)).Take(targets.Max)),
            ChooseAction => DecisionResponse.Pass,
            _ => new EagerAgent().Decide(state, decision),
        };
    }

    static (Game Game, Picker You, ObjectId Wall, ObjectId First, ObjectId Second) Blocked(string card, bool helped = false, bool reblock = true)
    {
        var you = new Picker();
        var game = Started(you, new PassiveAgent());
        var source = card == "False Orders" ? Put(game, Cards.Named(card), 0, Zone.Hand) : Put(game, Cards.Named(card), 0);
        Put(game, Cards.Basic("Mountain"), 0);
        var wall = Put(game, Creature("Wall", "{1}{W}", 0, 5, "Wall"), 0);
        var first = Put(game, Creature("Ogre", "{2}{R}", 3, 3, "Ogre"), 1);
        var second = Put(game, Creature("Ogre", "{2}{R}", 3, 3, "Ogre"), 1);
        var other = helped ? Put(game, Creature("Bear", "{1}{G}", 2, 2, "Bear"), 0) : default;
        Settle(game);
        game.Emit(new TurnBegan(game.State.Turn + 1, P1));
        game.Emit(new StepBegan(Step.DeclareAttackers, P1));
        game.Emit(new AttackersDeclared(P1, [first, second]));
        game.Emit(new StepBegan(Step.DeclareBlockers, P1));
        game.Emit(new BlockersDeclared(P0, helped ? [(wall, first), (other, first)] : [(wall, first)]));
        you.Picks = reblock ? [wall, second] : [wall];
        var action = game.LegalActions(P0).First(x => x is ActivateAbility { Source: var s } && s == source || x is CastSpell { Card: var c } && c == source);
        game.Take(action, P0);
        Settle(game);
        return (game, you, wall, first, second);
    }

    [Fact]
    public void TheWarlordSendsTheWallToTheOther()
    {
        var (game, _, wall, first, second) = Blocked("Balduvian Warlord");

        Assert.False(History.WasBlocked(game.State, first));
        Assert.True(History.WasBlocked(game.State, second));
        Assert.Equal(second, game.State.Object(wall).Blocking);
    }

    [Fact]
    public void BlockedByAnotherStaysBlocked()
    {
        var (game, _, wall, first, second) = Blocked("Balduvian Warlord", helped: true);

        Assert.True(History.WasBlocked(game.State, first));
        Assert.Equal(second, game.State.Object(wall).Blocking);
    }

    [Fact]
    public void FalseOrdersReblocks()
    {
        var (game, _, wall, first, second) = Blocked("False Orders");

        Assert.False(History.WasBlocked(game.State, first));
        Assert.Equal(second, game.State.Object(wall).Blocking);
    }

    [Fact]
    public void FalseOrdersMayLeaveItOut()
    {
        var (game, _, wall, first, second) = Blocked("False Orders", reblock: false);

        Assert.False(History.WasBlocked(game.State, first));
        Assert.False(History.WasBlocked(game.State, second));
        Assert.Null(game.State.Object(wall).Blocking);
    }

    [Fact]
    public void FogPatchIsCastOnTheirDeclareBlockersStep()
    {
        var game = Started(new PassiveAgent(), new PassiveAgent());
        var patch = Put(game, Cards.Named("Fog Patch"), 0, Zone.Hand);
        Put(game, Cards.Basic("Forest"), 0);
        Put(game, Cards.Basic("Forest"), 0);
        var ogre = Put(game, Creature("Ogre", "{2}{R}", 3, 3, "Ogre"), 1);
        Settle(game);
        game.Emit(new TurnBegan(game.State.Turn + 1, P1));
        game.Emit(new StepBegan(Step.DeclareAttackers, P1));
        game.Emit(new AttackersDeclared(P1, [ogre]));
        Assert.DoesNotContain(game.LegalActions(P0), x => x is CastSpell { Card: var c } && c == patch);
        game.Emit(new StepBegan(Step.DeclareBlockers, P1));

        Assert.Contains(game.LegalActions(P0), x => x is CastSpell { Card: var c } && c == patch);
    }
}
