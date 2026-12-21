namespace MTGEngine.Tests;

/// <summary>
/// Lobelia, Defender of Bag End: "when lobelia enters, look at the top card of each opponent's library and exile those cards
/// face down" and the mode "until end of turn, you may play a card exiled with lobelia without paying its mana cost".
/// </summary>
public sealed class LobeliaExilePlayTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class FirstOfEverything : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                YesNo => new DecisionResponse(Yes: true),
                ChooseOne => DecisionResponse.Choose(0),
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(1, targets.Min))),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    [Fact]
    public void Lobelia_lets_you_play_a_card_she_exiled_for_free()
    {
        var bear = Cards.Vanilla("Bear", "{3}{G}{G}", 2, 2);
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Swamp"), 30)), Cards.DeckOf("B", (bear, 30)), new FirstOfEverything(), new FirstOfEverything(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        ObjectId Put(CardDefinition card, Zone zone)
        {
            var id = new ObjectId(game.State.NextObjectId);
            game.Emit(new ObjectCreated(new GameObject(id, card, P0, P0, Zone.Hand)));
            if (zone != Zone.Hand)
                game.MoveToZone(id, zone, P0);
            return id;
        }
        void Settle()
        {
            game.CheckStateAndTriggers();
            while (game.State.Stack.Count > 0)
            {
                game.ResolveStack();
                game.CheckStateAndTriggers();
            }
        }
        for (var n = 0; n < 3; n++)
            Put(Cards.Basic("Swamp"), Zone.Battlefield);
        var splitter = Put(Cards.Named("Bonesplitter"), Zone.Battlefield);
        var lobelia = Put(Cards.Named("Lobelia, Defender of Bag End"), Zone.Hand);
        var top = game.State.Player(P1).Library[0];

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == lobelia), P0);
        Settle();
        Assert.Equal(Zone.Exile, game.State.Object(top).Zone);
        // Not playable before the mode.
        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == top);

        game.Emit(new SummoningSicknessCleared(P0));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == lobelia), P0);
        Settle();
        Assert.Equal(Zone.Graveyard, game.State.Object(splitter).Zone);

        // All three Swamps are tapped; the five-mana card is cast without paying.
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == top), P0);
        Settle();
        Assert.Equal(Zone.Battlefield, game.State.Object(top).Zone);
        Assert.Equal(P0, game.State.Object(top).Controller);
    }
}
