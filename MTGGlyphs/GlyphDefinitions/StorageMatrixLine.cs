namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Storage Matrix, held whole with what it means.</summary>
/// <exampledoc>Storage Matrix</exampledoc>
[WholeLine]
public class StorageMatrixLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["as long as this artifact is untapped, each player chooses artifact, creature, or land during their untap step. that player can untap only permanents of the chosen type this step"];

    // As long as this artifact is untapped, each player chooses artifact, creature, or land during their untap step and can untap only permanents of the chosen type.
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.UntapLimit(new(), new Ir.Special("ChosenTypeArtifactCreatureOrLand")),
        new Ir.ObjectIs(ThisCard, [TapState.Untapped], Tense: "Is"));
}
