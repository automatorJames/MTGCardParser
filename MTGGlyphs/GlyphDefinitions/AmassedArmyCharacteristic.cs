namespace MTGGlyphs.GlyphDefinitions;

/// <summary>"The amassed army's power": of the army that amassing just put counters on.</summary>
/// <exampledoc>Surrounded by Orcs</exampledoc>
/// <examplecapture>the amassed army's power</examplecapture>
[Dependent]
public class AmassedArmyCharacteristic : Glyph
{
    public override Nib[] Nibs => ["the amassed army's", Prop(Characteristic)];

    public Characteristic Characteristic { get; set; }
}
