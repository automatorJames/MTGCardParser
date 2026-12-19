namespace MTGEngine.Tests;

/// <summary>Cards new to the corpus on 2026-12-19 (the card table completed from the printings table).</summary>
public sealed class NewCorpusCardTests
{
    // A modal spell whose mode makes a token copy and then says "it": the pronoun repair rebuilds the modes, which the engine
    // keeps as an ImmutableList, and once failed with "List<Mode> cannot be converted", so the card couldn't be built.
    [Fact]
    public void A_modal_spell_with_a_token_copy_mode_builds_with_all_its_modes()
    {
        var card = Cards.Named("Cabaretti Confluence");
        var modal = card.Abilities.OfType<SpellAbility>().Select(x => x.Effect).OfType<ModalEffect>().Single();
        Assert.Equal(3, modal.Modes.Count);
    }
}
