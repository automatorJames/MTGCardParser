namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Visions of Dread, held whole with what it means.</summary>
/// <exampledoc>Visions of Dread</exampledoc>
[Fallback]
public class VisionsOfDreadRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["target opponent puts a creature card of their choice from their graveyard onto the battlefield under your control"];

    // The opponent chooses the card; it enters under your control.
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.PlayerDoes(
            new Ir.PlayerSelector(Ir.PlayerKind.TargetOpponent, Binding: "#1"),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Any,
                    new([Ir.ObjectKind.Card], [CardType.Creature], Zone: new("Graveyard", Player(Ir.PlayerKind.ThatPlayer)))),
                new("Battlefield"),
                UnderControlOf: new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, ThisCard))));
}
