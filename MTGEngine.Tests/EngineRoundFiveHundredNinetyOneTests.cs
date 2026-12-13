using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round five hundred and ninety-one (override batch 479): Expensive Taste's exiled cards to play, and The Ringhart Crest's green
/// for creature spells of the chosen type or legendary ones.
/// </summary>
public sealed class EngineRoundFiveHundredNinetyOneTests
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

    static bool CanCast(Game game, ObjectId card) => game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == card);

    [Fact]
    public void ExpensiveTasteExilesTwoToPlay()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        var dragon = Put(game, Cards.Named("Decadent Dragon // Expensive Taste"), 0, Zone.Hand);
        for (var i = 0; i < 3; i++)
            Put(game, Cards.Basic("Swamp"), 0);
        var bear = Put(game, Creature("Bear", "{1}", 2, 2, "Bear"), 1, Zone.Library);
        var mountain = Put(game, Cards.Basic("Mountain"), 1, Zone.Library);
        Settle(game);
        game.Emit(new StepBegan(Step.Main1, P0));
        var top = game.State.Player(P1).Library.Take(2).ToList();
        Assert.Contains(bear, top);
        Assert.Contains(mountain, top);

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == dragon && x.Alternative == Game.BackFaceCast), P0);
        Settle(game);

        Assert.Equal(Zone.Exile, game.State.Object(bear).Zone);
        Assert.True(game.State.Object(bear).FaceDown);
        Assert.Contains(game.LegalActions(P0), x => x is PlayLand { Card: var land } && land == mountain);
        Assert.Contains(game.LegalActions(P1), x => x is PassPriority);
        Assert.DoesNotContain(game.LegalActions(P1), x => x is CastSpell { Card: var c } && c == bear);
    }

    static (Game Game, ObjectId Crest) Crest()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        // (A modal double-faced card's back face, put as itself.)
        var crest = Put(game, Cards.Named("Kolvori, God of Kinship // The Ringhart Crest").Back, 0);
        Settle(game);
        game.Emit(new ChoiceRecorded(crest, "CreatureType", "Elf"));
        Settle(game);
        game.Emit(new StepBegan(Step.Main1, P0));
        return (game, crest);
    }

    [Fact]
    public void TheCrestPaysForTheChosenType()
    {
        var (game, _) = Crest();
        var elf = Put(game, Cards.Vanilla("Elf", "{G}", 1, 1, "Elf"), 0, Zone.Hand);

        Assert.True(CanCast(game, elf));
    }

    [Fact]
    public void TheCrestPaysForALegend()
    {
        var (game, _) = Crest();
        var lord = Put(game, Cards.Vanilla("Lord", "{G}", 3, 3) with { Supertypes = ["Legendary"] }, 0, Zone.Hand);

        Assert.True(CanCast(game, lord));
    }

    [Fact]
    public void TheCrestDoesntPayForOthers()
    {
        var (game, _) = Crest();
        var bear = Put(game, Cards.Vanilla("Bear", "{G}", 2, 2, "Bear"), 0, Zone.Hand);
        var growth = Put(game, Cards.Named("Giant Growth"), 0, Zone.Hand);

        Assert.False(CanCast(game, bear));
        Assert.False(CanCast(game, growth));
    }
}
