using NuciLog.Core;

namespace HoneygainPotOpener.Logging
{
    public sealed class MyOperation : Operation
    {
        MyOperation(string name) : base(name) { }

        public static Operation LogIn => new MyOperation(nameof(LogIn));
        public static Operation ClaimReward => new MyOperation(nameof(ClaimReward));
        public static Operation OpenPot => new MyOperation(nameof(OpenPot));
        public static Operation UpdatePotLastOpenedAt => new MyOperation(nameof(UpdatePotLastOpenedAt));
        public static Operation RetrieveCredentials => new MyOperation(nameof(RetrieveCredentials));
    }
}
