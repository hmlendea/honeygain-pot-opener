namespace HoneygainPotOpener.Configuration
{
    public sealed class OrchestratorSettings
    {
        public static string SectionName => "orchestratorSettings";

        public string Url { get; set; } = string.Empty;

        public string ApiKey { get; set; } = string.Empty;

        public bool HasValidConfiguration
            => !string.IsNullOrWhiteSpace(Url) && !string.IsNullOrWhiteSpace(ApiKey);
    }
}
