using System.Runtime.CompilerServices;
using System.Text.Json;
using MTGEngine.Agents.Evaluation;
using MTGEngine.Agents.Heuristics;
using MTGEngine.Agents.Search;
using Xunit.Abstractions;

namespace MTGEngine.Tests;

/// <summary>What the arena's <c>record=</c> writes: that it is what happened, that nothing in it was hidden from the player, and that a file goes on where it ends.</summary>
public sealed class DecisionRecordTests(ITestOutputHelper output)
{
    static string Root([CallerFilePath] string here = null) => Path.GetDirectoryName(Path.GetDirectoryName(here));

    /// <summary>One of the draft decks in decks/dsk.</summary>
    static Deck Draft(string name) => new(name, File.ReadLines(Path.Combine(Root(), "decks", "dsk", name, "curated.txt")).Select(x => x.Trim().Split(' ', 2))
        .TakeWhile(x => !x[0].StartsWith("Sideboard")).Where(x => x.Length == 2 && int.TryParse(x[0], out _))
        .SelectMany(x => Enumerable.Repeat(x[1] is "Forest" or "Plains" or "Island" or "Swamp" or "Mountain" ? Cards.Basic(x[1]) : Cards.Named(x[1]), int.Parse(x[0]))).ToImmutableList());

    static SearchAgent Bot(int seed, double explore = 0, DeckModel decks = null) => new(new HeuristicAgent(seed, restrain: true),
        new SearchOptions(Rollouts: 6, Seed: seed, Parallelism: 4, RolloutPolicy: s => new HeuristicAgent(s), HoldTricks: true, HoldInstants: true, Explore: explore, Decks: decks));

    /// <summary>Notes, beside each searched decision, where the game's log stood, and hands the game itself to <paramref name="look"/>.</summary>
    sealed class Noting(SearchAgent bot, List<(SearchedDecision Made, int LogAt)> noted, Action<Game, SearchedDecision> look) : IGameDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => bot.Decide(state, decision);

