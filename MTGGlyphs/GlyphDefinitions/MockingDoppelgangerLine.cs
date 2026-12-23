namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Mocking Doppelganger, held whole with what it means.</summary>
/// <exampledoc>Mocking Doppelganger</exampledoc>
[WholeLine]
public class MockingDoppelgangerLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you may have this creature enter as a copy of a creature an opponent controls, except it has \"other creatures with the same name as this creature are goaded.\" (they attack each combat if able and attack a player other than you if able"];

    public override Joiner Joiner => Joiner.None;

    public Ir.IrNode Means => new Ir.EffectLine(
        new Ir.Optional(
            new Ir.BecomeCopy(
                ThisCard,
                new Ir.ObjectSelector(
                    Ir.Quantifier.Any,
                    new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.EachOpponent)))),
                "EntersAs",
                Exceptions: [
                    new Ir.GrantAbility(
                        new Ir.Reference(null, "it"),
                        new Ir.StaticAbility(
                            new Ir.MustCombat(
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.All,
                                    new([CardType.Creature], With: [new Ir.SharesCharacteristic("Name", ThisCard)]),
                                    Other: true),
                                ["Attack"],
                                Goaded: true)))]),
            You));
}
