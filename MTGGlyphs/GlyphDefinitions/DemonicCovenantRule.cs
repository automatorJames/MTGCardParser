namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Demonic Covenant, held whole with what it means.</summary>
/// <exampledoc>Demonic Covenant</exampledoc>
[Fallback]
public class DemonicCovenantRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if two cards that share all their card types were milled this way, sacrifice this enchantment"];

    public Ir.IrNode Means => new Ir.Conditional(
        new Ir.WasAffectedThisWay(
            new Ir.ObjectSelector(Ir.Quantifier.Count, new([Ir.ObjectKind.Card], With: [new Ir.ShareAspect("AllCardTypes")]), 2),
            "Milled"),
        new Ir.Sacrifice(You, ThisCard));
}
