using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round four hundred and four (override batch 293): Enthralling Hold and Dream Leash - an aura that can't target an untapped
/// creature (permanent) as it is cast, but still resolves if its target has untapped by then.
/// </summary>
public sealed class EngineRoundFourHundredFourTests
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

    static (Game Game, ObjectId Aura, ObjectId Ogre) Ready(string aura, bool tapped)
    {
        var game = Started();
        for (var i = 0; i < 5; i++)
            Put(game, Cards.Basic("Island"), 0);
        var card = Put(game, Cards.Named(aura), 0, Zone.Hand);
        var ogre = Put(game, Creature("Ogre", "{2}{R}", 3, 3), 1);
        if (tapped)
            game.Emit(new Tapped(ogre));
        Settle(game);
        return (game, card, ogre);
    }

    static bool Castable(Game game, ObjectId aura) => game.LegalActions(P0).OfType<CastSpell>().Any(c => c.Card == aura);

    [Theory]
    [InlineData("Enthralling Hold")]
    [InlineData("Dream Leash")]
    public void AnUntappedTargetCantBeChosen(string aura)
    {
        var (game, card, _) = Ready(aura, tapped: false);

        Assert.False(Castable(game, card));
    }

    [Theory]
    [InlineData("Enthralling Hold")]
    [InlineData("Dream Leash")]
    public void ATappedTargetIsTaken(string aura)
    {
        var (game, card, ogre) = Ready(aura, tapped: true);

        Cast(game, card);

        Assert.Equal(P0, game.State.Object(ogre).Controller);
        Assert.Equal(ogre, game.State.Object(card).AttachedTo);
    }

    [Fact]
    public void ItStillResolvesIfTheTargetUntaps()
    {
        var (game, card, ogre) = Ready("Enthralling Hold", tapped: true);

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(c => c.Card == card), P0);
        game.Emit(new Untapped(ogre));
        Settle(game);

        Assert.Equal(Zone.Battlefield, game.State.Object(card).Zone);
        Assert.Equal(P0, game.State.Object(ogre).Controller);
    }
}
