using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round eight hundred and one: a token that has left the battlefield can't move to another zone or come back (111.8) —
/// Cloudshift on a token returned it. Probes sourced from the special cases another engine's zone-change and replacement code
/// guards, all passing and kept: an entering permanent is judged as it would be on the battlefield (614.12, Opalescence under
/// Thalia), Blind Obedience, a stolen creature dies into its owner's graveyard, Anointed Procession doubles made tokens but not a
/// copied creature spell that resolves into one (111.11).
/// </summary>
public sealed class EngineRoundEightHundredOneTests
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
        Lands(game, "Island", "Island", "Island", "Island", "Island");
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

    [Fact]
    public void UnderOpalescenceAnEnchantmentEntersTappedUnderThalia()
    {
        var game = Fresh();
        Put(game, Cards.Named("Thalia, Heretic Cathar"), 1);
        Put(game, Cards.Named("Opalescence"), 0);
        Settle(game);
        var solemnity = Put(game, Cards.Named("Solemnity"), 0);
        Settle(game);
        Assert.True(game.State.Object(solemnity).Tapped);
    }

    [Fact]
    public void WithoutOpalescenceAnEnchantmentEntersUntapped()
    {
        var game = Fresh();
        Put(game, Cards.Named("Thalia, Heretic Cathar"), 1);
        var solemnity = Put(game, Cards.Named("Solemnity"), 0);
        Settle(game);
        Assert.False(game.State.Object(solemnity).Tapped);
    }

    [Fact]
    public void ThaliaTapsCreaturesAndNonbasicLandsButNotBasics()
    {
        var game = Fresh();
        Put(game, Cards.Named("Thalia, Heretic Cathar"), 1);
        var bear = Bear(game, 0);
        var urborg = Put(game, Cards.Named("Urborg, Tomb of Yawgmoth"), 0);
        var swamp = Put(game, Cards.Basic("Swamp"), 0);
        Settle(game);
        Assert.True(game.State.Object(bear).Tapped);
        Assert.True(game.State.Object(urborg).Tapped);
        Assert.False(game.State.Object(swamp).Tapped);
    }

    [Fact]
    public void ThaliaDoesntTapItsOwnSide()
    {
        var game = Fresh();
        Put(game, Cards.Named("Thalia, Heretic Cathar"), 1);
        var bear = Bear(game, 1);
        Settle(game);
        Assert.False(game.State.Object(bear).Tapped);
    }

    [Fact]
    public void BlindObedienceTapsAnArtifactEnteringForTheOpponent()
    {
        var game = Fresh();
        Put(game, Cards.Named("Blind Obedience"), 1);
        var orb = Put(game, Cards.Named("Torpor Orb"), 0);
        Settle(game);
        Assert.True(game.State.Object(orb).Tapped);
    }

    [Fact]
    public void ABlinkedTokenDoesntComeBack()
    {
        var (game, aim) = Aimed();
        var token = Put(game, Cards.Named("Kitchen Finks") with { IsToken = true }, 0);
        CastAt(game, aim, "Cloudshift", token, "Plains");
        Assert.DoesNotContain(game.State.Battlefield, x => x.Card.Name == "Kitchen Finks");
    }

    [Fact]
    public void AStolenCreatureDiesIntoItsOwnersGraveyard()
    {
        var (game, aim) = Aimed();
        var bear = Bear(game, 1);
        CastAt(game, aim, "Control Magic", bear, "Island", "Island", "Island", "Island");
        Assert.Equal(P0, game.State.Object(bear).Controller);
        game.Destroy(bear);
        Settle(game);
        Assert.Contains(bear, game.State.Player(P1).Graveyard);
        Assert.DoesNotContain(bear, game.State.Player(P0).Graveyard);
    }

    [Fact]
    public void AnointedProcessionDoublesMadeTokens()
    {
        var game = Fresh();
        Put(game, Cards.Named("Anointed Procession"), 0);
        Lands(game, "Plains", "Plains");
        var alarm = Put(game, Cards.Named("Raise the Alarm"), 0, Zone.Hand);
        Settle(game);
        Cast(game, alarm);
        Assert.Equal(4, game.State.Battlefield.Count(x => x.IsToken));
    }

    [Fact]
    public void ACopiedCreatureSpellBecomesATokenThatIsntCreated()
    {
        var game = Fresh();
        Put(game, Cards.Named("Anointed Procession"), 0);
        Lands(game, "Forest", "Forest", "Forest", "Island");
        var finks = Put(game, Cards.Named("Grizzly Bears"), 0, Zone.Hand);
        var major = Put(game, Cards.Named("Double Major"), 0, Zone.Hand);
        Settle(game);
        Begin(game, finks);
        Begin(game, major);
        Settle(game);
        // 111.11: the copy resolves into a token, not "created", so Anointed Procession doesn't double it.
        Assert.Equal(1, game.State.Battlefield.Count(x => x.IsToken && x.Card.Name == "Grizzly Bears"));
        Assert.Equal(2, game.State.Battlefield.Count(x => x.Card.Name == "Grizzly Bears"));
    }
}
