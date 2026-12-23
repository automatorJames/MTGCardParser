namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Blow Your House Down, held whole with what it means.</summary>
/// <exampledoc>Blow Your House Down</exampledoc>
[WholeLine]
public class BlowYourHouseDownLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["up to three target creatures can't block this turn. destroy any of them that are walls"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.CombatRestriction(
                new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), 3, true, Binding: "#1"),
                ["Block"],
                Duration: new Ir.ThisTurn()),
            new Ir.Destroy(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new([CreatureType.Wall], With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#1", "them"))])))));
}
