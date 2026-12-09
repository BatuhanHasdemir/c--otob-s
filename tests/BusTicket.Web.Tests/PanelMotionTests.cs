using BusTicket.Web.Layout;

namespace BusTicket.Web.Tests;

/// <summary>Where a panel's tab highlight slides from when the next panel page opens (phase 16).</summary>
public sealed class PanelTabMemoryTests
{
    private const string Company = "Firma paneli";
    private const string Platform = "Yönetim paneli";
    private static readonly DateTimeOffset Closed = new(2026, 12, 9, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void A_click_on_another_tab_slides_the_highlight_from_the_tab_the_closed_page_showed()
    {
        var memory = new PanelTabMemory();
        memory.Leave(Company, "firma", Closed);

        Assert.Equal("firma", memory.SlideFrom(Company, "firma/seferler", Closed.AddMilliseconds(15)));
    }

    [Fact]
    public void The_answer_is_given_once()
    {
        var memory = new PanelTabMemory();
        memory.Leave(Company, "firma", Closed);

        memory.SlideFrom(Company, "firma/seferler", Closed);

        Assert.Null(memory.SlideFrom(Company, "firma/otobusler", Closed));
    }

    [Fact]
    public void Another_page_of_the_same_section_shows_the_highlight_in_place()
    {
        // Seferler → Yeni sefer: both pages are in the "Seferler" tab.
        var memory = new PanelTabMemory();
        memory.Leave(Company, "firma/seferler", Closed);

        Assert.Null(memory.SlideFrom(Company, "firma/seferler", Closed));
    }

    [Fact]
    public void The_other_panel_does_not_slide_from_this_one()
    {
        var memory = new PanelTabMemory();
        memory.Leave(Company, "firma/kayitlar", Closed);

        Assert.Null(memory.SlideFrom(Platform, "yonetim/kayitlar", Closed));
    }

    [Fact]
    public void Coming_back_to_the_panel_later_shows_the_highlight_in_place()
    {
        // Firma özeti → Parola değiştir → (a while later) the logo back to the panel.
        var memory = new PanelTabMemory();
        memory.Leave(Company, "firma", Closed);

        Assert.Null(memory.SlideFrom(Company, "firma/seferler", Closed + PanelTabMemory.Window + TimeSpan.FromTicks(1)));
    }

    [Fact]
    public void A_page_that_opens_within_the_window_still_slides()
    {
        var memory = new PanelTabMemory();
        memory.Leave(Company, "firma", Closed);

        Assert.Equal("firma", memory.SlideFrom(Company, "firma/kayitlar", Closed + PanelTabMemory.Window));
    }

    [Fact]
    public void The_first_panel_page_of_a_visit_shows_the_highlight_in_place()
    {
        Assert.Null(new PanelTabMemory().SlideFrom(Company, "firma", Closed));
    }

    [Fact]
    public void A_page_outside_the_tabs_leaves_nothing_to_slide_from()
    {
        var memory = new PanelTabMemory();
        memory.Leave(Company, "firma", Closed);
        memory.Leave(Company, null, Closed.AddMilliseconds(5));

        Assert.Null(memory.SlideFrom(Company, "firma/seferler", Closed.AddMilliseconds(10)));
    }

    [Fact]
    public void Only_the_last_closed_page_counts()
    {
        var memory = new PanelTabMemory();
        memory.Leave(Company, "firma", Closed);
        memory.Leave(Company, "firma/otobusler", Closed.AddMilliseconds(5));

        Assert.Equal("firma/otobusler", memory.SlideFrom(Company, "firma/seferler", Closed.AddMilliseconds(10)));
    }

    [Fact]
    public void A_clock_that_went_back_shows_the_highlight_in_place()
    {
        var memory = new PanelTabMemory();
        memory.Leave(Company, "firma", Closed);

        Assert.Null(memory.SlideFrom(Company, "firma/seferler", Closed.AddSeconds(-1)));
    }

    [Fact]
    public void A_bar_without_a_current_tab_does_not_slide()
    {
        var memory = new PanelTabMemory();
        memory.Leave(Company, "firma", Closed);

        Assert.Null(memory.SlideFrom(Company, null, Closed));
    }

    [Theory]
    [MemberData(nameof(Panels))]
    public void Every_tab_of_a_panel_has_its_own_address(string label)
    {
        // js/panel.js finds the tab to slide from by its href.
        var links = label == Company ? PanelLinks.Company : PanelLinks.Platform;

        Assert.Equal(links.Count, links.Select(l => l.Href).Distinct(StringComparer.Ordinal).Count());
    }

    public static TheoryData<string> Panels => new() { Company, Platform };
}
