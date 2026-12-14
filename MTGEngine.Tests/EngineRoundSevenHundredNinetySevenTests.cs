using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round seven hundred and ninety-seven: a copy of a face-down permanent copies its face-down values (707.2) — a nameless
/// 2/2 with no abilities — not the card hidden under them. A Clone or Kiki-Jiki copying a manifested Kitchen Finks made a 3/2 that
/// gained 2 life; now a 2/2 that stays one when the original turns face up. A Clone of a transformed Delver copies its back face.
/// </summary>
public sealed class EngineRoundSevenHundredNinetySevenTests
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
        Lands(game, "Island", "Island", "Island", "Island", "Island");
        var clone = Put(game, Cards.Named(name), 0, Zone.Hand);
        Settle(game);
        Cast(game, clone);
        return clone;
    }

    const string Delver = "Delver of Secrets // Insectile Aberration";

    [Fact]
    public void ACloneOfATransformedCreatureCopiesItsBackFace()
    {
        var game = Fresh();
        var delver = Put(game, Cards.Named(Delver), 1);
        game.Transform(delver);
        Settle(game);
        Assert.Equal((3, 2), Stats(game, delver));
        var clone = CloneIn(game);
        Assert.Equal((3, 2), Stats(game, clone));
        Assert.Contains("Flying", Characteristics.Of(game.State, game.State.Object(clone)).Keywords);
        Assert.DoesNotContain(game.State.Battlefield, x => x.Card.Name == "Delver of Secrets" && x.Id == clone);
    }

    [Fact]
    public void ACloneOfAnUntransformedDelverIsADelver()
    {
        var game = Fresh();
        Put(game, Cards.Named(Delver), 1);
        var clone = CloneIn(game);
        Assert.Equal((1, 1), Stats(game, clone));
        Assert.DoesNotContain("Flying", Characteristics.Of(game.State, game.State.Object(clone)).Keywords);
    }

    [Fact]
    public void ACloneOfAFaceDownCreatureIsANamelessTwoTwo()
    {
        var game = Fresh();
        var card = Put(game, Cards.Named("Kitchen Finks"), 1, Zone.Library);
        var down = game.Manifest(card, P1).Value;
        Settle(game);
        Assert.Equal((2, 2), Stats(game, down));
        var lifeBefore = game.State.Player(P0).Life;
        var clone = CloneIn(game);
        Assert.Equal((2, 2), Stats(game, clone));
        Assert.False(game.State.Object(clone).FaceDown);
        Assert.Empty(Characteristics.Of(game.State, game.State.Object(clone)).Keywords);
        Assert.Empty(Filters.NamesOf(game.State.Object(clone)));
        Assert.Equal(lifeBefore, game.State.Player(P0).Life);
    }

    [Fact]
    public void KikiJikiCopyingAFaceDownCreatureMakesANamelessTwoTwo()
    {
        var game = Fresh();
        var kiki = Put(game, Cards.Named("Kiki-Jiki, Mirror Breaker"), 0);
        var card = Put(game, Cards.Named("Kitchen Finks"), 0, Zone.Library);
        game.Manifest(card, P0);
        Settle(game);
        var life = game.State.Player(P0).Life;
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == kiki), P0);
        Settle(game);
        var token = game.State.Battlefield.Single(x => x.IsToken);
        Assert.Equal((2, 2), Stats(game, token.Id));
        Assert.Equal(life, game.State.Player(P0).Life);
        Assert.Contains("Haste", Characteristics.Of(game.State, token).Keywords);
    }

    [Fact]
    public void TheCloneStaysATwoTwoWhenTheOriginalTurnsFaceUp()
    {
        var game = Fresh();
        var card = Put(game, Cards.Named("Kitchen Finks"), 1, Zone.Library);
        var down = game.Manifest(card, P1).Value;
        Settle(game);
        var clone = CloneIn(game);
        game.TurnUp(down, pay: false);
        Settle(game);
        Assert.Equal((3, 2), Stats(game, down));
        Assert.Equal((2, 2), Stats(game, clone));
    }
}
