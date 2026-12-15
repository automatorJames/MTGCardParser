using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round eight hundred and forty-seven: an instant's or sorcery's own trigger — "whenever a creature dies this turn, you gain 1
/// life" (Death Frenzy), "when you discard a nonland card this way, …" (Glacial Dragonhunt) — is set up by the spell as it resolves
/// (`CardDefinition.DelayedThisTurn`); as an ability of a card never on the battlefield it had never triggered. False Memories, Burn Away
/// probes.
/// </summary>
public sealed class EngineRoundEightHundredFortySevenTests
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
    public void DeathFrenzyGainsALifeForEachCreatureThatDiesThisTurn()
    {
        var game = Fresh();
        Put(game, Creature("A", "{1}", 2, 2, "Human"), 0);
        Put(game, Creature("B", "{1}", 1, 1, "Human"), 1);
        Put(game, Creature("C", "{1}", 4, 4, "Human"), 1);
        Lands(game, "Swamp", "Swamp", "Swamp", "Forest", "Forest");
        var frenzy = Put(game, Cards.Named("Death Frenzy"), 0, Zone.Hand);
        Settle(game);
        Cast(game, frenzy);
        Settle(game);
        Assert.Equal(22, game.State.Player(P0).Life);
        // Later this turn, another death: one more.
        game.DealDamage(null, TargetRef.Of(game.State.Battlefield.First(x => x.Card.Name == "C").Id), 5, combat: false);
        Settle(game);
        Assert.Equal(23, game.State.Player(P0).Life);
    }

    [Fact]
    public void FalseMemoriesExilesSevenAtTheNextEndStep()
    {
        var game = Fresh();
        Lands(game, "Island", "Island");
        for (var i = 0; i < 10; i++)
            Put(game, Cards.Basic("Island"), 0, Zone.Library);
        var memories = Put(game, Cards.Named("False Memories"), 0, Zone.Hand);
        Settle(game);
        Cast(game, memories);
        Settle(game);
        Assert.Equal(8, game.State.Player(P0).Graveyard.Count);
        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);
        Assert.Single(game.State.Player(P0).Graveyard);
    }

    [Theory]
    [InlineData(4, true)]
    [InlineData(8, false)]
    public void BurnAwayExilesTheGraveyardOnlyIfTheCreatureDies(int toughness, bool dies)
    {
        var (game, aim) = Aimed();
        var target = Put(game, Creature("T", "{1}", 1, toughness, "Human"), 1);
        var old = Put(game, Creature("Old", "{1}", 1, 1, "Human"), 1, Zone.Graveyard);
        Lands(game, "Mountain", "Mountain", "Mountain", "Mountain", "Mountain");
        var burn = Put(game, Cards.Named("Burn Away"), 0, Zone.Hand);
        Settle(game);
        aim.Wanted = [TargetRef.Of(target)];
        Cast(game, burn);
        Settle(game);
        Assert.Equal(dies ? Zone.Exile : Zone.Graveyard, game.State.Object(old).Zone);
    }

    [Theory]
    [InlineData(true, 3)]
    [InlineData(false, 0)]
    public void GlacialDragonhuntDealsDamageForANonlandDiscard(bool nonland, int damage)
    {
        var (game, aim) = Aimed();
        var target = Put(game, Creature("T", "{1}", 1, 5, "Human"), 1);
        Lands(game, "Island", "Mountain");
        var hunt = Put(game, Cards.Named("Glacial Dragonhunt"), 0, Zone.Hand);
        var fodder = Put(game, nonland ? Creature("F", "{2}", 2, 2, "Human") : Cards.Basic("Plains"), 0, Zone.Hand);
        Settle(game);
        aim.Wanted = [TargetRef.Of(fodder), TargetRef.Of(target)];
        Cast(game, hunt);
        Settle(game);
        Assert.Equal(Zone.Graveyard, game.State.Object(fodder).Zone);
        Assert.Equal(damage, game.State.Object(target).Damage);
    }
}
