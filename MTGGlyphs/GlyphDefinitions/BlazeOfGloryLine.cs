namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Blaze of Glory, held whole with what it means.</summary>
/// <exampledoc>Blaze of Glory</exampledoc>
[WholeLine]
public class BlazeOfGloryLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["target creature defending player controls can block any number of creatures this turn. it blocks each attacking creature this turn if able"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.CanBlock(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.DefendingPlayer))),
                    Binding: "#1"),
                Count: "AnyNumber",
                Period: "ThisTurn"),
            new Ir.MustBlock(
                new Ir.Reference("#1", "it", "creature"),
                new Ir.ObjectSelector(Ir.Quantifier.Each, new([CardType.Creature], [CombatState.Attacking]), Binding: "#2"),
                new Ir.ThisTurn())));
}
