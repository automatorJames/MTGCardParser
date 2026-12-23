namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Archangel of Strife, held whole with what it means.</summary>
/// <exampledoc>Archangel of Strife</exampledoc>
[Fallback]
public class ArchangelOfStrifeThirdRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["creatures controlled by players who chose peace get +0/+3"];

    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.StaticAbility(
                new Ir.Pump(new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], Controller: YouControl)), 0, 3),
                new Ir.ChoiceMade("peace", You)),
            new Ir.StaticAbility(
                new Ir.Pump(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.AnyOpponent)))),
                    0,
                    3),
                new Ir.ChoiceMade("peace", Player(Ir.PlayerKind.AnyOpponent)))]);
}
