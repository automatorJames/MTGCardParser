using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round eight hundred and twenty-three: "that player adds" on a phase or cast trigger is that player's mana (Eladamri's Vineyard
/// on the opponent's turn, Tangleroot for the caster); triggered mana abilities with more than mana in them (Overabundance) or set off
/// by the mana made (Gauntlet of Power, Caged Sun) resolve at once too, and payment counts on them; Marsh Viper poisons whom it hit.
/// </summary>
public sealed class EngineRoundEightHundredTwentyThreeTests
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
    public void MuseVesselLetsYouCastTheExiledCard()
    {
        var (game, aim) = Aimed();
        var vessel = Put(game, Cards.Named("Muse Vessel"), 0);
        Lands(game, "Forest", "Forest", "Forest", "Forest", "Forest", "Forest");
        var bear = Put(game, Creature("Bear", "{1}{G}", 2, 2, "Bear"), 1, Zone.Hand);
        Settle(game);
        aim.Wanted = [TargetRef.Of(P1)];
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == vessel && x.Index == 0), P0);
        Settle(game);
        Assert.Equal(Zone.Exile, game.State.Object(bear).Zone);
        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == bear);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == vessel && x.Index != 0), P0);
        Settle(game);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == bear), P0);
        Settle(game);
        Assert.Equal(Zone.Battlefield, game.State.Object(bear).Zone);
        Assert.Equal(P0, game.State.Object(bear).Controller);
    }

    [Fact]
    public void EladamrisVineyardGivesTheActivePlayerTheMana()
    {
        var game = Fresh();
        Put(game, Cards.Named("Eladamri's Vineyard"), 0);
        Settle(game);
        game.Emit(new TurnBegan(2, P1));
        game.Emit(new StepBegan(Step.Main1, P1));
        Settle(game);
        Assert.Equal(2, game.State.Player(P1).Pool.Total);
        Assert.Equal(0, game.State.Player(P0).Pool.Total);
    }

    [Fact]
    public void TanglerootGivesTheCasterTheMana()
    {
        var game = Fresh();
        Put(game, Cards.Named("Tangleroot"), 1);
        Lands(game, "Forest", "Forest");
        var bear = Put(game, Creature("Bear", "{1}{G}", 2, 2, "Bear"), 0, Zone.Hand);
        Settle(game);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == bear), P0);
        game.ResolveStack();
        var mine = game.State.Player(P0).Pool.Total;
        var theirs = game.State.Player(P1).Pool.Total;
        Assert.Equal((1, 0), (mine, theirs));
    }

    [Fact]
    public void MarshViperPoisonsThePlayerItHits()
    {
        var game = Fresh();
        var viper = Put(game, Cards.Named("Marsh Viper"), 0);
        game.DealDamage(viper, TargetRef.Of(P1), 1, combat: true);
        Settle(game);
        Assert.Equal(2, game.State.Player(P1).Poison);
        Assert.Equal(0, game.State.Player(P0).Poison);
    }

    [Fact]
    public void OverabundanceAddsAtOnceAndHurts()
    {
        var game = Fresh();
        Put(game, Cards.Named("Overabundance"), 1);
        Put(game, Cards.Basic("Forest"), 0);
        Assert.True(Castable(game, "{G}{G}"));
        var spell = Put(game, Creature("Ogre", "{G}{G}", 2, 2, "Ogre"), 0, Zone.Hand);
        Settle(game);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        Assert.Single(game.State.Stack);
        Assert.Equal(19, game.State.Player(P0).Life);
    }

    [Theory]
    [InlineData("Green", true)]
    [InlineData("Red", false)]
    public void GauntletOfPowerAddsOnlyForItsColor(string color, bool castable)
    {
        var game = Fresh();
        var gauntlet = Put(game, Cards.Named("Gauntlet of Power"), 0);
        game.Emit(new ChoiceRecorded(gauntlet, "Color", color));
        Put(game, Cards.Basic("Forest"), 0);
        Assert.Equal(castable, Castable(game, "{G}{G}"));
    }

    [Fact]
    public void CagedSunsManaResolvesAtOnceAndPays()
    {
        var game = Fresh();
        var sun = Put(game, Cards.Named("Caged Sun"), 0);
        game.Emit(new ChoiceRecorded(sun, "Color", "Green"));
        Put(game, Cards.Basic("Forest"), 0);
        Put(game, Cards.Basic("Mountain"), 0);
        Assert.True(Castable(game, "{1}{G}{R}"));
        Assert.False(Castable(game, "{1}{R}{R}"));
        var spell = Put(game, Creature("Ogre", "{1}{G}{R}", 2, 2, "Ogre"), 0, Zone.Hand);
        Settle(game);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        Assert.Equal(0, game.State.Player(P0).Pool.Total);
        Assert.Single(game.State.Stack);
    }
}
