using MTGEngine.Agents;
using MTGEngine.Agents.Lookahead;
using MTGEngine.Agents.Heuristics;

namespace MTGEngine.Tests;

/// <summary>
/// Copying a game for lookahead: a copy plays exactly as the original from where it was copied, playing copies leaves
/// the original alone, a copy can stop after a turn, and hidden cards can be dealt again for the player looking ahead.
/// </summary>
public sealed class LookaheadTests
{
    static Deck RandomDeck(string player, Random rng)
    {
        var spells = Cards.All.Where(x => !x.IsLand).ToList();
        var lands = new[] { "Plains", "Island", "Swamp", "Mountain", "Forest" }.Select(Cards.Basic).ToList();
        List<CardDefinition> deck = [];
        for (var i = 0; i < 24; i++)
            deck.Add(spells[rng.Next(spells.Count)]);
        for (var i = 0; i < 16; i++)
            deck.Add(lands[rng.Next(lands.Count)]);
        return new Deck(player, deck.ToImmutableList());
    }

    static Deck[] Decks(int seed)
    {
        var rng = new Random(seed);
        return [RandomDeck("A", rng), RandomDeck("B", rng)];
    }

    [Fact]
    public void ACopiedRandomStreamDrawsWhatTheOriginalWould()
    {
        var original = new GameRandom(17);
        for (var i = 0; i < 50; i++)
            _ = (i % 4) switch { 0 => original.Next(), 1 => original.Next(i), 2 => original.Next(-3, i), _ => (int)(original.NextDouble() * 100) };
        var copy = original.Copy();

        for (var i = 0; i < 40; i++)
        {
            var expected = (i % 3) switch { 0 => original.Next(), 1 => original.Next(1, 7), _ => original.Next(52) };
            var actual = (i % 3) switch { 0 => copy.Next(), 1 => copy.Next(1, 7), _ => copy.Next(52) };
            Assert.Equal(expected, actual);
        }
        Assert.Equal(original.Samples, copy.Samples);
    }

