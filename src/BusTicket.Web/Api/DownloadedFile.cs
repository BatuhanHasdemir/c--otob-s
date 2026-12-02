namespace BusTicket.Web.Api;

/// <summary>A file the API sent, held in memory until the browser saves it.</summary>
public sealed record DownloadedFile(string FileName, string ContentType, byte[] Content)
{
    public const string DefaultTicketName = "bilet.pdf";
}
