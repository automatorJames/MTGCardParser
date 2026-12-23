namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Grist, the Plague Swarm, held whole with what it means.</summary>
/// <exampledoc>Grist, the Plague Swarm</exampledoc>
[WholeLine]
public class GristThePlagueSwarmLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["[+1]: create a 1/1 black and green insect creature token, then mill two cards. put a deathtouch counter on the token if a black card was milled this way"];

    // Mill first, then the insect, with Aberrant Researcher's milled-this-way check deciding its deathtouch counter (the same outcome: nothing between reads the token).
    public Ir.IrNode Means => new Ir.LoyaltyAbility(
        1,
        Steps(
            new Ir.Mill(You, 2),
            new Ir.Conditional(
                new Ir.WasAffectedThisWay(
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Card], [ManaColor.Black])),
                    "Milled"),
                Steps(
                    new Ir.CreateTokens(new Ir.TokenSpec(["Creature"], ["Insect"], ["Black", "Green"], 1, 1), 1),
                    new Ir.PutCounters(new Ir.Reference(null, "the token"), new("deathtouch", 1))),
                new Ir.CreateTokens(new Ir.TokenSpec(["Creature"], ["Insect"], ["Black", "Green"], 1, 1), 1))));
}
