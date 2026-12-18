using MTGEngine.Agents.Heuristics;

namespace MTGEngine.Tests;

public sealed class EngineRoundNineHundredEightyFiveTests
{
    static readonly PlayerId P0 = new(0), P1 = new(1);

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        return id;
    }

    static Game Start(IDecisionMaker agent = null)
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Forest"), 30));
        var game = GameExtensions.Started(deck, deck, agent ?? new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static Game OnTheirTurn(out ObjectId ritual)
    {
        var game = Start();
        foreach (var held in game.State.Player(P0).Hand.ToList())
            game.MoveToZone(held, Zone.Library, P0);
        Put(game, Cards.Basic("Mountain"), P0, Zone.Battlefield);
        for (var i = 0; i < 2; i++)
            Put(game, Cards.Vanilla("Goblin", "{R}", 1, 1, "Goblin"), P0, Zone.Battlefield);
        ritual = Put(game, Cards.Named("Brightstone Ritual"), P0, Zone.Hand);
        Put(game, Cards.Named("Manamorphose"), P0, Zone.Hand);
        game.Emit(new TurnBegan(game.State.Turn + 1, P1));
        game.Emit(new StepBegan(Step.Main1, P1));
        return game;
    }

    [Fact]
    public void Brightstone_Ritual_isnt_cast_for_a_Manamorphose_alone()
    {
        // On the opponent's turn, Brightstone Ritual's two red mana would only feed Manamorphose, which turns it into more unused mana.
        var game = OnTheirTurn(out var ritual);
        Assert.True(Restraint.RitualForNothing(game.State, P0, new CastSpell(ritual)));

        // Negative case: with Counterspell in hand, the two mana has a use.
        var game2 = OnTheirTurn(out var ritual2);
        Put(game2, Cards.Named("Counterspell"), P0, Zone.Hand);
        Assert.False(Restraint.RitualForNothing(game2.State, P0, new CastSpell(ritual2)));
    }

    [Fact]
    public void Armored_Scrapgorger_becomes_tapped_by_attacking()
    {
        var game = Start();
        var gorger = Put(game, Cards.Named("Armored Scrapgorger"), P0, Zone.Battlefield);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), P0, Zone.Battlefield);
        Put(game, Cards.Vanilla("Dead", "{1}{B}", 2, 2), P1, Zone.Graveyard);
        game.Emit(new SummoningSicknessCleared(P0));

        // Negative case: another creature attacking leaves it untapped, and nothing triggers.
        game.Emit(new AttackersDeclared(P0, [bear]));
        game.CheckStateAndTriggers();
        Assert.DoesNotContain(game.State.Stack, x => x.Source == gorger);

        game.Emit(new AttackersDeclared(P0, [gorger]));
        game.CheckStateAndTriggers();
        Assert.True(game.State.Object(gorger).Tapped);
        Assert.Contains(game.State.Stack, x => x.Source == gorger);
    }

    [Fact]
    public void Mulldrifters_evoke_is_offered_for_U_under_two_Sunscape_Familiars()
    {
        static bool EvokeOffered(int familiars)
        {
            var game = Start();
            var drifter = Put(game, Cards.Named("Mulldrifter"), P0, Zone.Hand);
            for (var i = 0; i < familiars; i++)
                Put(game, Cards.Named("Sunscape Familiar"), P0, Zone.Battlefield);
            game.Emit(new ManaAdded(P0, Color.Blue, 1));
            return game.LegalActions(P0).OfType<CastSpell>().Any(a => a.Card == drifter && a.Alternative == -8);
        }
        Assert.True(EvokeOffered(2));
        // Negative case: one Familiar leaves {1}{u}, more than the one blue mana.
        Assert.False(EvokeOffered(1));
    }
}
