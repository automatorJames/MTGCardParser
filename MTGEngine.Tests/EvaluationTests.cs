using System.Collections.Immutable;
using MTGEngine.Agents;
using MTGEngine.Agents.Evaluation;

namespace MTGEngine.Tests;

/// <summary>The board evaluation points the right way on positions whose better side isn't in doubt, and is antisymmetric between two players.</summary>
public sealed class EvaluationTests
{
    static readonly PlayerId Me = new(0), Them = new(1);
    static readonly BoardEvaluator Eval = BoardEvaluator.Default;

    static CardDefinition Bear => Cards.Vanilla("Bear", "{1}{G}", 2, 2);

    static CardDefinition Keyworded(string name, int power, int toughness, params string[] keywords) =>
        Cards.Vanilla(name, "{3}", power, toughness) with { Keywords = [.. keywords.Select(CardDefinition.Normalize)] };

    /// <summary>Two players with twenty cards each and nothing in play; the first seven of each in hand.</summary>
    static Game Board(CardDefinition mine = null, CardDefinition theirs = null)
    {
        var forest = Cards.Basic("Forest");
        return GameExtensions.Started(
            Cards.DeckOf("A", (mine ?? Bear, 10), (forest, 10)),
            Cards.DeckOf("B", (theirs ?? Bear, 10), (forest, 10)), new PassiveAgent(), new PassiveAgent());
    }

    static void Play(Game game, PlayerId player, string name, int count = 1)
    {
        foreach (var card in game.State.Player(player).Hand.Concat(game.State.Player(player).Library).Select(game.State.Object).Where(x => x.Card.Name == name).Take(count).ToList())
            game.MoveToZone(card.Id, Zone.Battlefield, player);
    }

    static double Score(Game game) => Eval.Score(game.State, Me);

    [Fact]
    public void AnEvenPositionScoresZeroAndTheScoreIsAntisymmetric()
    {
        var game = Board();
        Assert.Equal(0, Score(game), 6);
        Play(game, Me, "Bear");
        Play(game, Me, "Forest", 2);
        Assert.True(Score(game) > 0);
        Assert.Equal(Score(game), -Eval.Score(game.State, Them), 6);
        Assert.Equal(1, Eval.WinProbability(game.State, Me) + Eval.WinProbability(game.State, Them), 6);
    }

    [Fact]
    public void TheCardsOfAPositionLeaveOutWhatThePlayerCantSee()
    {
        var game = Board(mine: Cards.Vanilla("Wolf", "{1}{G}", 2, 2));
        Play(game, Me, "Wolf");
        Play(game, Them, "Bear", 2);
        var hidden = game.State.Battlefield.First(x => x.Controller == Them).Id;
        game.Emit(new TurnedFace(hidden, FaceDown: true));
        var mine = PositionCards.Of(game.State, Me);
        var theirs = PositionCards.Of(game.State, Them);
        // Its owner knows the face-down card; the other player sees only that there is one.
        Assert.Equal(["?", "Bear"], mine.Where(x => x is { Zone: 'B', Mine: false }).Select(x => x.Card).Order(StringComparer.Ordinal));
        Assert.Equal(["Bear", "Bear"], theirs.Where(x => x is { Zone: 'B', Mine: true }).Select(x => x.Card));
        // Nobody's hand but one's own.
        Assert.DoesNotContain(mine, x => x is { Zone: 'H', Mine: false });
        Assert.Equal(game.State.Player(Me).Hand.Count, mine.Count(x => x.Zone == 'H'));
        Assert.DoesNotContain(theirs, x => x is { Zone: 'H', Mine: false });
    }

    [Fact]
    public void MoreLifeIsBetterAndALifePointMattersMoreWhenLow()
    {
        var game = Board();
        game.Emit(new LifeChanged(Me, -5, "test"));
        var at15 = Score(game);
        Assert.True(at15 < 0);
        game.Emit(new LifeChanged(Me, -10, "test"));
        var at5 = Score(game);
        game.Emit(new LifeChanged(Me, -1, "test"));
        var at4 = Score(game);
        Assert.True(at5 - at4 > (0 - at15) / 5, "a point at 5 life should be worth more than the average point between 20 and 15");
    }

    [Fact]
    public void ACreatureOnTheBattlefieldIsWorthMoreThanACardInHandAndBiggerIsBetter()
    {
        var game = Board(theirs: Cards.Vanilla("Giant", "{4}{G}", 5, 5));
        // A bear moved from hand to the battlefield: one card fewer in hand, one creature more.
        var before = Score(game);
        Play(game, Me, "Bear");
        Assert.True(Score(game) > before);
        // Their 5/5 against my 2/2.
        Play(game, Them, "Giant");
        Assert.True(Score(game) < 0);
    }

    [Fact]
    public void KeywordsAddValueEvasionMoreSoOnABiggerCreature()
    {
        var game = Board();
        var state = game.State;
        double Value(CardDefinition card) => EvaluationTerms.CreatureValue(new GameObject(new ObjectId(999), card, Me, Me, Zone.Battlefield), Characteristics.Of(state, new GameObject(new ObjectId(999), card, Me, Me, Zone.Battlefield)));

        Assert.True(Value(Keyworded("Flier", 2, 2, "Flying")) > Value(Keyworded("Plain", 2, 2)));
        Assert.True(Value(Keyworded("Toucher", 2, 2, "Deathtouch")) > Value(Keyworded("Plain", 2, 2)));
        var smallGain = Value(Keyworded("Small flier", 1, 1, "Flying")) - Value(Keyworded("Small", 1, 1));
        var bigGain = Value(Keyworded("Big flier", 6, 6, "Flying")) - Value(Keyworded("Big", 6, 6));
        Assert.True(bigGain > smallGain);
        Assert.True(Value(Keyworded("Wall", 0, 4, "Defender")) < Value(Keyworded("Body", 0, 4)) + 1e-9);
        // A vanilla creature has no abilities beyond its keywords to count.
        Assert.Equal(0.4 + 0.3 * 2 + 0.2 * 2, Value(Bear), 6);
    }

