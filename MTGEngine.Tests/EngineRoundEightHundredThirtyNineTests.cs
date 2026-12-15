using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round eight hundred and thirty-nine: "whenever you activate an ability" probes, all passing, kept as regression tests —
/// Ceaseless Searblades (an Elemental's), Crackdown Construct (an artifact's or creature's, not a mana ability, not a land's), Harsh
/// Mentor (an opponent's, not mana), Herald of Anafenza (its outlast), Elrond (once each turn), Way of the Paradox (a loyalty ability).
/// </summary>
public sealed class EngineRoundEightHundredThirtyNineTests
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

    /// <summary>Activates <paramref name="source"/>'s first non-mana (or, with <paramref name="mana"/>, its mana) ability as <paramref name="player"/>.</summary>
    static void Activate(Game game, ObjectId source, PlayerId player, bool mana = false)
    {
        if (mana)
            game.Take(new TapForMana(source, Color.Green), player);
        else
            game.Take(game.LegalActions(player).OfType<ActivateAbility>().First(x => x.Source == source), player);
        Settle(game);
    }

    [Theory]
    [InlineData("Flamekin Brawler", 1)]
    [InlineData("Shivan Dragon", 0)]
    public void CeaselessSearbladesGrowsForAnElementalsAbility(string card, int grows)
    {
        var game = Fresh();
        var blades = Put(game, Cards.Named("Ceaseless Searblades"), 0);
        var creature = Put(game, Cards.Named(card), 0);
        Lands(game, "Mountain");
        Settle(game);
        var power = Of(game, blades).Power;
        Activate(game, creature, P0);
        Assert.Equal(power + grows, Of(game, blades).Power);
    }

    [Theory]
    [InlineData("Shivan Dragon", false, 1)]
    [InlineData("Llanowar Elves", true, 0)]
    [InlineData("Mishra's Factory", false, 0)]
    public void CrackdownConstructGrowsForNonManaAbilitiesOfArtifactsAndCreatures(string card, bool mana, int grows)
    {
        var game = Fresh();
        var construct = Put(game, Cards.Named("Crackdown Construct"), 0);
        var source = Put(game, Cards.Named(card), 0);
        Lands(game, "Mountain");
        Settle(game);
        var power = Of(game, construct).Power;
        Activate(game, source, P0, mana);
        Assert.Equal(power + grows, Of(game, construct).Power);
    }

    [Theory]
    [InlineData("Shivan Dragon", false, 2)]
    [InlineData("Llanowar Elves", true, 0)]
    public void HarshMentorPunishesAnOpponentsNonManaAbility(string card, bool mana, int damage)
    {
        var game = Started(new EagerAgent(), new EagerAgent());
        Put(game, Cards.Named("Harsh Mentor"), 0);
        var source = Put(game, Cards.Named(card), 1);
        Put(game, Cards.Basic("Mountain"), 1);
        game.Emit(new TurnBegan(2, P1));
        game.Emit(new StepBegan(Step.Main1, P1));
        game.Emit(new PriorityGiven(P1));
        Activate(game, source, P1, mana);
        Assert.Equal(20 - damage, game.State.Player(P1).Life);
    }

    [Fact]
    public void HeraldOfAnafenzaMakesAWarriorWhenItOutlasts()
    {
        var game = Fresh();
        var herald = Put(game, Cards.Named("Herald of Anafenza"), 0);
        Lands(game, "Plains", "Plains", "Plains");
        Settle(game);
        Activate(game, herald, P0);
        Assert.Equal(1, game.State.Object(herald).CountersOf("+1/+1"));
        Assert.Contains(game.State.Battlefield, x => x.IsToken && x.Card.Subtypes.Contains("Warrior"));
    }

    [Fact]
    public void ElrondDrawsOnlyOnceEachTurn()
    {
        var game = Fresh();
        Put(game, Cards.Named("Elrond, Moon-Reader"), 0);
        var dragon = Put(game, Cards.Named("Shivan Dragon"), 0);
        Lands(game, "Mountain", "Mountain");
        Settle(game);
        var hand = game.State.Player(P0).Hand.Count;
        Activate(game, dragon, P0);
        Activate(game, dragon, P0);
        Assert.Equal(hand + 1, game.State.Player(P0).Hand.Count);
    }

    [Fact]
    public void WayOfTheParadoxGainsOnALoyaltyAbility()
    {
        var game = Fresh();
        Put(game, Cards.Named("Way of the Paradox"), 0);
        var walker = Put(game, Cards.Named("Ajani Unrelenting"), 0);
        Settle(game);
        Activate(game, walker, P0);
        Assert.True(game.State.Player(P0).Life >= 21);
    }
}
