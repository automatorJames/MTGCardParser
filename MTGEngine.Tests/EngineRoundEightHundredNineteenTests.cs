using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round eight hundred and nineteen: triggered mana abilities (605.1b) — "whenever a land is tapped for mana, … adds an
/// additional {g}" (Mana Flare, Wild Growth, Vernal Bloom, Utopia Sprawl, Crypt Ghast, 35 cards) — resolve as the mana ability that
/// set them off does, not on the stack (605.4a); the mana is the tapping player's; and payment counts on the mana of set kinds they add.
/// </summary>
public sealed class EngineRoundEightHundredNineteenTests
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
    public void ManaFlareMakesAForestTapForTwo()
    {
        var game = Fresh();
        Put(game, Cards.Named("Mana Flare"), 1);
        Put(game, Cards.Basic("Forest"), 0);
        Assert.True(Castable(game, "{1}{G}"));
        Assert.False(Castable(game, "{2}{G}"));
    }

    [Fact]
    public void ManaReflectionAndManaFlareMakeThree()
    {
        var game = Fresh();
        Put(game, Cards.Named("Mana Flare"), 1);
        Put(game, Cards.Named("Mana Reflection"), 0);
        Put(game, Cards.Basic("Forest"), 0);
        Assert.True(Castable(game, "{2}{G}"));
        Assert.False(Castable(game, "{3}{G}"));
    }

    [Fact]
    public void VernalBloomAddsGreenToForestsOnly()
    {
        var game = Fresh();
        Put(game, Cards.Named("Vernal Bloom"), 1);
        Put(game, Cards.Basic("Forest"), 0);
        Assert.True(Castable(game, "{G}{G}"));
        var other = Fresh();
        Put(other, Cards.Named("Vernal Bloom"), 1);
        Put(other, Cards.Basic("Mountain"), 0);
        Assert.False(Castable(other, "{1}{R}"));
    }

    [Fact]
    public void UtopiaSprawlAddsItsChosenColor()
    {
        var (game, aim) = Aimed();
        var forest = Put(game, Cards.Basic("Forest"), 0);
        aim.Choice = ["Blue"];
        aim.Wanted = [TargetRef.Of(forest)];
        Lands(game, "Forest");
        var sprawl = Put(game, Cards.Named("Utopia Sprawl"), 0, Zone.Hand);
        Settle(game);
        Cast(game, sprawl);
        Assert.Equal(forest, game.State.Object(sprawl).AttachedTo);
        game.Emit(new Untapped(forest));
        foreach (var land in game.State.Battlefield.Where(x => x.Id != forest && x.Card.Name == "Forest").ToList())
            game.MoveToZone(land.Id, Zone.Exile);
        Assert.Equal("Blue", game.State.Object(sprawl).Chosen("Color"));
        Assert.True(Castable(game, "{G}{U}"));
        Assert.False(Castable(game, "{G}{R}"));
    }

    [Fact]
    public void Sanity()
    {
        var game = Fresh();
        Put(game, Cards.Basic("Forest"), 0);
        Assert.True(Castable(game, "{G}"), "G");
        Assert.True(Castable(game, "{G}"), "G again");
        var other = Fresh();
        Put(other, Cards.Named("Mana Reflection"), 0);
        Put(other, Cards.Basic("Forest"), 0);
        Assert.True(Castable(other, "{1}{G}"), "reflection");
    }

    [Fact]
    public void WildGrowthsManaPaysAsTheLandIsTapped()
    {
        var game = Fresh();
        var forest = Put(game, Cards.Basic("Forest"), 0);
        var growth = Put(game, Cards.Named("Wild Growth"), 0);
        game.Emit(new Attached(growth, forest, null));
        var bear = Put(game, Creature("Bear", "{1}{G}", 2, 2, "Bear"), 0, Zone.Hand);
        Settle(game);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == bear), P0);
        Assert.Equal(0, game.State.Player(P0).Pool.Total);
        Assert.Single(game.State.Stack);
        Settle(game);
        Assert.Equal(Zone.Battlefield, game.State.Object(bear).Zone);
    }

    [Fact]
    public void AnOpponentsVernalBloomGivesTheManaToWhoeverTapsTheForest()
    {
        var game = Fresh();
        Put(game, Cards.Named("Vernal Bloom"), 1);
        Put(game, Cards.Basic("Forest"), 0);
        var bear = Put(game, Creature("Bear", "{1}{G}", 2, 2, "Bear"), 0, Zone.Hand);
        Settle(game);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == bear), P0);
        Assert.Equal(0, game.State.Player(P0).Pool.Total);
        Assert.Equal(0, game.State.Player(P1).Pool.Total);
        Assert.Single(game.State.Stack);
    }

    [Fact]
    public void AnOpponentsCryptGhastDoesNothingForYourSwamps()
    {
        var game = Fresh();
        Put(game, Cards.Named("Crypt Ghast"), 1);
        Put(game, Cards.Basic("Swamp"), 0);
        Assert.False(Castable(game, "{1}{B}"));
        var own = Fresh();
        Put(own, Cards.Named("Crypt Ghast"), 0);
        Put(own, Cards.Basic("Swamp"), 0);
        Assert.True(Castable(own, "{1}{B}"));
    }

    [Fact]
    public void FertileGroundsColorIsChosenAsItResolvesAndFloats()
    {
        var game = Fresh();
        var forest = Put(game, Cards.Basic("Forest"), 0);
        var ground = Put(game, Cards.Named("Fertile Ground"), 0);
        game.Emit(new Attached(ground, forest, null));
        var elf = Put(game, Creature("Elf", "{G}", 1, 1, "Elf"), 0, Zone.Hand);
        Settle(game);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == elf), P0);
        Assert.Equal(1, game.State.Player(P0).Pool.Total);
        Assert.Single(game.State.Stack);
    }
}
