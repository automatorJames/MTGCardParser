namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Ore-Rich Stalactite, held whole with what it means.</summary>
/// <exampledoc>Ore-Rich Stalactite // Cosmium Catalyst</exampledoc>
[WholeLine]
public class OreRichStalactiteLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["craft with four or more red instant and/or sorcery cards {3}{r}{r} ({3}{r}{r}, exile this artifact, exile the four or more from your graveyard: return this card transformed under its owner's control. craft only as a sorcery"];

    public Ir.IrNode Means => new Ir.KeywordLine(
        [new("Craft", Cost: new Ir.PayMana(["{3}", "{r}", "{r}"]), Parameter: "four or more red instant and/or sorcery cards")]);
}
