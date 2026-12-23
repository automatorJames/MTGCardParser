namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Archangel of Strife, held whole with what it means.</summary>
/// <exampledoc>Archangel of Strife</exampledoc>
[Fallback]
public class ArchangelOfStrifeRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["as this creature enters, each player chooses war or peace"];

    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.AsEventHappens(
            new Ir.ObjectEvent(ThisCard, ["Enters"]),
            new Ir.ChooseOption(Player(Ir.PlayerKind.EachPlayer), [new("war", "Option"), new("peace", "Option")])));
}
