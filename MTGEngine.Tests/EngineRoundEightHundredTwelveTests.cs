using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round eight hundred and twelve: "{this}" in what a permanent gives. In "equipped creature has "{t}, sacrifice {this}:
/// {this} deals 2 damage to any target."" both lowered as Self, the creature: Blazing Torch sacrificed the creature.
/// `SelfReferenceRepair.GranterSelf` makes a quote's "{this}" the giver ("#granter"), "this creature" staying the holder, matched in
/// order where a quote has both (Sunfire Torch); 18 cards. Costs on the giver (`Game.NamedObject`: sacrifice, remove counters, tap)
/// are paid from it. `GrantedTail` also reaches a quote inside a pump or a label (Heliod's Punishment, Spare Dagger), never folding
/// a cost rule ("this ability costs {x} less").
/// </summary>
public sealed class EngineRoundEightHundredTwelveTests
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

    [Fact]
    public void HeliodsPunishmentGoesWhenItsLastTaskCounterIsRemoved()
    {
        var game = Fresh();
        var bear = Bear(game, 0);
        var punishment = Put(game, Cards.Named("Heliod's Punishment"), 0);
        game.Emit(new Attached(punishment, bear, null));
        game.Emit(new CountersChanged(punishment, "task", 2 - game.State.Object(punishment).CountersOf("task")));
        Settle(game);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == bear), P0);
        Settle(game);
        Assert.Equal(1, game.State.Object(punishment).CountersOf("task"));
        Assert.Equal(Zone.Battlefield, game.State.Object(punishment).Zone);
        game.Emit(new Untapped(bear));
        Settle(game);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == bear), P0);
        Settle(game);
        Assert.Equal(Zone.Graveyard, game.State.Object(punishment).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(bear).Zone);
    }

    static ObjectId Equip(Game game, string name, ObjectId on)
    {
        var equipment = Put(game, Cards.Named(name), 0);
        game.Emit(new Attached(equipment, on, null));
        Settle(game);
        return equipment;
    }

    [Fact]
    public void BlazingTorchSacrificesItselfNotTheCreature()
    {
        var (game, aim) = Aimed();
        var bear = Bear(game, 0);
        var torch = Equip(game, "Blazing Torch", bear);
        aim.Wanted = [TargetRef.Of(P1)];
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == bear), P0);
        Settle(game);
        Assert.Equal(Zone.Graveyard, game.State.Object(torch).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(bear).Zone);
        Assert.Equal(18, game.State.Player(P1).Life);
    }

    [Fact]
    public void RazorBoomerangDealsItsDamageAndGoesBackToHand()
    {
        var (game, aim) = Aimed();
        var bear = Bear(game, 0);
        var boomerang = Equip(game, "Razor Boomerang", bear);
        aim.Wanted = [TargetRef.Of(P1)];
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == bear), P0);
        Settle(game);
        Assert.Equal(Zone.Hand, game.State.Object(boomerang).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(bear).Zone);
        Assert.Equal(19, game.State.Player(P1).Life);
    }

    [Fact]
    public void RakdosRiteknifePutsItsBloodCounterOnItself()
    {
        var game = Fresh();
        var bear = Bear(game, 0);
        Bear(game, 0);
        var knife = Equip(game, "Rakdos Riteknife", bear);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == bear), P0);
        Settle(game);
        Assert.Equal(1, game.State.Object(knife).CountersOf("blood"));
        Assert.Equal(0, game.State.Object(bear).CountersOf("blood"));
    }
}
