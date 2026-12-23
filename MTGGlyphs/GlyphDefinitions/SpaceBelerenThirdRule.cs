namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Space Beleren, held whole with what it means.</summary>
/// <exampledoc>Space Beleren</exampledoc>
[Fallback]
public class SpaceBelerenThirdRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["[−5]: destroy all creatures in the sector of your choice"];

    public Ir.IrNode Means => new Ir.LoyaltyAbility(
        -5,
        Steps(
            new Ir.ChooseOption(You, [new("Alpha", "ChosenSector"), new("Beta", "ChosenSector"), new("Gamma", "ChosenSector")]),
            new Ir.Destroy(
                new Ir.ObjectSelector(Ir.Quantifier.Each, new([CardType.Creature], With: [new Ir.OfChosen("InTheChosenSector")])))));
}
