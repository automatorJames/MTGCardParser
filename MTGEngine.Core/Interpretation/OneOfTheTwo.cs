namespace MTGEngine.Core;

/// <summary>
/// "It deals that much damage to that player or a planeswalker that player controls" (Vial Smasher the Fierce, Curse of the Pierced Heart):
/// one of the player and their planeswalkers, which the controller of the effect says as it is dealt; nothing is targeted.
/// </summary>
static class OneOfTheTwo
{
    /// <summary>The one picked, or null where <paramref name="to"/> isn't such a choice.</summary>
    public static ImmutableList<TargetRef> Of(Selector to, EffectContext ctx)
    {
        if (to is not Union { Conjunction: Connective.Or, Members: [Reference or PlayerSelector, ObjectSelector { Quantifier: Quantifier.Any, Count: null } theirs] members } || ctx.Game is null
            || members[0] is PlayerSelector { Kind: PlayerKind.TargetPlayer or PlayerKind.TargetOpponent })
            return null;
        ImmutableList<TargetRef> options =
        [
            .. Resolver.Players(members[0], ctx).Select(TargetRef.Of),
            .. Resolver.Objects(theirs with { Quantifier = Quantifier.All, Binding = null }, ctx).Select(TargetRef.Of),
        ];
        if (options.Count <= 1)
            return options;
        return ctx.Game.Decide(new ChooseTargets(ctx.Controller, "Deal the damage to", options, 1, 1)).Targets?.Where(options.Contains).Take(1).ToImmutableList() is { Count: 1 } picked ? picked : [options[0]];
    }
}
