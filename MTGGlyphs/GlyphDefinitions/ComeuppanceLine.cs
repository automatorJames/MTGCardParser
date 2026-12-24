namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Comeuppance, held whole with what it means.</summary>
/// <exampledoc>Comeuppance</exampledoc>
[WholeLine]
public class ComeuppanceLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["prevent all damage that would be dealt to you and planeswalkers you control this turn by sources you don't control. if damage from a creature source is prevented this way, ", Nib.This, " deals that much damage to that creature. if damage from a noncreature source is prevented this way, ", Nib.This, " deals that much damage to the source's controller"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.PreventDamage(
            new Ir.Special("All"),
            To: new Ir.Union([You, new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Planeswalker], Controller: YouControl))]),
            Source: new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Source], Controller: new(You, Negated: true))),
            Duration: new Ir.ThisTurn(),
            Then: new Ir.Conditional(
                new Ir.IsKind(new Ir.Reference("#dealer", "it"), [CardType.Creature]),
                new Ir.DealDamage(ThisCard, [new(new Ir.Special("ThatMuch"), new Ir.Reference("#dealer", "that creature"))]),
                new Ir.DealDamage(
                    ThisCard,
                    [
                        new(
                            new Ir.Special("ThatMuch"),
                            new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#dealer", "its")))]))));
}
