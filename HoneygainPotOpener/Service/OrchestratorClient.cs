using System;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

using NuciAPI.Client;
using NuciAPI.Responses;

using HoneygainPotOpener.Configuration;

namespace HoneygainPotOpener.Service
{
    public sealed class OrchestratorClient(
        OrchestratorSettings settings,
        HttpClient httpClient) : IOrchestratorClient
    {
        private const string ClientIdentifier = "HoneygainPotOpener";

        private static string NextPotEndpoint => "/Accounts/next-pot";

        private static string PotLastOpenedAtEndpoint(string emailAddress)
            => string.Concat(
                "/Accounts/",
                Uri.EscapeDataString(emailAddress),
                "/pot-last-opened-at");

        public async Task<AccountCredentials?> GetNextPotAccountAsync(
            CancellationToken cancellationToken)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(settings.Url);
            ArgumentException.ThrowIfNullOrWhiteSpace(settings.ApiKey);
            ArgumentNullException.ThrowIfNull(httpClient);
            cancellationToken.ThrowIfCancellationRequested();

            INuciApiClient apiClient = new NuciApiClient(settings.Url, httpClient);
            NuciApiResponse? response;

            try
            {
                response = await apiClient
                    .SendRequestAsync<GetNextPotRequest, GetNextPotResponse>(
                        HttpMethod.Get,
                        new GetNextPotRequest(),
                        CreateAuthorisationInfo(),
                        NextPotEndpoint)
                    .ConfigureAwait(false);
            }
            catch (JsonException)
            {
                response = null;
            }

            cancellationToken.ThrowIfCancellationRequested();

            if (response is NuciApiErrorResponse errorResponse
                && string.Equals(
                    errorResponse.Code,
                    NuciApiResponseCodes.ErrorCodes.NotFound,
                    StringComparison.Ordinal))
            {
                return null;
            }

            if (response is not GetNextPotResponse account
                || !account.IsSuccessful)
            {
                throw new InvalidOperationException(
                    "The orchestrator did not return a valid Honeygain account.");
            }

            if (string.IsNullOrWhiteSpace(account.Email)
                || string.IsNullOrWhiteSpace(account.Password))
            {
                throw new InvalidOperationException(
                    "The orchestrator did not return a valid Honeygain account.");
            }

            return new AccountCredentials(account.Email, account.Password);
        }

        public async Task UpdatePotLastOpenedAtAsync(
            string emailAddress,
            DateTimeOffset potLastOpenedAt,
            CancellationToken cancellationToken)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(emailAddress);
            ArgumentException.ThrowIfNullOrWhiteSpace(settings.Url);
            ArgumentException.ThrowIfNullOrWhiteSpace(settings.ApiKey);
            ArgumentNullException.ThrowIfNull(httpClient);
            cancellationToken.ThrowIfCancellationRequested();

            INuciApiClient apiClient = new NuciApiClient(settings.Url, httpClient);
            NuciApiResponse? response;

            try
            {
                response = await apiClient
                    .SendRequestAsync<
                        UpdatePotLastOpenedAtRequest,
                        NuciApiSuccessResponse>(
                        HttpMethod.Put,
                        new UpdatePotLastOpenedAtRequest
                        {
                            PotLastOpenedAt = potLastOpenedAt
                        },
                        CreateAuthorisationInfo(),
                        PotLastOpenedAtEndpoint(emailAddress))
                    .ConfigureAwait(false);
            }
            catch (JsonException)
            {
                response = null;
            }

            cancellationToken.ThrowIfCancellationRequested();

            if (response is NuciApiErrorResponse
                || response is not NuciApiSuccessResponse)
            {
                throw new InvalidOperationException(
                    "The orchestrator did not confirm the pot opening timestamp update.");
            }
        }

        private NuciApiRequestAuthorisationInfo CreateAuthorisationInfo()
            => new()
            {
                BearerToken = settings.ApiKey,
                ClientId = ClientIdentifier
            };
    }
}
