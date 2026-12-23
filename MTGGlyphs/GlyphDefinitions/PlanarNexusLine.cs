namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Planar Nexus, held whole with what it means.</summary>
/// <exampledoc>Planar Nexus</exampledoc>
[WholeLine]
public class PlanarNexusLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["this land is every nonbasic land type. (nonbasic land types include cave, desert, gate, lair, locus, mine, power-plant, sphere, tower, and urza's"];

    // The nonbasic land types of rule 205.3i.
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.Animate(
            ThisCard,
            Subtypes: ["Cave", "Desert", "Gate", "Lair", "Locus", "Mine", "Planet", "Power-Plant", "Sphere", "Tower", "Town", "Urza's"],
            InAddition: true));
}
