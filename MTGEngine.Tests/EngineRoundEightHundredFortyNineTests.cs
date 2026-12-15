using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round eight hundred and forty-nine: "• … deals 4 damage to target creature. If that creature would die this turn, exile it
/// instead." — the rider is folded into the mode (`ReplacementRiders.WithRider`); as an ability of its own it ended the run of modes and
/// the ones after were lost (Agate Assault, Gnashing of Teeth, Suplex, Pinecone Strike, Brutal Expulsion). Glissa probes.
/// </summary>
public sealed class EngineRoundEightHundredFortyNineTests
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

    sealed class ModePicker(int mode) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseOne one when one.Prompt.Contains("mode", StringComparison.OrdinalIgnoreCase) => new DecisionResponse(mode),
                ChooseOne => new DecisionResponse(0),
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Where(x => !x.IsPlayer || x.Player != new PlayerId(0)).Take(Math.Max(1, targets.Min))),
                ChooseAction => DecisionResponse.Pass,
                YesNo => new DecisionResponse(Yes: true),
                _ => new DecisionResponse(),
            };
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void AgateAssaultsModes(int mode)
    {
        var game = Started(new ModePicker(mode));
        var bear = Put(game, Creature("Bear", "{1}{G}", 2, 2, "Bear"), 1);
        var artifact = Put(game, Cards.Named("Ornithopter"), 1);
        Lands(game, "Mountain", "Mountain", "Mountain");
        var assault = Put(game, Cards.Named("Agate Assault"), 0, Zone.Hand);
        Settle(game);
        Cast(game, assault);
        Settle(game);
        if (mode == 0)
            Assert.Equal(Zone.Exile, game.State.Object(bear).Zone);
        else
        {
            Assert.Equal(Zone.Exile, game.State.Object(artifact).Zone);
            Assert.Equal(Zone.Battlefield, game.State.Object(bear).Zone);
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void GnashingOfTeethsModes(int mode)
    {
        var game = Started(new ModePicker(mode));
        var big = Put(game, Creature("Big", "{3}", 5, 5, "Giant"), 1);
        var small = Put(game, Creature("Small", "{1}", 1, 1, "Human"), 1);
        Lands(game, "Swamp", "Swamp", "Swamp");
        var gnash = Put(game, Cards.Named("Gnashing of Teeth"), 0, Zone.Hand);
        Settle(game);
        Cast(game, gnash);
        Settle(game);
        if (mode == 0)
            Assert.Equal(Zone.Exile, game.State.Object(game.State.Object(big).Zone == Zone.Exile ? big : small).Zone);
        else
        {
            Assert.Equal(Zone.Graveyard, game.State.Object(small).Zone);
            Assert.Equal(4, Of(game, big).Power);
        }
    }

    [Fact]
    public void GlissaIsItselfAndNotAZeroZeroArtifact()
    {
        var game = Fresh();
        var glissa = Put(game, Cards.Named("Glissa, Herald of Predation"), 0);
        Settle(game);
        Assert.Equal(Zone.Battlefield, game.State.Object(glissa).Zone);
        var traits = Of(game, glissa);
        Assert.Equal((3, 5), (traits.Power, traits.Toughness));
        Assert.DoesNotContain("Artifact", traits.Types);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void GlissasModesAtTheBeginningOfCombat(int mode)
    {
        var game = Started(new ModePicker(mode));
        var glissa = Put(game, Cards.Named("Glissa, Herald of Predation"), 0);
        game.Emit(new StepBegan(Step.BeginCombat, P0));
        Settle(game);
        if (mode == 0)
            Assert.Equal(2, game.State.Battlefield.Count(x => x.IsToken && x.Controller == P0));
        else
            Assert.True(Of(game, glissa).HasKeyword("Deathtouch"));
    }
}
