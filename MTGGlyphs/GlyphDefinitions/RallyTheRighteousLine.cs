namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Rally the Righteous, held whole with what it means.</summary>
/// <exampledoc>Rally the Righteous</exampledoc>
[WholeLine]
public class RallyTheRighteousLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["radiance — untap target creature and each other creature that shares a color with it. those creatures get +2/+0 until end of turn"];

    public Ir.IrNode Means => new Ir.LabeledAbility(
        "Radiance",
        new Ir.SpellAbility(
            Steps(
                new Ir.Untap(
                    new Ir.Union(
                        [
                            new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), Binding: "#1"),
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Each,
                                new(
                                    [CardType.Creature],
                                    With: [new Ir.SharesCharacteristic("Color", new Ir.Reference("#1", "it"))]),
                                Other: true)])),
                new Ir.Pump(new Ir.Reference("#2", "those creatures"), 2, 0, Duration: new Ir.UntilPhase(new("EndOfTurn"))))));
}
