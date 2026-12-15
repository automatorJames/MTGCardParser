using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round eight hundred and sixty-four: more of castcheck's no-effect list. "Target player chooses three cards from their hand and
/// puts them on top of their library": in what that player does, "them" after a choice of cards is the cards, not the player (Stunted
/// Growth). "Any number of target artifact cards from target player's graveyard": the player is a slot of its own, chosen first, and
/// the cards' slot depends on it (Drafna's Restoration did nothing; Suffer the Past was never offered when the first player tried had
/// an empty graveyard).
/// </summary>
public sealed class EngineRoundEightHundredSixtyFourTests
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


    static bool Castable(Game game, string cost)
    {
        var card = Put(game, Creature("Probe", cost, 1, 1, "Human"), 0, Zone.Hand);
        Settle(game);
        var can = game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card);
        game.MoveToZone(card, Zone.Exile);
        return can;
    }

    static ObjectId Hand(Game game, string name, params string[] lands)
    {
        Lands(game, lands);
        var card = Put(game, Cards.Named(name), 0, Zone.Hand);
        Settle(game);
        return card;
    }

    [Fact]
    public void StuntedGrowth()
    {
        var (game, aim) = Aimed();
        aim.Wanted = [TargetRef.Of(P1)];
        var a = Put(game, Creature("A", "{1}", 1, 1), 1, Zone.Hand);
        var b = Put(game, Creature("B", "{1}", 1, 1), 1, Zone.Hand);
        var c = Put(game, Creature("C", "{1}", 1, 1), 1, Zone.Hand);
        var d = Put(game, Creature("D", "{1}", 1, 1), 1, Zone.Hand);
        var hand = game.State.Player(P1).Hand.Count;
        var card = Hand(game, "Stunted Growth", "Forest", "Forest", "Forest", "Forest", "Forest");
        Cast(game, card);
        Assert.Equal(hand - 3, game.State.Player(P1).Hand.Count);
        Assert.Equal(3, new[] { a, b, c, d }.Count(x => game.State.Object(x).Zone == Zone.Library));
        Assert.Contains(game.State.Player(P1).Library.Take(3), x => x == a || x == b || x == c || x == d);
    }

    [Fact]
    public void DrafnasRestoration()
    {
        var (game, aim) = Aimed();
        var relic = Put(game, new CardDefinition("Relic", ManaCost.Parse("{3}"), [], ["Artifact"], [], null, null, null, [], [], []), 1, Zone.Graveyard);
        aim.Wanted = [TargetRef.Of(P1), TargetRef.Of(relic)];
        var card = Hand(game, "Drafna's Restoration", "Island");
        Cast(game, card);
        Assert.Equal(Zone.Library, game.State.Object(relic).Zone);
    }

    [Fact]
    public void StuntedGrowthWithTwoCardsPutsBoth()
    {
        var (game, aim) = Aimed();
        aim.Wanted = [TargetRef.Of(P1)];
        foreach (var x in game.State.Player(P1).Hand.ToList())
            game.MoveToZone(x, Zone.Exile);
        var a = Put(game, Creature("A", "{1}", 1, 1), 1, Zone.Hand);
        var b = Put(game, Creature("B", "{1}", 1, 1), 1, Zone.Hand);
        var mine = game.State.Player(P0).Hand.Count;
        var card = Hand(game, "Stunted Growth", "Forest", "Forest", "Forest", "Forest", "Forest");
        Cast(game, card);
        Assert.Empty(game.State.Player(P1).Hand);
        Assert.Equal(Zone.Library, game.State.Object(a).Zone);
        Assert.Equal(Zone.Library, game.State.Object(b).Zone);
        Assert.Equal(mine, game.State.Player(P0).Hand.Count);
    }

    [Fact]
    public void DrafnasRestorationLeavesOtherCardsAndOtherGraveyards()
    {
        var (game, aim) = Aimed();
        var relic = Put(game, new CardDefinition("Relic", ManaCost.Parse("{3}"), [], ["Artifact"], [], null, null, null, [], [], []), 1, Zone.Graveyard);
        var dead = Put(game, Creature("Fallen", "{2}{B}", 2, 1), 1, Zone.Graveyard);
        var mine = Put(game, new CardDefinition("Idol", ManaCost.Parse("{2}"), [], ["Artifact"], [], null, null, null, [], [], []), 0, Zone.Graveyard);
        aim.Wanted = [TargetRef.Of(P1), TargetRef.Of(relic)];
        var card = Hand(game, "Drafna's Restoration", "Island");
        Cast(game, card);
        Assert.Equal(relic, game.State.Player(P1).Library[0]);
        Assert.Equal(Zone.Graveyard, game.State.Object(dead).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(mine).Zone);
    }

    [Fact]
    public void SufferThePastExilesFromTheTargetPlayersGraveyard()
    {
        var (game, aim) = Aimed();
        var first = Put(game, Creature("Fallen", "{2}{B}", 2, 1), 1, Zone.Graveyard);
        var second = Put(game, Creature("Lost", "{1}{B}", 1, 1), 1, Zone.Graveyard);
        aim.Wanted = [TargetRef.Of(P1), TargetRef.Of(first), TargetRef.Of(second)];
        Lands(game, "Swamp", "Swamp", "Swamp");
        var card = Put(game, Cards.Named("Suffer the Past"), 0, Zone.Hand);
        Settle(game);
        var life = game.State.Player(P1).Life;
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card), P0);
        Settle(game);
        Assert.Equal(Zone.Exile, game.State.Object(first).Zone);
        Assert.Equal(Zone.Exile, game.State.Object(second).Zone);
        Assert.True(game.State.Player(P1).Life < life);
    }
}
