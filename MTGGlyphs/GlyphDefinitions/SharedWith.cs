namespace MTGGlyphs.GlyphDefinitions;

/// <summary>What something has a name, a color, a type or a mana value in common with: "it", "that card", "the sacrificed creature", "a creature you control", "a card exiled with this artifact". Kept apart from the phrases for permanents at large, which may themselves say what they share.</summary>
/// <exampledoc>Descendants' Path</exampledoc>
/// <examplecapture>a creature you control</examplecapture>
[Dependent]
public class SharedWith : GlyphOneOf
{
    public It It { get; set; }
    public ThisCreature ThisCreature { get; set; }
    public ThisSpell ThisSpell { get; set; }
    public EnchantedPermanent EnchantedPermanent { get; set; }
    public ThatCardPhrase ThatCardPhrase { get; set; }
    public ThatCard ThatCard { get; set; }
    public ThatStackObject ThatStackObject { get; set; }
    public HandledObject Handled { get; set; }
    public CardsHandledThisWay HandledThisWay { get; set; }
    public TheAffectedThisWay AffectedThisWay { get; set; }
    public CardsExiledWithThis CardsExiledWithThis { get; set; }
    public NamesakePermanent Permanent { get; set; }
    public NamesakeCard Card { get; set; }
}
