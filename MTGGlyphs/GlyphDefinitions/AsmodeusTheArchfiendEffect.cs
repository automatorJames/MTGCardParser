namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Asmodeus the Archfiend, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Asmodeus the Archfiend</exampledoc>
[Dependent]
public class AsmodeusTheArchfiendEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["return all cards exiled with asmodeus to their owner's hand and you lose that much life"];

    // "that much" is the number of cards returned.
    public Ir.IrNode Means => Steps(
        new Ir.ChangeZone(
            new Ir.ObjectSelector(
                Ir.Quantifier.All,
                new([Ir.ObjectKind.Card], With: [new Ir.Related(Ir.Relation.ExiledWith, ThisCard)]),
                Binding: "#1"),
            new("Hand", new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference("#1", "their")))),
        new Ir.LoseLife(You, new Ir.Special("ThatMany")));
}
