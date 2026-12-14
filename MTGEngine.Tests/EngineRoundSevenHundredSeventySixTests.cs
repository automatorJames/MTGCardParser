using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred and seventy-six: probes of simultaneous deaths and look-back triggers (603.10a). Under a board wipe
/// each "whenever this or another creature dies" sees every creature dying with it, itself among them; "another … you control" sees
/// the others but not itself; an equipment's "whenever equipped creature dies" fires though it came off in the same moment; and of
/// both players' triggers from one event, the active player's go on the stack first, so the other player's resolve first (APNAP).
/// </summary>
public sealed class EngineRoundSevenHundredSeventySixTests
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

    static int Triggers(Game game, ObjectId source) =>
        game.Log.OfType<Triggered>().Count(x => x.Item.Source == source);

    static Game Wrath(Game game)
    {
        Lands(game, "Plains", "Plains", "Plains", "Plains");
        var wrath = Put(game, Cards.Named("Wrath of God"), 0, Zone.Hand);
        Settle(game);
        Cast(game, wrath);
        return game;
    }

    [Fact]
    public void BloodArtistSeesItselfAndEveryCreatureDyingWithIt()
    {
        var game = Started(new EagerAgent(), new EagerAgent());
        var artist = Put(game, Cards.Named("Blood Artist"), 0);
        Bear(game, 0);
        Bear(game, 0);
        Bear(game, 1);

        Wrath(game);

        Assert.Equal(4, Triggers(game, artist));
    }

    [Fact]
    public void ZulaportCutthroatSeesItselfAndYourCreaturesOnly()
    {
        var game = Started(new EagerAgent(), new EagerAgent());
        var cutthroat = Put(game, Cards.Named("Zulaport Cutthroat"), 0);
        Bear(game, 0);
        Bear(game, 0);
        Bear(game, 1);

        Wrath(game);

        Assert.Equal(3, Triggers(game, cutthroat));
        Assert.Equal(17, game.State.Player(P1).Life);
    }

    [Fact]
    public void GrimHaruspexSeesTheOthersButNotItself()
    {
        var game = Started(new EagerAgent(), new EagerAgent());
        var haruspex = Put(game, Cards.Named("Grim Haruspex"), 0);
        Bear(game, 0);
        Bear(game, 0);
        Bear(game, 1);

        Wrath(game);

        Assert.Equal(2, Triggers(game, haruspex));
    }

    [Fact]
    public void SkullclampDrawsForTheCreatureDyingUnderIt()
    {
        var game = Started(new EagerAgent(), new EagerAgent());
        var clamp = Put(game, Cards.Named("Skullclamp"), 0);
        var bear = Bear(game, 0);
        game.Emit(new Attached(clamp, bear));
        var hand = game.State.Player(P0).Hand.Count;

        Wrath(game);

        Assert.Equal(1, Triggers(game, clamp));
        Assert.Equal(hand + 2, game.State.Player(P0).Hand.Count);
    }

    [Fact]
    public void FecundityLetsEachControllerDraw()
    {
        var game = Started(new EagerAgent(), new EagerAgent());
        Put(game, Cards.Named("Fecundity"), 0);
        Bear(game, 0);
        Bear(game, 0);
        Bear(game, 1);
        var (mine, theirs) = (game.State.Player(P0).Hand.Count, game.State.Player(P1).Hand.Count);

        Wrath(game);

        Assert.Equal(mine + 2, game.State.Player(P0).Hand.Count);
        Assert.Equal(theirs + 1, game.State.Player(P1).Hand.Count);
    }

    [Fact]
    public void TheOtherPlayersTriggersResolveFirst()
    {
        var game = Started(new EagerAgent(), new EagerAgent());
        var mine = Put(game, Cards.Named("Blood Artist"), 0);
        var theirs = Put(game, Cards.Named("Blood Artist"), 1);

        Wrath(game);

        var resolvedSources = game.Log.OfType<Triggered>().Select(x => x.Item).ToList();
        var order = game.Log.OfType<ResolutionBegan>().Select(b => resolvedSources.FirstOrDefault(x => x.Id == b.StackId)?.Source).Where(x => x is not null).ToList();
        Assert.Equal(4, order.Count);
        Assert.Equal(theirs, order[0]);
        Assert.Equal(theirs, order[1]);
        Assert.Equal(mine, order[3]);
    }

    [Fact]
    public void ACreatureDyingLaterIsntSeenByABloodArtistAlreadyGone()
    {
        var game = Started(new EagerAgent(), new EagerAgent());
        var artist = Put(game, Cards.Named("Blood Artist"), 0);
        var bear = Bear(game, 0);
        Settle(game);

        game.MoveToZone(artist, Zone.Graveyard, P0);
        Settle(game);
        game.MoveToZone(bear, Zone.Graveyard, P0);
        Settle(game);

        Assert.Equal(1, Triggers(game, artist));
    }
}
