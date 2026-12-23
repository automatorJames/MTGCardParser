namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Selfless Exorcist, held whole with what it means.</summary>
/// <exampledoc>Selfless Exorcist</exampledoc>
[WholeLine]
public class SelflessExorcistLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{t}: exile target creature card from a graveyard. that card deals damage equal to its power to this creature"];

    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.TapSelf()],
        Steps(
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new([Ir.ObjectKind.Card], [CardType.Creature], Zone: new("Graveyard")),
                    Binding: "#1")),
            new Ir.DealDamage(
                new Ir.Reference("#1", "that card"),
                [new(new Ir.CharacteristicOf(new Ir.Reference("#1", "its"), "Power"), ThisCard)])));
}
