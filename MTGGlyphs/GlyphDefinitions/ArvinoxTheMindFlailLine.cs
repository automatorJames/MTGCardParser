namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Arvinox, the Mind Flail, held whole with what it means.</summary>
/// <exampledoc>Arvinox, the Mind Flail</exampledoc>
[WholeLine]
public class ArvinoxTheMindFlailLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your end step, exile the bottom card of each opponent's library face down. for as long as those cards remain exiled, you may look at them, you may cast permanent spells from among them, and you may spend mana as though it were mana of any color to cast those spells"];

    // As Gonti keeps its card, permanent spells only.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("EndStep", "Beginning", You)),
        Steps(
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Bottom], Zone: new("Library", Player(Ir.PlayerKind.AnyOpponent))),
                    1,
                    Binding: "#1"),
                Manner: "FaceDown"),
            new Ir.Conditional(
                new Ir.IsKind(new Ir.Reference("#1", "it"), [CardType.Instant, CardType.Sorcery, CardType.Land], true),
                Steps(
                    new Ir.Optional(
                        new Ir.PlayCard(
                            You,
                            new Ir.Reference("#1", "it"),
                            Duration: new Ir.While(new Ir.Did(new Ir.Remains(new Ir.Reference("#1", "it"), "Exiled")))),
                        You),
                    new Ir.Optional(
                        new Ir.SpendManaAsThough(You, AsThough: "Color", For: [new("Cast", new Ir.Reference("#1", "it"))]),
                        You)))));
}
