namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Obsidian Fireheart, held whole with what it means.</summary>
/// <exampledoc>Obsidian Fireheart</exampledoc>
[WholeLine]
public class ObsidianFireheartLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{1}{r}{r}: put a blaze counter on target land without a blaze counter on it. for as long as that land has a blaze counter on it, it has \"at the beginning of your upkeep, this land deals 1 damage to you.\" (the land continues to burn after this creature has left the battlefield"];

    public override Joiner Joiner => Joiner.None;

    // Literals ObsidianFireheartEffect, ObsidianFireheartRule.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.PayMana(["{1}", "{r}", "{r}"])],
        Steps(
            new Ir.PutCounters(new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Land], With: [new Ir.WithCounters(new("blaze", 0))]), Binding: "#1"), new("blaze", 1)),
            new Ir.Lasting(
                new Ir.GrantAbility(
                    new Ir.Reference("#1", "that land"),
                    new Ir.TriggeredAbility(
                        new Ir.PhaseEvent(new("Upkeep", "Beginning", You)),
                        new Ir.DealDamage(ThisCard, [new(1, You)]))),
                new Ir.While(
                    new Ir.HasCountersCondition(
                        new Ir.Reference("#1", "that land"),
                        new("blaze", 1, Bound: "OrMore"),
                        Tense: "Has")))));
}
