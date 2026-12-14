using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round eight hundred and twenty-seven: "… unless they sacrifice a creature / discard a card" is paid by whoever the effect is
/// against, not the ability's controller (Mogis, Wrench Mind, Demanding Dragon, Painful Quandary), and "each player … unless they …" by
/// each player for themselves (Possessed Portal).
/// </summary>
public sealed class EngineRoundEightHundredTwentySevenTests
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

    [Fact]
    public void MogisIsPaidForByTheOpponent()
    {
        var game = Started(new EagerAgent(), new EagerAgent());
        Put(game, Cards.Named("Mogis, God of Slaughter"), 0);
        var mine = Put(game, Creature("Mine", "{1}", 1, 1, "Human"), 0);
        var theirs = Put(game, Creature("Theirs", "{1}", 1, 1, "Human"), 1);
        game.Emit(new TurnBegan(2, P1));
        game.Emit(new StepBegan(Step.Upkeep, P1));
        Settle(game);
        Assert.Equal(Zone.Battlefield, game.State.Object(mine).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(theirs).Zone);
        Assert.Equal(20, game.State.Player(P1).Life);
    }

    [Fact]
    public void MogisHurtsAnOpponentWithNothingToSacrifice()
    {
        var game = Started(new EagerAgent(), new EagerAgent());
        Put(game, Cards.Named("Mogis, God of Slaughter"), 0);
        var mine = Put(game, Creature("Mine", "{1}", 1, 1, "Human"), 0);
        game.Emit(new TurnBegan(2, P1));
        game.Emit(new StepBegan(Step.Upkeep, P1));
        Settle(game);
        Assert.Equal(Zone.Battlefield, game.State.Object(mine).Zone);
        Assert.Equal(18, game.State.Player(P1).Life);
    }

    [Fact]
    public void WrenchMindsArtifactComesFromTheTargetsHand()
    {
        var aim = new Aim();
        var game = Started(aim, new EagerAgent());
        var myArtifact = Put(game, Cards.Named("Sol Ring"), 0, Zone.Hand);
        var theirArtifact = Put(game, Cards.Named("Sol Ring"), 1, Zone.Hand);
        var other = Put(game, Creature("Other", "{1}", 1, 1, "Human"), 1, Zone.Hand);
        Lands(game, "Swamp", "Swamp");
        var wrench = Put(game, Cards.Named("Wrench Mind"), 0, Zone.Hand);
        Settle(game);
        aim.Wanted = [TargetRef.Of(P1)];
        Cast(game, wrench);
        Settle(game);
        Assert.Equal(Zone.Hand, game.State.Object(myArtifact).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(theirArtifact).Zone);
        Assert.Equal(Zone.Hand, game.State.Object(other).Zone);
    }

    [Fact]
    public void DemandingDragonIsPaidForByTheTargetedOpponent()
    {
        var aim = new Aim();
        var game = Started(aim, new EagerAgent());
        var mine = Put(game, Creature("Mine", "{1}", 1, 1, "Human"), 0);
        var theirs = Put(game, Creature("Theirs", "{1}", 1, 1, "Human"), 1);
        aim.Wanted = [TargetRef.Of(P1)];
        Put(game, Cards.Named("Demanding Dragon"), 0);
        Settle(game);
        Assert.Equal(Zone.Battlefield, game.State.Object(mine).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(theirs).Zone);
        Assert.Equal(20, game.State.Player(P1).Life);
    }

    [Fact]
    public void PossessedPortalEachPlayerDiscardsOrSacrifices()
    {
        var game = Started(new EagerAgent(), new EagerAgent());
        var portal = Put(game, Cards.Named("Possessed Portal"), 0);
        var myCard = Put(game, Creature("Mine", "{1}", 1, 1, "Human"), 0, Zone.Hand);
        var theirCard = Put(game, Creature("Theirs", "{1}", 1, 1, "Human"), 1, Zone.Hand);
        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);
        Assert.Equal(Zone.Graveyard, game.State.Object(myCard).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(theirCard).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(portal).Zone);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PainfulQuandaryTheCasterDiscardsOrLosesFive(bool hasACard)
    {
        var game = Started(new EagerAgent(), new EagerAgent());
        Put(game, Cards.Named("Painful Quandary"), 0);
        var mine = Put(game, Creature("Mine", "{1}", 1, 1, "Human"), 0, Zone.Hand);
        var spare = hasACard ? Put(game, Creature("Spare", "{1}", 1, 1, "Human"), 1, Zone.Hand) : (ObjectId?)null;
        Put(game, Cards.Basic("Forest"), 1);
        var elf = Put(game, Creature("Elf", "{G}", 1, 1, "Elf"), 1, Zone.Hand);
        game.Emit(new TurnBegan(2, P1));
        game.Emit(new StepBegan(Step.Main1, P1));
        Settle(game);
        game.Take(game.LegalActions(P1).OfType<CastSpell>().First(x => x.Card == elf), P1);
        Settle(game);
        Assert.Equal(Zone.Hand, game.State.Object(mine).Zone);
        Assert.Equal(20, game.State.Player(P0).Life);
        if (spare is { } card)
            Assert.Equal(Zone.Graveyard, game.State.Object(card).Zone);
        else
            Assert.Equal(15, game.State.Player(P1).Life);
    }
}
