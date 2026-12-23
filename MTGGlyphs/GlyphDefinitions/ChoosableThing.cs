namespace MTGGlyphs.GlyphDefinitions;

/// <summary>What "choose" picks beside the plainer things of <see cref="Choose"/>: a card name of a kind, one of what the effect just described acted on, a spell, or another player.</summary>
/// <exampledoc>Author of Shadows</exampledoc>
/// <examplecapture>a nonland card exiled this way</examplecapture>
[Dependent]
public class ChoosableThing : GlyphOneOf
{
    public QualifiedCardName QualifiedCardName { get; set; }

    public ObjectsAffectedThisWay AffectedThisWay { get; set; }

    public CardsRevealedThisWay CardsRevealedThisWay { get; set; }

    public TargetSpell TargetSpell { get; set; }

    public CardsUsedToCraft CardsUsedToCraft { get; set; }

    public CardsFromAmong CardsFromAmong { get; set; }
}
