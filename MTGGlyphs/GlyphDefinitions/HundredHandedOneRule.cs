namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Hundred-Handed One, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Hundred-Handed One</exampledoc>
[Fallback]
public class HundredHandedOneRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["as long as this creature is monstrous, it has reach and can block an additional ninety-nine creatures each combat"];

    // Ninety-nine additional blockers written as any number.
    public Ir.IrNode Means => new Ir.StaticAbility(
        Steps(
            new Ir.Pump(ThisCard, Keywords: [new("Reach")]),
            new Ir.CanBlock(ThisCard, Count: "AnyNumberOfCreatures", Period: "EachCombat")),
        new Ir.ObjectIs(ThisCard, [PermanentDesignation.Monstrous], Tense: "Is"));
}
