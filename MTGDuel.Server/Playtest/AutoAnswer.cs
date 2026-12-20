using MTGDuel.Server.Views;

namespace MTGDuel.Server.Playtest;

/// <summary>How much the server answers for a playtester: nothing, or the decisions that have only one answer.</summary>
public enum AutoAnswerMode { Off, Trivial }

/// <summary>
/// Decisions with nothing to decide, answered by the server so they never reach the playtester (and cost it a turn of
/// conversation): priority where passing is all it can do, a choice of one, a number with one value, targets that must
/// all be chosen (not where the player may back out of a spell), an attack or block with no creature able to.
/// </summary>
public static class AutoAnswer
{
    /// <summary>The answer and a word for it ("pass"), or null when the decision is the player's to make.</summary>
    public static (PromptAnswer Answer, string Why)? Trivial(PromptView prompt)
    {
        switch (prompt.Kind)
        {
            case "action":
                // The options the playtester would be shown (PlaytestText/CompactText list the same).
                var shown = (prompt.Actions ?? []).Where(a => !a.ViaLand && !a.Disabled && (a.Kind != "mana" || !a.Text.StartsWith("Add {", StringComparison.Ordinal))).ToList();
                return shown is [{ Kind: "pass" } pass] ? (new PromptAnswer(prompt.Seq, Index: pass.Index), "pass") : null;
            case "choose" when prompt.AnyName is null && prompt.Choices is [var only]:
                return (new PromptAnswer(prompt.Seq, Index: 0), $"chose \"{only}\"");
            case "number" when prompt.Min == prompt.Max:
                return (new PromptAnswer(prompt.Seq, Number: prompt.Min), $"number {prompt.Min}");
            case "targets" or "bottom" when !prompt.Cancelable && prompt.Candidates is { Count: > 0 } all && prompt.Min >= all.Count:
                return (new PromptAnswer(prompt.Seq, Targets: all.ToList()), $"{prompt.Kind}: all {all.Count}");
            case "attackers" when prompt.Attackers is null or { Count: 0 }:
                return (new PromptAnswer(prompt.Seq, Objects: []), "no attackers possible");
            case "blockers" when prompt.Blocks is null or { Count: 0 }:
                return (new PromptAnswer(prompt.Seq, Blocks: []), "no blocks possible");
            default:
                return null;
        }
    }
}
