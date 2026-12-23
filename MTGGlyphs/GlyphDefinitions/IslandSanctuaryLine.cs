namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Island Sanctuary, held whole with what it means.</summary>
/// <exampledoc>Island Sanctuary</exampledoc>
[WholeLine]
public class IslandSanctuaryLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if you would draw a card during your draw step, instead you may skip that draw. if you do, until your next turn, you can't be attacked except by creatures with flying and/or islandwalk"];

    // Optional draw-step replacement skipping the draw so until your next turn only creatures with flying or islandwalk can attack you.
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.Replacement(
            new Ir.WouldHappen(You, new Ir.Draw(You, 1)),
            new Ir.Optional(
                new Ir.CombatRestriction(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new([CardType.Creature], [Not(Keyword.Flying), Not(Keyword.Islandwalk)])),
                    ["Attack"],
                    Recipient: "You",
                    Duration: new Ir.UntilPhase(new("Turn", Whose: You, Next: true))),
                You)),
        new Ir.ItsPhase(new("DrawStep", Whose: You)));
}
