namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Trinisphere, held whole with what it means.</summary>
/// <exampledoc>Trinisphere</exampledoc>
[WholeLine]
public class TrinisphereLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["as long as this artifact is untapped, each spell that would cost less than three mana to cast costs three mana to cast. (additional mana in the cost may be paid with any color of mana or colorless mana. for example, a spell that would cost {1}{b} to cast costs {2}{b} to cast instead"];

    // Spells cost at least three mana while it's untapped.
    public Ir.IrNode Means => new Ir.StaticAbility(new Ir.SpellCostFloor(3), new Ir.ObjectIs(ThisCard, [TapState.Untapped], Tense: "Is"));
}
