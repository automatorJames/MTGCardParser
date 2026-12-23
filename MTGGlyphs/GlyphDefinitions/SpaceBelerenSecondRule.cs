namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Space Beleren, held whole with what it means.</summary>
/// <exampledoc>Space Beleren</exampledoc>
[Fallback]
public class SpaceBelerenSecondRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["[−1]: put a +1/+1 counter on each creature in the sector of your choice"];

    public Ir.IrNode Means => new Ir.LoyaltyAbility(
        -1,
        Steps(
            new Ir.ChooseOption(You, [new("Alpha", "ChosenSector"), new("Beta", "ChosenSector"), new("Gamma", "ChosenSector")]),
            new Ir.PutCounters(
                new Ir.ObjectSelector(Ir.Quantifier.Each, new([CardType.Creature], With: [new Ir.OfChosen("InTheChosenSector")])),
                new("+1/+1", 1))));
}
