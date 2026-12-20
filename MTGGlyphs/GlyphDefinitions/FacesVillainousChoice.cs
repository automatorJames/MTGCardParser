namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A choice between two outcomes made by the player facing it: "faces a villainous choice — that player sacrifices a creature of their choice, or you create a 3/3 black dalek artifact creature token with menace". The clause's subject chooses; "they" and "that player" in each option are that player, and "you" is the controller.</summary>
/// <exampledoc>The Dalek Emperor</exampledoc>
/// <examplecapture>faces a villainous choice — that player sacrifices a creature of their choice, or you create a 3/3 black dalek artifact creature token with menace</examplecapture>
public class FacesVillainousChoice : Glyph, IPredicate
{
    public override Nib[] Nibs => [Pattern("faces? a villainous choice"), "—", Prop(FirstSubject), Prop(First), ",", "or", Prop(SecondSubject), Prop(Second)];

    [Optional]
    public Subject FirstSubject { get; set; }
    [TypeFilter(typeof(IPredicate))]
    public DynamicGlyph First { get; set; }
    [Optional]
    public Subject SecondSubject { get; set; }
    [TypeFilter(typeof(IPredicate))]
    public DynamicGlyph Second { get; set; }
}
