namespace HoneygainPotOpener.Configuration
{
    public sealed class AccountCredentials(string emailAddress, string password)
    {
        public string EmailAddress { get; } = emailAddress;

        public string Password { get; } = password;
    }
}
