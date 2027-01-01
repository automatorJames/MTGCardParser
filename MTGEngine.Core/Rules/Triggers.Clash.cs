namespace MTGEngine.Core;

public static partial class Triggers
{
    /// <summary>Of a resolving "whenever you clash", whether its controller won that clash; null of anything else.</summary>
    internal static bool? ClashWonBy(EffectContext ctx) =>
        ctx.Game is { } game && ctx.State.Stack.FirstOrDefault(x => x.Id == game.ResolvingItem) is { Kind: StackKind.Triggered, DelayedId: null, AbilityIndex: >= 0 and var index, Source: { } id, Amount: { } won }
        && (ctx.State.Object(id) ?? ctx.State.LastKnownOf(id)) is { } source
        && Characteristics.AbilitiesOf(ctx.State, source).ElementAtOrDefault(index) is TriggeredAbility { Trigger: EffectEvent { Effect: KeywordAction { Actions: [{ Keyword: "Clash" }] } } } ? won > 0 : null;
}
