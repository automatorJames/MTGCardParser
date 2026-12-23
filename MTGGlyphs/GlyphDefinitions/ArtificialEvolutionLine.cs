namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Artificial Evolution, held whole with what it means.</summary>
/// <exampledoc>Artificial Evolution</exampledoc>
[WholeLine]
public class ArtificialEvolutionLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["change the text of target spell or permanent by replacing all instances of one creature type with another. the new creature type can't be wall. (this effect lasts indefinitely"];

    // Change the text of a spell or permanent: one word of a kind for another (Game.ChangeText).
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.ChangeText(
            new Ir.ObjectSelector(Ir.Quantifier.Target, new([Ir.ObjectKind.Spell, CardType.Permanent]), Binding: "#1"),
            ["CreatureType"],
            NotTo: ["Wall"]));
}
