using MTGRulesIR.Model;

namespace MTGEngine.Core;

public static partial class Resolver
{
    /// <summary>
    /// "Put all land cards from among them onto the battlefield tapped and the rest on the bottom of your library in a random order. … untap those lands"
    /// (Animist's Awakening): the lands put onto the battlefield, though what the last step moved is the rest. Null where what was last acted on
    /// may be what is meant.
    /// </summary>
    static ImmutableList<TargetRef> PutOntoTheBattlefieldBefore(Reference reference, EffectContext ctx)
    {
        var type = reference is not { Binding: null } ? null : reference.Text switch
        {
            "those lands" => "Land", "those creatures" => "Creature", "those artifacts" => "Artifact", "those enchantments" => "Enchantment", _ => null,
        };
        if (type is null || ctx.Last is not { Count: > 0 } last || last.Any(x => !x.IsObject || ctx.State.Object(x.Object.Value) is not { Zone: Zone.Library or Zone.Hand or Zone.Graveyard }))
            return null;
        return ctx.Game?.PutOntoBattlefieldWhileResolving().Where(id => ctx.State.Object(id) is { Zone: Zone.Battlefield } there && Characteristics.Of(ctx.State, there).Types.Contains(type))
            .Select(TargetRef.Of).ToImmutableList();
    }
}
