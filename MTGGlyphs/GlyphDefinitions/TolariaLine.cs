namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Tolaria, held whole with what it means.</summary>
/// <exampledoc>Tolaria</exampledoc>
[WholeLine]
public class TolariaLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{t}: target creature loses banding and all \"bands with other\" abilities until end of turn. activate only during any upkeep step"];

    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.ActivatedAbility(
                [new Ir.TapSelf()],
                new Ir.Pump(
                    new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), Binding: "#1"),
                    Keywords: [new("Banding"), new("BandsWithOther")],
                    Duration: new Ir.UntilPhase(new("EndOfTurn")),
                    Remove: true)),
            new Ir.ActivationLimits([new("During", new("Upkeep", Whose: Player(Ir.PlayerKind.AnyPlayer)))])]);
}
