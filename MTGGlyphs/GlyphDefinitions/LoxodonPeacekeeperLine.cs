namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Loxodon Peacekeeper, held whole with what it means.</summary>
/// <exampledoc>Loxodon Peacekeeper</exampledoc>
[WholeLine]
public class LoxodonPeacekeeperLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your upkeep, the player with the lowest life total gains control of this creature. if two or more players are tied for lowest life total, you choose one of them, and that player gains control of this creature"];

    // The player with the lowest life total gains control of it; where two or more are tied, you choose one of them.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("Upkeep", "Beginning", You)),
        Steps(
            new Ir.ChooseEffect(
                You,
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new([Ir.ObjectKind.Player], With: [new Ir.HasExtreme("Life", "Least")]),
                        1,
                        Binding: "#2")]),
            new Ir.GainControl(new Ir.Reference("#2", "that player", "player"), ThisCard)));
}
