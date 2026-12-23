namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of The Unluckiest Planeswalker, held whole with what it means.</summary>
/// <exampledoc>The Unluckiest Planeswalker</exampledoc>
[Fallback]
public class TheUnluckiestPlaneswalkerRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["for each aura attached to you, attach it to an opponent of your choice"];

    public Ir.IrNode Means => new Ir.Attach(
        new Ir.ObjectSelector(
            Ir.Quantifier.All,
            new([new("Aura", "EnchantmentType")], With: [new Ir.Related(Ir.Relation.AttachedTo, You)])),
        Player(Ir.PlayerKind.EachOpponent));
}
