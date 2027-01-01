using System.Text.Json;
using System.Text.Json.Nodes;
using MTGDuel.Server.Decks;
using MTGDuel.Server.Play;
using MTGEngine.Core;

namespace MTGDuel.Server.Logs;

/// <summary>A decision as the log has it: who answered, whether it was given for them (a stop passed), and the answer.</summary>
public sealed record RecordedDecision(int Player, int Seat, bool Auto, string Kind, RecordedResponse Response);

/// <summary>
/// A saved game read back: its header, every decision's answer, and how it ended. <see cref="Run"/> plays it again
/// through the engine, giving each recorded answer in turn, which reproduces the game exactly as long as the engine
/// and rules behave as they did (the header names the engine commit).
/// </summary>
public sealed class GameReplay
{
    public GameHeader Header { get; private init; }
    public IReadOnlyList<RecordedDecision> Answers { get; private init; }
    public JsonObject End { get; private init; }

    public static GameReplay Read(string path)
    {
        GameHeader header = null;
        var answers = new List<RecordedDecision>();
        JsonObject end = null;
        var lines = File.ReadAllLines(path).Where(x => !string.IsNullOrWhiteSpace(x)).ToList();
        for (var i = 0; i < lines.Count; i++)
        {
            JsonObject node;
            try
            {
                node = JsonNode.Parse(lines[i])!.AsObject();
            }
            // A log whose server stopped mid-write ends in a cut-off line: the game up to it still replays.
            catch (JsonException) when (i == lines.Count - 1 && header is not null)
            {
                break;
            }
            switch ((string)node["type"])
            {
                case "game":
                    header = node.Deserialize<GameHeader>(EventJson.Options);
                    break;
                case "decision":
                    answers.Add(new RecordedDecision((int)node["player"], (int)node["seat"], (bool)node["auto"], (string)node["kind"], node["response"].Deserialize<RecordedResponse>(EventJson.Options)));
                    break;
                case "end":
                    end = node;
                    break;
            }
        }
        return new GameReplay { Header = header ?? throw new InvalidDataException($"{path} has no game header"), Answers = answers, End = end };
    }

    /// <summary>
    /// Plays the game again. <paramref name="onDecision"/> sees the game before each recorded answer is given (the
    /// decision's index, the decision). Stops where the log stops (a concession, a clock running out); a recorded
    /// answer for the wrong player means the engine no longer plays this game the same way.
    /// </summary>
    public Game Run(DeckCatalog catalog, Action<Game, int, Decision> onDecision = null)
    {
        var decks = Header.Players.OrderBy(x => x.Player)
            .Select(p => new Deck(p.Name, p.Cards.Select(name => catalog.Definition(name) ?? throw new InvalidDataException($"{name} can't be played by this engine")).ToImmutableList(),
                p.Sideboard?.Select(catalog.Definition).Where(x => x is not null).ToImmutableList(), Header.Fewest?[p.Player] ?? 60))
            .ToList();
        var feed = new Feed(this, onDecision);
        var agents = decks.Select(_ => (IDecisionMaker)feed).ToList();
        try
        {
            feed.Game = Game.Start(decks, agents, Header.Seed, startingLife: Header.StartingLife, handSize: Header.HandSize, mulligans: Header.Mulligans, lives: Header.Lives,
                ahead: Header.HeadStarts(catalog), house: SeatAhead.House(catalog, Header.House));
            feed.Game.TapsForManaByHand = (Header.TapsForManaByHand ?? []).Select(p => new PlayerId(p)).ToImmutableHashSet();
            feed.Game.Run(Header.MaxTurns);
        }
        catch (LogExhausted)
        {
        }
        return feed.Game ?? throw new InvalidDataException("The log ends before the game starts.");
    }

    sealed class LogExhausted : Exception;

    /// <summary>Thrown when a replay's decisions stop matching the log.</summary>
    public sealed class Diverged(string message) : Exception(message);

    sealed class Feed(GameReplay replay, Action<Game, int, Decision> onDecision) : IGameDecisionMaker
    {
        int _next;
        public Game Game { get; set; }

        public DecisionResponse Decide(GameState state, Decision decision) => throw new InvalidOperationException();

        public DecisionResponse Decide(Game game, Decision decision)
        {
            Game = game;
            if (_next >= replay.Answers.Count)
                throw new LogExhausted();
            var (player, _, _, kind, response) = replay.Answers[_next];
            // (Logged before companions could be revealed: none was.)
            if (decision is ChooseTargets { Prompt: Game.CompanionPrompt } && kind != "targets")
                return new DecisionResponse(Targets: []);
            if (player != decision.Player.Value)
                throw new Diverged($"Decision {_next}: the log has player {player} answering, the engine asks player {decision.Player.Value} ({decision.Prompt})");
            onDecision?.Invoke(game, _next, decision);
            // (Logged when the division was asked one number at a time.)
            if (decision is DivideDamage divide && replay.Answers[_next].Kind == "number")
                return RecordedResponse.FromNumbers(divide, () => _next < replay.Answers.Count ? replay.Answers[_next++].Response.Number : throw new LogExhausted());
            _next++;
            return response.ToResponse();
        }
    }
}
