using System;
using System.Text.Json.Serialization;

using NuciAPI.Requests;

namespace HoneygainPotOpener.Service
{
    public sealed class UpdatePotLastOpenedAtRequest : NuciApiRequest
    {
        [JsonPropertyName("potLastOpenedAt")]
        public DateTimeOffset? PotLastOpenedAt { get; set; }
    }
}
