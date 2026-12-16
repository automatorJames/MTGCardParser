using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round eight hundred and forty-five: "{G}: Choose one. Activate only once each turn." — the line's activation limits came
/// between the ability and its modes, so `Modal.Rewrite` found no modes and Skinshifter (and Triassic Egg) did nothing; the limits now
/// stay after the modal ability. Ring of Xathrid and Rise of the Hobgoblins probes (the wide run's do-nothing resolutions, fine).
/// </summary>
public sealed class EngineRoundEightHundredFortyFiveTests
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

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RingOfXathridRegeneratesTheEquippedCreature(bool regenerate)
    {
        var game = Fresh();
        var ring = Put(game, Cards.Named("Ring of Xathrid"), 0);
        var bear = Put(game, Creature("Bear", "{1}{G}", 2, 2, "Bear"), 0);
        game.Emit(new Attached(ring, bear));
        Lands(game, "Swamp", "Swamp");
        Settle(game);
        if (regenerate)
        {
            game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == ring && x.Text.Contains("regenerate", StringComparison.OrdinalIgnoreCase)), P0);
            Settle(game);
        }
        game.Destroy(bear);
        Settle(game);
        Assert.Equal(regenerate ? Zone.Battlefield : Zone.Graveyard, game.State.Object(bear).Zone);
    }

    [Theory]
    [InlineData("Black", 1)]
    [InlineData("Green", 0)]
    public void RingOfXathridGrowsABlackCreatureEachUpkeep(string color, int counters)
    {
        var game = Fresh();
        var ring = Put(game, Cards.Named("Ring of Xathrid"), 0);
        var creature = Put(game, Creature("C", color == "Black" ? "{1}{B}" : "{1}{G}", 2, 2, "Human"), 0);
        game.Emit(new Attached(ring, creature));
        game.Emit(new TurnBegan(3, P0));
        game.Emit(new StepBegan(Step.Upkeep, P0));
        Settle(game);
        Assert.Equal(counters, game.State.Object(creature).CountersOf("+1/+1"));
    }

    [Fact]
    public void RiseOfTheHobgoblinsGivesRedAndWhiteCreaturesFirstStrike()
    {
        var game = Fresh();
        var rise = Put(game, Cards.Named("Rise of the Hobgoblins"), 0);
        var red = Put(game, Creature("Red", "{1}{R}", 2, 2, "Goblin"), 0);
        var white = Put(game, Creature("White", "{1}{W}", 2, 2, "Soldier"), 0);
        var green = Put(game, Creature("Green", "{1}{G}", 2, 2, "Bear"), 0);
        var theirs = Put(game, Creature("Theirs", "{1}{R}", 2, 2, "Goblin"), 1);
        // Its "enters, you may pay {x}" trigger resolves before there's mana to pay with.
        Settle(game);
        Lands(game, "Mountain");
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == rise), P0);
        Settle(game);
        Assert.True(Of(game, red).HasKeyword("First Strike") || Of(game, red).HasKeyword("FirstStrike"));
        Assert.True(Of(game, white).HasKeyword("First Strike") || Of(game, white).HasKeyword("FirstStrike"));
        Assert.False(Of(game, green).HasKeyword("First Strike") || Of(game, green).HasKeyword("FirstStrike"));
        Assert.False(Of(game, theirs).HasKeyword("First Strike") || Of(game, theirs).HasKeyword("FirstStrike"));
    }

    sealed class ModePicker(int mode) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseOne => new DecisionResponse(mode),
                ChooseAction => DecisionResponse.Pass,
                YesNo => new DecisionResponse(Yes: true),
                _ => new DecisionResponse(),
            };
    }

    [Theory]
    [InlineData(0, "Rhino", 4, 4, "Trample")]
    [InlineData(1, "Bird", 2, 2, "Flying")]
    [InlineData(2, "Plant", 0, 8, null)]
    public void SkinshifterBecomesTheChosenForm(int mode, string type, int power, int toughness, string keyword)
    {
        var game = Started(new ModePicker(mode));
        var shifter = Put(game, Cards.Named("Skinshifter"), 0);
        Lands(game, "Forest", "Forest");
        Settle(game);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == shifter), P0);
        Settle(game);
        var traits = Of(game, shifter);
        Assert.Equal((power, toughness), (traits.Power, traits.Toughness));
        Assert.Contains(type, traits.Subtypes);
        if (keyword is not null)
            Assert.True(traits.HasKeyword(keyword));
        // "Activate only once each turn": still in force.
        Assert.DoesNotContain(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == shifter);
    }
}
