namespace WW.VV.Common.Configuration
{
    public class PerforceCredentials
    {
        public bool Defined { get; init; } = false;

        public string ServerUrl { get; init; } = string.Empty;
        public string User { get; init; } = string.Empty;
        public string? TicketPath { get; init; } = string.Empty;

        public PerforceCredentials()
        {
        }
        public PerforceCredentials(string serverUrl, string user, string? ticketPath)
        {
            Defined = true;

            ServerUrl = serverUrl;
            User = user;
            TicketPath = ticketPath;
        }
    }

}
