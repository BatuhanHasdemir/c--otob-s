using BusTicket.Contracts.Fleet;

namespace BusTicket.Web.Management;

public enum SeatLayoutPreset
{
    /// <summary>Single seat in column 1, aisle in column 2, a pair in columns 3–4.</summary>
    TwoPlusOne,

    /// <summary>A pair in columns 1–2, aisle in column 3, a pair in columns 4–5.</summary>
    TwoPlusTwo,
}

/// <summary>A seat in the editor. <c>Adjacent</c> is the seat number of its neighbour, if it has one.</summary>
public sealed record EditorSeat(int Number, int Row, int Column, int? Adjacent);

/// <summary>
/// The bus type seat editor's state (no UI): a grid of rows and columns, seen from above with the front at the
/// top. A cell holds a seat or is empty; an empty column is the aisle. Neighbours (the adjacent-seat rule) sit in
/// the same row in neighbouring columns, and every seat has at most one. The server validates the result again
/// (PLAN.md §4); the limits here only keep the editor from building something it would refuse.
/// </summary>
public sealed class SeatLayoutEditor
{
    public const int MaxRows = 30;
    public const int MaxColumns = 9;
    public const int MaxSeats = 80;
    public const int MaxSeatNumber = 99;

    private readonly Dictionary<(int Row, int Column), EditorSeat> _seats = [];

    private SeatLayoutEditor(int rows, int columns)
    {
        Rows = Math.Clamp(rows, 1, MaxRows);
        Columns = Math.Clamp(columns, 1, MaxColumns);
    }

    public int Rows { get; private set; }

    public int Columns { get; private set; }

    /// <summary>In pair mode, the seat clicked first, waiting for its neighbour.</summary>
    public int? PendingSeat { get; private set; }

    public IReadOnlyList<EditorSeat> Seats => _seats.Values.OrderBy(s => s.Number).ToList();

    public int SeatCount => _seats.Count;

    public static SeatLayoutEditor Empty(int rows = 10, int columns = 5) => new(rows, columns);

    /// <summary>A ready layout, numbered row by row from the front, neighbours paired.</summary>
    public static SeatLayoutEditor FromPreset(SeatLayoutPreset preset, int rows)
    {
        int[] seatColumns = preset == SeatLayoutPreset.TwoPlusOne ? [1, 3, 4] : [1, 2, 4, 5];
        var editor = new SeatLayoutEditor(Math.Min(rows, MaxSeats / seatColumns.Length), seatColumns.Max());
        var number = 1;
        for (var row = 1; row <= editor.Rows; row++)
        {
            foreach (var column in seatColumns)
            {
                editor._seats[(row, column)] = new EditorSeat(number++, row, column, null);
            }
        }

        editor.PairNeighbours();
        return editor;
    }

    /// <summary>An existing bus type's layout; the grid is as large as its furthest seat.</summary>
    public static SeatLayoutEditor FromSeats(IReadOnlyCollection<SeatDto> seats)
    {
        var editor = new SeatLayoutEditor(
            seats.Count == 0 ? 10 : seats.Max(s => s.Row),
            seats.Count == 0 ? 5 : seats.Max(s => s.Column));
        foreach (var seat in seats)
        {
            editor._seats[(seat.Row, seat.Column)] = new EditorSeat(seat.SeatNumber, seat.Row, seat.Column, seat.AdjacentSeatNumber);
        }

        return editor;
    }

    public EditorSeat? At(int row, int column) => _seats.GetValueOrDefault((row, column));

    /// <summary>Changes the grid size; seats outside it are removed (and their neighbours unpaired).</summary>
    public void Resize(int rows, int columns)
    {
        Rows = Math.Clamp(rows, 1, MaxRows);
        Columns = Math.Clamp(columns, 1, MaxColumns);
        foreach (var seat in _seats.Values.Where(s => s.Row > Rows || s.Column > Columns).ToList())
        {
            Remove(seat);
        }

        PendingSeat = null;
    }

    /// <summary>Adds a seat to an empty cell (with the lowest free number) or removes the seat there.</summary>
    /// <returns>Why nothing changed, or null.</returns>
    public string? ToggleSeat(int row, int column)
    {
        PendingSeat = null;
        if (At(row, column) is { } existing)
        {
            Remove(existing);
            return null;
        }

        if (row < 1 || row > Rows || column < 1 || column > Columns)
        {
            return null;
        }

        if (_seats.Count >= MaxSeats)
        {
            return $"Bir otobüs tipinde en fazla {MaxSeats} koltuk olabilir.";
        }

        var used = _seats.Values.Select(s => s.Number).ToHashSet();
        var number = Enumerable.Range(1, MaxSeatNumber).First(n => !used.Contains(n));
        _seats[(row, column)] = new EditorSeat(number, row, column, null);
        return null;
    }

