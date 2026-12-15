using System;
using System.Text.Json.Serialization;

using NuciAPI.Responses;

namespace HoneygainPotOpener.Service
{
    public sealed class GetNextPotResponse : NuciApiSuccessResponse
    {
        [JsonPropertyName("accountId")]
        public Guid AccountId { get; set; }

        [JsonPropertyName("email")]
        public string Email { get; set; } = string.Empty;

        [JsonPropertyName("password")]
        public string Password { get; set; } = string.Empty;

        [JsonPropertyName("potLastOpenedAt")]
        public DateTimeOffset? PotLastOpenedAt { get; set; }
    }
}
