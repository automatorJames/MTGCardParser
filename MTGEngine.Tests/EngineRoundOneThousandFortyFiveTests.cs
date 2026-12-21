using System.Collections.Immutable;

namespace MTGEngine.Tests;

public sealed class EngineRoundOneThousandFortyFiveTests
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

    static Game Start(IDecisionMaker first = null)
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Mountain"), 30));
        var game = GameExtensions.Started(deck, deck, first ?? new PassiveAgent(), new PassiveAgent(), 0);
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

    /// <summary>Picks the most X offered, and the first of everything else.</summary>
    sealed class Greedy : IDecisionMaker
    {
        readonly PassiveAgent _rest = new();

        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseNumber { Prompt: "Choose X" } number => new DecisionResponse(Number: number.Max),
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Max)),
            YesNo => new DecisionResponse(Yes: true),
            _ => _rest.Decide(state, decision),
        };
    }

    // Batch 1045: under the opponent's Teferi, Time Raveler, Search held two Vensers, Shaper Savant, to the end of the game:
    // offered in its main phase, they were kept as answers for a turn it could never cast them in.
    [Fact]
    public void Teferi_lets_a_flash_spell_be_cast_at_sorcery_speed()
    {
        var game = Start();
        Put(game, Cards.Named("Teferi, Time Raveler"), P1, Zone.Battlefield);
        for (var n = 0; n < 4; n++)
            Put(game, Cards.Basic("Island"), P0, Zone.Battlefield);
        var venser = Put(game, Cards.Named("Venser, Shaper Savant"), P0, Zone.Hand);
        game.Emit(new TurnBegan(2, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        game.Emit(new PriorityGiven(P0));

        Assert.Contains(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == venser);
        Assert.True(MTGEngine.Agents.Heuristics.Restraint.SorcerySpeedOnly(game.State, P0));
        Assert.Equal(0, MTGEngine.Agents.Heuristics.Restraint.OpenFor(game.State, P0));
        Assert.False(MTGEngine.Agents.Heuristics.Restraint.SorcerySpeedOnly(game.State, P1));
    }

    // Batch 1045: Court Hussar ("sacrifice it unless {w} was spent to cast it") was paid {u}{r}{r} with a Snow-Covered Plains
    // and Hallowed Fountain untapped, and was sacrificed.
    [Fact]
    public void Court_hussar_is_paid_with_white_when_white_is_there()
    {
        var game = Start(new Greedy());
        Put(game, Cards.Named("Izzet Boilerworks"), P0, Zone.Battlefield);
        for (var n = 0; n < 3; n++)
            Put(game, Cards.Named("Steam Vents"), P0, Zone.Battlefield);
        Put(game, Cards.Named("Snow-Covered Plains"), P0, Zone.Battlefield);
        Put(game, Cards.Named("Hallowed Fountain"), P0, Zone.Battlefield);
        Put(game, Cards.Named("Snow-Covered Island"), P0, Zone.Battlefield);
        Put(game, Cards.Named("Venser, Shaper Savant"), P0, Zone.Hand);
        Put(game, Cards.Named("Venser, Shaper Savant"), P0, Zone.Hand);
        var hussar = Put(game, Cards.Named("Court Hussar"), P0, Zone.Hand);
        game.Emit(new TurnBegan(2, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == hussar), P0);
        Settle(game);

        Assert.Equal(Zone.Battlefield, game.State.Object(hussar)?.Zone);
    }
}
