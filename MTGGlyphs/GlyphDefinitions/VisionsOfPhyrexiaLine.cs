namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Visions of Phyrexia, held whole with what it means.</summary>
/// <exampledoc>Visions of Phyrexia</exampledoc>
[WholeLine]
public class VisionsOfPhyrexiaLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your end step, if you didn't play a card from exile this turn, create a tapped powerstone token. (it's an artifact with \"{t}: add {c}. this mana can't be spent to cast a nonartifact spell"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("EndStep", "Beginning", You)),
        new Ir.CreateTokens(new Ir.TokenSpec(Tapped: true, Predefined: "Powerstone"), 1),
        new Ir.Not(
            new Ir.Happened(
                new Ir.PlayerAction(
                    You,
                    "Played",
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Card], Zone: new("Exile")))),
                "ThisTurn")));
}
