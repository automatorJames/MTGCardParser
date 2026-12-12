using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round four hundred and eleven (override batch 300): Dwarven Sea Clan - an attacking or blocking creature whose controller
/// controls an Island, targeted now, is dealt 2 damage at end of combat; and Seasinger's island clause restored.
/// </summary>
public sealed class EngineRoundFourHundredElevenTests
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

    static (Game Game, ObjectId Clan, ObjectId Ogre) InCombat(bool island)
    {
        var game = Started();
        var clan = Put(game, Cards.Named("Dwarven Sea Clan"), 0);
        var ogre = Put(game, Creature("Ogre", "{2}{R}", 3, 3), 1);
        if (island)
            Put(game, Cards.Basic("Island"), 1);
        Settle(game);
        game.Emit(new StepBegan(Step.DeclareAttackers, P1));
        game.Emit(new AttackersDeclared(P1, [ogre]));
        game.Emit(new StepBegan(Step.DeclareBlockers, P1));
        Settle(game);
        return (game, clan, ogre);
    }

    static List<ActivateAbility> Abilities(Game game, ObjectId source) =>
        game.LegalActions(P0).OfType<ActivateAbility>().Where(a => a.Source == source).ToList();

    [Fact]
    public void TheDamageComesAtEndOfCombat()
    {
        var (game, clan, ogre) = InCombat(island: true);

        game.Take(Assert.Single(Abilities(game, clan)), P0);
        Settle(game);
        Assert.Equal(0, game.State.Object(ogre).Damage);

        game.Emit(new StepBegan(Step.EndCombat, P1));
        game.CheckStateAndTriggers();
        Settle(game);

        Assert.Equal(2, game.State.Object(ogre).Damage);
    }

    [Fact]
    public void NoIslandNoTarget()
    {
        var (game, clan, _) = InCombat(island: false);

        Assert.Empty(Abilities(game, clan));
    }

    [Fact]
    public void NotAtEndOfCombat()
    {
        var (game, clan, _) = InCombat(island: true);
        game.Emit(new StepBegan(Step.EndCombat, P1));

        Assert.Empty(Abilities(game, clan));
    }

    sealed class Recorder : IDecisionMaker
    {
        public List<TargetRef> Offered = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is ChooseTargets targets)
            {
                Offered.AddRange(targets.Candidates);
                return DecisionResponse.Of(targets.Candidates.Take(1));
            }
            return decision is YesNo ? new DecisionResponse(Yes: true) : new DecisionResponse();
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SeasingerNeedsTheirIsland(bool island)
    {
        var me = new Recorder();
        var game = Started(me);
        // It is sacrificed when you control no islands; with one, it can target itself.
        Put(game, Cards.Basic("Island"), 0);
        var seasinger = Put(game, Cards.Named("Seasinger"), 0);
        var ogre = Put(game, Creature("Ogre", "{2}{R}", 3, 3), 1);
        if (island)
            Put(game, Cards.Basic("Island"), 1);
        Settle(game);

        game.Take(Assert.Single(Abilities(game, seasinger)), P0);

        Assert.Equal(island, me.Offered.Contains(TargetRef.Of(ogre)));
        Assert.Contains(TargetRef.Of(seasinger), me.Offered);
    }
}
