namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Teferi's Talent, held whole with what it means.</summary>
/// <exampledoc>Teferi's Talent</exampledoc>
[WholeLine]
public class TeferisTalentLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["enchanted planeswalker has \"[−12]: you get an emblem with 'you may activate loyalty abilities of planeswalkers you control on any player's turn any time you could cast an instant"];

    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.GrantAbility(
            new Ir.ObjectSelector(Ir.Quantifier.Attached, new([CardType.Planeswalker], [AttachedBy.Enchanted])),
            new Ir.LoyaltyAbility(
                -12,
                new Ir.CreateEmblem(
                    You,
                    new Ir.StaticAbility(
                        new Ir.ActivateAnyTime(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new(
                                    [Ir.ObjectKind.Ability],
                                    [Ir.AbilityCategory.Loyalty],
                                    With: [
                                        new Ir.Related(
                                            Ir.Relation.AbilityOf,
                                            new Ir.ObjectSelector(
                                                Ir.Quantifier.All,
                                                new([CardType.Planeswalker], Controller: YouControl),
                                                Binding: "#1"))])),
                            true))))));
}
