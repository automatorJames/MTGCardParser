namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Esper Terra, held whole with what it means.</summary>
/// <exampledoc>Esper Terra</exampledoc>
[WholeLine]
public class EsperTerraLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["iv — add {w}{w}, {u}{u}, {b}{b}, {r}{r}, and {g}{g}. exile ", Nib.This, ", then return it to the battlefield (front face up)"];

    // All ten mana, not one pair of them; then the exile and return.
    public Ir.IrNode Means => new Ir.ChapterAbility(
        [4],
        Steps(
            new Ir.AddMana([new Ir.ManaAmount(["{w}", "{w}"])]),
            new Ir.AddMana([new Ir.ManaAmount(["{u}", "{u}"])]),
            new Ir.AddMana([new Ir.ManaAmount(["{b}", "{b}"])]),
            new Ir.AddMana([new Ir.ManaAmount(["{r}", "{r}"])]),
            new Ir.AddMana([new Ir.ManaAmount(["{g}", "{g}"])]),
            new Ir.Exile(ThisCard),
            new Ir.ChangeZone(
                ThisCard,
                new("Battlefield"),
                UnderControlOf: new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference(null, "its")))));
}
