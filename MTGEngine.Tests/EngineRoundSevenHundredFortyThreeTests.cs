using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred and forty-three (override batch 629): Tawnos's Coffin - exile a creature and its auras, noting its counters
/// (NoteCounters); when the Coffin leaves the battlefield or untaps, the creature returns tapped with them and the auras attached to it
/// (ReturnExiledWithNotedCounters).
/// </summary>
public sealed class EngineRoundSevenHundredFortyThreeTests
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

    static (Game Game, ObjectId Coffin, ObjectId Bear, ObjectId Aura) Coffined()
    {
        var game = Started(new EagerAgent(yesNo: _ => true), new PassiveAgent());
        var coffin = Put(game, Cards.Named("Tawnos's Coffin"), 0);
        for (var i = 0; i < 3; i++)
            Put(game, Cards.Basic("Forest"), 0);
        var bear = Put(game, Creature("Bear", "{1}{G}", 2, 2, "Bear"), 1);
        game.Emit(new CountersChanged(bear, "+1/+1", 2));
        var aura = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(aura, new CardDefinition("Plain Aura", ManaCost.Parse("{W}"), [], ["Enchantment"], ["Aura"], null, null, null, [], [], [Color.White]), P1, P1, Zone.Hand)));
        game.MoveToZone(aura, Zone.Battlefield, P1, attachTo: bear);
        Settle(game);

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().Single(x => x.Source == coffin), P0);
        Settle(game);
        return (game, coffin, bear, aura);
    }

    [Fact]
    public void ItStaysExiledWhileTheCoffinStaysTapped()
    {
        var (game, coffin, bear, aura) = Coffined();

        Assert.Equal(Zone.Exile, game.State.Object(bear).Zone);
        Assert.Equal(Zone.Exile, game.State.Object(aura).Zone);
        Assert.True(game.State.Object(coffin).Tapped);
    }

    [Fact]
    public void UntappingReturnsItTappedWithItsCountersAndAuras()
    {
        var (game, coffin, bear, aura) = Coffined();

        game.Emit(new Untapped(coffin));
        Settle(game);

        var back = game.State.Object(bear);
        Assert.Equal(Zone.Battlefield, back.Zone);
        Assert.True(back.Tapped);
        Assert.Equal(P1, back.Controller);
        Assert.Equal(2, back.CountersOf("+1/+1"));
        Assert.Equal(bear, game.State.Object(aura).AttachedTo);
        Assert.Equal(Zone.Battlefield, game.State.Object(aura).Zone);
    }

    [Fact]
    public void LeavingReturnsItToo()
    {
        var (game, coffin, bear, _) = Coffined();

        game.MoveToZone(coffin, Zone.Graveyard);
        Settle(game);

        Assert.Equal(Zone.Battlefield, game.State.Object(bear).Zone);
        Assert.Equal(2, game.State.Object(bear).CountersOf("+1/+1"));
    }
}
