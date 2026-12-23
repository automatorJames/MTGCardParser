namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Baron Helmut Zemo, held whole with what it means.</summary>
/// <exampledoc>Baron Helmut Zemo</exampledoc>
[WholeLine]
public class BaronHelmutZemoLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["boast — exile any number of black cards from your graveyard with fifteen or more black mana symbols among their mana costs: copy those exiled cards. you may cast up to three of the copies without paying their mana costs. (activate only if this creature attacked this turn and only once each turn"];

    // Boast: exile black cards with 15+ black symbols from your graveyard, copy them, cast up to three copies free.
    public Ir.IrNode Means => new Ir.FlavorAbility(
        "boast",
        new Ir.ActivatedAbility(
            [
                new Ir.ActionCost(
                    new Ir.ExileFromGraveyardTotaling(15, new([Ir.ObjectKind.Card], [ManaColor.Black]), "BlackManaSymbols"))],
            Steps(
                new Ir.CopySpell(new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [ThisWayAction.Exiled]))),
                new Ir.Optional(
                    new Ir.PlayCard(
                        You,
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Count,
                            new(
                                [Ir.ObjectKind.Card],
                                With: [
                                    new Ir.Related(
                                        Ir.Relation.Among,
                                        new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Copy])))]),
                            3,
                            true),
                        Free: true),
                    You))));
}
