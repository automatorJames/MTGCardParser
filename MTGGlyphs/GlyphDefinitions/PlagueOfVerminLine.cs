namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Plague of Vermin, held whole with what it means.</summary>
/// <exampledoc>Plague of Vermin</exampledoc>
[WholeLine]
public class PlagueOfVerminLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["starting with you, each player may pay any amount of life. repeat this process until no one pays life. each player creates a 1/1 black rat creature token for each 1 life they paid this way"];

    // Rounds of paying life until no one pays; a 1/1 rat per life paid.
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.PayLifeRounds(new Ir.CreateTokens(new Ir.TokenSpec(["Creature"], ["Rat"], ["Black"], 1, 1), new Ir.Variable("X"))));
}
