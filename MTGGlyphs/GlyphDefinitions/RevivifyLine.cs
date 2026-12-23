namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Revivify, held whole with what it means.</summary>
/// <exampledoc>Revivify</exampledoc>
[WholeLine]
public class RevivifyLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["15+ | return those cards from your graveyard to the battlefield"];

    // Those cards are the row's before.
    public Ir.IrNode Means => new Ir.DieResultRow(
        15,
        9999,
        new Ir.ChangeZone(
            new Ir.ObjectSelector(
                Ir.Quantifier.All,
                new(
                    [Ir.ObjectKind.Card],
                    [CardType.Creature],
                    With: [new Ir.Satisfying(new Ir.Happened(new Ir.ObjectEvent(null, ["PutThereFromTheBattlefield"]), "ThisTurn"))],
                    Zone: new("Graveyard", You))),
            new("Battlefield")));
}
