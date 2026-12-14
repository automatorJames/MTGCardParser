using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred and ninety: "Destroy all creatures. They can't be regenerated" and "destroy target nonartifact,
/// nonblack creature. It can't be regenerated" resolve the second sentence after the first, so a regeneration shield had already
/// saved the creature — Wrath of God and Terror let Drudge Skeletons and River Boa live. A destruction now looks ahead in the
/// resolving item for a "can't be regenerated" naming what it destroys (701.19c). Probes of regeneration (a shield saves, taps,
/// heals and is used up; Doom Blade lets it regenerate; shields end with the turn), indestructible (survives Wrath and lethal
/// damage, not zero toughness) and Pestilence (damage, and its end-step sacrifice only with no creatures) pass and are kept.
/// </summary>
public sealed class EngineRoundSevenHundredNinetyTests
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

    sealed class Aim : IDecisionMaker
    {
        readonly EagerAgent _rest = new();
        public List<TargetRef> Wanted = [];
        public DecisionResponse Decide(GameState state, Decision decision) => decision is ChooseTargets targets
            ? DecisionResponse.Of(targets.Candidates.OrderBy(x => Wanted.IndexOf(x) is var at && at >= 0 ? at : int.MaxValue).Take(targets.Min > 0 ? targets.Min : targets.Max))
            : _rest.Decide(state, decision);
    }

    static (Game Game, Aim Aim) Aimed()
    {
        var aim = new Aim();
        return (Started(aim, new PassiveAgent()), aim);
    }

    static void Begin(Game game, ObjectId card) =>
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card), P0);

    static void Activate(Game game, ObjectId source)
    {
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == source), P0);
        Settle(game);
    }

    static ObjectId Shielded(Game game)
    {
        var skeletons = Put(game, Cards.Named("Drudge Skeletons"), 0);
        Lands(game, "Swamp");
        Settle(game);
        Activate(game, skeletons);
        return skeletons;
    }

    [Fact]
    public void ARegeneratedCreatureSurvivesABoltTapped()
    {
        var (game, aim) = Aimed();
        var skeletons = Shielded(game);
        aim.Wanted = [TargetRef.Of(skeletons)];
        Lands(game, "Mountain");
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Hand);
        Settle(game);
        Cast(game, bolt);
        var after = game.State.Object(skeletons);
        Assert.Equal(Zone.Battlefield, after.Zone);
        Assert.True(after.Tapped);
        Assert.Equal(0, after.Damage);
    }

    [Fact]
    public void ARegenerationShieldIsUsedUp()
    {
        var (game, aim) = Aimed();
        var skeletons = Shielded(game);
        aim.Wanted = [TargetRef.Of(skeletons)];
        Lands(game, "Mountain", "Mountain");
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Hand);
        var second = Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Hand);
        Settle(game);
        Cast(game, bolt);
        Cast(game, second);
        Assert.Equal(Zone.Graveyard, game.State.Object(skeletons).Zone);
    }

    [Fact]
    public void WrathOfGodSaysItCantBeRegenerated()
    {
        var game = Fresh();
        var skeletons = Shielded(game);
        Lands(game, "Plains", "Plains", "Plains", "Plains");
        var wrath = Put(game, Cards.Named("Wrath of God"), 0, Zone.Hand);
        Settle(game);
        Cast(game, wrath);
        Assert.Equal(Zone.Graveyard, game.State.Object(skeletons).Zone);
    }

    [Fact]
    public void TerrorSaysItCantBeRegenerated()
    {
        var (game, aim) = Aimed();
        // (Not the skeletons: they're black.)
        var skeletons = Put(game, Cards.Named("River Boa"), 0);
        Lands(game, "Forest");
        Settle(game);
        Activate(game, skeletons);
        Assert.Equal(1, game.State.Object(skeletons).CountersOf("regeneration-shield"));
        aim.Wanted = [TargetRef.Of(skeletons)];
        Lands(game, "Swamp", "Swamp");
        var terror = Put(game, Cards.Named("Terror"), 0, Zone.Hand);
        Settle(game);
        Cast(game, terror);
        Assert.Equal(Zone.Graveyard, game.State.Object(skeletons).Zone);
    }

    [Fact]
    public void ARegenerationShieldEndsWithTheTurn()
    {
        var game = Fresh();
        var skeletons = Shielded(game);
        Assert.Equal(1, game.State.Object(skeletons).CountersOf("regeneration-shield"));
        game.PlayTurn(P0);
        Assert.Equal(0, game.State.Object(skeletons).CountersOf("regeneration-shield"));
        game.Destroy(skeletons);
        Settle(game);
        Assert.Equal(Zone.Graveyard, game.State.Object(skeletons).Zone);
    }

    [Fact]
    public void IndestructibleSurvivesWrathAndLethalDamage()
    {
        var (game, aim) = Aimed();
        var myr = Put(game, Cards.Named("Darksteel Myr"), 1);
        aim.Wanted = [TargetRef.Of(myr)];
        Lands(game, "Plains", "Plains", "Plains", "Plains", "Mountain");
        var wrath = Put(game, Cards.Named("Wrath of God"), 0, Zone.Hand);
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Hand);
        Settle(game);
        Cast(game, bolt);
        Cast(game, wrath);
        Assert.Equal(Zone.Battlefield, game.State.Object(myr).Zone);
    }

    [Fact]
    public void IndestructibleDiesToZeroToughness()
    {
        var (game, aim) = Aimed();
        var myr = Put(game, Cards.Named("Darksteel Myr"), 1);
        aim.Wanted = [TargetRef.Of(myr)];
        Lands(game, "Swamp");
        var disfigure = Put(game, Cards.Named("Disfigure"), 0, Zone.Hand);
        Settle(game);
        Cast(game, disfigure);
        Assert.Equal(Zone.Graveyard, game.State.Object(myr).Zone);
    }

    [Fact]
    public void PestilenceKillsXOneToughnessCreaturesAndHitsPlayers()
    {
        var game = Fresh();
        var pestilence = Put(game, Cards.Named("Pestilence"), 0);
        var bear = Bear(game, 1);
        Lands(game, "Swamp", "Swamp");
        Settle(game);
        Activate(game, pestilence);
        Assert.Equal(1, game.State.Object(bear).Damage);
        Assert.Equal(19, game.State.Player(P0).Life);
        Assert.Equal(19, game.State.Player(P1).Life);
        Activate(game, pestilence);
        Assert.Equal(Zone.Graveyard, game.State.Object(bear).Zone);
    }

    [Fact]
    public void PestilenceGoesAtTheEndStepWithNoCreatures()
    {
        var game = Fresh();
        var pestilence = Put(game, Cards.Named("Pestilence"), 0);
        game.PlayTurn(P0);
        Assert.Equal(Zone.Graveyard, game.State.Object(pestilence).Zone);
    }

    [Fact]
    public void PestilenceStaysWhileACreatureRemains()
    {
        var game = Fresh();
        var pestilence = Put(game, Cards.Named("Pestilence"), 0);
        Bear(game, 1);
        game.PlayTurn(P0);
        Assert.Equal(Zone.Battlefield, game.State.Object(pestilence).Zone);
    }

    [Fact]
    public void DoomBladeLetsItRegenerate()
    {
        var (game, aim) = Aimed();
        var boa = Put(game, Cards.Named("River Boa"), 0);
        Lands(game, "Forest");
        Settle(game);
        Activate(game, boa);
        aim.Wanted = [TargetRef.Of(boa)];
        Lands(game, "Swamp", "Swamp");
        var blade = Put(game, Cards.Named("Doom Blade"), 0, Zone.Hand);
        Settle(game);
        Cast(game, blade);
        Assert.Equal(Zone.Battlefield, game.State.Object(boa).Zone);
        Assert.True(game.State.Object(boa).Tapped);
    }
}
