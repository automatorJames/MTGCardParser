namespace MTGGlyphs.GlyphDefinitions;

/// <summary>What an effect may have acted on, beside the plainer objects of <see cref="ActedOnThisWay"/>.</summary>
/// <exampledoc>Trickbind</exampledoc>
/// <examplecapture>a permanent's ability</examplecapture>
[Dependent]
public class AffectedThing : GlyphOneOf
{
    public IndefiniteSpell IndefiniteSpell { get; set; }

    public APermanentsAbility APermanentsAbility { get; set; }

    public NarrowedCard NarrowedCard { get; set; }

    public EitherThing EitherThing { get; set; }

    public OnceControlled OnceControlled { get; set; }

    public TheyPlayer They { get; set; }
}
