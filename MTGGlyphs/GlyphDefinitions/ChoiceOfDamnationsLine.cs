namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Choice of Damnations, held whole with what it means.</summary>
/// <exampledoc>Choice of Damnations</exampledoc>
[WholeLine]
public class ChoiceOfDamnationsLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["target opponent chooses a number. you may have that player lose that much life. if you don't, that player sacrifices all but that many permanents of their choice"];

    // ChooseEffect(Number) sets X; if you decline to have them lose X life, they choose X permanents they control and sacrifice the rest.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.ChooseEffect(new Ir.PlayerSelector(Ir.PlayerKind.TargetOpponent, Binding: "#1"), ["Number"]),
            new Ir.Optional(new Ir.LoseLife(new Ir.Reference("#1", "that player"), new Ir.Variable("X")), You),
            new Ir.Conditional(
                new Ir.OutcomeCondition(You, "DidNot"),
                Steps(
                    new Ir.ChooseEffect(
                        new Ir.Reference("#1", "that player"),
                        From: [
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Count,
                                new([CardType.Permanent], Controller: new(new Ir.Reference("#1", "that player"))),
                                new Ir.Variable("X"))]),
                    new Ir.Sacrifice(new Ir.Reference("#1", "that player"), new Ir.ObjectSelector(Ir.Quantifier.Rest, new()))))));
}
