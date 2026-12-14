using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round eight hundred and six: state-based-action probes sourced from another engine's state-based-action loop. The world
/// rule (704.5m) was missing: `Game.WorldRule` now keeps only the newest world permanent (all of them on a tie). And a game whose
/// players all lost at once ended twice (a later check of the same state emitted a second GameEnded); it ends once now. Platinum
/// Angel against a simultaneous double loss, and a lord's pumped creature dying of lethal damage, were right.
/// </summary>
public sealed class EngineRoundEightHundredSixTests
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

    static ObjectId Bear(Game game, int player) => Put(game, Creature("Bear", "{1}{G}", 2, 2, "Bear"), player);

    static void Lands(Game game, params string[] names)
    {
        foreach (var name in names)
            Put(game, Cards.Basic(name), 0);
    }

    static ObjectId OnBattlefield(Game game, string name) => game.State.Battlefield.Single(x => x.Card.Name == name).Id;

    static Game Fresh() => Started(new EagerAgent(), new PassiveAgent());

    static ObjectId CloneIn(Game game, string name = "Clone")
    {
        Lands(game, "Plains", "Plains", "Plains", "Plains", "Plains", "Plains");
        var clone = Put(game, Cards.Named(name), 0, Zone.Hand);
        Settle(game);
        Cast(game, clone);
        return clone;
    }

    sealed class Aim : IDecisionMaker
    {
        readonly EagerAgent _rest = new();
        public List<TargetRef> Wanted = [];
        public DecisionResponse Decide(GameState state, Decision decision) => decision is ChooseTargets targets
            ? DecisionResponse.Of(targets.Candidates.OrderBy(x => Wanted.IndexOf(x) is var at && at >= 0 ? at : int.MaxValue).Take(targets.Min > 0 ? targets.Min : targets.Max))
            : decision is ChooseOne one && one.Options.FirstOrDefault(x => Choice.Any(c => x.Contains(c, StringComparison.OrdinalIgnoreCase))) is { } wanted
                ? DecisionResponse.Choose(one.Options.IndexOf(wanted))
                : _rest.Decide(state, decision);

        public List<string> Choice = [];
    }

    static (Game Game, Aim Aim) Aimed()
    {
        var aim = new Aim();
        return (Started(aim, new PassiveAgent()), aim);
    }

    static ObjectId Gargantuan(Game game)
    {
        Lands(game, "Island", "Island", "Island", "Island", "Island", "Island", "Island");
        var card = Put(game, Cards.Named("Quicksilver Gargantuan"), 0, Zone.Hand);
        Settle(game);
        Cast(game, card);
        return card;
    }

    static ObjectId Nightmare(Game game, int swamps)
    {
        for (var i = 0; i < swamps; i++)
            Put(game, Cards.Basic("Swamp"), 1);
        return Put(game, Cards.Named("Nightmare"), 1);
    }

    static void CastAt(Game game, Aim aim, string name, ObjectId at, params string[] lands)
    {
        aim.Wanted = [TargetRef.Of(at)];
        Lands(game, lands);
        var card = Put(game, Cards.Named(name), 0, Zone.Hand);
        Settle(game);
        Cast(game, card);
    }

    static void Begin(Game game, ObjectId card) =>
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card), P0);

    [Fact]
    public void BothPlayersHittingZeroTogetherIsADraw()
    {
        var game = Fresh();
        game.ChangeLife(P0, -19, "test");
        game.ChangeLife(P1, -19, "test");
        var pestilence = Put(game, Cards.Named("Pestilence"), 0);
        Lands(game, "Swamp");
        Settle(game);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == pestilence), P0);
        Settle(game);
        var ended = game.Log.OfType<GameEnded>().ToList();
        Assert.Single(ended);
        Assert.Null(ended[0].Winner);
    }

    [Fact]
    public void PlatinumAngelKeepsItsControllerInWhileTheOtherLoses()
    {
        var game = Fresh();
        game.ChangeLife(P0, -19, "test");
        game.ChangeLife(P1, -19, "test");
        Put(game, Cards.Named("Platinum Angel"), 0);
        var pestilence = Put(game, Cards.Named("Pestilence"), 0);
        Lands(game, "Swamp");
        Settle(game);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == pestilence), P0);
        Settle(game);
        var ended = game.Log.OfType<GameEnded>().ToList();
        Assert.Single(ended);
        Assert.Equal(P0, ended[0].Winner);
    }

    [Fact]
    public void TheWorldRuleKeepsTheNewestWorldEnchantment()
    {
        var game = Fresh();
        var first = Put(game, Cards.Named("Concordant Crossroads"), 0);
        Settle(game);
        var second = Put(game, Cards.Named("Field of Dreams"), 1);
        Settle(game);
        Assert.Equal(Zone.Graveyard, game.State.Object(first).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(second).Zone);
    }

    [Fact]
    public void ANonWorldEnchantmentIsNotSubjectToTheWorldRule()
    {
        var game = Fresh();
        var world = Put(game, Cards.Named("Concordant Crossroads"), 0);
        var anthem = Put(game, Cards.Named("Glorious Anthem"), 1);
        Settle(game);
        Assert.Equal(Zone.Battlefield, game.State.Object(world).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(anthem).Zone);
    }

    [Fact]
    public void ALordAndItsPumpedCreatureDieTogetherFromLethalDamage()
    {
        var game = Fresh();
        var anthem = Put(game, Cards.Named("Glorious Anthem"), 0);
        var bear = Bear(game, 0);
        var other = Bear(game, 0);
        Settle(game);
        Assert.Equal((3, 3), Stats(game, bear));
        game.DealDamageAtOnce([(other, TargetRef.Of(bear), 3), (bear, TargetRef.Of(other), 2)], combat: false);
        Settle(game);
        Assert.Equal(Zone.Graveyard, game.State.Object(bear).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(other).Zone);
    }
}
