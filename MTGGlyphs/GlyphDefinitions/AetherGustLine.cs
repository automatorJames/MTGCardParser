namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Aether Gust, held whole with what it means.</summary>
/// <exampledoc>Aether Gust</exampledoc>
[WholeLine]
public class AetherGustLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["choose target spell or permanent that's red or green. its owner puts it on their choice of the top or bottom of their library"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.ChangeZone(
            new Ir.ObjectSelector(
                Ir.Quantifier.Target,
                new([Ir.ObjectKind.Spell, CardType.Permanent], With: [new Ir.QualifierChoice([ManaColor.Red, ManaColor.Green])]),
                Binding: "#1"),
            new("Library", new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference("#1", "it")), "TopOrBottom")));
}
