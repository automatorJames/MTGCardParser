using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round four hundred and seventeen (override batch 306): Silhouette - this turn, damage a spell or ability targeting the chosen
/// creature would cause to it is prevented; other damage is not.
/// </summary>
public sealed class EngineRoundFourHundredSeventeenTests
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

    sealed class Aim : IDecisionMaker
    {
        public ObjectId Want;

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of([targets.Candidates.Contains(TargetRef.Of(Want)) ? TargetRef.Of(Want) : targets.Candidates[0]]),
                YesNo => new DecisionResponse(Yes: true),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static (Game Game, Aim Me, ObjectId Bear, ObjectId Bolt) Shielded()
    {
        var me = new Aim();
        var game = Started(me);
        Put(game, Cards.Basic("Island"), 0);
        Put(game, Cards.Basic("Island"), 0);
        Put(game, Cards.Basic("Mountain"), 0);
        var bear = Put(game, Creature("Bear", "{1}{G}", 2, 4), 0);
        var silhouette = Put(game, Cards.Named("Silhouette"), 0, Zone.Hand);
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Hand);
        Settle(game);
        me.Want = bear;
        Cast(game, silhouette);
        return (game, me, bear, bolt);
    }

    [Fact]
    public void ATargetingSpellsDamageIsPrevented()
    {
        var (game, _, bear, bolt) = Shielded();

        Cast(game, bolt);

        Assert.Equal(0, game.State.Object(bear).Damage);
    }

    [Fact]
    public void DamageNotFromATargetingSpellIsDealt()
    {
        var (game, _, bear, _) = Shielded();
        var ogre = Put(game, Creature("Ogre", "{2}{R}", 3, 3), 1);

        game.DealDamage(ogre, TargetRef.Of(bear), 3, true);

        Assert.Equal(3, game.State.Object(bear).Damage);
    }

    [Fact]
    public void AnotherCreatureIsntShielded()
    {
        var (game, me, _, bolt) = Shielded();
        var ogre = Put(game, Creature("Ogre", "{2}{R}", 3, 5), 1);
        me.Want = ogre;

        Cast(game, bolt);

        Assert.Equal(3, game.State.Object(ogre).Damage);
    }
}
