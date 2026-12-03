using BusTicket.Contracts.Fleet;
using BusTicket.Domain.Fleet;
using BusTicket.Web.Management;

namespace BusTicket.Web.Tests;

public sealed class SeatLayoutEditorTests
{
    /// <summary>The server's own validator (PLAN.md §4): what the editor builds must pass it.</summary>
    private static IReadOnlyList<string> ServerProblems(SeatLayoutEditor editor) =>
        SeatLayout.Validate(editor.ToRequestSeats()
            .Select(s => new SeatDefinition(s.SeatNumber, s.Row, s.Column, s.AdjacentSeatNumber))
            .ToList());

    [Fact]
    public void The_two_plus_one_preset_has_a_single_seat_an_aisle_and_a_pair_in_every_row()
    {
        var editor = SeatLayoutEditor.FromPreset(SeatLayoutPreset.TwoPlusOne, 2);

        Assert.Equal((2, 4), (editor.Rows, editor.Columns));
        Assert.Equal(
            [
                new SeatDto(1, 1, 1, null), new SeatDto(2, 1, 3, 3), new SeatDto(3, 1, 4, 2),
                new SeatDto(4, 2, 1, null), new SeatDto(5, 2, 3, 6), new SeatDto(6, 2, 4, 5),
            ],
            editor.ToRequestSeats());
        Assert.Empty(ServerProblems(editor));
    }

    [Fact]
    public void The_two_plus_two_preset_pairs_both_sides_and_stops_at_the_seat_limit()
    {
        var editor = SeatLayoutEditor.FromPreset(SeatLayoutPreset.TwoPlusTwo, 30);

        Assert.Equal(20, editor.Rows);
        Assert.Equal(SeatLayoutEditor.MaxSeats, editor.SeatCount);
        Assert.Equal([new SeatDto(1, 1, 1, 2), new SeatDto(2, 1, 2, 1), new SeatDto(3, 1, 4, 4), new SeatDto(4, 1, 5, 3)],
            editor.ToRequestSeats().Take(4));
        Assert.Empty(ServerProblems(editor));
    }

    [Fact]
    public void A_click_on_an_empty_cell_adds_a_seat_with_the_lowest_free_number()
    {
        var editor = SeatLayoutEditor.FromPreset(SeatLayoutPreset.TwoPlusOne, 2);
        editor.ToggleSeat(1, 3);

        Assert.Null(editor.ToggleSeat(2, 2));

        Assert.Equal(new EditorSeat(2, 2, 2, null), editor.At(2, 2));
    }

    [Fact]
    public void Removing_a_seat_unpairs_its_neighbour()
    {
        var editor = SeatLayoutEditor.FromPreset(SeatLayoutPreset.TwoPlusOne, 1);

        editor.ToggleSeat(1, 3);

        Assert.Null(editor.At(1, 3));
        Assert.Equal(new EditorSeat(3, 1, 4, null), editor.At(1, 4));
        Assert.Empty(ServerProblems(editor));
    }

    [Fact]
    public void No_seat_is_added_beyond_the_limit()
    {
        var editor = SeatLayoutEditor.FromPreset(SeatLayoutPreset.TwoPlusTwo, 20);

        var message = editor.ToggleSeat(1, 3);

        Assert.NotNull(message);
        Assert.Null(editor.At(1, 3));
        Assert.Equal(SeatLayoutEditor.MaxSeats, editor.SeatCount);
    }

    [Fact]
    public void In_pair_mode_two_neighbouring_seats_are_paired()
    {
        var editor = SeatLayoutEditor.Empty(1, 3);
        editor.ToggleSeat(1, 1);
        editor.ToggleSeat(1, 2);

        editor.ClickInPairMode(1, 1);
        Assert.Equal(1, editor.PendingSeat);
        editor.ClickInPairMode(1, 2);

        Assert.Null(editor.PendingSeat);
        Assert.Equal([new SeatDto(1, 1, 1, 2), new SeatDto(2, 1, 2, 1)], editor.ToRequestSeats());
    }

    [Fact]
    public void Seats_that_are_not_side_by_side_cannot_be_paired()
    {
        var editor = SeatLayoutEditor.Empty(2, 3);
        editor.ToggleSeat(1, 1);
        editor.ToggleSeat(1, 3);
        editor.ToggleSeat(2, 1);

        editor.ClickInPairMode(1, 1);
        var acrossTheAisle = editor.ClickInPairMode(1, 3);
        var behind = editor.ClickInPairMode(2, 1);

        Assert.NotNull(acrossTheAisle);
        Assert.NotNull(behind);
        Assert.Equal(1, editor.PendingSeat);
        Assert.All(editor.Seats, s => Assert.Null(s.Adjacent));
    }

