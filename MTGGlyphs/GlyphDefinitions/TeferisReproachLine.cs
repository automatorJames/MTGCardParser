namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Teferi's Reproach, held whole with what it means.</summary>
/// <exampledoc>Teferi's Reproach</exampledoc>
[WholeLine]
public class TeferisReproachLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["choose target opponent. until that player's next turn, they gain protection from everything and their life total can't change. all nonland permanents they control phase out. (while they're phased out, they're treated as though they don't exist. they phase in before that player untaps during their next untap step"];

    // As Teferi's Protection, for the one targeted.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.ChooseEffect(You, From: [new Ir.PlayerSelector(Ir.PlayerKind.TargetOpponent, Binding: "#1")]),
            new Ir.Lasting(
                new Ir.PlayerCant(new Ir.Reference("#1", "they"), "ChangeLifeTotal"),
                new Ir.UntilPhase(new("Turn", Whose: new Ir.Reference("#1", "that player"), Next: true))),
            new Ir.Pump(
                new Ir.Reference("#1", "they"),
                Keywords: [new("Protection", Parameter: "everything")],
                Duration: new Ir.UntilPhase(new("Turn", Whose: new Ir.Reference("#1", "that player"), Next: true))),
            new Ir.Phasing(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new([CardType.Permanent], [Not(CardType.Land)], new(new Ir.Reference("#1", "they")))),
                "Out")));
}
