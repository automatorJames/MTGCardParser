namespace MTGEngine.Core;

/// <summary>Whether all of what "you may … and …" offers can be done.</summary>
static class AllOfIt
{
    /// <summary>"You may exile it and collect evidence 4. If you do, …" (Lamplight Phoenix): steps that each give something up, one of which can't be done. None of them may be chosen then.</summary>
    public static bool NotAllCanBeDone(Sequence several, EffectContext ctx, Func<Effect, bool> impossible, PlayerId chooser) =>
        several.Steps.Count > 1 && several.Steps.All(x => x is Exile or Sacrifice or PayCost or KeywordAction { Actions: [{ Keyword: "CollectEvidence" }] })
        && several.Steps.Any(x => impossible(x)
            || x is PayCost { Cost: PayMana { Symbols: { } symbols } } && symbols.All(s => char.IsDigit(s[1]) || "{w}{u}{b}{r}{g}{c}".Contains(s, StringComparison.OrdinalIgnoreCase)) && ManaPayment.Plan(ctx.State, chooser, ManaCost.Parse(string.Concat(symbols))) is null);
}
