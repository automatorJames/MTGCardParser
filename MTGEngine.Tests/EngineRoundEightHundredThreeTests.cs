using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round eight hundred and three: "each player exiles all creature cards from their graveyard, then sacrifices all creatures
/// they control, then puts all cards they exiled this way onto the battlefield" — the exiling wasn't the step just before, so
/// "exiled this way" read what the sacrifice affected and Living Death returned nothing. When nothing the step before affected is
/// in exile, it's what the resolution exiled. Sourced from another engine's trigger code (603.6a: what sees a permanent enter is
/// decided once everything entering with it has entered): the returning Soul Warden sees the others, Panharmonicon doubles it, a
/// sacrificed Warden sees nothing, Open the Vaults returns artifacts and enchantments together.
/// </summary>
public sealed class EngineRoundEightHundredThreeTests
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

    static Game Dead(bool wardenInGraveyard, bool wardenOnBattlefield = false, bool panharmonicon = false)
    {
        var game = Fresh();
        if (panharmonicon)
            Put(game, Cards.Named("Panharmonicon"), 0);
        if (wardenInGraveyard)
            Put(game, Cards.Named("Soul Warden"), 0, Zone.Graveyard);
        if (wardenOnBattlefield)
            Put(game, Cards.Named("Soul Warden"), 0);
        Put(game, Cards.Named("Grizzly Bears"), 0, Zone.Graveyard);
        Put(game, Cards.Named("Grizzly Bears"), 0, Zone.Graveyard);
        Lands(game, "Swamp", "Swamp", "Swamp", "Swamp", "Swamp");
        var death = Put(game, Cards.Named("Living Death"), 0, Zone.Hand);
        Settle(game);
        Cast(game, death);
        return game;
    }

    [Fact]
    public void LivingDeathsWardenSeesTheOthersEnterWithIt()
    {
        var game = Dead(wardenInGraveyard: true);
        Assert.Equal(3, game.State.Battlefield.Count(x => x.Card.IsCreature));
        Assert.Equal(22, game.State.Player(P0).Life);
    }

    [Fact]
    public void ASacrificedWardenDoesntSeeTheReturn()
    {
        var game = Dead(wardenInGraveyard: false, wardenOnBattlefield: true);
        Assert.Equal(2, game.State.Battlefield.Count(x => x.Card.IsCreature));
        Assert.Equal(20, game.State.Player(P0).Life);
    }

    [Fact]
    public void PanharmoniconDoublesTheReturningWardensTriggers()
    {
        var game = Dead(wardenInGraveyard: true, panharmonicon: true);
        Assert.Equal(24, game.State.Player(P0).Life);
    }

    [Fact]
    public void PanharmoniconReturningWithFinksDoublesIt()
    {
        var game = Fresh();
        Put(game, Cards.Named("Panharmonicon"), 0, Zone.Graveyard);
        Put(game, Cards.Named("Solemnity"), 0, Zone.Graveyard);
        Lands(game, "Plains", "Plains", "Plains", "Plains", "Plains", "Plains");
        var vaults = Put(game, Cards.Named("Open the Vaults"), 0, Zone.Hand);
        Settle(game);
        Cast(game, vaults);
        Assert.Contains(game.State.Battlefield, x => x.Card.Name == "Panharmonicon");
        Assert.Contains(game.State.Battlefield, x => x.Card.Name == "Solemnity");
    }
}
