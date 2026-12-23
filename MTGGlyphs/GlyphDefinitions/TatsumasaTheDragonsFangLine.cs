namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Tatsumasa, the Dragon's Fang, held whole with what it means.</summary>
/// <exampledoc>Tatsumasa, the Dragon's Fang</exampledoc>
[WholeLine]
public class TatsumasaTheDragonsFangLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{6}, exile tatsumasa: create a 5/5 blue dragon spirit creature token with flying. return tatsumasa to the battlefield under its owner's control when that token dies"];

    // TatsumasaTheDragonsFangRule2.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.PayMana(["{6}"]), new Ir.ActionCost(new Ir.Exile(ThisCard))],
        Steps(
            new Ir.CreateTokens(
                new Ir.TokenSpec(["Creature"], ["Dragon", "Spirit"], ["Blue"], 5, 5, Keywords: [new("Flying")]),
                1),
            new Ir.Delayed(
                new Ir.ObjectEvent(new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Token])), ["Dies"]),
                new Ir.ChangeZone(
                    ThisCard,
                    new("Battlefield"),
                    UnderControlOf: new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference(null, "its"))))));
}
