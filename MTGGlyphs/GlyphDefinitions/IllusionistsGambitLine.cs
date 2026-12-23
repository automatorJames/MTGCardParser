namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Illusionist's Gambit, held whole with what it means.</summary>
/// <exampledoc>Illusionist's Gambit</exampledoc>
[WholeLine]
public class IllusionistsGambitLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["remove all attacking creatures from combat and untap them. after this phase, there is an additional combat phase. each of those creatures attacks that combat if able. they can't attack you or planeswalkers you control that combat"];

    // As Bumi, Unleashed.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.ChooseEffect(
                You,
                From: [new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], [CombatState.Attacking]), Binding: "#1")]),
            new Ir.RemoveFromCombat(new Ir.Reference("#1", "those creatures")),
            new Ir.Untap(new Ir.Reference("#1", "those creatures")),
            new Ir.AdditionalPhase("CombatPhase", "AfterThisPhase", "One"),
            new Ir.MustCombat(new Ir.Reference("#1", "those creatures"), ["Attack"], "ThisTurn"),
            new Ir.CombatRestriction(
                new Ir.Reference("#1", "those creatures"),
                ["Attack"],
                Recipient: "YouOrYourPlaneswalkers",
                Duration: new Ir.ThisTurn())));
}