    [Fact]
    public void Clicking_a_paired_seat_unpairs_it_and_clicking_the_picked_seat_again_cancels()
    {
        var editor = SeatLayoutEditor.FromPreset(SeatLayoutPreset.TwoPlusOne, 1);

        editor.ClickInPairMode(1, 4);
        Assert.All(editor.Seats, s => Assert.Null(s.Adjacent));
        Assert.Null(editor.PendingSeat);

        editor.ClickInPairMode(1, 3);
        editor.ClickInPairMode(1, 3);
        Assert.Null(editor.PendingSeat);
    }

    [Fact]
    public void Pairing_a_seat_with_a_new_neighbour_releases_its_old_one()
    {
        var editor = SeatLayoutEditor.Empty(1, 3);
        editor.ToggleSeat(1, 1);
        editor.ToggleSeat(1, 2);
        editor.ToggleSeat(1, 3);
        editor.ClickInPairMode(1, 1);
        editor.ClickInPairMode(1, 2);

        editor.ClickInPairMode(1, 3);
        editor.ClickInPairMode(1, 2);

        Assert.Equal([new SeatDto(1, 1, 1, null), new SeatDto(2, 1, 2, 3), new SeatDto(3, 1, 3, 2)], editor.ToRequestSeats());
        Assert.Empty(ServerProblems(editor));
    }

    [Fact]
    public void Automatic_pairing_pairs_each_run_of_seats_from_the_left()
    {
        // A back bench of five seats without an aisle: 1–2 and 3–4 are pairs, 5 has no neighbour.
        var editor = SeatLayoutEditor.Empty(1, 5);
        for (var column = 1; column <= 5; column++)
        {
            editor.ToggleSeat(1, column);
        }

        editor.PairNeighbours();

        Assert.Equal([2, 1, 4, 3, null], editor.Seats.Select(s => s.Adjacent));
        Assert.Empty(ServerProblems(editor));
    }

    [Fact]
    public void Renumbering_goes_row_by_row_from_the_front_and_keeps_the_pairs()
    {
        // Seat 1 moves from the front row to the aisle of the second row.
        var editor = SeatLayoutEditor.FromPreset(SeatLayoutPreset.TwoPlusOne, 2);
        editor.ToggleSeat(1, 1);
        editor.ToggleSeat(2, 2);
        Assert.Equal(1, editor.At(2, 2)!.Number);

        editor.Renumber();

        Assert.Equal(
            [
                new SeatDto(1, 1, 3, 2), new SeatDto(2, 1, 4, 1),
                new SeatDto(3, 2, 1, null), new SeatDto(4, 2, 2, null), new SeatDto(5, 2, 3, 6), new SeatDto(6, 2, 4, 5),
            ],
            editor.ToRequestSeats());
    }

    [Fact]
    public void Shrinking_the_grid_removes_the_seats_outside_and_unpairs_their_neighbours()
    {
        var editor = SeatLayoutEditor.FromPreset(SeatLayoutPreset.TwoPlusOne, 3);

        editor.Resize(2, 3);

        Assert.Equal(4, editor.SeatCount);
        Assert.All(editor.Seats, s => Assert.True(s.Row <= 2 && s.Column <= 3 && s.Adjacent is null));
        Assert.Empty(ServerProblems(editor));
    }

    [Fact]
    public void An_existing_layout_loads_as_it_was_saved()
    {
        List<SeatDto> seats = [new(7, 2, 1, null), new(8, 2, 3, 9), new(9, 2, 4, 8), new(1, 1, 1, null)];

        var editor = SeatLayoutEditor.FromSeats(seats);

        Assert.Equal((2, 4), (editor.Rows, editor.Columns));
        Assert.Equal(seats.OrderBy(s => s.SeatNumber), editor.ToRequestSeats());
    }

    [Fact]
    public void An_empty_layout_cannot_be_saved()
    {
        Assert.NotEmpty(SeatLayoutEditor.Empty().Problems());
        Assert.Empty(SeatLayoutEditor.FromPreset(SeatLayoutPreset.TwoPlusOne, 1).Problems());
    }

    [Fact]
    public void Any_sequence_of_edits_gives_a_layout_the_server_accepts()
    {
        var random = new Random(20261202);
        var editor = SeatLayoutEditor.FromPreset(SeatLayoutPreset.TwoPlusTwo, 10);

        for (var step = 0; step < 2_000; step++)
        {
            var row = random.Next(1, editor.Rows + 2);
            var column = random.Next(1, editor.Columns + 2);
            switch (random.Next(10))
            {
                case < 4:
                    editor.ToggleSeat(row, column);
                    break;
                case < 8:
                    editor.ClickInPairMode(row, column);
                    break;
                case 8:
                    editor.Renumber();
                    break;
                default:
                    editor.Resize(random.Next(1, 15), random.Next(1, 8));
                    break;
            }

            if (editor.SeatCount > 0)
            {
                Assert.Empty(ServerProblems(editor));
            }
        }
    }
}
