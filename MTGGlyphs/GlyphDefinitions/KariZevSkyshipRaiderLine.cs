namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Kari Zev, Skyship Raider, held whole with what it means.</summary>
/// <exampledoc>Kari Zev, Skyship Raider</exampledoc>
[WholeLine]
public class KariZevSkyshipRaiderLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever kari zev attacks, create ragavan, a legendary 2/1 red monkey creature token. ragavan enters tapped and attacking. exile that token at end of combat"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["Attacks"]),
        Steps(
            new Ir.CreateTokens(
                new Ir.TokenSpec(
                    ["Creature"],
                    ["Monkey"],
                    ["Red"],
                    2,
                    1,
                    "ragavan",
                    Tapped: true,
                    Attacking: true,
                    Legendary: true),
                1),
            new Ir.Delayed(
                new Ir.PhaseEvent(new("EndOfCombatStep", "End")),
                new Ir.Exile(new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Token]))))));
}
