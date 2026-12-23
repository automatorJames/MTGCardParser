namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Eon Frolicker, held whole with what it means.</summary>
/// <exampledoc>Eon Frolicker</exampledoc>
[WholeLine]
public class EonFrolickerLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this creature enters, if you cast it, target opponent takes an extra turn after this one. until your next turn, you and planeswalkers you control gain protection from that player. (you and planeswalkers you control can't be targeted, dealt damage, or enchanted by anything controlled by that player"];

    // The opponent is the one there is.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        Steps(
            new Ir.ExtraTurn(new Ir.PlayerSelector(Ir.PlayerKind.TargetOpponent, Binding: "#1")),
            new Ir.Pump(
                You,
                Keywords: [new("Protection", Parameter: "each of your opponents")],
                Duration: new Ir.UntilPhase(new("Turn", Whose: You, Next: true))),
            new Ir.Pump(
                new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Planeswalker], Controller: YouControl)),
                Keywords: [new("Protection", Parameter: "each of your opponents")],
                Duration: new Ir.UntilPhase(new("Turn", Whose: You, Next: true)))),
        new Ir.WasCast(new Ir.Reference(null, "it"), You));
}
