namespace HoneygainPotOpener.Configuration
{
    public sealed class DebugSettings
    {
        public static string SectionName => "debugSettings";

        public string CrashScreenshotFileName { get; set; } = string.Empty;

        public string CrashPageFileName { get; set; } = string.Empty;

        public bool IsDebugMode { get; set; }

        public string ChromeBinaryPath { get; set; } = string.Empty;

        public string ChromeDriverPath { get; set; } = string.Empty;

        public string FirefoxBinaryPath { get; set; } = string.Empty;

        public int DriverInitializationTimeoutSeconds { get; set; }

        public bool IsHeadless => !IsDebugMode;

        public bool IsCrashScreenshotEnabled => !string.IsNullOrWhiteSpace(CrashScreenshotFileName);

        public bool IsCrashPageEnabled => !string.IsNullOrWhiteSpace(CrashPageFileName);
    }
}
