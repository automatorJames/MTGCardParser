namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Teferi, Who Slows the Sunset, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Teferi, Who Slows the Sunset</exampledoc>
/// <examplecapture>you get an emblem with "untap all permanents you control during each opponent's untap step" and "you draw a card during each opponent's draw step</examplecapture>
[Dependent]
public class TeferiWhoSlowsTheSunsetEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you get an emblem with \"untap all permanents you control during each opponent's untap step\" and \"you draw a card during each opponent's draw step"];

    // The two-ability emblem as two emblems, 'during' steps as beginning-of-step triggers.
    public Ir.IrNode Means => Steps(
        new Ir.CreateEmblem(
            You,
            new Ir.TriggeredAbility(
                new Ir.PhaseEvent(new("UntapStep", "Beginning", Player(Ir.PlayerKind.EachOpponent))),
                new Ir.Untap(
                    new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Permanent], Controller: YouControl), Binding: "#1")))),
        new Ir.CreateEmblem(
            You,
            new Ir.TriggeredAbility(
                new Ir.PhaseEvent(new("DrawStep", "Beginning", Player(Ir.PlayerKind.EachOpponent))),
                new Ir.Draw(You, 1))));
}
