namespace HoneygainPotOpener.Configuration
{
    public sealed class DebugSettings
    {
        public bool IsDebugMode { get; set; }

        public string ChromeBinaryPath { get; set; } = string.Empty;

        public string ChromeDriverPath { get; set; } = string.Empty;

        public string FirefoxBinaryPath { get; set; } = string.Empty;

        public int DriverInitializationTimeoutSeconds { get; set; }

        public bool IsHeadless => !IsDebugMode;
    }
}
