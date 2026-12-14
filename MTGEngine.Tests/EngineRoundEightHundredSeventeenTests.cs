using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round eight hundred and seventeen: X in a spell's mana value (202.3e). Only "with mana value N" filters added X on
/// the stack (Spell Snare countered Blaze with X 1); Counterbalance, comparing mana values, saw Blaze as a 1 and let it resolve.
/// `GameObject.ManaValue` now counts X on the stack (and 0 elsewhere), the filter reading it once.
/// </summary>
public sealed class EngineRoundEightHundredSeventeenTests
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

    static Characteristics Of(Game game, ObjectId id) => Characteristics.Of(game.State, game.State.Object(id));


    static (Game Game, ObjectId Blaze, ObjectId Snare) BlazeAgainstSnare(int mountains)
    {
        var game = Started(new EagerAgent(), new EagerAgent());
        for (var i = 0; i < mountains; i++)
            Put(game, Cards.Basic("Mountain"), 0);
        Put(game, Cards.Basic("Island"), 1);
        var blaze = Put(game, Cards.Named("Blaze"), 0, Zone.Hand);
        var snare = Put(game, Cards.Named("Spell Snare"), 1, Zone.Hand);
        Settle(game);
        Begin(game, blaze);
        return (game, blaze, snare);
    }

    [Fact]
    public void AnXSpellOnTheStackCountsItsX()
    {
        var (game, blaze, snare) = BlazeAgainstSnare(2);
        Assert.Equal(2, game.State.Object(blaze).ManaValue);
        var cast = game.LegalActions(P1).OfType<CastSpell>().FirstOrDefault(x => x.Card == snare);
        Assert.NotNull(cast);
        game.Take(cast, P1);
        Settle(game);
        Assert.Equal(Zone.Graveyard, game.State.Object(blaze).Zone);
        Assert.Equal(20, game.State.Player(P0).Life);
        Assert.Equal(20, game.State.Player(P1).Life);
    }

    [Fact]
    public void AnXSpellWithXZeroIsNotManaValueTwo()
    {
        var (game, blaze, snare) = BlazeAgainstSnare(1);
        Assert.DoesNotContain(game.LegalActions(P1).OfType<CastSpell>(), x => x.Card == snare);
    }

    [Fact]
    public void AnXCardInHandHasXZero()
    {
        var game = Fresh();
        var blaze = Put(game, Cards.Named("Blaze"), 0, Zone.Hand);
        Settle(game);
        Assert.Equal(1, game.State.Object(blaze).ManaValue);
    }

    [Fact]
    public void CounterbalanceSeesAnXSpellsX()
    {
        var game = Started(new EagerAgent(), new EagerAgent());
        Put(game, Cards.Basic("Mountain"), 0);
        Put(game, Cards.Basic("Mountain"), 0);
        Put(game, Cards.Named("Counterbalance"), 1);
        var bears = Put(game, Cards.Vanilla("Grizzly Bears", "{1}{G}", 2, 2), 1, Zone.Hand);
        game.MoveToZone(bears, Zone.Library, P1, position: 0);
        var blaze = Put(game, Cards.Named("Blaze"), 0, Zone.Hand);
        Settle(game);
        Begin(game, blaze);
        Settle(game);
        Assert.Equal(Zone.Graveyard, game.State.Object(blaze).Zone);
        Assert.Equal(20, game.State.Player(P0).Life);
        Assert.Equal(20, game.State.Player(P1).Life);
    }
}
