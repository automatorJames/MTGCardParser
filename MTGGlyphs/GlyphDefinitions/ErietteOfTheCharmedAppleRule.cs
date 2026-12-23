namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Eriette of the Charmed Apple, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Eriette of the Charmed Apple</exampledoc>
[Fallback]
public class ErietteOfTheCharmedAppleRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each creature that's enchanted by an aura you control can't attack you or planeswalkers you control"];

    // "by an aura you control" is read as enchanted by any aura.
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.CombatRestriction(
            new Ir.ObjectSelector(
                Ir.Quantifier.Each,
                new(
                    [CardType.Creature],
                    With: [
                        new Ir.Related(
                            Ir.Relation.HostOf,
                            new Ir.ObjectSelector(Ir.Quantifier.All, new([CreatureType.Aura], Controller: YouControl)))])),
            ["Attack"],
            Recipient: "YouOrYourPlaneswalkers"));
}
