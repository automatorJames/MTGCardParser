namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Last Night Together, held whole with what it means.</summary>
/// <exampledoc>Last Night Together</exampledoc>
[WholeLine]
public class LastNightTogetherLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["choose two target creatures. untap them. put two +1/+1 counters on each of them. they gain vigilance, indestructible, and haste until end of turn. after this main phase, there is an additional combat phase. only the chosen creatures can attack during that combat phase"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Untap(new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), 2, Binding: "#1")),
            new Ir.PutCounters(new Ir.Reference("#1", "them"), new("+1/+1", 2)),
            new Ir.Pump(
                new Ir.Reference("#1", "they"),
                Keywords: [new("Vigilance"), new("Indestructible"), new("Haste")],
                Duration: new Ir.ThisTurn()),
            new Ir.AdditionalPhase("CombatPhase", "AfterThisMainPhase", "One"),
            new Ir.CombatRestriction(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new([CardType.Creature], With: [new Ir.NotAmong(new Ir.Reference("#1", "the chosen creatures"))])),
                ["Attack"],
                Duration: new Ir.UntilPhase(new("EndOfNextCombat")))));
}
