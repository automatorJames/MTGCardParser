namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Ward of Bones, held whole with what it means.</summary>
/// <exampledoc>Ward of Bones</exampledoc>
[WholeLine]
public class WardOfBonesLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each opponent who controls more creatures than you can't cast creature spells. the same is true for artifacts and enchantments"];

    // Opponents who control more creatures/artifacts/enchantments than you can't cast spells of that type.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.StaticAbility(
                new Ir.CantPlay(
                    new Ir.PlayerSelector(
                        Ir.PlayerKind.EachOpponent,
                        Where: new Ir.CompareControl(
                            Player(Ir.PlayerKind.ThatPlayer),
                            new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature])),
                            "More",
                            You)),
                    "Cast",
                    new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Spell], [CardType.Creature])))),
            new Ir.StaticAbility(
                new Ir.CantPlay(
                    new Ir.PlayerSelector(
                        Ir.PlayerKind.EachOpponent,
                        Where: new Ir.CompareControl(
                            Player(Ir.PlayerKind.ThatPlayer),
                            new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Artifact])),
                            "More",
                            You)),
                    "Cast",
                    new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Spell], [CardType.Artifact])))),
            new Ir.StaticAbility(
                new Ir.CantPlay(
                    new Ir.PlayerSelector(
                        Ir.PlayerKind.EachOpponent,
                        Where: new Ir.CompareControl(
                            Player(Ir.PlayerKind.ThatPlayer),
                            new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Enchantment])),
                            "More",
                            You)),
                    "Cast",
                    new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Spell], [CardType.Enchantment]))))]);
}
