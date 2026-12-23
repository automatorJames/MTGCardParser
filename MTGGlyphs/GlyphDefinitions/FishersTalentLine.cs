namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Fisher's Talent, held whole with what it means.</summary>
/// <exampledoc>Fisher's Talent</exampledoc>
[WholeLine]
public class FishersTalentLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your upkeep, look at the top card of your library. you may reveal it if it's a land card. create a 1/1 blue fish creature token if you revealed it this way. then draw a card"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("Upkeep", "Beginning", You)),
        Steps(
            new Ir.LookAt(
                You,
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                    1,
                    Binding: "#1")),
            new Ir.Conditional(
                new Ir.IsKind(new Ir.Reference("#1", "it"), [CardType.Land]),
                new Ir.Optional(
                    Steps(
                        new Ir.Reveal(You, new Ir.Reference("#1", "it")),
                        new Ir.CreateTokens(new Ir.TokenSpec(["Creature"], ["Fish"], ["Blue"], 1, 1), 1)),
                    You)),
            new Ir.Draw(You, 1)));
}
