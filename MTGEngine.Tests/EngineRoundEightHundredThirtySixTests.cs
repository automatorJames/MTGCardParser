using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round eight hundred and thirty-six: listed subtypes of different kinds of permanent are either of them — "Aura and Equipment
/// spells" had wanted both, so Sigarda's Aid granted no flash and Danitha Capashen reduced nothing; Push the Limit's "Mount and Vehicle
/// cards", Depala's "Dwarf and Vehicle cards" likewise.
/// </summary>
public sealed class EngineRoundEightHundredThirtySixTests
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
    [InlineData("Rancor", true, true)]
    [InlineData("Bonesplitter", true, true)]
    [InlineData("Rancor", false, false)]
    public void SigardasAidLetsAurasAndEquipmentBeCastAtInstantSpeed(string card, bool aid, bool castable)
    {
        var game = Fresh();
        if (aid)
            Put(game, Cards.Named("Sigarda's Aid"), 0);
        Put(game, Creature("Bear", "{1}{G}", 2, 2, "Bear"), 0);
        Lands(game, "Forest", "Forest");
        var spell = Put(game, Cards.Named(card), 0, Zone.Hand);
        game.Emit(new TurnBegan(2, P1));
        game.Emit(new StepBegan(Step.Main1, P1));
        game.Emit(new PriorityGiven(P0));
        Assert.Equal(castable, game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == spell));
    }

    [Fact]
    public void SigardasAidAttachesAnEquipmentAsItEnters()
    {
        var (game, aim) = Aimed();
        Put(game, Cards.Named("Sigarda's Aid"), 0);
        var bear = Put(game, Creature("Bear", "{1}{G}", 2, 2, "Bear"), 0);
        Lands(game, "Forest");
        var splitter = Put(game, Cards.Named("Bonesplitter"), 0, Zone.Hand);
        Settle(game);
        aim.Wanted = [TargetRef.Of(bear)];
        Cast(game, splitter);
        Settle(game);
        Assert.Equal(bear, game.State.Object(splitter).AttachedTo);
        Assert.Equal(4, Of(game, bear).Power);
    }

    [Theory]
    [InlineData("Rancor", true)]
    [InlineData("Bonesplitter", true)]
    [InlineData("Grizzly Bears", false)]
    public void DanithaMakesAurasAndEquipmentCheaper(string card, bool cheaper)
    {
        var game = Fresh();
        Put(game, Cards.Named("Danitha Capashen, Paragon"), 0);
        Lands(game, "Forest");
        var spell = Put(game, card == "Grizzly Bears" ? Creature("Grizzly Bears", "{1}{G}", 2, 2, "Bear") : Cards.Named(card), 0, Zone.Hand);
        Settle(game);
        // Rancor {G} stays {G}; Bonesplitter {1} becomes free; the Bears' {1}{G} doesn't fit one Forest.
        var castable = game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == spell);
        Assert.Equal(cheaper || card == "Rancor", castable);
        if (card == "Bonesplitter")
        {
            game.Emit(new Tapped(game.State.Battlefield.First(x => x.Card.Name == "Forest").Id));
            Assert.Contains(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == spell);
        }
    }

    [Fact]
    public void PushTheLimitReturnsMountsAndVehiclesButNotOtherCreatures()
    {
        var (game, aim) = Aimed();
        var copter = Put(game, Cards.Named("Smuggler's Copter"), 0, Zone.Graveyard);
        var bear = Put(game, Creature("Bear", "{1}{G}", 2, 2, "Bear"), 0, Zone.Graveyard);
        Lands(game, "Mountain", "Mountain", "Mountain", "Mountain", "Mountain", "Mountain", "Mountain");
        var push = Put(game, Cards.Named("Push the Limit"), 0, Zone.Hand);
        Settle(game);
        Cast(game, push);
        Settle(game);
        Assert.Equal(Zone.Battlefield, game.State.Object(copter).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(bear).Zone);
    }
}
