namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Silhouette, held whole with what it means.</summary>
/// <exampledoc>Silhouette</exampledoc>
[WholeLine]
public class SilhouetteLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["choose target creature. if a spell or ability that targets that creature would cause a source to deal damage to that creature this turn, prevent that damage"];

    // This turn, damage to it from spells or abilities targeting it is prevented.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.ChooseEffect(You, From: [new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), Binding: "#1")]),
            new Ir.PreventDamage(
                new Ir.Special("All"),
                "ByTargeting",
                new Ir.Reference("#1", "that creature", "creature"),
                Duration: new Ir.ThisTurn())));
}
