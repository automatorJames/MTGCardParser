namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Retether, held whole with what it means.</summary>
/// <exampledoc>Retether</exampledoc>
[WholeLine]
public class RetetherLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["return each aura card from your graveyard to the battlefield. only creatures can be enchanted this way. (aura cards that can't enchant a creature on the battlefield remain in your graveyard"];

    // The creatures-only attachment restriction is not represented.
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.ChangeZone(
            new Ir.ObjectSelector(Ir.Quantifier.Each, new([Ir.ObjectKind.Card], [CreatureType.Aura], Zone: new("Graveyard", You))),
            new("Battlefield")));
}
