namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Oversimplify, held whole with what it means.</summary>
/// <exampledoc>Oversimplify</exampledoc>
[WholeLine]
public class OversimplifyLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["exile all creatures. each player creates a 0/0 green and blue fractal creature token and puts a number of +1/+1 counters on it equal to the total power of creatures they controlled that were exiled this way"];

    // Each their own.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Exile(new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature]))),
            new Ir.PlayerDoes(
                Player(Ir.PlayerKind.EachPlayer),
                Steps(
                    new Ir.CreateTokens(new Ir.TokenSpec(["Creature"], ["Fractal"], ["Green", "Blue"], 0, 0), 1),
                    new Ir.PutCounters(
                        new Ir.Reference(null, "it"),
                        new("+1/+1", new Ir.Special("PowerExiledThisWayYouControlled")))))));
}