        public DecisionResponse Decide(Game game, Decision decision)
        {
            SearchedDecision made = null;
            bot.OnSearched = x => made = x;
            var response = bot.Decide(game, decision);
            if (made is not null)
            {
                noted.Add((made, game.Log.Count));
                look?.Invoke(game, made);
            }
            return response;
        }
    }

    static (Game Game, List<(SearchedDecision Made, int LogAt)> Noted) Play(string first, string second, int seed, double explore = 0, Action<Game, SearchedDecision> look = null, int turns = 16)
    {
        var noted = new List<(SearchedDecision, int)>();
        Deck[] decks = [Draft(first), Draft(second)];
        var model = new DeckModel(decks);
        var game = Game.Start(decks, [new Noting(Bot(seed, explore, model), noted, look), new Noting(Bot(seed + 7919, explore, model), noted, look)], seed, mulligans: true);
        game.Run(maxTurns: turns);
        return (game, noted);
    }

    /// <summary>The same position with everything the player can't see changed about: the opponent's hand and library, who is under their face-down cards, the player's own library (unless <paramref name="ownLibrary"/> is false).</summary>
    static GameState Elsewhere(GameState state, PlayerId me, int seed, bool ownLibrary = true)
    {
        var rng = new Random(seed);
        var other = HiddenInformation.Redeal(state, me, rng);
        foreach (var down in state.Battlefield.Concat(state.Stack.Where(x => x.Spell is not null).Select(x => state.Object(x.Spell.Value))).Where(x => x is { FaceDown: true } && x.Controller != me))
        {
            var hidden = other.Player(down.Owner).Library.Concat(other.Player(down.Owner).Hand).Select(other.Object).Where(x => !x.IsKnownTo(me) && x.Card.IsLand != down.Card.IsLand).ToList();
            if (hidden.Count == 0)
                continue;
            var (under, over) = (hidden[rng.Next(hidden.Count)], other.Object(down.Id));
            other = other.WithObject(over with { Card = under.Card, OriginalCard = under.OriginalCard, FrontFace = under.FrontFace })
                .WithObject(under with { Card = over.Card, OriginalCard = over.OriginalCard, FrontFace = over.FrontFace });
        }
        if (!ownLibrary)
            foreach (var id in state.Player(me).Library)
                other = other.WithObject(state.Object(id));
        return other;
    }

    static string Line(SearchedDecision x) => DecisionRecord.Line(x, "1-0", 0, "mine", "theirs", 1, 10, "bot");

    // Each line read back and held against the game's log: what was cast at what, activated, played, attacked with and blocked.
    [Theory]
    [InlineData("g-u-manifest-dread", "u-b-eerie-control", 1), InlineData("r-w-aggro", "b-g-delirium", 2), InlineData("u-r-rooms", "w-b-reanimator", 3)]
    public void A_recorded_game_is_what_the_log_says(string first, string second, int seed)
    {
        var (game, noted) = Play(first, second, seed, explore: 0.3);
        var kinds = new Dictionary<string, int>();
        var wrong = new List<string>();
        var answered = new List<string>();
        for (var n = 0; n < noted.Count; n++)
        {
            var (made, at) = noted[n];
            var me = made.Player;
            using var json = JsonDocument.Parse(DecisionRecord.Line(made, "1-0", n, "mine", "theirs", game.State.Winner == me ? 1 : 0, game.State.Turn, "bot"));
            var line = json.RootElement;
            var option = line.GetProperty("options")[line.GetProperty("chosen").GetInt32()];
            var cards = line.GetProperty("cards");
            // The rows' objects: on the battlefield, by what only the state itself says of them.
            var ids = PositionCards.Of(made.State, me).Select(x => x.Id).ToList();
            Assert.Equal(ids.Count, cards.GetArrayLength());
            ObjectId At(JsonElement place) => ids[place.GetInt32()];
            TargetRef? Target(JsonElement place) => place.GetInt32() switch { -1 => TargetRef.Of(me), -2 => TargetRef.Of(made.State.OpponentsOf(me).First()), -3 => null, var i => TargetRef.Of(ids[i]) };
            // What the player did until they were next asked (by the search), or the next turn began.
            var after = game.Log.Skip(at).Take((n + 1 < noted.Count ? noted.Skip(n + 1).Where(x => x.Made.Player == me).Select(x => x.LogAt).DefaultIfEmpty(game.Log.Count).First() : game.Log.Count) - at).TakeWhile(x => x is not TurnBegan).ToList();
            var kind = option.GetProperty("attack").ValueKind != JsonValueKind.Null ? "attack" : option.GetProperty("block").ValueKind != JsonValueKind.Null ? "block" : option.GetProperty("kind").GetString();
            kinds[kind] = kinds.GetValueOrDefault(kind) + 1;
            void Same(bool same, string what)
            {
                if (!same)
                    wrong.Add($"decision {n}, turn {made.State.Turn} {made.State.Step}, {option.GetProperty("text")}: {what}; then {string.Join(", ", after.Take(12))}");
            }
            var source = option.GetProperty("source").GetInt32() is var place && place >= 0 ? ids[place] : (ObjectId?)null;
            switch (kind)
            {
                case "land":
                    Same(after.OfType<LandPlayed>().FirstOrDefault(x => x.Player == me)?.Land == source, "another land was played");
                    break;
                case "cast":
                    var cast = after.OfType<SpellCast>().FirstOrDefault(x => x.Item.Controller == me)?.Item;
                    Same(cast?.Spell == source, $"cast {cast?.Spell}");
                    if (option.GetProperty("targets").GetArrayLength() > 0)
                        Same(option.GetProperty("targets").EnumerateArray().Select(Target).All(x => x is null || cast?.Targets?.Contains(x.Value) == true), $"at {string.Join(", ", cast?.Targets ?? [])}");
                    break;
                case "activate":
                    var activated = after.OfType<AbilityActivated>().FirstOrDefault(x => x.Item.Controller == me && x.Item.Source == source)?.Item;
                    Same(activated is not null, "nothing activated");
                    if (option.GetProperty("targets").GetArrayLength() > 0)
                        Same(option.GetProperty("targets").EnumerateArray().Select(Target).All(x => x is null || activated?.Targets?.Contains(x.Value) == true), $"at {string.Join(", ", activated?.Targets ?? [])}");
                    break;
                case "unlock":
                    Same(after.OfType<DoorUnlocked>().FirstOrDefault() is { } door && door.Room == source && door.Back == (option.GetProperty("ability").GetInt32() == 1), "another door");
                    break;
                case "attack":
                    var attackers = after.OfType<AttackersDeclared>().FirstOrDefault()?.Attackers ?? [];
                    // The attack is planned as combat begins. The opponent may answer first: the player is asked again, and that decision takes the plan's place.
                    if (!after.Any(x => x is AttackersDeclared) && after.OfType<SpellCast>().FirstOrDefault(x => x.Item.Controller != me)?.Item is { } answer
                        && noted.Skip(n + 1).FirstOrDefault(x => x.Made.Player == me).Made is { } again && again.State.Turn == made.State.Turn && again.State.Step == Step.BeginCombat)
                    {
                        answered.Add($"decision {n}: {made.State.Object(answer.Spell ?? default)?.Card.Name} at {string.Join(", ", answer.Targets?.Select(x => x.Object is { } o ? made.State.Object(o)?.Card.Name : "a player") ?? [])} came before the attack, {option.GetProperty("text")}");
                        break;
                    }
                    Same(option.GetProperty("attack").EnumerateArray().Select(At).ToHashSet().SetEquals(attackers), $"attacked with {string.Join(", ", attackers.Select(x => made.State.Object(x)?.Card.Name))}");
                    break;
                case "block":
                    var blocks = after.OfType<BlockersDeclared>().FirstOrDefault()?.Blocks ?? [];
                    Same(option.GetProperty("block").EnumerateArray().Select(x => (At(x[0]), At(x[1]))).ToHashSet().SetEquals(blocks), $"blocked {string.Join(", ", blocks)}");
                    break;
                case "pass":
                    Same(!after.TakeWhile(x => x is not StepBegan).Any(x => x is SpellCast { Item.Controller: var who } && who == me || x is LandPlayed { Player: var by } && by == me), "played something");
                    break;
            }
            foreach (var attacker in line.GetProperty("combat").EnumerateArray())
                Same(made.State.Object(At(attacker[0])).Attacking && attacker[1].EnumerateArray().All(b => made.State.Object(At(b)).Blocks(At(attacker[0]))), "combat");
        }
        output.WriteLine($"{noted.Count} decisions: {string.Join(", ", kinds.Select(x => $"{x.Key} {x.Value}"))}; {noted.Count(x => x.Made.Explored)} explored");
        output.WriteLine(string.Join("\n", answered.Concat(wrong)));
        Assert.True(wrong.Count == 0, string.Join("\n", wrong));
    }

    // The same line, word for word, whatever the opponent holds, draws next or has face down, and whatever is on top of the player's own library.
    // And the search itself, asked again with what the opponent hides changed about: the same plans with the same means. (Its own library in another
    // order is shuffled by the same luck into another, so only its plans are the same then.)
    [Theory]
    [InlineData("g-u-manifest-dread", "g-u-manifest-dread", 4), InlineData("u-b-eerie-control", "w-u-eerie", 5)]
    public void Nothing_the_player_cant_know_is_in_a_line_or_in_the_search(string first, string second, int seed)
    {
        var (told, faceDown) = (0, 0);
        var model = new DeckModel([Draft(first), Draft(second)]);
        var (searched, asked, differ) = (0, 0, new List<string>());
        SearchedDecision Again(Game game, GameState state, PlayerId me)
        {
            SearchedDecision made = null;
            var bot = Bot(99, decks: model);
            bot.OnSearched = x => made = x;
            try
            {
                game.Copy(game.State.Players.Select(p => (IDecisionMaker)new Once(p.Id == me ? bot : null)).ToList(), seed: 1, state: state).Continue(maxTurns: int.MaxValue, throughTurn: game.State.Turn);
            }
            catch (OperationCanceledException) { }
            return made;
        }
        var (_, noted) = Play(first, second, seed, turns: 12, look: (game, made) =>
        {
            // (Each is searched three times over: a sample does.)
            if (searched++ % 6 != 0)
                return;
            var (here, there) = (Again(game, game.State, made.Player), Again(game, Elsewhere(game.State, made.Player, seed + asked, ownLibrary: false), made.Player));
            var shuffled = Again(game, Elsewhere(game.State, made.Player, seed + asked), made.Player);
            asked++;
            string Told(SearchedDecision x) => x is null ? "not searched" : string.Join(" | ", x.Options.Select(o => $"{o.Plan.Describe(x.State, x.Actions, x.Player)} {o.Mean:F4}/{o.Rollouts}")) + $" -> {x.Chosen}, {x.Prior}";
            if (here?.Options.Count != shuffled?.Options.Count)
                differ.Add($"turn {game.State.Turn} {game.State.Step}, its own library in another order: {Told(here)}\n   {Told(shuffled)}");
            if (Told(here) != Told(there))
                differ.Add($"turn {game.State.Turn} {game.State.Step} (face down across: {game.State.Battlefield.Count(x => x.FaceDown && x.Controller != made.Player)})\n   {Told(here)}\n   {Told(there)}");
        });
        for (var n = 0; n < noted.Count; n++)
        {
            var made = noted[n].Made;
            var other = Elsewhere(made.State, made.Player, seed + n);
            Assert.Equal(Line(made), Line(made with { State = other }));
            // (It would show: the standard evaluation's own numbers do tell the two apart.)
            told += BoardEvaluator.Default.Features(made.State, made.Player).SequenceEqual(BoardEvaluator.Default.Features(other, made.Player)) ? 0 : 1;
            faceDown += made.State.Battlefield.Any(x => x.FaceDown && x.Controller != made.Player) ? 1 : 0;
        }
        output.WriteLine($"{noted.Count} decisions, {told} where the hand would have shown, {faceDown} with a face-down card of the opponent's; asked again, {differ.Count} of {asked} differ\n{string.Join("\n", differ)}");
        Assert.True(told > 0);
        Assert.True(asked > 4);
        Assert.Empty(differ);
    }

    /// <summary>Asks the bot once and stops the copy.</summary>
    sealed class Once(SearchAgent bot) : IGameDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => throw new OperationCanceledException();

        public DecisionResponse Decide(Game game, Decision decision)
        {
            bot?.Decide(game, decision);
            throw new OperationCanceledException();
        }
    }

    // A plan played only as far as the judges look goes through the very positions that one played to its end does.
    [Fact]
    public void A_short_playout_is_the_beginning_of_a_whole_one()
    {
        var (asked, positions, over, dealt, apart) = (0, 0, 0, 0, 0);
        Play("r-w-aggro", "g-u-manifest-dread", 6, turns: 10, look: (game, made) =>
        {
            if (asked++ % 5 != 0)
                return;
            var bot = Bot(5, decks: new DeckModel([Draft("r-w-aggro"), Draft("g-u-manifest-dread")]));
            var plans = made.Options.Select(x => x.Plan).ToList();
            var (whole, brief) = (bot.Study(game, made.Player, made.Actions, plans, 1, asked, horizon: 2), bot.Study(game, made.Player, made.Actions, plans, 1, asked, horizon: 2, whole: false, elsewhere: true));
            for (var plan = 0; plan < plans.Count; plan++)
            {
                // Carried out on a deal apart as well, which is another than the playout's: the opponent's hand tells, where it has cards.
                var (own, there) = (brief[plan][0].Carried, brief[plan][0].Elsewhere);
                Assert.Null(whole[plan][0].Elsewhere);
                Assert.True(there.Over || there.StackIsEmpty || there.Turn > made.State.Turn);
                Assert.InRange(there.Turn, made.State.Turn, made.State.Turn + 1);
                string Held(GameState x) => string.Join(", ", x.Player(new(1 - made.Player.Value)).Hand.Select(id => x.Object(id).Card.Name));
                if (made.State.Player(new(1 - made.Player.Value)).Hand.Count > 1)
                    (dealt, apart) = (dealt + 1, apart + (Held(own) == Held(there) ? 0 : 1));
                for (var turn = 0; turn <= 2; turn++)
                {
                    GameState At(SearchAgent.StudiedPlayout x) => turn == 0 ? x.Carried : x.At[turn];
                    string Told(SearchAgent.StudiedPlayout x) => DecisionRecord.Leaf(At(x), made.Player, "1-0", 0, plan, 0, null, bot.Judged(At(x), made.State.Turn, made.Player));
                    Assert.Equal(Told(whole[plan][0]), Told(brief[plan][0]));
                    Assert.Equal(whole[plan][0].Leaf, brief[plan][0].Leaf);
                    positions++;
                    over += At(brief[plan][0]).Over ? 1 : 0;
                    // (The plan carried out: nothing of it left on the stack, an attack or block fought, and no later than the next turn.)
                    if (turn == 0 && At(brief[plan][0]) is { Over: false } done && done.Turn == made.State.Turn)
                        Assert.True(done.StackIsEmpty && (plans[plan] is { Attackers: not { Count: > 0 }, Blocks: null } || done.Step >= Step.CombatDamage), $"{made.Options[plan].Plan}: {done.Turn} {done.Step}");
                    else if (turn == 0)
                        Assert.InRange(At(brief[plan][0]).Turn, made.State.Turn, made.State.Turn + 1);
                }
            }
        });
        output.WriteLine($"{positions} positions, {over} of them the game's end");
        Assert.True(positions > 20);
        Assert.True(dealt > 5 && apart > dealt * 0.8, $"{apart} of {dealt} dealt apart");
    }

    /// <summary>Who knows which card in a hand or a library, worked out from the events of the game's log alone: what was shown, looked at, or put there from where everyone sees it.</summary>
    sealed class Shown(IReadOnlyList<PlayerId> everyone)
    {
        readonly Dictionary<ObjectId, HashSet<PlayerId>> _known = [];
        readonly HashSet<ObjectId> _down = [];
        int _read;

        HashSet<PlayerId> Of(ObjectId id) => _known.TryGetValue(id, out var to) ? to : _known[id] = [];

        public Shown Read(IReadOnlyList<GameEvent> log, int end)
        {
            for (; _read < end; _read++)
                switch (log[_read])
                {
                    case ZoneMoved moved:
                        // Between hidden places a card stays known to whoever knew it; so does one exiled face down.
                        if (moved.From is not (Zone.Hand or Zone.Library or Zone.Outside) && !(moved.From == Zone.Exile && _down.Contains(moved.Object)))
                            _known[moved.Object] = [.. everyone];
                        else if (moved.To is not (Zone.Hand or Zone.Library))
                            _known.Remove(moved.Object);
                        _down.Remove(moved.Object);
                        break;
                    case TurnedFace turned:
                        if (turned.Unseen || turned.KnownBy is not null)
                            _known[turned.Object] = turned is { Unseen: false, KnownBy: { } by } ? [by] : [];
                        if (turned.FaceDown)
                            _down.Add(turned.Object);
                        else
                            _down.Remove(turned.Object);
                        break;
                    case Revealed revealed:
                        foreach (var id in revealed.Objects)
                            Of(id).UnionWith(revealed.To is { } to ? [to] : everyone);
                        break;
                    case Scryed scryed:
                        foreach (var id in scryed.Top.Concat(scryed.Bottom))
                            Of(id).Add(scryed.Player);
                        break;
                    case LibraryShuffled shuffled:
                        foreach (var id in shuffled.Order)
                            _known.Remove(id);
                        break;
                }
            return this;
        }

        /// <summary>The cards in the other player's hand that this one knows.</summary>
        public List<ObjectId> InHand(GameState state, PlayerId viewer) =>
            state.Players.Where(x => x.Id != viewer).SelectMany(x => x.Hand).Where(x => _known.TryGetValue(x, out var to) && to.Contains(viewer)).OrderBy(x => x.Value).ToList();
    }

    static List<ObjectId> Marked(GameState state, PlayerId viewer) =>
        state.Players.Where(x => x.Id != viewer).SelectMany(x => x.Hand).Where(x => state.Object(x).IsKnownTo(viewer)).OrderBy(x => x.Value).ToList();

    /// <summary>Holds what the game takes each player to know against its log at every decision.</summary>
    sealed class Held(IDecisionMaker inner, Shown shown, Action<List<ObjectId>> seen) : IGameDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => inner.Decide(state, decision);

        public DecisionResponse Decide(Game game, Decision decision)
        {
            shown.Read(game.Log, game.Log.Count);
            foreach (var viewer in game.State.PlayerIds)
            {
                var known = shown.InHand(game.State, viewer);
                Assert.Equal(known, Marked(game.State, viewer));
                seen(known);
            }
            return inner is IGameDecisionMaker knowing ? knowing.Decide(game, decision) : inner.Decide(game.State, decision);
        }
    }

    // A card named in the opponent's hand was shown openly before that decision, and one that was shown is named: a hidden card in the record would be learned as knowledge, a forgotten one never.
    [Theory]
    [InlineData("g-u-manifest-dread", "w-b-reanimator", 1), InlineData("g-u-manifest-dread", "w-b-reanimator", 4)]
    public void A_card_named_in_the_opponents_hand_was_shown(string first, string second, int seed)
    {
        var (game, noted) = Play(first, second, seed, explore: 0.2, turns: 24);
        var shown = new Shown([.. game.State.PlayerIds]);
        var named = 0;
        foreach (var (made, at) in noted)
        {
            var (state, me) = (made.State, made.Player);
            var known = shown.Read(game.Log, at).InHand(state, me);
            Assert.Equal(known, Marked(state, me));
            var line = JsonDocument.Parse(Line(made)).RootElement.GetProperty("cards").EnumerateArray().Where(x => x[1].GetString() == "H" && x[2].GetInt32() == 0).Select(x => x[0].GetString()).Order().ToList();
            Assert.Equal(known.Select(x => (state.Object(x).FrontFace ?? state.Object(x).Card).Name).Order().ToList(), line);
            named += line.Count;
        }
        output.WriteLine($"{noted.Count} decisions, {named} cards named in the opponent's hand");
        Assert.True(named > 0);
    }

    // The same at every decision of quick games between all the draft decks.
    [Fact]
    public void What_a_player_knows_of_a_hand_is_what_was_shown()
    {
        var decks = Directory.GetDirectories(Path.Combine(Root(), "decks", "dsk")).Where(x => File.Exists(Path.Combine(x, "curated.txt"))).Select(Path.GetFileName).Order().Select(Draft).ToList();
        var (asked, known) = (0, 0);
        Parallel.ForEach(Enumerable.Range(0, decks.Count * 4), new ParallelOptions { MaxDegreeOfParallelism = 4 }, g =>
        {
            Deck[] pair = [decks[g % decks.Count], decks[(g + 1 + g / decks.Count) % decks.Count]];
            var shown = new Shown([new(0), new(1)]);
            void Seen(List<ObjectId> x)
            {
                Interlocked.Increment(ref asked);
                Interlocked.Add(ref known, x.Count > 0 ? 1 : 0);
            }
            var game = Game.Start(pair, [new Held(new HeuristicAgent(g), shown, Seen), new Held(new HeuristicAgent(g + 7919), shown, Seen)], g, mulligans: true);
            game.Run(maxTurns: 40);
        });
        output.WriteLine($"{decks.Count} decks; {known} of {asked} looks at a hand knew a card of it ({(double)known / asked:P1})");
        Assert.True(known > 0);
    }

    // Decisions drawn by turns: at most one of a turn, any of it as likely as any other, and counted by one over the chance each was taken with, those taken stand for all.
    [Theory]
    [InlineData(0, 0.4), InlineData(0, 1), InlineData(0.3, 0)]
    public void Decisions_drawn_stand_for_all(double share, double perTurn)
    {
        // Turn 3 has one decision, turn 4 five, turn 6 two (turn 5 none).
        int[] turns = [3, 4, 4, 4, 4, 4, 6, 6];
        const int games = 200_000;
        var counted = new double[turns.Length];
        var often = new int[turns.Length];
        for (var game = 0; game < games; game++)
        {
            var took = new List<int>();
            var draw = new DecisionDraw<int>(new Random(game), share, perTurn, (x, chance) =>
            {
                took.Add(x);
                often[x]++;
                counted[x] += 1 / chance;
            });
            for (var i = 0; i < turns.Length; i++)
            {
                var one = i;
                draw.Meet(turns[i], () => one);
            }
            draw.TurnOver();
            if (perTurn > 0)
                Assert.Equal(took.Count, took.Select(x => turns[x]).Distinct().Count());
        }
        Assert.All(counted, x => Assert.InRange(x / games, 0.97, 1.03));
        Assert.All(often.Zip(turns), x => Assert.InRange(x.First / (double)games, (perTurn > 0 ? perTurn / turns.Count(t => t == x.Second) : share) * 0.97, (perTurn > 0 ? perTurn / turns.Count(t => t == x.Second) : share) * 1.03));
    }

    // Decisions written one by one: a file cut off anywhere keeps the whole ones, none is written twice, and another run's file is refused.
    [Fact]
    public void Decisions_are_written_one_by_one_and_none_twice()
    {
        var path = Path.Combine(Path.GetTempPath(), $"decisions-{Guid.NewGuid():N}.jsonl.gz");
        byte[] Line(int game, int d) => GameRecordFile.Pack($$"""{"v":1,"game":"5-{{game}}","d":{{d}},"teacher":"t","text":"é{{new string('x', 40)}}"}""" + "\n", packed: true);
        try
        {
            var ends = new List<long> { 0 };
            using (var file = new DecisionFile(path, 5, "t"))
                // (As they are done, the games' mixed up.)
                foreach (var (game, d) in new[] { (1, 0), (0, 1), (1, 1), (0, 0) })
                {
                    Assert.True(file.Add($"5-{game}", d, Line(game, d)));
                    Assert.False(file.Add($"5-{game}", d, Line(game, d)));
                    ends.Add(file.Bytes);
                }
            var whole = File.ReadAllBytes(path);
            for (var cut = 0; cut <= whole.Length; cut++)
            {
                File.WriteAllBytes(path, whole[..cut]);
                using (var file = new DecisionFile(path, 5, "t"))
                {
                    // (One whose text is whole and only the end of its packing cut off may be kept too.)
                    Assert.InRange(file.Known, ends.Count(x => x > 0 && x <= cut), ends.Count(x => x > 0 && x <= cut + 16));
                    foreach (var (game, d) in new[] { (1, 0), (0, 1), (1, 1), (0, 0) })
                        file.Add($"5-{game}", d, Line(game, d));
                }
                using var again = new DecisionFile(path, 5, "t");
                Assert.Equal(4, again.Known);
            }
            Assert.Throws<ArgumentException>(() => new DecisionFile(path, 6, "t"));
            Assert.Throws<ArgumentException>(() => new DecisionFile(path, 5, "u"));
        }
        finally
        {
            File.Delete(path);
            File.Delete(path + ".tmp");
        }
    }

    // A decision's playouts can be played later, on a copy kept from when it was made, and come to what they do in a study at that moment, whatever the order.
    [Fact]
    public void A_playout_on_a_kept_copy_is_the_studys()
    {
        Deck[] decks = [Draft("b-g-delirium"), Draft("b-r-sacrifice")];
        var checkedOnes = 0;
        Game kept = null;
        ChooseAction asked = null;
        var search = new SearchAgent(new HeuristicAgent(3), new SearchOptions(Seed: 3, Parallelism: 1, RolloutPolicy: s => new HeuristicAgent(s)));
        IReadOnlyList<IReadOnlyList<SearchAgent.StudiedPlayout>> then = null;
        List<Plan> plans = null;
        var watcher = new Asking(new HeuristicAgent(3), (game, choose) =>
        {
            if (kept is not null || game.State.Turn < 5 || !game.CanCopy || !SearchAgent.KeyStop(game.State, choose.Player) || search.Plans(game, choose) is not { Count: > 1 } found)
                return;
            (plans, asked) = (found, choose);
            then = search.Study(game, choose.Player, choose.Options, plans, 2, 7, horizon: 2, whole: false);
            kept = game.Copy([new HeuristicAgent(1), new HeuristicAgent(2)]);
        });
        Game.Start(decks, [watcher, new HeuristicAgent(4)], 11, mulligans: true).Run(maxTurns: 30);
        Assert.NotNull(kept);
        for (var plan = plans.Count - 1; plan >= 0; plan--)
            for (var deal = 1; deal >= 0; deal--)
            {
                var now = search.PlayOn(kept, asked.Player, plans[plan], 7, deal, 2, whole: false);
                var was = then[plan][deal];
                Assert.Equal((was.Won, was.Turns, was.Leaf), (now.Won, now.Turns, now.Leaf));
                Assert.Equal(was.At[2]?.NextObjectId, now.At[2]?.NextObjectId);
                checkedOnes++;
            }
        Assert.True(checkedOnes >= 4);
        // One that takes too long is given up, and says so by having no word.
        Assert.Null(search.PlayOn(kept, asked.Player, plans[0], 7, 0, 2, whole: false, most: TimeSpan.Zero).Leaf);
    }

    sealed class Asking(IDecisionMaker inner, Action<Game, ChooseAction> then) : IGameDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => inner.Decide(state, decision);

        public DecisionResponse Decide(Game game, Decision decision)
        {
            if (decision is ChooseAction { Paying: null } choose)
                then(game, choose);
            return inner.Decide(game.State, decision);
        }
    }

    // A run stopped from outside leaves its jobs on the workers in the file beside its record, wherever in a line it was cut off; the next one
    // finds those that hadn't ended, and with the last of them ended the file is gone.
    [Fact]
    public void A_runs_jobs_are_known_to_the_next_run()
    {
        var path = Path.Combine(Path.GetTempPath(), $"recording-{Guid.NewGuid():N}.jobs");
        try
        {
            var ledger = new JobLedger(path);
            Assert.Empty(ledger.Open);
            Assert.False(File.Exists(path));
            ledger.Started("ONE", "a1");
            ledger.Started("TWO", "b1");
            ledger.Ended("ONE", "a1");
            ledger.Started("ONE", "a2");
            // (Not its own: nothing happens.)
            ledger.Ended("TWO", "a2");
            Assert.Equal([("TWO", "b1"), ("ONE", "a2")], new JobLedger(path).Open);
            File.AppendAllText(path, "\n- TW");
            var next = new JobLedger(path);
            Assert.Equal([("TWO", "b1"), ("ONE", "a2")], next.Open);
            next.Ended("TWO", "b1");
            Assert.Equal([("ONE", "a2")], new JobLedger(path).Open);
            next.Ended("ONE", "a2");
            Assert.False(File.Exists(path));
        }
        finally
        {
            File.Delete(path);
        }
    }

    // A run killed anywhere in its writing: whatever the file ends on, the games before are kept, the one cut off is played again, and the
    // file is then as if nothing had happened.
    [Theory]
    [InlineData(".jsonl.gz"), InlineData(".jsonl")]
    public void A_recording_goes_on_where_it_ends(string kind)
    {
        var path = Path.Combine(Path.GetTempPath(), $"recording-{Guid.NewGuid():N}{kind}");
        string Lines(int game) => string.Concat(Enumerable.Range(0, 3 + game % 2).Select(d => $$"""{"v":1,"game":"5-{{game}}","d":{{d}},"player":{{game % 2}},"decks":["é","b"],"won":{{(d == 0 ? "null" : game % 2)}},"turns":{{9 + game}},"teacher":"t","text":"{{new string((char)('a' + d), 20)}}"}""" + "\n"));
        List<int> Write(params int[] games)
        {
            using var file = new GameRecordFile(path, 5);
            var before = file.Before.Keys.Order().ToList();
            foreach (var g in games.Where(g => !file.Before.ContainsKey(g)))
                file.Add(GameRecordFile.Pack(Lines(g), packed: true));
            return before;
        }
        string Text()
        {
            using var file = File.OpenRead(path);
            using var reader = new StreamReader(kind.EndsWith("gz") ? new System.IO.Compression.GZipStream(file, System.IO.Compression.CompressionMode.Decompress) : file);
            return reader.ReadToEnd();
        }
        try
        {
            // (In the order the games finished, not their own.)
            int[] order = [1, 0, 3, 2];
            var ends = new List<long>();
            using (var file = new GameRecordFile(path, 5))
                foreach (var g in order)
                {
                    file.Add(GameRecordFile.Pack(Lines(g), packed: true));
                    ends.Add(file.Bytes);
                }
            var whole = File.ReadAllBytes(path);
            var wanted = string.Concat(order.Select(Lines));
            Assert.Equal(wanted, Text());
            // Cut at every byte near a line's or a game's end or beginning, and at every seventh between.
            var near = ends.Concat(kind.EndsWith("gz") ? [] : Enumerable.Range(0, whole.Length).Where(i => whole[i] == '\n').Select(i => i + 1L)).Prepend(0).ToList();
            for (var cut = 0; cut <= whole.Length; cut++)
            {
                if (cut % 7 != 0 && !near.Any(x => Math.Abs(x - cut) <= 2))
                    continue;
                File.WriteAllBytes(path, whole[..cut]);
                // The games whole in the file are kept, but for the last, which is played again where it can't be told to be whole.
                var (kept, there) = (Write(order), ends.Count(x => x <= cut));
                Assert.InRange(kept.Count, Math.Max(0, there - 1), there);
                Assert.Equal(order.Take(kept.Count).Order(), kept);
                if (kind.EndsWith("gz") && ends.Contains(cut))
                    Assert.Equal(there, kept.Count);
                Assert.Equal(wanted, Text());
            }
            // The end of a machine that lost its power: the file as long as it was to be, the last of it zeros.
            File.WriteAllBytes(path, [.. whole[..(whole.Length - 30)], .. new byte[30]]);
            Write(order);
            Assert.Equal(wanted, Text());
            Assert.Throws<ArgumentException>(() => new GameRecordFile(path, 6));
        }
        finally
        {
            File.Delete(path);
        }
    }
}