    [Fact]
    public void TheRandomStreamIsTheOneTheGameAlwaysUsed()
    {
        // The engine's random numbers were new Random(seed)'s; seeded games and tests depend on them staying so.
        var stream = new GameRandom(5);
        var random = new Random(5);
        Assert.Equal(Enumerable.Range(0, 20).Select(i => random.Next(i + 1)), Enumerable.Range(0, 20).Select(i => stream.Next(i + 1)));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public void ACopyPlaysOnExactlyAsTheOriginalDid(int seed)
    {
        // Each copy is held to the original for the rest of its turn and two more: most copies, each short.
        var decks = Decks(seed);
        var picks = new Random(seed * 31);
        var result = CopyCheck.Run(agents => Game.Start(decks, agents, seed), [new RandomAgent(seed), new RandomAgent(seed + 100)], maxTurns: 16, _ => picks.Next(6) == 0, horizon: 2);

        Assert.True(result.Copies > 10, $"only {result.Copies} copies were made");
        Assert.True(result.Differences.Count == 0, string.Join("\n\n", result.Differences));
    }

    [Fact]
    public void ACopyPlaysOnToTheEndOfTheGameAsTheOriginalDid()
    {
        var decks = Decks(9);
        var picks = new Random(9);
        var result = CopyCheck.Run(agents => Game.Start(decks, agents, 9), [new RandomAgent(9), new RandomAgent(109)], maxTurns: 16, _ => picks.Next(60) == 0);

        Assert.True(result.Copies > 1, $"only {result.Copies} copies were made");
        Assert.True(result.Differences.Count == 0, string.Join("\n\n", result.Differences));
    }

    [Fact]
    public void ACopyStartsWithTheOriginalsEngineStateInCollectionsOfItsOwn()
    {
        // Behaviour alone can miss a shared collection whose contents happen not to matter in the games played, so the
        // copy's fields are checked directly: equal in content to the original's, and no mutable collection shared.
        var fields = typeof(Game).GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
        var checkedFields = 0;
        var actions = 0;
        var first = new FirstLook(game =>
        {
            var copy = game.Copy([new PassiveAgent(), new PassiveAgent()]);
            foreach (var field in fields)
            {
                var mine = field.GetValue(game);
                var theirs = field.GetValue(copy);
                if (field.Name is "_agents" or "_log" || field.FieldType == typeof(GameRandom))
                    continue;
                checkedFields++;
                Assert.True(StructuralText.Of(mine) == StructuralText.Of(theirs), $"Game.{field.Name} differs in the copy");
                var mutable = mine is System.Collections.IEnumerable && field.FieldType.Namespace == "System.Collections.Generic";
                Assert.False(mutable && ReferenceEquals(mine, theirs), $"Game.{field.Name} is shared between the game and its copy");
            }
        }, skip: 40, counter: () => actions++);
        var game = Game.Start(Decks(3), [first, new RandomAgent(5)], 3);
        game.Run(maxTurns: 6);

        Assert.True(actions > 40);
        Assert.True(checkedFields > 20);
    }

    /// <summary>Plays a copy one turn on with its own seed and agents at every action choice, then answers as the inner agent would.</summary>
    sealed class LookingAgent(IDecisionMaker inner, int seed) : IGameDecisionMaker
    {
        int _looks;
        public int Looks => _looks;

        public DecisionResponse Decide(Game game, Decision decision)
        {
            if (decision is ChooseAction)
            {
                var look = ++_looks;
                var copy = game.Copy([new RandomAgent(seed + look), new RandomAgent(seed - look)], seed: seed + look);
                try
                {
                    copy.Continue(throughTurn: game.State.Turn + 1);
                }
                catch (InvalidOperationException)
                {
                    // A runaway copy is the copy's own business.
                }
            }
            return inner.Decide(game.State, decision);
        }

        public DecisionResponse Decide(GameState state, Decision decision) => throw new InvalidOperationException();
    }

    [Theory]
    [InlineData(11)]
    [InlineData(12)]
    public void PlayingCopiesLeavesTheOriginalAsItWould(int seed)
    {
        var decks = Decks(seed);
        var plain = Game.Start(decks, [new RandomAgent(seed), new RandomAgent(seed + 100)], seed);
        plain.Run(maxTurns: 12);

        var looking = new LookingAgent(new RandomAgent(seed), seed * 1000);
        var watched = Game.Start(decks, [looking, new RandomAgent(seed + 100)], seed);
        watched.Run(maxTurns: 12);

        Assert.True(looking.Looks > 10);
        Assert.Equal(plain.Log.Select(StructuralText.Of), watched.Log.Select(StructuralText.Of));
    }

    [Fact]
    public void ACopyStopsAfterTheTurnItIsToldToWithoutEndingTheGame()
    {
        var decks = Decks(21);
        Game copy = null;
        var stopAt = 0;
        var first = new FirstLook(game =>
        {
            stopAt = game.State.Turn + 1;
            copy = game.Copy([new RandomAgent(1), new RandomAgent(2)], seed: 3);
        });
        var game = Game.Start(decks, [first, new RandomAgent(9)], 21);
        game.Run(maxTurns: 3);

        copy.Continue(throughTurn: stopAt);
        Assert.False(copy.State.Over);
        Assert.Equal(stopAt, copy.State.Turn);
        Assert.Throws<InvalidOperationException>(() => copy.Continue());
    }

    /// <summary>Runs an action once, at the first action choice after <paramref name="skip"/> of them, playing randomly (or passively, by default) otherwise.</summary>
    sealed class FirstLook(Action<Game> look, int skip = 0, Action counter = null) : IGameDecisionMaker
    {
        bool _looked;
        int _seen;
        readonly IDecisionMaker _play = skip > 0 ? new RandomAgent(77) : new PassiveAgent();

        public DecisionResponse Decide(Game game, Decision decision)
        {
            if (decision is ChooseAction)
            {
                counter?.Invoke();
                if (!_looked && _seen++ >= skip)
                {
                    _looked = true;
                    look(game);
                }
            }
            return _play.Decide(game.State, decision);
        }

        public DecisionResponse Decide(GameState state, Decision decision) => throw new InvalidOperationException();
    }

    [Fact]
    public void AGameIsCopiedOnlyWhileAPlayerChoosesAnAction()
    {
        var game = Game.Start(Decks(4), [new PassiveAgent(), new PassiveAgent()], 4);
        Assert.False(game.CanCopy);
        Assert.Throws<InvalidOperationException>(() => game.Copy([new PassiveAgent(), new PassiveAgent()]));
    }

    [Fact]
    public void RedealingShufflesOnlyWhatTheViewerCantSee()
    {
        var decks = Decks(8);
        GameState state = null;
        var game = Game.Start(decks, [new FirstLook(g => state = g.State), new PassiveAgent()], 8);
        game.Run(maxTurns: 1);

        var viewer = new PlayerId(0);
        var opponent = new PlayerId(1);
        var redealt = HiddenInformation.Redeal(state, viewer, new Random(1));
        string Card(GameState s, ObjectId id) => s.Object(id).Card.Name;
        IEnumerable<string> Cards(GameState s, IEnumerable<ObjectId> ids) => ids.Select(id => Card(s, id));

        // The viewer's hand is as it was; the opponent's hand and library hold the same cards between them, dealt again.
        Assert.Equal(Cards(state, state.Player(viewer).Hand), Cards(redealt, redealt.Player(viewer).Hand));
        Assert.Equal(Cards(state, state.Player(viewer).Library).Order(), Cards(redealt, redealt.Player(viewer).Library).Order());
        var hidden = state.Player(opponent).Hand.AddRange(state.Player(opponent).Library);
        Assert.Equal(Cards(state, hidden).Order(), Cards(redealt, hidden).Order());
        Assert.NotEqual(Cards(state, hidden), Cards(redealt, hidden));
        Assert.Equal(state.Player(opponent).Hand, redealt.Player(opponent).Hand);
        // Nothing public moved.
        Assert.All(state.Objects.Values.Where(x => x.Zone is not (Zone.Hand or Zone.Library)), x => Assert.Same(x, redealt.Object(x.Id)));
    }

    [Fact]
    public void ACardTheViewerHasSeenStaysWhereItIsWhenRedealt()
    {
        var viewer = new PlayerId(0);
        var opponent = new PlayerId(1);
        var bear = Cards.Vanilla("Bear", "{1}{G}", 2, 2);
        var game = GameExtensions.Started(
            Cards.DeckOf("A", (Cards.Basic("Swamp"), 20)),
            Cards.DeckOf("B", (bear, 1), (Cards.Named("Giant Growth"), 3), (Cards.Basic("Forest"), 16)),
            new PassiveAgent(), new PassiveAgent());
        var hand = game.State.Player(opponent).Hand;
        Assert.All(hand, id => Assert.False(game.State.Object(id).IsKnownTo(viewer)));
        Assert.All(hand, id => Assert.True(game.State.Object(id).IsKnownTo(opponent)));

        // The opponent's hand is revealed, so it's known to the viewer; their library isn't.
        game.Emit(new Revealed(hand));
        Assert.All(game.State.Player(opponent).Hand, id => Assert.True(game.State.Object(id).IsKnownTo(viewer)));
        Assert.All(game.State.Player(opponent).Library, id => Assert.False(game.State.Object(id).IsKnownTo(viewer)));
        for (var seed = 0; seed < 5; seed++)
        {
            var redealt = HiddenInformation.Redeal(game.State, viewer, new Random(seed));
            Assert.All(hand, id => Assert.Same(game.State.Object(id), redealt.Object(id)));
        }

        // A creature returned to its owner's hand from play is known to everyone; shuffled into a library, it isn't.
        var creature = game.State.Player(opponent).Hand.Concat(game.State.Player(opponent).Library).First(id => game.State.Object(id).Card.Name == "Bear");
        game.MoveToZone(creature, Zone.Battlefield, opponent);
        game.MoveToZone(creature, Zone.Hand, opponent);
        Assert.True(game.State.Object(creature).IsKnownTo(viewer));
        game.MoveToZone(creature, Zone.Library, opponent);
        Assert.True(game.State.Object(creature).IsKnownTo(viewer));
        game.Emit(new LibraryShuffled(opponent, game.State.Player(opponent).Library.Reverse().ToImmutableList()));
        Assert.False(game.State.Object(creature).IsKnownTo(viewer));
    }

    // The Search bot's rollouts had turned up the very card its opponent had manifested.
    [Fact]
    public void AnOpponentsManifestedCardIsDealtAgain()
    {
        var game = GameExtensions.Started(
            Cards.DeckOf("A", (Cards.Basic("Swamp"), 20)),
            Cards.DeckOf("B", (Cards.Vanilla("Bear", "{1}{G}", 2, 2), 1), (Cards.Named("Giant Growth"), 3), (Cards.Basic("Forest"), 16)),
            new PassiveAgent(), new PassiveAgent());
        var opponent = new PlayerId(1);
        var bear = game.State.Player(opponent).Hand.Concat(game.State.Player(opponent).Library).First(id => game.State.Object(id).Card.Name == "Bear");
        game.MoveToZone(bear, Zone.Library, opponent);
        Assert.NotNull(game.Manifest(bear, opponent));

        HashSet<string> SeenBy(int viewer) =>
            Enumerable.Range(0, 60).Select(seed => HiddenInformation.Redeal(game.State, new PlayerId(viewer), new Random(seed)).Object(bear)).Select(x =>
            {
                Assert.True(x.FaceDown && x.Zone == Zone.Battlefield);
                return x.Card.Name;
            }).ToHashSet();
        Assert.Contains("Forest", SeenBy(0));
        Assert.Contains("Giant Growth", SeenBy(0));
        Assert.Equal(["Bear"], SeenBy(1));
        // The opponent's cards are the same ones, in other places.
        var dealt = HiddenInformation.Redeal(game.State, new PlayerId(0), new Random(3));
        Assert.Equal(game.State.Objects.Values.Select(x => x.Card.Name).Order(), dealt.Objects.Values.Select(x => x.Card.Name).Order());
    }

    [Fact]
    public void DuressRevealsTheOpponentsHand()
    {
        var viewer = new PlayerId(0);
        var opponent = new PlayerId(1);
        var game = GameExtensions.Started(
            Cards.DeckOf("A", (Cards.Named("Duress"), 1), (Cards.Basic("Swamp"), 19)),
            Cards.DeckOf("B", (Cards.Named("Giant Growth"), 4), (Cards.Basic("Forest"), 16)),
            new HeuristicAgent(1, abilityChance: 0), new PassiveAgent());
        foreach (var card in game.State.Player(viewer).Hand.ToList())
            game.MoveToZone(card, Zone.Library);
        game.MoveToZone(game.State.Player(viewer).Library.First(id => game.State.Object(id).Card.Name == "Duress"), Zone.Hand, viewer);
        game.MoveToZone(game.State.Player(viewer).Library.First(id => game.State.Object(id).Card.Name == "Swamp"), Zone.Battlefield, viewer);
        game.Run(maxTurns: 1);

        Assert.Contains(game.State.Player(viewer).Graveyard, id => game.State.Object(id).Card.Name == "Duress");
        Assert.NotEmpty(game.State.Player(opponent).Hand);
        Assert.All(game.State.Player(opponent).Hand, id => Assert.True(game.State.Object(id).IsKnownTo(viewer)));
    }
}
