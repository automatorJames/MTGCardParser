using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round six hundred and ninety-one (override batch 578): Shuriken - a granted ability's "{this}" is the permanent granting it
/// (#granter, CardDefinition.FromGranter); "unattach {this}" takes that equipment off, not every equipment on the creature; the target's
/// controller gains the Shuriken unless the creature it came off is a ninja.
/// </summary>
public sealed class EngineRoundSixHundredNinetyOneTests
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

    // Takes every target offered among P1's creatures.
    sealed class Thrower : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Where(x => x.IsObject && state.Object(x.Object.Value)?.Controller == P1).Take(Math.Max(1, targets.Min))),
            ChooseAction => DecisionResponse.Pass,
            _ => new DecisionResponse(),
        };
    }

    static CardDefinition Plate() => new("Plate", ManaCost.Parse("{1}"), [], ["Artifact"], ["Equipment"], null, null, null, [], [], []);

    static (Game Game, ObjectId Shuriken, ObjectId Plate, ObjectId Holder, ObjectId Victim) Throw(params string[] holderTypes)
    {
        var game = Started(new Thrower(), new PassiveAgent());
        var holder = Put(game, Creature("Holder", "{1}{B}", 1, 1, holderTypes), 0);
        var shuriken = Put(game, Cards.Named("Shuriken"), 0);
        var plate = Put(game, Plate(), 0);
        var victim = Put(game, Creature("Victim", "{1}{G}", 2, 2, "Bear"), 1);
        game.Emit(new Attached(shuriken, holder));
        game.Emit(new Attached(plate, holder));
        Settle(game);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == holder), P0);
        Settle(game);
        return (game, shuriken, plate, holder, victim);
    }

    [Fact]
    public void ThrownItDealsTwoAndTheTargetsControllerTakesIt()
    {
        var (game, shuriken, plate, _, victim) = Throw("Human");

        Assert.Equal(Zone.Graveyard, game.State.Object(victim).Zone);
        Assert.Null(game.State.Object(shuriken).AttachedTo);
        Assert.Equal(P1, game.State.Object(shuriken).Controller);
    }

    [Fact]
    public void OnlyTheShurikenComesOff()
    {
        var (game, _, plate, holder, _) = Throw("Human");

        Assert.Equal(holder, game.State.Object(plate).AttachedTo);
    }

    [Fact]
    public void ANinjaKeepsIt()
    {
        var (game, shuriken, _, _, victim) = Throw("Human", "Ninja");

        Assert.Equal(Zone.Graveyard, game.State.Object(victim).Zone);
        Assert.Equal(P0, game.State.Object(shuriken).Controller);
    }
}
