namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of So Tiny, held whole with what it means.</summary>
/// <exampledoc>So Tiny</exampledoc>
[WholeLine]
public class SoTinyLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["enchanted creature gets -2/-0. it gets -6/-0 instead as long as its controller has seven or more cards in their graveyard"];

    // 'instead' split into two mutually exclusive statics.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.StaticAbility(
                new Ir.Pump(
                    new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Enchanted]), Binding: "#1"),
                    -2,
                    0),
                new Ir.Not(
                    new Ir.CompareCount(
                        new Ir.CountOf(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new(
                                    [Ir.ObjectKind.Card],
                                    Zone: new(
                                        "Graveyard",
                                        new Ir.PlayerSelector(
                                            Ir.PlayerKind.ControllerOf,
                                            new Ir.Reference("#1", "its", "creature")))))),
                        Ir.Comparison.GreaterOrEqual,
                        7))),
            new Ir.StaticAbility(
                new Ir.Pump(
                    new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Creature], [AttachedBy.Enchanted]), Binding: "#1"),
                    -6,
                    0),
                new Ir.CompareCount(
                    new Ir.CountOf(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new(
                                [Ir.ObjectKind.Card],
                                Zone: new(
                                    "Graveyard",
                                    new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#1", "its", "creature")))))),
                    Ir.Comparison.GreaterOrEqual,
                    7))]);
}
