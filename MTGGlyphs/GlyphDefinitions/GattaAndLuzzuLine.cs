namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Gatta and Luzzu, held whole with what it means.</summary>
/// <exampledoc>Gatta and Luzzu</exampledoc>
[WholeLine]
public class GattaAndLuzzuLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when ", Nib.This, " enters, choose target creature you control. if damage would be dealt to that creature this turn, prevent that damage and put that many +1/+1 counters on it"];

    // As Anti-Venom, for the chosen creature this turn.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        Steps(
            new Ir.ChooseEffect(
                You,
                From: [new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature], Controller: YouControl), Binding: "#1")]),
            new Ir.Replacement(
                new Ir.WouldHappen(null, new Ir.DealDamage(null, [new(null, new Ir.Reference("#1", "that creature"))])),
                Steps(
                    new Ir.PreventDamage(new Ir.Special("ThatMuch")),
                    new Ir.PutCounters(new Ir.Reference("#1", "that creature"), new("+1/+1", new Ir.Special("ThatMany")))),
                new Ir.ThisTurn())));
}
