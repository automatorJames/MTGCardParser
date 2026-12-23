namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Onakke Oathkeeper, held whole with what it means.</summary>
/// <exampledoc>Onakke Oathkeeper</exampledoc>
[Fallback]
public class OnakkeOathkeeperRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["creatures can't attack planeswalkers you control unless their controller pays {1} for each creature they control that's attacking a planeswalker you control"];

    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.UnlessPaid(
            new Ir.CombatRestriction(
                new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature]), Binding: "#1"),
                ["Attack"],
                Recipient: "YourPlaneswalkers"),
            new(new Ir.PayMana(["{1}"]), PerEach: new Ir.CountOf(new Ir.Reference(null, "those creatures")))));
}
