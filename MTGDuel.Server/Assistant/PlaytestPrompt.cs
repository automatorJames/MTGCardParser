using MTGDuel.Server.Play;

namespace MTGDuel.Server.Assistant;

/// <summary>What the assistant is told when the player has it play the seat, and each time it's told to go on.</summary>
public static class PlaytestPrompt
{
    /// <summary>What the assistant ends a stretch with that found nothing: the server drops it from the chat.</summary>
    public const string NothingToReport = "(nothing to report)";

    /// <summary>The check-in rule as it stands now (the player may change it while it plays).</summary>
    public static string CheckIns(bool on) => on
        ? "Check-ins are on: at the end of each stretch, write two or three sentences on what you noticed, even if nothing looked wrong."
        : $"Check-ins are off: the player doesn't want to read \"nothing looked wrong\" summaries. Write no text between tool calls. At the end of a stretch where nothing looked wrong and you filed nothing, reply with exactly {NothingToReport} and nothing else. Write a sentence or two only when you filed a report, found something suspicious you couldn't confirm, or have something the player should know.";

    /// <summary>What a tool says when the stretch is done.</summary>
    public static string StretchDone(int turn, bool checkIns) => checkIns
        ? $"Turn {turn} has begun: this stretch of play is done. Stop here. In two or three sentences say whether anything since you last stopped looked wrong (and file a report for each real bug), then end your reply; you'll be told to continue."
        : $"Turn {turn} has begun: this stretch of play is done. Stop here. File a report for each real bug since you last stopped. If there's nothing worth telling the player, reply with exactly {NothingToReport}; otherwise a sentence or two. Then end your reply; you'll be told to continue.";

    public static string Begin(Match match, int seat, bool checkIns)
    {
        var status = match.Status();
        var you = status.Seats[seat];
        var other = status.Seats.First(x => x.Index != seat);
        return $"""
            [Playtest] The player has handed you seat {seat}: you play {you.Name}'s deck ({you.DeckId}) against {other.Name} ({(other.Human ? "a human" : $"the {other.Bot} bot")}). They watch the screen and may pause you or send messages.

            Your job is to find bugs by playing, not to fix them:
            - Play the game properly and to win, the way a competent player would: develop mana, use your cards well, attack and block sensibly. Use `next_decision` to see the board and your decision, and `decide` to answer it; `decide` returns the next decision. Mana is paid for you.
            - Watch every outcome. When a spell or ability resolves, a trigger fires (or should have), combat damage is dealt, or the bot acts, check it against the cards' text (the `card` tool) and the rules. Look at the `log` after each resolution you care about. Note anything the engine did that the rules don't allow, or failed to do, and any clear bot misplay.
            - When you're sure something is a bug, check `reports` for an existing report of it, then file it with `file_report`: engine or bot; a title naming the card and the symptom; the log index it shows at, the cards, what the card text or rules say should have happened (expected) and what did (actual). Don't file guesses, cosmetic wording, or close strategic calls.
            - You play in stretches of about a round of turns. When a tool says the stretch is done, stop and end your reply as it says. You'll be told to go on. If a tool says the player paused you, stop at once.
            - Keep your replies short: the player reads them as you go. Don't narrate each move.
            - {CheckIns(checkIns)}

            Begin: call next_decision.
            """;
    }

    public static string GoOn(bool checkIns) => $"[Playtest] Go on playing: call next_decision. Stop when a tool says the stretch is done or you're paused. {CheckIns(checkIns)}";
}
