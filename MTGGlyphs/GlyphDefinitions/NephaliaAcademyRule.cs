namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Nephalia Academy, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Nephalia Academy</exampledoc>
/// <examplecapture>if a spell or ability an opponent controls causes you to discard a card, you may reveal that card and put it on top of your library instead of putting it anywhere else</examplecapture>
[Fallback]
public class NephaliaAcademyRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if a spell or ability an opponent controls causes you to discard a card, you may reveal that card and put it on top of your library instead of putting it anywhere else"];

    // Read where a card is discarded (Game.Discard): asked before the card's own replacements, which apply if declined.
    public Ir.IrNode Means => new Ir.EffectLine(
        new Ir.Conditional(
            new Ir.Happened(
                new Ir.ObjectEvent(
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Card])),
                    ["Discarded"],
                    By: "SpellOrAbility",
                    ByController: new(Player(Ir.PlayerKind.AnyOpponent))),
                null),
            new Ir.Optional(
                new Ir.Instead(
                    Steps(
                        new Ir.Reveal(You, new Ir.Reference(null, "that card")),
                        new Ir.ChangeZone(new Ir.Reference(null, "that card"), new("Library", You, "Top")))),
                You)));
}
