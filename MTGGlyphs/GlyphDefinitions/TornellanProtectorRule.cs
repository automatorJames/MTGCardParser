namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Tornellan Protector, held whole with what it means.</summary>
/// <exampledoc>Tornellan Protector</exampledoc>
[Fallback]
public class TornellanProtectorRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{t}: until end of turn, each time damage is dealt to target creature or player, prevent x of that damage, where x is a number from 1 to 3 chosen at random each time"];

    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.TapSelf()],
        new Ir.Replacement(
            new Ir.WouldHappen(
                new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature, PlayerIdentity.Player]), Binding: "#1"),
                new Ir.DealDamage(null, [new(null, new Ir.Reference("#1", "it"))])),
            new Ir.PreventDamage(new Ir.RandomNumber(1, 3)),
            new Ir.UntilPhase(new("EndOfTurn"))));
}
