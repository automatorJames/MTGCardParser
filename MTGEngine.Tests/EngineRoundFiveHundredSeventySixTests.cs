using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round five hundred and seventy-six (override batch 464): Master Warcraft (engine: ChooseAttacks, another player declaring the
/// attackers this turn) - cast in the opponent's beginning of combat, you choose their attackers and their blocks are yours anyway.
/// </summary>
public sealed class EngineRoundFiveHundredSeventySixTests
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

    sealed class Player(bool cast) : IDecisionMaker
    {
        public ObjectId Warcraft;
        public int AskedToAttack;
        public bool Cast;

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            switch (decision)
            {
                case ChooseAction choose when cast && !Cast && state.Step == Step.BeginCombat && choose.Options.OfType<CastSpell>().FirstOrDefault(x => x.Card == Warcraft) is { } spell:
                    Cast = true;
                    return DecisionResponse.Choose(choose.Options.IndexOf(spell));
                case ChooseAttackers attackers:
                    AskedToAttack++;
                    return DecisionResponse.Of(attackers.Candidates);
                case ChooseBlockers:
                    return new DecisionResponse(Blocks: []);
                case ChooseAction:
                    return DecisionResponse.Pass;
                default:
                    return new EagerAgent().Decide(state, decision);
            }
        }
    }

    sealed class Holder : IDecisionMaker
    {
        public int AskedToAttack;

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is ChooseAttackers)
            {
                AskedToAttack++;
                return DecisionResponse.Of(ImmutableList<ObjectId>.Empty);
            }
            return decision is ChooseAction ? DecisionResponse.Pass : new EagerAgent().Decide(state, decision);
        }
    }

    static (Player You, Holder Them, Game Game) TheirTurn(bool cast)
    {
        var you = new Player(cast);
        var them = new Holder();
        var game = Started(you, them);
        you.Warcraft = Put(game, Cards.Named("Master Warcraft"), 0, Zone.Hand);
        for (var i = 0; i < 4; i++)
            Put(game, Cards.Basic("Mountain"), 0);
        Put(game, Creature("Elk", "{3}{G}", 3, 3, "Elk"), 1);
        Settle(game);
        game.PlayTurn(P1);
        return (you, them, game);
    }

    [Fact]
    public void YouSendTheirElkIn()
    {
        var (you, them, game) = TheirTurn(cast: true);

        Assert.True(you.Cast);
        Assert.Equal(Zone.Graveyard, game.State.Object(you.Warcraft).Zone);
        Assert.Equal(1, you.AskedToAttack);
        Assert.Equal(0, them.AskedToAttack);
        Assert.Equal(17, game.State.Player(P0).Life);
    }

    [Fact]
    public void OtherwiseTheyHoldBack()
    {
        var (you, them, game) = TheirTurn(cast: false);

        Assert.Equal(0, you.AskedToAttack);
        Assert.Equal(1, them.AskedToAttack);
        Assert.Equal(20, game.State.Player(P0).Life);
    }
}
