namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Thorin, Mountain-king, held whole with what it means.</summary>
/// <exampledoc>Thorin, Mountain-king</exampledoc>
[WholeLine]
public class ThorinMountainKingLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when thorin enters, attach any number of target equipment you control to target creature you control. when one or more equipment become attached to that creature this way, that creature deals damage equal to its power to up to one target creature"];

    // ThorinMountainKingRule; the reflexive trigger as WhenDone.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        Steps(
            new Ir.Attach(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new([CreatureType.Equipment], Controller: YouControl),
                    new Ir.Special("AnyNumber"),
                    Binding: "#1"),
                new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature], Controller: YouControl), Binding: "#2")),
            new Ir.WhenDone(
                You,
                new Ir.DealDamage(
                    new Ir.Reference("#2", "that creature", "creature"),
                    [
                        new(
                            new Ir.CharacteristicOf(new Ir.Reference("#2", "its", "creature"), "Power"),
                            new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), 1, true, Binding: "#3"))]))));
}
