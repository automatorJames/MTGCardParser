namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A static ability whose condition comes after it, for predicates with no duration of their own: "this creature can block an additional creature each combat as long as you're the monarch", "this creature can't be blocked as long as defending player controls the most creatures". Tried after the predicates that read "as long as" themselves, so their lines keep their parse.</summary>
/// <exampledoc>Entourage of Trest</exampledoc>
/// <examplecapture>this creature can block an additional creature each combat as long as you're the monarch</examplecapture>
[YieldsTo(typeof(SubjectDoes))]
public class WhileConditionAfter : Glyph
{
    public override Nib[] Nibs => [Prop(Subject), Prop(Predicate), "as long as", Prop(Condition)];

    public Subject Subject { get; set; }
    [TypeFilter(typeof(IPredicate))]
    public DynamicGlyph Predicate { get; set; }
    public OneOf<BothStates, GameState, YouControlEnchanted> Condition { get; set; }
}
