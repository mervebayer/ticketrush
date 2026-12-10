using System.Buffers.Text;
using System.Globalization;
using System.Text;
using TicketRush.Application.Events;

namespace TicketRush.Api.Contracts.Events;

internal static class SeatCursorEncoder
{
    private const char Separator = ':';

    public static string Encode(SeatCursor cursor)
    {
        string raw = $"{cursor.Row}{Separator}{cursor.SeatNumber.ToString(CultureInfo.InvariantCulture)}";
        byte[] bytes = Encoding.UTF8.GetBytes(raw);
        return Base64Url.EncodeToString(bytes);
    }

    public static bool TryDecode(string value, out SeatCursor? cursor)
    {
        cursor = null;

        byte[] bytes;
        try
        {
            bytes = Base64Url.DecodeFromChars(value);
        }
        catch (FormatException)
        {
            return false;
        }

        string raw = Encoding.UTF8.GetString(bytes);

        int separatorIndex = raw.LastIndexOf(Separator);
        if (separatorIndex <= 0)
            return false;

        string row = raw[..separatorIndex];
        string seatNumberText = raw[(separatorIndex + 1)..];

        if (!int.TryParse(seatNumberText, NumberStyles.None, CultureInfo.InvariantCulture, out int seatNumber))
            return false;

        cursor = new SeatCursor(row, seatNumber);
        return true;
    }
}
