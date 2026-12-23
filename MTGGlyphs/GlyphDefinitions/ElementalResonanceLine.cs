namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Elemental Resonance, held whole with what it means.</summary>
/// <exampledoc>Elemental Resonance</exampledoc>
[WholeLine]
public class ElementalResonanceLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your first main phase, add mana equal to enchanted permanent's mana cost. (mana cost includes color. if a mana symbol has multiple colors, choose one"];

    // Adds a mana for each symbol of the enchanted permanent's mana cost (a multicolored symbol as one of its colors).
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("MainPhase", "Beginning", You)),
        new Ir.AddMana(
            [
                new Ir.ManaChoice(
                    1,
                    "ManaCostOf",
                    Producer: new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Permanent], [AttachedBy.Enchanted])))]));
}
