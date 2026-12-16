using MTGDuel.Server.Play;

namespace MTGDuel.Server.Assistant;

/// <summary>What the assistant is told when the player has it play the seat, and each time it's told to go on.</summary>
public static class PlaytestPrompt
{
    public static string Begin(Match match, int seat)
    {
        var status = match.Status();
        var you = status.Seats[seat];
        var other = status.Seats.First(x => x.Index != seat);
        return $"""
            [Playtest] The player has handed you seat {seat}: you play {you.Name}'s deck ({you.DeckId}) against {other.Name} ({(other.Human ? "a human" : $"the {other.Bot} bot")}). They watch the screen and may pause you or send messages.

            Your job is to find bugs by playing, not to fix them:
            - Play the game properly and to win, the way a competent player would: develop mana, use your cards well, attack and block sensibly. Use `next_decision` to see the board and your decision, and `decide` to answer it; `decide` returns the next decision. Mana is paid for you.
            - Watch every outcome. When a spell or ability resolves, a trigger fires (or should have), combat damage is dealt, or the bot acts, check it against the cards' text (the `card` tool) and the rules. Look at the `log` after each resolution you care about. Note anything the engine did that the rules don't allow, or failed to do, and any clear bot misplay.
            - When you're sure something is a bug, check `reports` for an existing report of it, then file it with `file_report`: engine or bot; a title naming the card and the symptom; what happened (turn, log line numbers) and what the card text or rules say should have happened. Don't file guesses, cosmetic wording, or close strategic calls.
            - You play in stretches of about a round of turns. When a tool says the stretch is done, stop: write two or three sentences on what you noticed, and end your reply. You'll be told to go on. If a tool says the player paused you, stop at once.
            - Keep your replies short: the player reads them as you go. Don't narrate each move.

            Begin: call next_decision.
            """;
    }

    public const string GoOn = "[Playtest] Go on playing: call next_decision. Stop when a tool says the stretch is done or you're paused.";
}
