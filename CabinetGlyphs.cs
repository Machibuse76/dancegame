namespace PacDancegameDemo;

// Original 5-by-7 cabinet alphabet. Each byte is one row, left-to-right.
internal static class CabinetGlyphs
{
    public const int Columns = 5, Rows = 7, Advance = 6;
    private static readonly string[] Digits =
    [
        "0E11131317110E", "040C040404040E", "0E11010204081F", "1F02040201110E", "02060A121F0202",
        "1F101E0101110E", "0608101E11110E", "1F010204080808", "0E11110E11110E", "0E11110F01020C"
    ];
    private static readonly string[] Letters =
    [
        "0E11111F111111", "1E11111E11111E", "0F10101010100F", "1E11111111111E",
        "1F10101E10101F", "1F10101E101010", "0F10101711110F", "1111111F111111",
        "1F04040404041F", "0702020212120C", "11121418141211", "1010101010101F",
        "111B1515111111", "11191915131311", "0E11111111110E", "1E11111E101010",
        "0E11111115120D", "1E11111E141211", "0F10100E01011E", "1F040404040404",
        "1111111111110E", "11111111110A04", "11111115151B11", "11110A040A1111",
        "11110A04040404", "1F01020408101F"
    ];

    public static string RowsFor(char symbol) => char.ToUpperInvariant(symbol) switch
    {
        >= '0' and <= '9' => Digits[symbol - '0'],
        >= 'A' and <= 'Z' => Letters[char.ToUpperInvariant(symbol) - 'A'],
        '!' => "04040404040004", '/' => "01010204081010",
        '-' or '−' => "0000001F000000", '+' => "0004041F040400",
        '.' => "00000000000C0C", ':' => "000C0C000C0C00",
        ' ' => "00000000000000", _ => "0E110204040004"
    };

    public static int Width(string text) => text.Length == 0 ? 0 : text.Length * Advance - 1;
}
