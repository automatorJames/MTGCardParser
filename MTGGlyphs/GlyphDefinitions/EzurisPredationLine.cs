namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Ezuri's Predation, held whole with what it means.</summary>
/// <exampledoc>Ezuri's Predation</exampledoc>
[WholeLine]
public class EzurisPredationLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["for each creature your opponents control, create a 4/4 green phyrexian beast creature token. each of those tokens fights a different one of those creatures"];

    // One token for each, fighting it.
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.ForEachOf(
            Steps(
                new Ir.CreateTokens(new Ir.TokenSpec(["Creature"], ["Phyrexian", "Beast"], ["Green"], 4, 4), 1),
                new Ir.Fight(new Ir.Reference(null, "that token"), new Ir.Reference("#1", "that creature"))),
            new Ir.CountOf(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.YourOpponents))),
                    Binding: "#1"))));
}
