using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round three hundred and sixty-two (override batch 251): Lazav, the Multifarious - {X}: a copy of a creature card in your
/// graveyard with mana value X, keeping its name, legendary, with this ability; Soulgorger Orgg - the life lost as it entered noted
/// on it (NoteNumber) and given back when it leaves.
/// </summary>
public sealed class EngineRoundThreeHundredSixtyTwoTests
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

    const string Lazav = "Lazav, the Multifarious";

    static void Become(Game game, ObjectId lazav, ObjectId card)
    {
        game.Emit(new ManaAdded(P0, Color.Blue, game.State.Object(card).Card.ManaCost.ManaValue));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(a => a.Source == lazav), P0);
        Settle(game);
    }

    static (Game Game, ObjectId Lazav, ObjectId Angel, ObjectId Bears) Graveyard(int x)
    {
        var game = Started(new EagerAgent(pickNumber: _ => x));
        var lazav = Put(game, Cards.Named(Lazav), 0);
        var angel = Put(game, Cards.Named("Serra Angel"), 0, Zone.Graveyard);
        var bears = Put(game, Cards.Named("Grizzly Bears"), 0, Zone.Graveyard);
        return (game, lazav, angel, bears);
    }

    [Fact]
    public void ItBecomesTheCardWithManaValueX()
    {
        var (game, lazav, angel, _) = Graveyard(5);

        Become(game, lazav, angel);

        var obj = game.State.Object(lazav);
        var traits = Characteristics.Of(game.State, obj);
        Assert.True(Filters.HasName(obj, Lazav));
        Assert.Equal(4, traits.Power);
        Assert.True(traits.HasKeyword("Flying"));
        Assert.Contains("Legendary", traits.Supertypes);
    }

    [Fact]
    public void ItKeepsTheAbilityToCopyAgain()
    {
        var game = Started(new EagerAgent(pickNumber: _ => 5));
        var lazav = Put(game, Cards.Named(Lazav), 0);
        var angel = Put(game, Cards.Named("Serra Angel"), 0, Zone.Graveyard);
        Become(game, lazav, angel);
        game.MoveToZone(angel, Zone.Exile);
        var bears = Put(game, Cards.Named("Grizzly Bears"), 0, Zone.Graveyard);
        game.Emit(new ManaAdded(P0, Color.Blue, 5));

        Assert.Contains(game.LegalActions(P0).OfType<ActivateAbility>(), a => a.Source == lazav);
    }

    [Fact]
    public void WithoutManaForTheCardsValueItIsntOffered()
    {
        var game = Started();
        var lazav = Put(game, Cards.Named(Lazav), 0);
        Put(game, Cards.Named("Serra Angel"), 0, Zone.Graveyard);
        game.Emit(new ManaAdded(P0, Color.Blue, 4));

        Assert.DoesNotContain(game.LegalActions(P0).OfType<ActivateAbility>(), a => a.Source == lazav);
        game.Emit(new ManaAdded(P0, Color.Blue, 1));
        Assert.Contains(game.LegalActions(P0).OfType<ActivateAbility>(), a => a.Source == lazav);
    }

    [Fact]
    public void TheOrggTakesAllButOneAndGivesItBack()
    {
        var game = Started();
        var orgg = Put(game, Cards.Named("Soulgorger Orgg"), 0, Zone.Hand);
        game.MoveToZone(orgg, Zone.Battlefield);
        Settle(game);
        Assert.Equal(1, game.State.Player(P0).Life);

        game.ChangeLife(P0, 4, "gain");
        game.MoveToZone(orgg, Zone.Graveyard);
        Settle(game);

        Assert.Equal(1 + 4 + 19, game.State.Player(P0).Life);
    }
}
