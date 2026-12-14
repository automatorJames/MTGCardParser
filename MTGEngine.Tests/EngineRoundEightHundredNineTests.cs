using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round eight hundred and nine: layer probes. Yixlid Jailer ("cards in graveyards lose all abilities") reached no card:
/// statics now reach "cards in [zone]" (`Characteristics.InZone`), and a card that lost its abilities there has no flashback,
/// disturb or graveyard keyword cast of its own. Splinter Twin's token was never exiled: the second sentence of a quoted granted
/// ability lowered as a line of the aura; `SelfReferenceRepair.GrantedTail` folds it back in (18 cards, Quicksilver Dagger's draw
/// among them). Life and Limb and Darksteel Citadel under March of the Machines were right.
/// </summary>
public sealed class EngineRoundEightHundredNineTests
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
    public void LifeAndLimbMakesSaprolingsForestsThatTapForGreen()
    {
        var game = Fresh();
        Put(game, Cards.Named("Life and Limb"), 1);
        var saproling = Put(game, Creature("Saproling", "", 1, 1, "Saproling"), 0);
        var forest = Put(game, Cards.Basic("Forest"), 0);
        var elves = Put(game, Cards.Named("Llanowar Elves"), 0, Zone.Hand);
        Settle(game);
        Assert.Contains("Forest", Of(game, saproling).Subtypes);
        Assert.Contains("Land", Of(game, saproling).Types);
        Assert.Contains("Creature", Of(game, forest).Types);
        Assert.Equal((1, 1), Stats(game, forest));
        Assert.Contains(Color.Green, Of(game, forest).Colors);
        game.Emit(new Tapped(forest));
        Settle(game);
        Assert.Contains(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == elves);
    }

    [Fact]
    public void DarksteelCitadelUnderMarchOfTheMachinesDiesAtZeroToughness()
    {
        var game = Fresh();
        var citadel = Put(game, Cards.Named("Darksteel Citadel"), 0);
        Settle(game);
        Put(game, Cards.Named("March of the Machines"), 1);
        Settle(game);
        Assert.Equal(Zone.Graveyard, game.State.Object(citadel).Zone);
    }

    [Fact]
    public void YixlidJailerTakesFlashbackAway()
    {
        var game = Fresh();
        var twice = Put(game, Cards.Named("Think Twice"), 0, Zone.Graveyard);
        Lands(game, "Island", "Island", "Island");
        Settle(game);
        Assert.Contains(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == twice);
        var jailer = Put(game, Cards.Named("Yixlid Jailer"), 1);
        Settle(game);
        Assert.True(Of(game, twice).LostAbilities, "lost");
        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == twice);
        game.Destroy(jailer);
        Settle(game);
        Assert.Contains(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == twice);
    }

    [Fact]
    public void SplinterTwinMakesAHastyCopyExiledAtEndStep()
    {
        var game = Fresh();
        var goblin = Put(game, Creature("Goblin", "{R}", 1, 1, "Goblin"), 0);
        var twin = Put(game, Cards.Named("Splinter Twin"), 0);
        game.Emit(new Attached(twin, goblin, null));
        Settle(game);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == goblin), P0);
        Settle(game);
        var copy = game.State.Battlefield.Single(x => x.IsToken && x.Card.Name == "Goblin");
        Assert.Contains("Haste", Of(game, copy.Id).Keywords);
        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);
        Assert.DoesNotContain(game.State.Battlefield, x => x.IsToken);
    }

    [Fact]
    public void QuicksilverDaggersGivenAbilityAlsoDraws()
    {
        var (game, aim) = Aimed();
        var goblin = Put(game, Creature("Goblin", "{R}", 1, 1, "Goblin"), 0);
        var dagger = Put(game, Cards.Named("Quicksilver Dagger"), 0);
        game.Emit(new Attached(dagger, goblin, null));
        Settle(game);
        aim.Wanted = [TargetRef.Of(P1)];
        var hand = game.State.Player(P0).Hand.Count;
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == goblin), P0);
        Settle(game);
        Assert.Equal(19, game.State.Player(P1).Life);
        Assert.Equal(hand + 1, game.State.Player(P0).Hand.Count);
        Assert.Equal(Zone.Battlefield, game.State.Object(dagger).Zone);
    }
}
