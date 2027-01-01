namespace MTGEngine.Core;

public static partial class Triggers
{
    /// <summary>
    /// Whether a trigger is about one or more objects that did it together, and so is set off once for them all: "whenever one or more creatures you control die", also
    /// as the one half of two events ("when Layla Hassan enters and whenever one or more assassins you control deal combat damage to a player"), but not as it is set off
    /// by the other half, the source itself.
    /// </summary>
    internal static bool OfOneOrMore(Event trigger, ObjectId source, TargetRef? subject) => trigger switch
    {
        ObjectEvent { Subject: ObjectSelector { Count: Special { Kind: "OneOrMore" } } } => true,
        EitherEvent { Events: var halves } => halves.Any(x => OfOneOrMore(x, source, subject)) && !(subject?.Object == source && halves.Any(x => x is ObjectEvent { Subject: Self })),
        _ => false,
    };
}
