namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Approach of the Second Sun, held whole with what it means.</summary>
/// <exampledoc>Approach of the Second Sun</exampledoc>
[WholeLine]
public class ApproachOfTheSecondSunLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if this spell was cast from your hand and you've cast another spell named ", Nib.This, " this game, you win the game. otherwise, put ", Nib.This, " into its owner's library seventh from the top and you gain 7 life"];

    // ApproachOfTheSecondSunRule2.
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.Conditional(
            new Ir.And(
                [
                    new Ir.WasCast(ThisCard, null, new("Hand", You)),
                    new Ir.Happened(
                        new Ir.PlayerAction(
                            You,
                            "Cast",
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Any,
                                new([Ir.ObjectKind.Spell], [Ir.Distinction.NamedThis]),
                                Other: true)),
                        "ThisGame")]),
            new Ir.GameOutcome(You, "Win"),
            Steps(
                new Ir.ChangeZone(
                    ThisCard,
                    new(
                        "Library",
                        new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference(null, "its")),
                        "SeventhFromTheTop")),
                new Ir.GainLife(You, 7))));
}
