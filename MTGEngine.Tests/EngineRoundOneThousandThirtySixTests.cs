using System.Collections.Immutable;

namespace MTGEngine.Tests;

public sealed class EngineRoundOneThousandThirtySixTests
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

    /// <summary>Says no to every question, noting each.</summary>
    sealed class Refuser : IDecisionMaker
    {
        public readonly List<string> Asked = [];
        readonly IDecisionMaker _rest = new Greedy();

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is YesNo question)
            {
                Asked.Add(question.Prompt);
                return new DecisionResponse(Yes: false);
            }
            return _rest.Decide(state, decision);
        }
    }

    // Batch 1036: with Pithing Needle naming Spara's Headquarters, its cycling from the hand was still offered (the Needle's
    // "unless they're mana abilities" kept it from reading as a ban in every zone).
    [Fact]
    public void Pithing_needle_stops_cycling_the_named_card()
    {
        var game = Start();
        for (var n = 0; n < 3; n++)
            Put(game, Cards.Basic("Plains"), P1, Zone.Battlefield);
        var needle = Put(game, Cards.Named("Pithing Needle"), P0, Zone.Battlefield);
        game.Emit(new ChoiceRecorded(needle, "CardName", "Spara's Headquarters"));
        var hq = Put(game, Cards.Named("Spara's Headquarters"), P1, Zone.Hand);
        game.Emit(new StepBegan(Step.Main1, P1));
        game.Emit(new PriorityGiven(P1));

        Assert.DoesNotContain(game.LegalActions(P1), x => x is ActivateAbility a && a.Source == hq);
    }

    // Batch 1036: Bloodthirsty Adversary's "you may pay {2}{r} any number of times" asked the same "may" twice, the second
    // after declining.
    [Fact]
    public void Bloodthirsty_adversary_asks_once_when_declined()
    {
        var refuser = new Refuser();
        var game = Start(refuser);
        for (var n = 0; n < 6; n++)
            Put(game, Cards.Basic("Mountain"), P0, Zone.Battlefield);
        var adversary = Put(game, Cards.Named("Bloodthirsty Adversary"), P0, Zone.Hand);
        game.MoveToZone(adversary, Zone.Battlefield);
        Settle(game);

        Assert.Single(refuser.Asked);
        Assert.Equal(0, game.State.Object(adversary).CountersOf("+1/+1"));
    }

    // Batch 1036: Bramblewood Paragon ("each other warrior creature you control enters with an additional +1/+1 counter") put
    // a counter on Ezuri, put in with it by Genesis Wave (614.12: it applies only if already on the battlefield).
    [Fact]
    public void Bramblewood_paragon_entering_together_gives_no_counter()
    {
        var game = Start(new Greedy());
        for (var n = 0; n < 9; n++)
            Put(game, Cards.Basic("Forest"), P0, Zone.Battlefield);
        foreach (var id in game.State.Player(P0).Library.ToList())
            game.MoveToZone(id, Zone.Exile);
        var paragon = Put(game, Cards.Named("Bramblewood Paragon"), P0, Zone.Library);
        var ezuri = Put(game, Cards.Named("Ezuri, Renegade Leader"), P0, Zone.Library);
        game.MoveToZone(ezuri, Zone.Library);
        var wave = Put(game, Cards.Named("Genesis Wave"), P0, Zone.Hand);
        var later = Put(game, Cards.Named("Elvish Warrior"), P0, Zone.Hand);
        game.Emit(new PriorityGiven(P0));

        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == wave), P0);
        Settle(game);
        Assert.Equal(Zone.Battlefield, game.State.Object(paragon).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(ezuri).Zone);
        Assert.Equal(0, game.State.Object(ezuri).CountersOf("+1/+1"));

        foreach (var land in game.State.Battlefield.Where(x => x.Controller == P0 && x.Card.IsLand).Select(x => x.Id).ToList())
            game.Emit(new Untapped(land));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == later), P0);
        Settle(game);
        Assert.Equal(1, game.State.Object(later).CountersOf("+1/+1"));
    }
}
