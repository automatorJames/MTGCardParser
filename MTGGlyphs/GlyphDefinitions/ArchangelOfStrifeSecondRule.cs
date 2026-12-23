namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Archangel of Strife, held whole with what it means.</summary>
/// <exampledoc>Archangel of Strife</exampledoc>
[Fallback]
public class ArchangelOfStrifeSecondRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["creatures controlled by players who chose war get +3/+0"];

    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.StaticAbility(
                new Ir.Pump(new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], Controller: YouControl)), 3, 0),
                new Ir.ChoiceMade("war", You)),
            new Ir.StaticAbility(
                new Ir.Pump(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.AnyOpponent)))),
                    3,
                    0),
                new Ir.ChoiceMade("war", Player(Ir.PlayerKind.AnyOpponent)))]);
}
