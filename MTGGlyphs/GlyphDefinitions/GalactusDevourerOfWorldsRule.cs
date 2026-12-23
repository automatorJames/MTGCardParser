namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Galactus, Devourer of Worlds, held whole with what it means.</summary>
/// <exampledoc>Galactus, Devourer of Worlds</exampledoc>
[Fallback]
public class GalactusDevourerOfWorldsRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["insatiable hunger — galactus attacks an opponent with the most life among your opponents each combat if able unless you control a creature named silver surfer, galactus's herald"];

    public Ir.IrNode Means => new Ir.FlavorAbility(
        "insatiable hunger",
        new Ir.StaticAbility(
            new Ir.MustCombat(ThisCard, ["Attack"], "EachCombat"),
            new Ir.Controls(
                You,
                new Ir.ObjectSelector(
                    Ir.Quantifier.Any,
                    new([CardType.Creature], With: [new Ir.Named("Silver Surfer, Galactus's Herald")])),
                true)));
}
