namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Stangg, held whole with what it means.</summary>
/// <exampledoc>Stangg</exampledoc>
[WholeLine]
public class StanggLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when ", Nib.This, " enters, create ", Nib.This, " twin, a legendary 3/4 red and green human warrior creature token. exile that token when ", Nib.This, " leaves the battlefield. sacrifice ", Nib.This, " when that token leaves the battlefield"];

    // StanggRule, StanggRule2.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        Steps(
            new Ir.CreateTokens(
                new Ir.TokenSpec(["Creature"], ["Human", "Warrior"], ["Red", "Green"], 3, 4, "Stangg Twin", Legendary: true),
                1),
            new Ir.Delayed(
                new Ir.ObjectEvent(ThisCard, ["LeavesTheBattlefield"]),
                new Ir.Exile(new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Token])))),
            new Ir.Delayed(
                new Ir.ObjectEvent(
                    new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Token])),
                    ["LeavesTheBattlefield"]),
                new Ir.Sacrifice(You, ThisCard))));
}
