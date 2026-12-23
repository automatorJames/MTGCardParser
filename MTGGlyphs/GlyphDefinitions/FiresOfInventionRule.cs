namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Fires of Invention, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Fires of Invention</exampledoc>
[Fallback]
public class FiresOfInventionRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you can cast spells only during your turn and you can cast no more than two spells each turn"];

    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.StaticAbility(
                new Ir.CantPlay(You, "Cast", new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Spell]))),
                new Ir.Not(new Ir.ItsPhase(new("Turn", Whose: You)))),
            new Ir.StaticAbility(
                new Ir.CantPlay(You, "Cast", new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Spell])), 2))]);
}
