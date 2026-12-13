using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round six hundred and ninety-eight (override batch 585): Celestial Reunion - "you may choose a creature type and behold two
/// creatures of that type" (a Behold of the chosen type chooses the type first, among those there are enough of) and the found creature
/// card onto the battlefield instead of the hand when the cost was paid and it's that type.
/// </summary>
public sealed class EngineRoundSixHundredNinetyEightTests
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

    static (Game Game, ObjectId Found, ObjectId Spell) Reunion(bool elves, string wanted, bool pay = true)
    {
        var game = Started(new EagerAgent(yesNo: q => pay), new PassiveAgent());
        for (var i = 0; i < 4; i++)
            Put(game, Cards.Basic("Forest"), 0);
        if (elves)
        {
            Put(game, Creature("Elf Scout", "{G}", 1, 1, "Elf"), 0);
            Put(game, Creature("Elf Sage", "{1}{G}", 1, 2, "Elf", "Druid"), 0, Zone.Hand);
        }
        else
            Put(game, Creature("Lone Elf", "{G}", 1, 1, "Elf"), 0);
        var found = Put(game, Creature("Searched", "{2}{G}", 3, 3, wanted), 0, Zone.Library);
        var spell = Put(game, Cards.Named("Celestial Reunion"), 0, Zone.Hand);
        Settle(game);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        Settle(game);
        return (game, found, spell);
    }

    [Fact]
    public void BeheldElvesPutAnElfOntoTheBattlefield()
    {
        var (game, found, _) = Reunion(elves: true, wanted: "Elf");

        Assert.Equal(Zone.Battlefield, game.State.Object(found).Zone);
    }

    [Fact]
    public void ANonElfGoesToTheHand()
    {
        var (game, found, _) = Reunion(elves: true, wanted: "Goblin");

        Assert.Equal(Zone.Hand, game.State.Object(found).Zone);
    }

    [Fact]
    public void WithOneElfTheCostCantBePaid()
    {
        var (game, found, _) = Reunion(elves: false, wanted: "Elf");

        Assert.Equal(Zone.Hand, game.State.Object(found).Zone);
    }

    [Fact]
    public void DecliningTheCostKeepsItInHand()
    {
        var (game, found, _) = Reunion(elves: true, wanted: "Elf", pay: false);

        Assert.Equal(Zone.Hand, game.State.Object(found).Zone);
    }
}
