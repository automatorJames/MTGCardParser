namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Squee's Revenge, held whole with what it means.</summary>
/// <exampledoc>Squee's Revenge</exampledoc>
[WholeLine]
public class SqueesRevengeLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["choose a number. flip a coin that many times or until you lose a flip, whichever comes first. if you win all the flips, draw two cards for each flip"];

    // The chosen number is the most flips (FlipCoin Count ThatMany, UntilLost); all won draws twice the flips won.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.ChooseEffect(You, ["Number"]),
            new Ir.FlipCoin(You, UntilLost: true, Count: new Ir.Special("ThatMany")),
            new Ir.Conditional(new Ir.OutcomeCondition(You, "WonFlip"), new Ir.Draw(You, new Ir.Special("TwiceThatMany")))));
}
