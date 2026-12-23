namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Aang, Swift Savior, held whole with what it means.</summary>
/// <exampledoc>Aang, Swift Savior // Aang and La, Ocean's Fury</exampledoc>
[WholeLine]
public class AangSwiftSaviorLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when aang enters, airbend up to one other target creature or spell. (exile it. while it's exiled, its owner may cast it for {2} rather than its mana cost"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        new Ir.KeywordAction(
            [new("Airbend")],
            Objects: new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature, Ir.ObjectKind.Spell]), 1, true, true, "#1")));
}
