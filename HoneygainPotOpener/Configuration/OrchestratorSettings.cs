namespace HoneygainPotOpener.Configuration
{
    public sealed class OrchestratorSettings
    {
        public string Url { get; set; } = string.Empty;

        public string ApiKey { get; set; } = string.Empty;

        public bool HasValidConfiguration
            => !string.IsNullOrWhiteSpace(Url) && !string.IsNullOrWhiteSpace(ApiKey);
    }
}
