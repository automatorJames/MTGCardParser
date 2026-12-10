using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round two hundred and seventy-one: override batch 166 — replacing draws, searches and discards, and placing
/// cards in a library: Abundance's draw replaced by a reveal of the chosen kind, Aven Mindcensor's search of the top four,
/// Library of Leng's discard put on top, Sylvan Library's cards drawn this turn, Head Games and Jester's Mask, Dream
/// Harvest's exile to a total mana value, Over the Top's reveal per player — and, found on the way, draw replacements
/// chosen by the player who would draw (616.1) and applied to the draws that replace a draw (614.5), "until you reveal
/// three nonland cards" stopping at the first, and "search that player's library" searched by that player.
/// </summary>
public sealed class EngineRoundTwoHundredSeventyOneTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    /// <summary>Notes each decision, and answers it as told: targets by the pick given, else as offered; yes unless told; the option given, else the first; passes priority.</summary>
    sealed class Scripted(List<Decision> log = null, Func<GameState, ChooseTargets, IEnumerable<TargetRef>> pick = null, Func<ChooseOne, int> one = null, Func<YesNo, bool> yes = null) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision)
        {
            log?.Add(decision);
            return decision switch
            {
                ChooseTargets targets => DecisionResponse.Of((pick?.Invoke(state, targets) ?? targets.Candidates).Take(targets.Max)),
                YesNo asked => new DecisionResponse(Yes: yes?.Invoke(asked) ?? true),
                ChooseNumber asked => new DecisionResponse(Number: asked.Max),
                ChooseOne chosen => new DecisionResponse(one?.Invoke(chosen) ?? 0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
        }
    }

    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone == Zone.Library)
            game.MoveToZone(id, zone, owner, position: 0);
        else if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static Game Started(IDecisionMaker first = null, IDecisionMaker second = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), first ?? new Scripted(), second ?? new Scripted(yes: _ => false), 0);
        // A turn of its own: the opening turn's history is behind it.
        game.Emit(new TurnBegan(game.State.Turn + 1, P0));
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

    static ObjectId Cast(Game game, CardDefinition card)
    {
        Flush(game);
        var spell = Put(game, card, 0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        Settle(game);
        return spell;
    }

    static CardDefinition Bear(string name = "Bear") => Cards.Vanilla(name, "{1}{G}", 2, 2);

    static Zone Where(Game game, ObjectId id) => game.State.Object(id).Zone;

    static ImmutableList<ObjectId> Library(Game game, PlayerId player) => game.State.Player(player).Library;

    static ImmutableList<ObjectId> Hand(Game game, PlayerId player) => game.State.Player(player).Hand;

    static ImmutableList<ObjectId> Graveyard(Game game, PlayerId player) => game.State.Player(player).Graveyard;

    static bool Drew(Game game, PlayerId player) => game.State.ThisTurnEventList.OfType<Drew>().Any(x => x.Player == player);

    /// <summary>Empties a player's library into exile.</summary>
    static void EmptyLibrary(Game game, PlayerId player)
    {
        foreach (var id in Library(game, player).ToList())
            game.MoveToZone(id, Zone.Exile);
    }

    /// <summary>Picks the option of a draw-replacement choice by the name of the card stating it; the first option of any other choice.</summary>
    static Func<ChooseOne, int> Replacement(string name) => chosen => chosen.Prompt.StartsWith("Choose the replacement", StringComparison.Ordinal) ? chosen.Options.IndexOf(name) : 0;

    /// <summary>Targets what the chooser doesn't control first.</summary>
    static IEnumerable<TargetRef> OthersFirst(GameState state, ChooseTargets targets) =>
        targets.Candidates.OrderBy(x => x.IsObject && state.Object(x.Object.Value)?.Controller == targets.Player ? 1 : 0);

    // --- Abundance -----------------------------------------------------------------------------------------------------

    [Fact]
    public void AbundanceReplacesADrawWithARevealOfTheChosenKindAndNoDrawTriggers()
    {
        List<Decision> log = [];
        // Land is the first choice.
        var game = Started(new Scripted(log));
        Put(game, Cards.Named("Abundance"), 0);
        // "Whenever you draw a card, you may have target player mill a card."
        Put(game, Cards.Named("Jace's Erasure"), 0);
        var land = Library(game, P0)[0];
        var lower = Put(game, Bear("Lower Bear"), 0, Zone.Library);
        var upper = Put(game, Bear("Upper Bear"), 0, Zone.Library);
        var size = Library(game, P0).Count;

        game.Draw(P0, 1);
        game.CheckStateAndTriggers();

        Assert.Equal([land], Hand(game, P0));
        // The other cards revealed go to the bottom; the library is the land fewer.
        Assert.Equal(size - 1, Library(game, P0).Count);
        Assert.Equal([lower, upper], Library(game, P0).TakeLast(2).OrderBy(x => x.Value).ToList());
        // A replaced draw is no draw (614.6, 121.6): nothing drawn, no "whenever you draw a card" trigger.
        Assert.False(Drew(game, P0));
        Assert.Empty(game.State.Stack);
        Assert.Contains(log, x => x is YesNo { Player: var asked } && asked == P0);
        Assert.Contains(log, x => x is ChooseOne { Options.Count: 2 } && x.Player == P0);
    }

    [Fact]
    public void AbundanceRevealsUntilANonlandCardWhenNonlandIsChosen()
    {
        var game = Started(new Scripted(one: _ => 1));
        Put(game, Cards.Named("Abundance"), 0);
        var bear = Put(game, Bear(), 0, Zone.Library);
        var forest = Put(game, Cards.Basic("Forest"), 0, Zone.Library);

        game.Draw(P0, 1);

        Assert.Equal([bear], Hand(game, P0));
        Assert.Equal(forest, Library(game, P0)[^1]);
    }

    [Fact]
    public void AbundanceDeclinedLeavesTheDrawToHappen()
    {
        var game = Started(new Scripted(yes: asked => !asked.Prompt.StartsWith("You may", StringComparison.Ordinal)));
        Put(game, Cards.Named("Abundance"), 0);
        Put(game, Cards.Named("Jace's Erasure"), 0);
        var bear = Put(game, Bear(), 0, Zone.Library);

        game.Draw(P0, 1);
        game.CheckStateAndTriggers();

        Assert.Equal([bear], Hand(game, P0));
        Assert.True(Drew(game, P0));
        Assert.Single(game.State.Stack);
    }

    [Fact]
    public void AbundanceWithAnEmptyLibraryReplacesTheDrawAndThePlayerDoesntLose()
    {
        var game = Started();
        Put(game, Cards.Named("Abundance"), 0);
        EmptyLibrary(game, P0);

        game.Draw(P0, 1);
        game.CheckStateAndTriggers();

        Assert.False(game.P0().DrewFromEmptyLibrary);
        Assert.False(game.P0().Lost);
        Assert.Empty(Hand(game, P0));

        // Without it, the draw from an empty library loses the game.
        var plain = Started();
        EmptyLibrary(plain, P0);
        plain.Draw(P0, 1);
        Assert.True(plain.P0().DrewFromEmptyLibrary);
    }

    [Fact]
    public void AbundanceWithNoCardOfTheChosenKindPutsEveryCardRevealedOnTheBottom()
    {
        var game = Started();
        Put(game, Cards.Named("Abundance"), 0);
        EmptyLibrary(game, P0);
        var first = Put(game, Bear("First"), 0, Zone.Library);
        var second = Put(game, Bear("Second"), 0, Zone.Library);

        game.Draw(P0, 1);

        Assert.Empty(Hand(game, P0));
        Assert.Equal([first, second], Library(game, P0).OrderBy(x => x.Value).ToList());
    }

    // --- Draw replacements together (616.1, 614.5) ---------------------------------------------------------------------

    [Fact]
    public void ThePlayerWhoWouldDrawChoosesWhichDrawReplacementApplies()
    {
        // Underrealm Lich: "if you would draw a card, instead look at the top three cards of your library, then put one into
        // your hand and the rest into your graveyard."
        List<Decision> log = [];
        var game = Started(new Scripted(log, one: Replacement("Underrealm Lich")));
        Put(game, Cards.Named("Abundance"), 0);
        Put(game, Cards.Named("Underrealm Lich"), 0);

        game.Draw(P0, 1);

        var choice = Assert.Single(log.OfType<ChooseOne>(), x => x.Prompt.StartsWith("Choose the replacement", StringComparison.Ordinal));
        Assert.Equal(P0, choice.Player);
        Assert.Equal(["Abundance", "Underrealm Lich"], choice.Options);
        Assert.Single(Hand(game, P0));
        Assert.Equal(2, Graveyard(game, P0).Count);
        // Abundance didn't apply as well: it wasn't offered.
        Assert.DoesNotContain(log, x => x is YesNo);

        var other = Started(new Scripted(one: Replacement("Abundance")));
        Put(other, Cards.Named("Abundance"), 0);
        Put(other, Cards.Named("Underrealm Lich"), 0);
        other.Draw(P0, 1);
        Assert.Single(Hand(other, P0));
        Assert.Empty(Graveyard(other, P0));
    }

    [Fact]
    public void ADeclinedOptionalReplacementLeavesTheDrawToTheOtherReplacement()
    {
        var game = Started(new Scripted(one: Replacement("Abundance"), yes: asked => !asked.Prompt.StartsWith("You may", StringComparison.Ordinal)));
        Put(game, Cards.Named("Abundance"), 0);
        Put(game, Cards.Named("Underrealm Lich"), 0);

        game.Draw(P0, 1);

        Assert.Single(Hand(game, P0));
        Assert.Equal(2, Graveyard(game, P0).Count);
    }

    [Fact]
    public void TheDrawThatReplacesADrawCanBeReplacedInTurn()
    {
        // Notion Thief: "if an opponent would draw a card except the first one they draw in each of their draw steps,
        // instead that player skips that draw and you draw a card." Its controller's draw is Underrealm Lich's to replace.
        var game = Started();
        Put(game, Cards.Named("Notion Thief"), 1);
        Put(game, Cards.Named("Underrealm Lich"), 1);

        game.Draw(P0, 1);

        Assert.Empty(Hand(game, P0));
        Assert.Single(Hand(game, P1));
        Assert.Equal(2, Graveyard(game, P1).Count);
        Assert.False(Drew(game, P1));
    }

    [Fact]
    public void AReplacementDoesntReplaceTheDrawItMakesItself()
    {
        // Breathstealer's Crypt: "if a player would draw a card, instead they draw a card and reveal it. if it's a creature
        // card, that player discards it unless they pay 3 life." The draw it makes is drawn.
        var game = Started();
        Put(game, Cards.Named("Breathstealer's Crypt"), 0);
        var bear = Put(game, Bear(), 0, Zone.Library);

        game.Draw(P0, 1);

        Assert.Equal([bear], Hand(game, P0));
        // "That player discards it unless they pay 3 life": the player who drew pays, not an opponent of the Crypt's controller.
        Assert.Equal(17, game.P0().Life);
        Assert.Single(game.State.ThisTurnEventList.OfType<Drew>(), x => x.Player == P0);
    }

    // --- Aven Mindcensor ---------------------------------------------------------------------------------------------

    [Fact]
    public void AvenMindcensorLimitsAnOpponentsSearchToTheTopFourCards()
    {
        List<Decision> log = [];
        var game = Started(new Scripted(log));
        Put(game, Cards.Named("Aven Mindcensor"), 1);
        var forest = Put(game, Cards.Basic("Forest"), 0, Zone.Library);
        for (var i = 0; i < 3; i++)
            Put(game, Bear(), 0, Zone.Library);

        Cast(game, Cards.Named("Rampant Growth"));

        // The search offered the one basic land among the top four, and none of the library below them.
        var search = Assert.Single(log.OfType<ChooseTargets>(), x => x.Prompt.StartsWith("Search", StringComparison.Ordinal));
        Assert.Equal([TargetRef.Of(forest)], search.Candidates);
        Assert.Equal(Zone.Battlefield, Where(game, forest));
        // Searching part of a library is searching it (701.19).
        Assert.Contains(game.State.ThisTurnEventList, x => x is LibrarySearched { Player: var searcher } && searcher == P0);
    }

    [Fact]
    public void AvenMindcensorFindsNothingBelowTheTopFourAndLeavesItsControllersSearchAlone()
    {
        var game = Started();
        Put(game, Cards.Named("Aven Mindcensor"), 1);
        for (var i = 0; i < 4; i++)
            Put(game, Bear(), 0, Zone.Library);
        Cast(game, Cards.Named("Rampant Growth"));
        Assert.DoesNotContain(game.State.Battlefield, x => x.Card.Name == "Forest");

        var own = Started();
        Put(own, Cards.Named("Aven Mindcensor"), 0);
        for (var i = 0; i < 4; i++)
            Put(own, Bear(), 0, Zone.Library);
        Cast(own, Cards.Named("Rampant Growth"));
        Assert.Contains(own.State.Battlefield, x => x.Card.Name == "Forest");
    }

    // --- Head Games, Jester's Mask -----------------------------------------------------------------------------------

    [Fact]
    public void HeadGamesPutsTheHandOnTopAndTheCasterSearchesForThatManyCards()
    {
        List<Decision> log = [];
        // The caster hands back lands: the Plains among what it's offered.
        var game = Started(new Scripted(log, pick: (state, targets) => targets.Prompt.StartsWith("Search", StringComparison.Ordinal) ? targets.Candidates.Where(x => state.Object(x.Object.Value)?.Card.Name == "Plains") : targets.Candidates));
        var bears = Enumerable.Range(0, 3).Select(_ => Put(game, Bear(), 1, Zone.Hand)).ToList();
        var library = Library(game, P1).Count;

        Cast(game, Cards.Named("Head Games"));

        var search = Assert.Single(log.OfType<ChooseTargets>(), x => x.Prompt.StartsWith("Search", StringComparison.Ordinal));
        Assert.Equal(P0, search.Player);
        Assert.Equal(library + 3, search.Candidates.Count);
        // "That many cards" of no stated quality: all three are found.
        Assert.Equal((3, 3), (search.Min, search.Max));
        Assert.Equal(3, Hand(game, P1).Count);
        Assert.All(Hand(game, P1), x => Assert.Equal("Plains", game.State.Object(x).Card.Name));
        Assert.All(bears, x => Assert.Equal(Zone.Library, Where(game, x)));
        Assert.Contains(game.Log, x => x is LibraryShuffled { Player: var shuffled } && shuffled == P1);
    }

    [Fact]
    public void HeadGamesWithAnEmptyHandFindsNothingAndUnderAvenMindcensorSearchesTheTopFour()
    {
        List<Decision> log = [];
        var game = Started(new Scripted(log));
        Cast(game, Cards.Named("Head Games"));
        Assert.Empty(Hand(game, P1));
        Assert.DoesNotContain(log, x => x is ChooseTargets { Prompt: var prompt } && prompt.StartsWith("Search", StringComparison.Ordinal));

        List<Decision> censored = [];
        var other = Started(new Scripted(censored));
        Put(other, Cards.Named("Aven Mindcensor"), 1);
        Put(other, Bear(), 1, Zone.Hand);
        Put(other, Bear(), 1, Zone.Hand);
        Cast(other, Cards.Named("Head Games"));
        var search = Assert.Single(censored.OfType<ChooseTargets>(), x => x.Prompt.StartsWith("Search", StringComparison.Ordinal));
        Assert.Equal(4, search.Candidates.Count);
        Assert.Equal(2, Hand(other, P1).Count);
    }

    [Fact]
    public void JestersMaskDoesTheSameFromItsActivatedAbility()
    {
        var game = Started(new Scripted(pick: (state, targets) => targets.Candidates.Where(x => !x.IsObject || state.Object(x.Object.Value)?.Card.Name != "Bear")));
        var mask = Put(game, Cards.Named("Jester's Mask"), 0);
        game.Emit(new Untapped(mask));
        Put(game, Bear(), 1, Zone.Hand);
        Put(game, Bear(), 1, Zone.Hand);
        Flush(game);

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == mask), P0);
        Settle(game);

        Assert.Equal(Zone.Graveyard, Where(game, mask));
        Assert.Equal(2, Hand(game, P1).Count);
        Assert.All(Hand(game, P1), x => Assert.Equal("Plains", game.State.Object(x).Card.Name));
    }

    [Fact]
    public void SearchThatPlayersLibraryIsTheSearchOfTheOneWhoseEffectItIs()
    {
        // Dichotomancy: "for each tapped nonland permanent target opponent controls, search that player's library for a card
        // with the same name as that permanent. put those cards onto the battlefield under your control …".
        List<Decision> log = [];
        var game = Started(new Scripted(log), new Scripted(log));
        var tapped = Put(game, Bear(), 1);
        game.Emit(new Tapped(tapped));
        var copy = Put(game, Bear(), 1, Zone.Library);

        Cast(game, Cards.Named("Dichotomancy"));

        var search = Assert.Single(log.OfType<ChooseTargets>(), x => x.Prompt.StartsWith("Search", StringComparison.Ordinal));
        Assert.Equal(P0, search.Player);
        Assert.Equal(Zone.Battlefield, Where(game, copy));
        Assert.Equal(P0, game.State.Object(copy).Controller);
    }

    // --- Library of Leng ---------------------------------------------------------------------------------------------

    [Fact]
    public void LibraryOfLengPutsACardAnEffectDiscardsOnTopOfTheLibrary()
    {
        List<Decision> log = [];
        // Mind Rot aimed at its caster.
        var game = Started(new Scripted(log, pick: (_, targets) => targets.Candidates.Where(x => x.IsPlayer && x.Player == P0).DefaultIfEmpty(targets.Candidates[0])));
        Put(game, Cards.Named("Library of Leng"), 0);
        var first = Put(game, Bear("First"), 0, Zone.Hand);
        var second = Put(game, Bear("Second"), 0, Zone.Hand);

        Cast(game, Cards.Named("Mind Rot"));

        Assert.Empty(Hand(game, P0));
        Assert.Equal([first, second], Library(game, P0).Take(2).OrderBy(x => x.Value).ToList());
        // Still discarded ("discard it, but …"), and not revealed.
        Assert.Equal(2, game.State.ThisTurnEventList.OfType<Discarded>().Count(x => x.Player == P0));
        Assert.DoesNotContain(game.Log, x => x is Revealed);
        Assert.Equal(2, log.OfType<YesNo>().Count(x => x.Prompt.Contains("on top of your library", StringComparison.Ordinal)));
    }

    [Fact]
    public void LibraryOfLengLeavesADiscardToACostAlone()
    {
        List<Decision> log = [];
        var game = Started(new Scripted(log));
        Put(game, Cards.Named("Library of Leng"), 0);
        // Wild Mongrel: "discard a card: this creature gets +1/+1 …".
        var mongrel = Put(game, Cards.Named("Wild Mongrel"), 0);
        var card = Put(game, Bear(), 0, Zone.Hand);

        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == mongrel), P0);
        Settle(game);

        Assert.Equal(Zone.Graveyard, Where(game, card));
        Assert.DoesNotContain(log, x => x is YesNo { Prompt: var prompt } && prompt.Contains("on top of your library", StringComparison.Ordinal));
    }

    // --- Sylvan Library ----------------------------------------------------------------------------------------------

    /// <summary>The draw step's draw, then Sylvan Library's trigger, as the draw step begins.</summary>
    static void DrawStep(Game game)
    {
        game.Draw(P0, 1);
        game.Emit(new StepBegan(Step.Draw, P0));
        Settle(game);
    }

    [Fact]
    public void SylvanLibraryChoosesAmongCardsDrawnThisTurnAndPutsBackTheOnesNotPaidFor()
    {
        List<Decision> log = [];
        var paid = 0;
        // Of the cards drawn this turn, the two drawn by Sylvan Library are chosen; 4 life is paid for the first only.
        var game = Started(new Scripted(log, pick: (_, targets) => targets.Prompt.StartsWith("Choose cards", StringComparison.Ordinal) ? targets.Candidates.OrderBy(x => x.Object.Value.Value) : targets.Candidates,
            yes: asked => !asked.Prompt.StartsWith("Pay 4 life", StringComparison.Ordinal) || paid++ == 0));
        Put(game, Cards.Named("Sylvan Library"), 0);
        var kept = Put(game, Bear("Kept"), 0, Zone.Hand);
        var drawn = Enumerable.Range(0, 3).Select(n => Put(game, Bear($"Drawn {n}"), 0, Zone.Library)).Reverse().ToList();

        DrawStep(game);

        // The card in hand before the turn wasn't drawn this turn, so it isn't offered.
        var choice = Assert.Single(log.OfType<ChooseTargets>(), x => x.Prompt.StartsWith("Choose cards", StringComparison.Ordinal));
        Assert.Equal(drawn.OrderBy(x => x.Value), choice.Candidates.Select(x => x.Object.Value).OrderBy(x => x.Value));
        Assert.Equal((2, 2), (choice.Min, choice.Max));
        Assert.Equal(16, game.P0().Life);
        Assert.Equal(3, Hand(game, P0).Count);
        Assert.Contains(kept, Hand(game, P0));
        // One of the two chosen went back on top of the library.
        Assert.Contains(Library(game, P0)[0], drawn.Skip(1));
    }

    [Fact]
    public void SylvanLibraryWithoutTheLifeToPayPutsBothCardsBack()
    {
        var game = Started(new Scripted());
        Put(game, Cards.Named("Sylvan Library"), 0);
        game.Emit(new LifeChanged(P0, -17, "test"));
        var drawn = Enumerable.Range(0, 3).Select(n => Put(game, Bear($"Drawn {n}"), 0, Zone.Library)).Reverse().ToList();

        DrawStep(game);

        Assert.Equal(3, game.P0().Life);
        Assert.Single(Hand(game, P0));
        Assert.Equal(2, Library(game, P0).Take(2).Count(drawn.Contains));
    }

    [Fact]
    public void SylvanLibraryDeclinedDrawsNothingMore()
    {
        var game = Started(new Scripted(yes: _ => false));
        Put(game, Cards.Named("Sylvan Library"), 0);

        DrawStep(game);

        Assert.Single(Hand(game, P0));
        Assert.Equal(20, game.P0().Life);
    }

    // --- Dream Harvest -----------------------------------------------------------------------------------------------

    [Fact]
    public void DreamHarvestExilesUntilATotalManaValueOfFiveAndLetsTheCasterCastThemFree()
    {
        var game = Started();
        var plains = Library(game, P1)[0];
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 1, Zone.Library);
        var bear = Put(game, Bear(), 1, Zone.Library);
        var other = Put(game, Bear("Other Bear"), 1, Zone.Library);
        var land = Put(game, Cards.Basic("Plains"), 1, Zone.Library);

        Cast(game, Cards.Named("Dream Harvest"));

        // 0 + 2 + 2 + 1: five reached at the bolt; the plains beneath stays.
        Assert.All([land, other, bear, bolt], x => Assert.Equal(Zone.Exile, Where(game, x)));
        Assert.Equal(Zone.Library, Where(game, plains));
        Assert.Contains(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == bolt && x.Free);
        Assert.Contains(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == bear && x.Free);
        // Cast: the land exiled this way can't be played.
        Assert.DoesNotContain(game.LegalActions(P0), x => x is PlayLand { Card: var played } && played == land);
    }

    // --- Over the Top --------------------------------------------------------------------------------------------------

    [Fact]
    public void OverTheTopRevealsForEachPlayerAsManyCardsAsTheirNonlandPermanents()
    {
        var game = Started();
        Put(game, Bear(), 0);
        Put(game, Bear(), 0);
        Put(game, Cards.Basic("Forest"), 0);
        Put(game, Bear(), 1);
        var forest = Library(game, P0)[0];
        var bolt = Put(game, Cards.Named("Lightning Bolt"), 0, Zone.Library);
        var bear = Put(game, Bear("Revealed Bear"), 0, Zone.Library);
        var plains = Library(game, P1)[0];
        var next = Library(game, P1)[1];

        Cast(game, Cards.Named("Over the Top"));

        Assert.Equal(Zone.Battlefield, Where(game, bear));
        Assert.Equal(P0, game.State.Object(bear).Controller);
        Assert.Equal(Zone.Graveyard, Where(game, bolt));
        Assert.Equal(Zone.Library, Where(game, forest));
        // The opponent controls one nonland permanent: one card, a permanent card, onto the battlefield under their control.
        Assert.Equal(Zone.Battlefield, Where(game, plains));
        Assert.Equal(P1, game.State.Object(plains).Controller);
        Assert.Equal(Zone.Library, Where(game, next));
    }

    // --- Quarry Colossus -----------------------------------------------------------------------------------------------

    [Fact]
    public void QuarryColossusPutsTheCreatureJustBeneathTheTopXCards()
    {
        var game = Started(new Scripted(pick: OthersFirst));
        var victim = Put(game, Bear(), 1);
        for (var i = 0; i < 3; i++)
            Put(game, Cards.Basic("Plains"), 0);
        var above = Library(game, P1).Take(3).ToList();

        Cast(game, Cards.Named("Quarry Colossus"));

        // Three plains: three cards above it, the fourth from the top.
        Assert.Equal(Zone.Library, Where(game, victim));
        Assert.Equal(3, Library(game, P1).IndexOf(victim));
        Assert.Equal(above, Library(game, P1).Take(3).ToList());
    }

    [Fact]
    public void QuarryColossusWithMorePlainsThanCardsPutsTheCreatureAtTheBottom()
    {
        var game = Started(new Scripted(pick: OthersFirst));
        EmptyLibrary(game, P1);
        Put(game, Cards.Basic("Plains"), 1, Zone.Library);
        var victim = Put(game, Bear(), 1);
        for (var i = 0; i < 2; i++)
            Put(game, Cards.Basic("Plains"), 0);

        Cast(game, Cards.Named("Quarry Colossus"));

        Assert.Equal(victim, Library(game, P1)[^1]);
        Assert.Equal(2, Library(game, P1).Count);
    }

    // --- Reveal until that many ----------------------------------------------------------------------------------------

    [Fact]
    public void FathomTrawlRevealsUntilThreeNonlandCardsNotOne()
    {
        var game = Started();
        EmptyLibrary(game, P0);
        var cards = new List<ObjectId>();
        foreach (var card in new[] { "Forest", "Bear 3", "Forest", "Bear 2", "Forest", "Bear 1" })
            cards.Add(Put(game, card == "Forest" ? Cards.Basic("Forest") : Bear(card), 0, Zone.Library));

        Cast(game, Cards.Named("Fathom Trawl"));

        Assert.Equal(3, Hand(game, P0).Count);
        Assert.All(Hand(game, P0), x => Assert.StartsWith("Bear", game.State.Object(x).Card.Name, StringComparison.Ordinal));
        // The two lands revealed among them go to the bottom; the one below the third bear was never revealed.
        Assert.Equal(cards[0], Library(game, P0)[0]);
    }
}
