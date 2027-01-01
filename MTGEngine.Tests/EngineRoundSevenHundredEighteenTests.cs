using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred and eighteen (override batch 604): Equinox - enchanted land has "{T}: counter target spell if it would
/// destroy a land you control" (Distinction WouldDestroyLandYouControl: a Destroy targeting one, or sweeping lands that include one).
/// </summary>
public sealed class EngineRoundSevenHundredEighteenTests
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

    static List<GameObject> Tokens(Game game, PlayerId player, string subtype) =>
        game.State.Battlefield.Where(x => x.Controller == player && x.IsToken && x.Card.Subtypes.Contains(subtype)).ToList();

    // Stone Rain's target: a land of yours or the opponent's.
    sealed class Aim(bool own) : IDecisionMaker
    {
        readonly EagerAgent _rest = new();

        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets when targets.Candidates.Any(t => t.IsObject && state.Object(t.Object.Value)?.Card.Name is "Island" or "Mountain") =>
                DecisionResponse.Of(targets.Candidates.Where(t => t.IsObject && state.Object(t.Object.Value) is { } land && (land.Controller == P0) == own && land.Card.Name is "Island" or "Mountain").Take(1)),
            _ => _rest.Decide(state, decision),
        };
    }

    // Your own land destruction on the stack, so you hold priority with it there; Equinox on a Plains of yours.
    static (Game Game, ObjectId Plains, ActivateAbility Counter) Setup(string spell, bool targetOwn)
    {
        var game = Started(new Aim(targetOwn), new PassiveAgent());
        var plains = Put(game, Cards.Basic("Plains"), 0);
        var equinox = Put(game, Cards.Named("Equinox"), 0);
        game.Emit(new Attached(equinox, plains));
        List<ObjectId> spare = [];
        for (var i = 0; i < 4; i++)
            spare.Add(Put(game, Cards.Basic(spell == "Stone Rain" ? "Mountain" : "Plains"), 0));
        var theirs = Put(game, Cards.Basic("Island"), 1);
        var land = Put(game, Cards.Named(spell), 0, Zone.Hand);
        Settle(game);
        game.TapsForManaByHand = [P0];
        foreach (var id in spare)
            game.Take(game.LegalActions(P0).OfType<TapForMana>().First(x => x.Source == id), P0);
        var cast = game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == land);
        game.Take(cast, P0);
        var counter = game.LegalActions(P0).OfType<ActivateAbility>().FirstOrDefault(x => x.Source == plains);
        return (game, plains, counter);
    }

    [Fact]
    public void ASweepOfLandsIsCountered()
    {
        var (game, plains, counter) = Setup("Armageddon", targetOwn: true);

        Assert.NotNull(counter);
        game.Take(counter, P0);
        Settle(game);

        Assert.Equal(Zone.Battlefield, game.State.Object(plains).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Objects.Values.First(x => x.Card.Name == "Armageddon").Zone);
        Assert.Contains(game.State.Battlefield, x => x.Controller == P1 && x.Card.Name == "Island");
    }

    [Fact]
    public void DestroyingYourLandIsCountered()
    {
        var (game, plains, counter) = Setup("Stone Rain", targetOwn: true);

        Assert.NotNull(counter);
        game.Take(counter, P0);
        Settle(game);

        Assert.Equal(Zone.Graveyard, game.State.Objects.Values.First(x => x.Card.Name == "Stone Rain").Zone);
        Assert.DoesNotContain(game.State.Objects.Values, x => x.Card.Name is "Mountain" or "Plains" or "Island" && x.Zone == Zone.Graveyard);
    }

    [Fact]
    public void DestroyingTheirLandIsNot()
    {
        var (game, plains, counter) = Setup("Stone Rain", targetOwn: false);

        game.Take(counter, P0);
        Settle(game);

        Assert.True(game.State.Object(plains).Tapped);
        Assert.Contains(game.State.Objects.Values, x => x.Card.Name == "Island" && x.Zone == Zone.Graveyard);
    }
}
