using System.Collections.Concurrent;
using System.Collections.Immutable;
using MTGEngine.Agents.Heuristics;
using MTGEngine.Agents.Search;

namespace MTGEngine.Tests;

/// <summary>
/// Choices asked for while something resolves, weighed by rollouts (<see cref="SearchOptions.Within"/>): the bot's own from games played against it, and that nothing it can't know is dealt as it lies.
/// </summary>
public sealed class WithinTests
{
    static readonly PlayerId P0 = new(0), P1 = new(1);

    static ObjectId Put(Game game, string name, PlayerId owner, Zone zone, int? at = null)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, name is "Swamp" or "Plains" or "Island" or "Mountain" or "Forest" ? Cards.Basic(name) : Cards.Named(name), owner, owner, Zone.Exile)));
        game.MoveToZone(id, zone, owner);
        return id;
    }

    /// <summary>The first player's third turn: what it has out, in hand and on top of its library once it has drawn a Hill Giant for the turn (the first the topmost, not known to anyone), the rest in the order of a seed; what the other has out.</summary>
    static Game Board(string[] mine, string[] hand, string[] top, string[] theirs, IDecisionMaker first, int lies = 101)
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Plains"), 20), (Cards.Named("Hill Giant"), 20));
        var game = GameExtensions.Started(Cards.DeckOf("A", [.. top.Select(x => (x == "Swamp" ? Cards.Basic(x) : Cards.Named(x), 1)), (Cards.Basic("Plains"), 20), (Cards.Named("Hill Giant"), 20)]), deck, first, new PassiveAgent(), 0);
        foreach (var player in new[] { P0, P1 })
            foreach (var card in game.State.Player(player).Hand.ToList())
                game.MoveToZone(card, Zone.Library);
        foreach (var name in mine)
            Put(game, name, P0, Zone.Battlefield);
        foreach (var name in theirs)
            Put(game, name, P1, Zone.Battlefield);
        foreach (var name in hand)
            Put(game, name, P0, Zone.Hand);
        // (Shuffled first, so that no one knows a card of either library, then the top put there.)
        var order = game.State.Player(P0).Library.ToList();
        var above = top.Prepend("Hill Giant").Select(name => order.First(x => game.State.Object(x).Card.Name == name)).ToList();
        game.Emit(new LibraryShuffled(P0, [.. above, .. order.Except(above).OrderBy(x => x.Value * 7919 % lies)]));
        game.Emit(new LibraryShuffled(P1, [.. game.State.Player(P1).Library.OrderBy(x => x.Value * 7907 % lies)]));
        game.Emit(new TurnBegan(3, P0));
        game.Emit(new SummoningSicknessCleared(P0));
        game.Emit(new SummoningSicknessCleared(P1));
        return game;
    }

    static SearchAgent Bot(int seed, bool within = true, Func<int, IDecisionMaker> players = null) => new(new HeuristicAgent(seed, restrain: true),
        new SearchOptions(Rollouts: 32, Seed: seed, Parallelism: 1, RolloutPolicy: players ?? (s => new HeuristicAgent(s)), HoldTricks: true, HoldInstants: true, Within: within));

    /// <summary>Casts one card, attacks with everything, and leaves what is asked on the way to the bot.</summary>
    sealed class Casts(string name, SearchAgent bot) : IGameDecisionMaker
    {
        public readonly List<(string Prompt, ImmutableList<string> Chosen)> Answered = [];

        public DecisionResponse Decide(GameState state, Decision decision) => throw new NotSupportedException();

        public DecisionResponse Decide(Game game, Decision decision)
        {
            game.Remember();
            if (decision is ChooseAction choose)
                return DecisionResponse.Choose(Math.Max(0, choose.Options.FindIndex(x => x is CastSpell cast && game.State.Object(cast.Card).Card.Name == name)));
            if (decision is ChooseAttackers attackers)
                return DecisionResponse.Of(attackers.Candidates);
            var response = bot.Decide(game, decision);
            Answered.Add((decision.Prompt, [.. (response.Targets ?? []).Where(x => x.IsObject).Select(x => game.State.Object(x.Object.Value).Card.Name)]));
            return response;
        }
    }

    static List<(string Prompt, ImmutableList<string> Chosen)> Asked(string casts, Func<IDecisionMaker, Game> board, SearchAgent bot, int life = 20)
    {
        var player = new Casts(casts, bot);
        var game = board(player);
        game.Emit(new LifeChanged(P0, life - 20, "test"));
        game.PlayTurn(P0);
        return player.Answered;
    }

    // Commune with Evil with Rite of the Moth and Emerge from the Cocoon in hand, three Plains and a Swamp out: it took Winter's Intervention and put the Swamp they waited for into the graveyard with two creatures to bring back.
    [Fact]
    public void It_takes_the_land_that_its_hand_waits_for()
    {
        List<string> Taken(bool within) => [.. Enumerable.Range(1, 3).Select(seed => Asked("Commune with Evil", first => Board(["Plains", "Plains", "Plains", "Swamp"], ["Commune with Evil", "Rite of the Moth", "Emerge from the Cocoon"],
            ["Winter's Intervention", "Swamp", "Vile Mutilator", "Shroudstomper"], ["Craw Wurm"], first), Bot(seed, within)).First(x => x.Prompt.Contains("into your hand")).Chosen.Single())];
        Assert.All(Taken(true), x => Assert.Equal("Swamp", x));
        Assert.All(Taken(false), x => Assert.NotEqual("Swamp", x));
    }

    // Drowned Diner's discard: Unable to Scream, the one card it had the mana left to cast and its only answer to the 7/6 that killed it next turn.
    [Fact]
    public void It_does_not_discard_the_one_answer_it_can_still_cast() =>
        Assert.All(Enumerable.Range(1, 3), seed => Assert.DoesNotContain("Unable to Scream", Asked("Faithless Looting", first => Board(["Mountain", "Island"], ["Faithless Looting", "Unable to Scream", "Glimmerburst"],
            ["Craw Wurm", "Craw Wurm"], ["Slavering Branchsnapper"], first), Bot(seed), life: 7).Single(x => x.Prompt.Contains("Discard")).Chosen));

    // Fear of Surveillance's surveil with three lands out and no land in hand, but three four-drops: it kept a fourth on top.
    [Fact]
    public void It_does_not_keep_a_fourth_card_it_cannot_cast_on_top() =>
        Assert.All(Enumerable.Range(1, 3), seed => Assert.Equal(["Unsettling Twins"], Asked("", first => Board(["Fear of Surveillance", "Plains", "Plains", "Plains"], ["Unsettling Twins", "Hill Giant"],
            ["Unsettling Twins"], [], first), Bot(seed)).Single(x => x.Prompt.StartsWith("Surveil")).Chosen));

    // Osseous Sticktwister's "may sacrifice a nonland permanent or discard a card", else 2 damage, on the opponent's turn: at 18 life with nothing in hand it gave up its only creature, and the next turn's too.
    [Fact]
    public void It_takes_two_damage_rather_than_give_up_its_only_creature() =>
        Assert.All(Enumerable.Range(1, 3), seed =>
        {
            var player = new Casts("", Bot(seed));
            var game = Board(["Plains", "Plains", "Plains", "Plains", "Hill Giant"], [], [], ["Osseous Sticktwister", "Grizzly Bears"], player);
            foreach (var card in new[] { "Raise Dead", "Terror", "Grizzly Bears", "Pacifism" })
                Put(game, card, P1, Zone.Graveyard);
            game.PlayTurn(P1);
            Assert.Contains(player.Answered, x => x.Prompt.StartsWith("Pay one of the costs", StringComparison.Ordinal));
            Assert.Contains(game.State.Battlefield, x => x.Controller == P0 && x.Card.Name == "Hill Giant");
            Assert.Equal(18, game.State.Player(P0).Life);
        });

    /// <summary>Notes the position it is first asked in.</summary>
    sealed class Noting(ConcurrentBag<GameState> seen, IDecisionMaker inner) : IDecisionMaker
    {
        bool _seen;

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (!_seen)
                seen.Add(state);
            _seen = true;
            return inner.Decide(state, decision);
        }
    }

    // What it was shown lies where it lay on every deal; the rest of its library and all of the opponent's cards are dealt anew.
    [Fact]
    public void Only_what_it_has_seen_is_dealt_as_it_lies()
    {
        ConcurrentBag<GameState> seen = [];
        Game game = null;
        ObjectId fifth = default, held = default;
        List<ObjectId> four = [];
        var asked = Asked("Commune with Evil", first =>
        {
            game = Board(["Plains", "Plains", "Plains", "Swamp"], ["Commune with Evil"], ["Winter's Intervention", "Swamp", "Vile Mutilator", "Shroudstomper", "Craw Wurm"], ["Hill Giant"], first);
            // The opponent holds a card no one has seen, and the fifth card from the top isn't one of the four looked at.
            held = game.State.Player(P1).Library[0];
            game.MoveToZone(held, Zone.Hand);
            four = [.. game.State.Player(P0).Library.Skip(1).Take(4)];
            fifth = game.State.Player(P0).Library[5];
            return game;
        }, Bot(1, players: s => new Noting(seen, new HeuristicAgent(s))));
        Assert.Contains(asked, x => x.Prompt.Contains("into your hand"));
        Assert.True(seen.Count >= 32);
        string At(GameState state, ObjectId id) => state.Object(id).Card.Name;
        Assert.All(seen, x => Assert.Equal(["Winter's Intervention", "Swamp", "Vile Mutilator", "Shroudstomper"], four.Select(id => At(x, id))));
        // (Craw Wurm lies fifth in the game, one card of 41; what the opponent holds is a land or a creature about as often.)
        Assert.InRange(seen.Count(x => At(x, fifth) == "Craw Wurm"), 0, seen.Count / 8);
        Assert.InRange(seen.Count(x => At(x, held) == "Plains"), seen.Count / 5, seen.Count * 4 / 5);
    }

    // Neither the order of its library nor what the opponent holds sways it: the same cards unseen, however they lie, and it makes the same of each answer to the last digit.
    // (Asked at every such choice of games between decks that surveil, scry, manifest dread, look at hands, put cards back and discard, on either's turn, for either's spells.)
    [Fact]
    public void How_the_unseen_cards_lie_changes_nothing()
    {
        string[] spells = ["Fear of Surveillance", "Oblivious Bookworm", "Faithless Looting", "Commune with Evil", "Duress", "Mind Rot", "Opt", "Unsettling Twins", "Unable to Scream", "Grizzly Bears", "Winter's Intervention", "Raise Dead"];
        var deck = Cards.DeckOf("A", [.. spells.Select(x => (Cards.Named(x), 2)), .. new[] { "Plains", "Swamp", "Island", "Mountain", "Forest" }.Select(x => (Cards.Basic(x), 5))]);
        List<Checking> all = [];
        for (var seed = 1; seed <= 2; seed++)
        {
            var players = new[] { new Checking(seed), new Checking(seed + 100) };
            Game.Start([deck, deck], players, seed).Run(maxTurns: 16);
            all.AddRange(players);
        }
        Assert.True(all.Sum(x => x.Checked.Count) >= 10, $"{all.Sum(x => x.Checked.Count)} choices");
        Assert.All(all, x => Assert.Empty(x.Swayed));
    }

    /// <summary>The bot, asked again at each choice on the way in games that differ only in how the cards it hasn't seen lie.</summary>
    sealed class Checking(int seed) : IGameDecisionMaker
    {
        readonly HeuristicAgent _plays = new(seed);

        public List<string> Checked { get; } = [];
        public List<string> Swayed { get; } = [];
        public HashSet<string> Seen { get; } = [];

        public DecisionResponse Decide(GameState state, Decision decision) => throw new NotSupportedException();

        public DecisionResponse Decide(Game game, Decision decision)
        {
            game.Remember();
            if (decision is not ChooseAction && Weighed(game, decision) is { } here)
            {
                Checked.Add($"{decision.GetType().Name} {(game.State.ActivePlayer == decision.Player ? "own turn" : "their turn")}: {decision.Prompt}");
                var way = game.Way.Value;
                // What it has seen by now, on the way or before, is dealt as it is: a card kept on top, one put back, the opponent's hand once looked at, its own face-down ones.
                var hidden = HiddenInformation.Hidden(game.State, decision.Player);
                var dealt = HiddenInformation.Redeal(way.From.State, decision.Player, new Random(seed), null, game.State);
                Swayed.AddRange(game.State.Objects.Values.Where(x => !hidden.Contains(x.Id) && dealt.Object(x.Id) is { } y && y.Card.Name != way.From.State.Object(x.Id).Card.Name).Select(x => $"turn {game.State.Turn}: {x.Card.Name} in {x.Zone} dealt anew"));
                foreach (var x in game.State.Objects.Values.Where(x => x.Zone == Zone.Library || x.Zone == Zone.Hand && x.Owner != decision.Player || x.FaceDown))
                    Seen.Add($"{x.Zone}, {(x.Owner == decision.Player ? "its own" : "the other's")}, {(hidden.Contains(x.Id) ? "unseen" : "seen")}");
                for (var other = 1; other <= 2; other++)
                {
                    var lies = HiddenInformation.Redeal(way.From.State, decision.Player, new Random(other), null, game.State);
                    string there = null;
                    var again = new Again(way.Answers, (x, asked) => there = Weighed(x, asked));
                    try
                    {
                        way.From.Copy([again, again], state: lies).Continue();
                    }
                    catch (OperationCanceledException)
                    {
                    }
                    if (there != here)
                        Swayed.Add($"turn {game.State.Turn}, {decision.Prompt}: {here}; and otherwise dealt {there}");
                }
            }
            return _plays.Decide(game.State, decision);
        }

        static string Weighed(Game game, Decision decision)
        {
            var bot = new SearchAgent(new HeuristicAgent(7, restrain: true), new SearchOptions(Rollouts: 8, Seed: 7, Parallelism: 1, RolloutPolicy: s => new HeuristicAgent(s), Within: true));
            bot.Decide(game, decision);
            return bot.LastWithin is { } x ? $"{x.Taken} of {string.Join(", ", x.Answers.Select(y => $"{y.Answer} {y.Rollouts} {y.WinChance:R}"))}" : null;
        }
    }

    sealed class Again(IReadOnlyList<(Decision Asked, DecisionResponse Answer)> given, Action<Game, Decision> then) : IGameDecisionMaker
    {
        int _next;

        public DecisionResponse Decide(GameState state, Decision decision) => throw new NotSupportedException();

        public DecisionResponse Decide(Game game, Decision decision)
        {
            game.Remember();
            if (_next < given.Count)
                return given[_next++].Answer;
            then(game, decision);
            throw new OperationCanceledException();
        }
    }

    [Fact]
    public void The_way_is_kept_only_where_it_is_asked_for_and_not_by_a_copy()
    {
        (int Asked, bool Kept)? there = null;
        var game = Board(["Mountain", "Island"], ["Faithless Looting"], [], [], new Looks(x => there = x));
        game.PlayTurn(P0);
        Assert.Equal((0, false), there);
        there = null;
        game = Board(["Mountain", "Island"], ["Faithless Looting"], [], [], new Looks(x => there = x, remember: true));
        game.PlayTurn(P0);
        // (The spell's action, the opponent's and its own passes aren't on the way any more: only the last pass is.)
        Assert.Equal((1, false), there);
    }

    sealed class Looks(Action<(int, bool)> say, bool remember = false) : IGameDecisionMaker
    {
        bool _copied;

        public DecisionResponse Decide(GameState state, Decision decision) => throw new NotSupportedException();

        public DecisionResponse Decide(Game game, Decision decision)
        {
            if (remember)
                game.Remember();
            if (decision is ChooseAction choose)
            {
                _copied = game.CanCopy && game.Copy([new PassiveAgent(), new PassiveAgent()]).Way is not null;
                return DecisionResponse.Choose(Math.Max(0, choose.Options.FindIndex(x => x is CastSpell)));
            }
            if (decision.Prompt.Contains("Discard"))
                say((game.Way?.Answers.Count ?? 0, _copied));
            return new PassiveAgent().Decide(game.State, decision);
        }
    }
}
