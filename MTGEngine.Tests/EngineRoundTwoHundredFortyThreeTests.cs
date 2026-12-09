using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and forty-three: override batch 138 — other players' choices and payments. The chain spells
/// ask the target's player or controller to pay and copy (the copy theirs), each player discards for Mind Bomb, any player
/// but the caster may pay a spell's mana cost to counter it, life is paid card by card, and an opponent's discard is
/// answered by the discarded card or by a permanent.
/// </summary>
public sealed class EngineRoundTwoHundredFortyThreeTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>
    /// Takes every target offered, the other player's first; answers yes (or no), the largest number, the first option;
    /// passes priority. <paramref name="answer"/> may answer a decision first; every decision asked is kept.
    /// </summary>
    sealed class EagerAgent(bool yes = true, Func<Decision, DecisionResponse> answer = null) : IDecisionMaker
    {
        public List<Decision> Asked { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Asked.Add(decision);
            if (answer?.Invoke(decision) is { } given)
                return given;
            return decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates
                    .OrderBy(x => x.IsAbility ? 0 : x.IsPlayer ? (x.Player == targets.Player ? 3 : 1) : state.Object(x.Object.Value)?.Controller == targets.Player ? 2 : 0)
                    .Take(targets.Max)),
                YesNo => new DecisionResponse(Yes: yes),
                ChooseNumber asked => new DecisionResponse(Number: asked.Max),
                ChooseOne => new DecisionResponse(0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
        }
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

    static Game Started(IDecisionMaker first = null, IDecisionMaker second = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), first ?? new EagerAgent(), second ?? new EagerAgent(false), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        game.ResolveStack();
        game.CheckStateAndTriggers();
    }

    static void Flush(Game game, int player = 0)
    {
        foreach (var color in Enum.GetValues<Color>())
            game.Emit(new ManaAdded(new PlayerId(player), color, 4));
    }

    static ObjectId CastOnly(Game game, CardDefinition card)
    {
        var spell = Put(game, card, 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        return spell;
    }

    static CardDefinition Bear(string name = "Bear") => Cards.Vanilla(name, "{1}{G}", 2, 2);

    static Zone Where(Game game, ObjectId id) => game.State.Object(id).Zone;

    static int Life(Game game, PlayerId player) => game.State.Player(player).Life;

    static List<StackItem> Copies(Game game) => game.Log.OfType<SpellCopied>().Select(x => x.Item).ToList();

    [Fact]
    public void ChainLightningLetsTheDamagedPlayerPayRedRedAndCopyItBack()
    {
        var game = Started(new EagerAgent(false), new EagerAgent());
        Flush(game);
        game.Emit(new ManaAdded(P1, Color.Red, 2));

        CastOnly(game, Cards.Named("Chain Lightning"));
        Settle(game);

        Assert.Equal(17, Life(game, P1));
        // The copy is the other player's, aimed back at the caster; the caster declines to go on.
        Assert.Equal(P1, Assert.Single(Copies(game)).Controller);
        Assert.Equal(17, Life(game, P0));
        Assert.Equal(0, game.State.Player(P1).Pool.Of(Color.Red));
    }

    [Fact]
    public void ChainLightningAsksTheControllerOfTheCreatureItKilled()
    {
        var game = Started(new EagerAgent(false), new EagerAgent());
        Flush(game);
        game.Emit(new ManaAdded(P1, Color.Red, 2));
        var bear = Put(game, Bear(), 1);

        CastOnly(game, Cards.Named("Chain Lightning"));
        Settle(game);

        Assert.Equal(Zone.Graveyard, Where(game, bear));
        Assert.Equal(P1, Assert.Single(Copies(game)).Controller);
        Assert.Equal(17, Life(game, P0));
        Assert.Equal(20, Life(game, P1));
    }

    [Fact]
    public void ChainLightningIsNotCopiedWhenThePlayerDeclinesOrCannotPay()
    {
        var declining = Started(new EagerAgent(false), new EagerAgent(false));
        Flush(declining);
        declining.Emit(new ManaAdded(P1, Color.Red, 2));
        CastOnly(declining, Cards.Named("Chain Lightning"));
        Settle(declining);
        Assert.Equal(17, Life(declining, P1));
        Assert.Empty(Copies(declining));
        Assert.Equal(2, declining.State.Player(P1).Pool.Of(Color.Red));

        // Willing, but with no red mana: nothing is paid, so there's no copy.
        var broke = Started(new EagerAgent(false), new EagerAgent());
        Flush(broke);
        broke.Emit(new ManaAdded(P1, Color.Green, 2));
        CastOnly(broke, Cards.Named("Chain Lightning"));
        Settle(broke);
        Assert.Empty(Copies(broke));
        Assert.Equal(20, Life(broke, P0));
    }

    [Fact]
    public void ChainOfPlasmaCopiesForTheTargetedPlayerWhoDiscards()
    {
        var game = Started(new EagerAgent(false), new EagerAgent());
        Flush(game);
        var card = Put(game, Bear("Kept"), 1, Zone.Hand);

        CastOnly(game, Cards.Named("Chain of Plasma"));
        Settle(game);

        Assert.Equal(Zone.Graveyard, Where(game, card));
        Assert.Equal(P1, Assert.Single(Copies(game)).Controller);
        Assert.Equal(17, Life(game, P0));
        Assert.Equal(17, Life(game, P1));

        // With an empty hand there's nothing to discard, and no copy.
        var empty = Started(new EagerAgent(false), new EagerAgent());
        Flush(empty);
        CastOnly(empty, Cards.Named("Chain of Plasma"));
        Settle(empty);
        Assert.Empty(Copies(empty));
        Assert.Equal(20, Life(empty, P0));
    }

    [Fact]
    public void ChainOfVaporAsksThePlayerWhoSacrificedTheLandToCopyIt()
    {
        // (Found on the way: "if the player does, they may copy this spell" asked the caster, and every chain spell's copy was the caster's.)
        var opponent = new EagerAgent();
        var game = Started(new EagerAgent(false), opponent);
        Flush(game);
        var theirs = Put(game, Bear("Theirs"), 1);
        var land = Put(game, Cards.Basic("Plains"), 1);
        var mine = Put(game, Bear("Mine"), 0);

        CastOnly(game, Cards.Named("Chain of Vapor"));
        Settle(game);

        Assert.Equal(Zone.Hand, Where(game, theirs));
        Assert.Equal(Zone.Graveyard, Where(game, land));
        Assert.Equal(P1, Assert.Single(Copies(game)).Controller);
        Assert.Equal(Zone.Hand, Where(game, mine));
    }

    [Fact]
    public void MindBombDealsEachPlayerThreeLessTheCardsTheyDiscarded()
    {
        // The caster keeps their hand; the other player discards one card of two.
        DecisionResponse Keep(Decision decision) => decision is ChooseTargets { Prompt: "Discard" } ? DecisionResponse.Of(Array.Empty<TargetRef>()) : null;
        DecisionResponse One(Decision decision) => decision is ChooseTargets { Prompt: "Discard" } discard ? DecisionResponse.Of(discard.Candidates.Take(1)) : null;
        var game = Started(new EagerAgent(answer: Keep), new EagerAgent(answer: One));
        Flush(game);
        var kept = Put(game, Bear("Kept"), 0, Zone.Hand);
        Put(game, Bear("A"), 1, Zone.Hand);
        Put(game, Bear("B"), 1, Zone.Hand);

        CastOnly(game, Cards.Named("Mind Bomb"));
        Settle(game);

        Assert.Equal(Zone.Hand, Where(game, kept));
        Assert.Equal(17, Life(game, P0));
        Assert.Single(game.State.Player(P1).Hand);
        Assert.Equal(18, Life(game, P1));
    }

    [Fact]
    public void MindBombSparesAPlayerWhoDiscardsThree()
    {
        var game = Started(new EagerAgent(), new EagerAgent());
        Flush(game);
        for (var i = 0; i < 4; i++)
            Put(game, Bear($"Card {i}"), 1, Zone.Hand);

        CastOnly(game, Cards.Named("Mind Bomb"));
        Settle(game);

        Assert.Single(game.State.Player(P1).Hand);
        Assert.Equal(20, Life(game, P1));
        Assert.Equal(17, Life(game, P0));
    }

    [Fact]
    public void IceCaveLetsAnotherPlayerPayTheManaCostToCounterTheSpell()
    {
        var game = Started(new EagerAgent(), new EagerAgent());
        Put(game, Cards.Named("Ice Cave"), 0);
        Flush(game);
        game.Emit(new ManaAdded(P1, Color.Green, 2));

        var bear = CastOnly(game, Bear());
        Settle(game);

        Assert.Equal(Zone.Graveyard, Where(game, bear));
        Assert.Equal(0, game.State.Player(P1).Pool.Of(Color.Green));
    }

    [Fact]
    public void IceCaveDoesNotAskTheCasterAndNeedsTheWholeCost()
    {
        // The caster would pay to counter their own spell if asked; the other player declines.
        var caster = new EagerAgent();
        var game = Started(caster, new EagerAgent(false));
        Put(game, Cards.Named("Ice Cave"), 0);
        Flush(game);
        game.Emit(new ManaAdded(P1, Color.Green, 2));
        var bear = CastOnly(game, Bear());
        Settle(game);
        Assert.Equal(Zone.Battlefield, Where(game, bear));
        Assert.DoesNotContain(caster.Asked, x => x is YesNo && x.Prompt.Contains("Pay", StringComparison.OrdinalIgnoreCase));

        // "That spell's mana cost" on the stack has its x: Blaze for 2 costs {2}{r}, which {r}{r} can't pay.
        DecisionResponse Two(Decision decision) => decision is ChooseNumber ? new DecisionResponse(Number: 2) : null;
        var short_ = Started(new EagerAgent(answer: Two), new EagerAgent());
        Put(short_, Cards.Named("Ice Cave"), 1);
        Flush(short_);
        short_.Emit(new ManaAdded(P1, Color.Red, 2));
        CastOnly(short_, Cards.Named("Blaze"));
        Settle(short_);
        Assert.Equal(18, Life(short_, P1));

        var paid = Started(new EagerAgent(answer: Two), new EagerAgent());
        Put(paid, Cards.Named("Ice Cave"), 1);
        Flush(paid);
        paid.Emit(new ManaAdded(P1, Color.Red, 3));
        CastOnly(paid, Cards.Named("Blaze"));
        Settle(paid);
        Assert.Equal(20, Life(paid, P1));
        Assert.Equal(0, paid.State.Player(P1).Pool.Of(Color.Red));
    }

    [Fact]
    public void MoonlightBargainKeepsTheCardsPaidForAndBinsTheRest()
    {
        var paid = 0;
        DecisionResponse TwoPayments(Decision decision) => decision is YesNo { Prompt: var prompt } && prompt.StartsWith("Pay 2 life", StringComparison.Ordinal) ? new DecisionResponse(Yes: ++paid <= 2) : null;
        var game = Started(new EagerAgent(answer: TwoPayments), new EagerAgent(false));
        Flush(game);
        var cards = Enumerable.Range(0, 5).Select(i => Put(game, Bear($"Top {i}"), 0, Zone.Library)).ToList();

        CastOnly(game, Cards.Named("Moonlight Bargain"));
        Settle(game);

        Assert.Equal(16, Life(game, P0));
        Assert.Equal(2, cards.Count(x => Where(game, x) == Zone.Hand));
        Assert.Equal(3, cards.Count(x => Where(game, x) == Zone.Graveyard));
        Assert.Equal(5, paid);
    }

    [Fact]
    public void MoonlightBargainCannotPayLifeItDoesNotHave()
    {
        var game = Started(new EagerAgent(), new EagerAgent(false));
        Flush(game);
        game.ChangeLife(P0, -17, "lose");
        var cards = Enumerable.Range(0, 5).Select(i => Put(game, Bear($"Top {i}"), 0, Zone.Library)).ToList();

        CastOnly(game, Cards.Named("Moonlight Bargain"));
        Settle(game);

        Assert.Equal(1, Life(game, P0));
        Assert.Single(cards, x => Where(game, x) == Zone.Hand);
        Assert.Equal(4, cards.Count(x => Where(game, x) == Zone.Graveyard));
    }

    [Fact]
    public void MangarasBlessingGainsLifeAndReturnsWhenAnOpponentMakesYouDiscardIt()
    {
        ObjectId blessing = default;
        Func<Decision, DecisionResponse> blessingFirst = decision => decision is ChooseTargets { Prompt: "Discard" } discard
            ? DecisionResponse.Of(discard.Candidates.OrderBy(x => x.IsObject && x.Object == blessing ? 0 : 1).Take(discard.Max)) : null;
        var game = Started(new EagerAgent(), new EagerAgent(false, blessingFirst));
        Flush(game);
        blessing = Put(game, Cards.Named("Mangara's Blessing"), 1, Zone.Hand);
        Put(game, Bear(), 1, Zone.Hand);

        CastOnly(game, Cards.Named("Mind Rot"));
        Settle(game);
        Assert.Equal(Zone.Graveyard, Where(game, blessing));
        Assert.Equal(22, Life(game, P1));

        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);
        Assert.Equal(Zone.Hand, Where(game, blessing));
    }

    [Fact]
    public void MangarasBlessingDoesNothingWhenYouDiscardItYourself()
    {
        var game = Started(new EagerAgent(), new EagerAgent(false));
        var blessing = Put(game, Cards.Named("Mangara's Blessing"), 1, Zone.Hand);

        game.Discard(P1, blessing, P1);
        Settle(game);
        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);

        Assert.Equal(20, Life(game, P1));
        Assert.Equal(Zone.Graveyard, Where(game, blessing));
    }

    [Fact]
    public void NephaliaAcademyPutsCardsAnOpponentMakesYouDiscardOnTopOfYourLibrary()
    {
        var game = Started(new EagerAgent(), new EagerAgent());
        Flush(game);
        Put(game, Cards.Named("Nephalia Academy"), 1);
        var first = Put(game, Bear("First"), 1, Zone.Hand);
        var second = Put(game, Bear("Second"), 1, Zone.Hand);

        CastOnly(game, Cards.Named("Mind Rot"));
        Settle(game);

        Assert.Equal(Zone.Library, Where(game, first));
        Assert.Equal(Zone.Library, Where(game, second));
        Assert.Contains(first, game.State.Player(P1).Library.Take(2));
        Assert.Contains(second, game.State.Player(P1).Library.Take(2));
        Assert.Equal(2, game.Log.OfType<Discarded>().Count(x => x.Player == P1));
        Assert.Contains(game.Log.OfType<Revealed>(), x => x.Objects.Contains(first));
    }

    [Fact]
    public void NephaliaAcademyIsOptionalAndOnlyForAnOpponentsDiscard()
    {
        var declining = Started(new EagerAgent(), new EagerAgent(false));
        Flush(declining);
        Put(declining, Cards.Named("Nephalia Academy"), 1);
        var card = Put(declining, Bear("Card"), 1, Zone.Hand);
        CastOnly(declining, Cards.Named("Mind Rot"));
        Settle(declining);
        Assert.Equal(Zone.Graveyard, Where(declining, card));

        // Its controller's own discard isn't replaced, even when they would say yes.
        var own = Started(new EagerAgent(), new EagerAgent());
        Put(own, Cards.Named("Nephalia Academy"), 1);
        var discarded = Put(own, Bear("Card"), 1, Zone.Hand);
        own.Discard(P1, discarded, P1);
        Assert.Equal(Zone.Graveyard, Where(own, discarded));

        // And only its controller's discards: the opponent's own cards go to their graveyard.
        var other = Started(new EagerAgent(), new EagerAgent());
        Put(other, Cards.Named("Nephalia Academy"), 0);
        var theirs = Put(other, Bear("Card"), 1, Zone.Hand);
        other.Discard(P1, theirs, P0);
        Assert.Equal(Zone.Graveyard, Where(other, theirs));
    }
}
