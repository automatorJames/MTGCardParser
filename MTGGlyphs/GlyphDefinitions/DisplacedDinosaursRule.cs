namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Displaced Dinosaurs, held whole with what it means.</summary>
/// <exampledoc>Displaced Dinosaurs</exampledoc>
[Fallback]
public class DisplacedDinosaursRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["as a historic permanent you control enters, it becomes a 7/7 dinosaur creature in addition to its other types"];

    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.EntersBattlefield(
            new Ir.ObjectSelector(Ir.Quantifier.Each, new([CardType.Permanent], [CardGroup.Historic], YouControl)),
            With: [new Ir.Animate(ThisCard, 7, 7, Subtypes: ["Dinosaur"], Types: ["Creature"], InAddition: true)]));
}