    /// <summary>
    /// Pair mode: the first click picks a seat, a click on a seat next to it (same row, neighbouring column) pairs
    /// the two. Clicking a paired seat first unpairs it; clicking the picked seat again cancels the pick.
    /// </summary>
    /// <returns>Why nothing changed, or null.</returns>
    public string? ClickInPairMode(int row, int column)
    {
        if (At(row, column) is not { } seat)
        {
            return null;
        }

        if (PendingSeat is not { } pendingNumber)
        {
            if (seat.Adjacent is not null)
            {
                Unpair(seat);
            }
            else
            {
                PendingSeat = seat.Number;
            }

            return null;
        }

        var pending = _seats.Values.Single(s => s.Number == pendingNumber);
        if (pending.Number == seat.Number)
        {
            PendingSeat = null;
            return null;
        }

        if (pending.Row != seat.Row || Math.Abs(pending.Column - seat.Column) != 1)
        {
            return "Yan yana koltuklar aynı sırada ve bitişik sütunlarda olmalı.";
        }

        Unpair(seat);
        Set(pending with { Adjacent = seat.Number });
        Set(seat with { Adjacent = pending.Number });
        PendingSeat = null;
        return null;
    }

    public void CancelPending() => PendingSeat = null;

    /// <summary>
    /// Pairs seats automatically: in each row, every run of seats without a gap is paired from the left (1–2, 3–4);
    /// a seat left over (the single seat of a 2+1 row) has no neighbour.
    /// </summary>
    public void PairNeighbours()
    {
        PendingSeat = null;
        foreach (var seat in _seats.Values.ToList())
        {
            Set(seat with { Adjacent = null });
        }

        for (var row = 1; row <= Rows; row++)
        {
            EditorSeat? waiting = null;
            for (var column = 1; column <= Columns + 1; column++)
            {
                var seat = At(row, column);
                if (seat is null)
                {
                    waiting = null;
                }
                else if (waiting is null)
                {
                    waiting = seat;
                }
                else
                {
                    Set(waiting with { Adjacent = seat.Number });
                    Set(seat with { Adjacent = waiting.Number });
                    waiting = null;
                }
            }
        }
    }

    /// <summary>Numbers the seats 1, 2, 3… row by row from the front, left to right; pairs stay paired.</summary>
    public void Renumber()
    {
        PendingSeat = null;
        var ordered = _seats.Values.OrderBy(s => s.Row).ThenBy(s => s.Column).ToList();
        var newNumbers = ordered.Select((seat, index) => (seat.Number, New: index + 1)).ToDictionary(p => p.Number, p => p.New);
        foreach (var seat in ordered)
        {
            Set(seat with
            {
                Number = newNumbers[seat.Number],
                Adjacent = seat.Adjacent is { } adjacent ? newNumbers[adjacent] : null,
            });
        }
    }

    /// <summary>What the server would refuse for sure (it checks everything again).</summary>
    public IReadOnlyList<string> Problems()
    {
        var problems = new List<string>();
        if (_seats.Count == 0)
        {
            problems.Add("En az bir koltuk ekleyin.");
        }

        if (_seats.Count > MaxSeats)
        {
            problems.Add($"Bir otobüs tipinde en fazla {MaxSeats} koltuk olabilir.");
        }

        return problems;
    }

    public List<SeatDto> ToRequestSeats() =>
        Seats.Select(s => new SeatDto(s.Number, s.Row, s.Column, s.Adjacent)).ToList();

    private void Remove(EditorSeat seat)
    {
        Unpair(seat);
        _seats.Remove((seat.Row, seat.Column));
        if (PendingSeat == seat.Number)
        {
            PendingSeat = null;
        }
    }

    private void Unpair(EditorSeat seat)
    {
        if (seat.Adjacent is { } adjacent && _seats.Values.SingleOrDefault(s => s.Number == adjacent) is { } partner)
        {
            Set(partner with { Adjacent = null });
        }

        if (At(seat.Row, seat.Column) is { } current)
        {
            Set(current with { Adjacent = null });
        }
    }

    private void Set(EditorSeat seat) => _seats[(seat.Row, seat.Column)] = seat;
}
