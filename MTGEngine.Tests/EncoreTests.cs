using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Encore (grammar for the cards new to the corpus): "{cost}, exile this card from your graveyard: for each opponent, create a token copy that
/// attacks that opponent this turn if able. they gain haste. sacrifice them at the beginning of the next end step. activate only as a sorcery."
/// Two-player, so one copy.
/// </summary>
public sealed class EncoreTests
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

    static void Lands(Game game, params string[] names)
    {
        foreach (var name in names)
            Put(game, Cards.Basic(name), 0);
    }

    [Fact]
    public void EncoreMakesAHastyCopyThatMustAttackAndIsSacrificedAtTheEndStep()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        var tracker = Put(game, Cards.Named("Trove Tracker"), 0, Zone.Graveyard);
        Lands(game, "Island", "Island", "Island", "Island", "Island", "Island", "Island");
        Settle(game);

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == tracker), P0);
        Settle(game);

        Assert.Equal(Zone.Exile, game.State.Object(tracker).Zone);
        var token = Assert.Single(game.State.Battlefield, x => x.Card.Name == "Trove Tracker");
        Assert.True(token.IsToken);
        Assert.True(Characteristics.Of(game.State, token).HasKeyword("Haste"));
        Assert.Contains(game.State.Temporary, x => x.Target == token.Id && x.Restrictions?.Contains("MustAttack") == true);

        // At the next end step it's sacrificed, and its own "when this creature dies, draw a card" draws.
        var hand = game.State.Player(P0).Hand.Count;
        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);
        Assert.DoesNotContain(game.State.Battlefield, x => x.Card.Name == "Trove Tracker");
        Assert.Equal(hand + 1, game.State.Player(P0).Hand.Count);
    }

    [Fact]
    public void EncoreIsOnlyAtSorcerySpeed()
    {
        var game = Started(new EagerAgent(), new PassiveAgent());
        var tracker = Put(game, Cards.Named("Trove Tracker"), 0, Zone.Graveyard);
        Lands(game, "Island", "Island", "Island", "Island", "Island", "Island", "Island");
        Settle(game);
        game.Emit(new StepBegan(Step.Upkeep, P0));

        Assert.DoesNotContain(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == tracker);
    }
}
