namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Etching of Kumano, held whole with what it means.</summary>
/// <exampledoc>Etching of Kumano</exampledoc>
[Fallback]
public class EtchingOfKumanoRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if a creature dealt damage this turn by a source you controlled would die, exile it instead"];

    // Damaged by your source this turn: exiled instead of dying.
    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.Replacement(
            new Ir.ObjectEvent(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Any,
                    new([CardType.Creature], [new("DealtDamageThisTurnByYou", Vocabulary: "DamageHistory")]),
                    Binding: "#1"),
                ["Die"]),
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Any,
                    new([CardType.Creature], [new("DealtDamageThisTurnByYou", Vocabulary: "DamageHistory")]),
                    Binding: "#1"))));
}
