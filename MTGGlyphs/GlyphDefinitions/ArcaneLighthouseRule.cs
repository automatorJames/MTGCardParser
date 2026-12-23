namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Arcane Lighthouse, held whole with what it means.</summary>
/// <exampledoc>Arcane Lighthouse</exampledoc>
[Fallback]
public class ArcaneLighthouseRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{1}, {t}: until end of turn, creatures your opponents control lose hexproof and shroud and can't have hexproof or shroud"];

    // Lost and barred until end of turn.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.PayMana(["{1}"]), new Ir.TapSelf()],
        Steps(
            new Ir.Pump(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.YourOpponents)))),
                Keywords: [new("Hexproof"), new("Shroud")],
                Duration: new Ir.UntilPhase(new("EndOfTurn")),
                Remove: true),
            new Ir.Lasting(
                new Ir.CantHaveKeywords(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.YourOpponents)))),
                    ["Hexproof", "Shroud"]),
                new Ir.UntilPhase(new("EndOfTurn")))));
}
