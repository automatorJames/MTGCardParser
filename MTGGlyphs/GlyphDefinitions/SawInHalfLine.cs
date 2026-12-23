namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Saw in Half, held whole with what it means.</summary>
/// <exampledoc>Saw in Half</exampledoc>
[WholeLine]
public class SawInHalfLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["destroy target creature. if that creature dies this way, its controller creates two tokens that are copies of that creature, except their power is half that creature's power and their toughness is half that creature's toughness. round up each time"];

    // Half its last power and toughness, rounded up.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Destroy(new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), Binding: "#1")),
            new Ir.Conditional(
                new Ir.WasAffectedThisWay(new Ir.Reference("#1", "that creature"), "Dies"),
                new Ir.CreateTokens(
                    new Ir.TokenCopy(
                        new Ir.Reference("#1", "that creature"),
                        Exceptions: [
                            new Ir.Animate(
                                new Ir.Reference(null, "it"),
                                new Ir.Scaled(
                                    new Ir.CharacteristicOf(new Ir.Reference("#1", "that creature"), "Power"),
                                    "Half",
                                    "Up"),
                                new Ir.Scaled(
                                    new Ir.CharacteristicOf(new Ir.Reference("#1", "that creature"), "Toughness"),
                                    "Half",
                                    "Up"))]),
                    2,
                    Player: new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#1", "its"))))));
}
