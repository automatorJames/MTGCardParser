namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Clash of Elements, held whole with what it means.</summary>
/// <exampledoc>Clash of Elements</exampledoc>
[WholeLine]
public class ClashOfElementsLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["choose target nonland permanent. its owner may put it on top of their library. if they do, ", Nib.This, " deals 2 damage to them. if they didn't put the card on top of their library, they put it on the bottom"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Optional(
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Permanent], [Not(CardType.Land)]), Binding: "#1"),
                    new("Library", new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference("#1", "their")), "Top")),
                new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference("#1", "its"))),
            new Ir.Conditional(
                new Ir.OutcomeCondition(You, "Did"),
                new Ir.DealDamage(
                    ThisCard,
                    [new(2, new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference("#1", "them")))]),
                new Ir.ChangeZone(
                    new Ir.Reference("#1", "the card"),
                    new("Library", new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference("#1", "their")), "Bottom")))));
}