    [Fact]
    public void DamageMarkedLowersACreaturesWorth()
    {
        var game = Board();
        Play(game, Me, "Bear");
        var bear = game.BattlefieldOf(0).Single(x => x.Card.Name == "Bear");
        var healthy = Score(game);
        game.Emit(new DamageDealt(bear.Id, TargetRef.Of(bear.Id), 1, false));
        Assert.True(Score(game) < healthy);
    }

    [Fact]
    public void AFasterClockIsBetter()
    {
        var game = Board();
        Play(game, Me, "Bear", 2);
        Play(game, Them, "Bear", 2);
        var even = Score(game);
        Assert.Equal(0, even, 6);
        game.Emit(new LifeChanged(Them, -16, "test"));
        // Four power against four life: one turn from winning.
        var clock = Eval.Explain(game.State, Me).Single(x => x.Term == "Clock");
        Assert.Equal(2, clock.Mine, 6);
        Assert.True(clock.Contribution > 1);
    }

    [Fact]
    public void AWonGameScoresTheMostAndALostOneTheLeast()
    {
        var game = Board();
        game.Emit(new LifeChanged(Them, -20, "test"));
        game.Emit(new PlayerLost(Them, "life"));
        Assert.Equal(BoardEvaluator.Win, Score(game));
        Assert.Equal(-BoardEvaluator.Win, Eval.Score(game.State, Them));
    }

    [Fact]
    public void PersonalitiesWeighTheSidesDifferently()
    {
        var game = Board();
        game.Emit(new LifeChanged(Them, -6, "test"));
        game.Emit(new LifeChanged(Me, -6, "test"));
        Assert.Equal(0, Score(game), 6);
        var aggressive = Eval.With(new Dictionary<string, (double, double)> { ["Life"] = (0.8, 1.3) });
        Assert.True(aggressive.Score(game.State, Me) > 0, "an aggressive evaluator counts the opponent's lost life more than its own");
    }

    [Fact]
    public void FeaturesAndExplanationAgreeWithTheScore()
    {
        var game = Board();
        Play(game, Me, "Bear");
        Play(game, Them, "Forest", 3);
        var explained = Eval.Explain(game.State, Me);
        Assert.Equal(Score(game), explained.Sum(x => x.Contribution), 6);
        var features = Eval.Features(game.State, Me);
        Assert.Equal(Eval.Terms.Count * 2, features.Length);
        Assert.Equal(Score(game), Eval.Terms.Select((t, i) => Eval.Weights[t.Name].Mine * features[2 * i] - Eval.Weights[t.Name].Theirs * features[2 * i + 1]).Sum(), 6);
    }

    [Fact]
    public void RoleWeightsCountForTheFasterDeckOnly()
    {
        var game = GameExtensions.Started(
            Cards.DeckOf("Fast", (Cards.Vanilla("Bear", "{1}{G}", 2, 2), 20), (Cards.Basic("Forest"), 20)),
            Cards.DeckOf("Slow", (Cards.Vanilla("Giant", "{4}{G}", 5, 5), 20), (Cards.Basic("Forest"), 20)), new PassiveAgent(), new PassiveAgent());
        var plain = BoardEvaluator.Default;
        var racing = plain.With(new Dictionary<string, (double, double)>(), roleWeights: new Dictionary<string, (double, double)> { ["Life"] = (0, 1) });
        var before = game.State;
        double Gain(BoardEvaluator eval, PlayerId player, PlayerId hurt)
        {
            // What the other player's 5 life lost is worth to the player.
            var after = before with { Players = before.Players.Select(x => x.Id == hurt ? x with { Life = x.Life - 5 } : x).ToImmutableArray() };
            return eval.Score(after, player) - eval.Score(before, player);
        }

        Assert.Equal(1, Matchup.Role(game.State, Me));
        Assert.Equal(-1, Matchup.Role(game.State, Them));
        // The beatdown weighs the opponent's life more than the plain evaluation does, the control less.
        Assert.True(Gain(racing, Me, Them) > Gain(plain, Me, Them));
        Assert.True(Gain(racing, Them, Me) < Gain(plain, Them, Me));
        Assert.Equal(racing.ToJson(), plain.WithJson(racing.ToJson()).ToJson());
    }

    [Fact]
    public void SavedWeightsLoadBackTheSame()
    {
        var tuned = BoardEvaluator.Default.With(new Dictionary<string, (double, double)> { ["Life"] = (0.31, 0.29), ["Clock"] = (0.67, 0.6) }, scale: 1);
        var loaded = BoardEvaluator.Default.WithJson(tuned.ToJson());

        Assert.Equal(tuned.Scale, loaded.Scale);
        foreach (var term in tuned.Terms)
            Assert.Equal(tuned.Weights[term.Name], loaded.Weights[term.Name]);
        Assert.Throws<FormatException>(() => BoardEvaluator.Default.WithJson("""{"Scale": 1, "Weights": {"Lief": [1, 1]}}"""));
    }
}
