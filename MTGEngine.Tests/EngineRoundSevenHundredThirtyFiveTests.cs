using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred and thirty-five (override batch 621): Baron Helmut Zemo - boast: exile black cards from your graveyard with
/// fifteen or more black mana symbols among their mana costs (ExileFromGraveyardTotaling, collect evidence's way), copy them, and cast up to
/// three of the copies free.
/// </summary>
public sealed class EngineRoundSevenHundredThirtyFiveTests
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

    static (Game Game, ObjectId Zemo) Setup(int horrors, bool attacked = true)
    {
        var game = Started(new EagerAgent(yesNo: _ => true), new PassiveAgent());
        var zemo = Put(game, Cards.Named("Baron Helmut Zemo"), 0);
        for (var i = 0; i < horrors; i++)
            Put(game, Creature("Horror", "{B}{B}{B}{B}{B}", 5, 5, "Horror"), 0, Zone.Graveyard);
        Put(game, Creature("Dragon", "{R}{R}{R}{R}{R}", 5, 5, "Dragon"), 0, Zone.Graveyard);
        Settle(game);
        if (attacked)
            game.Emit(new AttackersDeclared(P0, [zemo]));
        return (game, zemo);
    }

    static ActivateAbility Boast(Game game, ObjectId zemo) => game.LegalActions(P0).OfType<ActivateAbility>().FirstOrDefault(x => x.Source == zemo);

    [Fact]
    public void FifteenBlackSymbolsBecomeThreeFreeHorrors()
    {
        var (game, zemo) = Setup(3);

        game.Take(Boast(game, zemo), P0);
        Settle(game);

        Assert.Equal(3, game.State.Battlefield.Count(x => x.Card.Name == "Horror" && x.IsToken));
        Assert.Equal(3, game.State.Player(P0).Exile.Count);
        Assert.Single(game.State.Player(P0).Graveyard.Select(game.State.Object), x => x.Card.Name == "Dragon");
    }

    [Fact]
    public void FourteenIsNotEnough()
    {
        var game = Started(new EagerAgent(yesNo: _ => true), new PassiveAgent());
        var zemo = Put(game, Cards.Named("Baron Helmut Zemo"), 0);
        Put(game, Creature("Horror", "{B}{B}{B}{B}{B}", 5, 5, "Horror"), 0, Zone.Graveyard);
        Put(game, Creature("Horror", "{B}{B}{B}{B}{B}", 5, 5, "Horror"), 0, Zone.Graveyard);
        Put(game, Creature("Shade", "{B}{B}{B}{B}", 4, 4, "Shade"), 0, Zone.Graveyard);
        Put(game, Creature("Dragon", "{R}{R}{R}{R}{R}", 5, 5, "Dragon"), 0, Zone.Graveyard);
        Settle(game);
        game.Emit(new AttackersDeclared(P0, [zemo]));

        Assert.Null(Boast(game, zemo));
    }

    [Fact]
    public void OnlyAfterItAttacked()
    {
        var (game, zemo) = Setup(3, attacked: false);

        Assert.Null(Boast(game, zemo));
    }
}
