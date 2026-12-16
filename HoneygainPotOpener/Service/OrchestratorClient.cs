using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

using NuciAPI.Client;
using NuciAPI.Requests;
using NuciAPI.Responses;

using NuciLog.Core;

using HoneygainPotOpener.Configuration;
using HoneygainPotOpener.Logging;

namespace HoneygainPotOpener.Service
{
    public sealed class OrchestratorClient(
        OrchestratorSettings settings,
        HttpClient httpClient,
        ILogger logger) : IOrchestratorClient
    {
        private const string ClientIdentifier = "HoneygainPotOpener";

        private const string InvalidAccountMessage =
            "The orchestrator did not return a valid Honeygain account.";

        private const string MissingUpdateConfirmationMessage =
            "The orchestrator did not confirm the pot opening timestamp update.";

        private static string NextPotEndpoint => "/Accounts/next-pot";

        private static string PotLastOpenedAtEndpointOf(string emailAddress)
            => string.Concat(
                "/Accounts/",
                Uri.EscapeDataString(emailAddress),
                "/pot-last-opened-at");

        public async Task<AccountCredentials?> GetNextPotAccountAsync(
            CancellationToken cancellationToken)
        {
            ValidateCommonDependencies(cancellationToken);

            logger.Info(MyOperation.RetrieveCredentials, OperationStatus.Started);

            // The API client must not be disposed: its disposal frees the injected HttpClient.
            NuciApiClient apiClient = new(settings.Url, httpClient);
            NuciApiResponse? response = await SendRequestAsync<GetNextPotRequest, GetNextPotResponse>(
                apiClient,
                HttpMethod.Get,
                new GetNextPotRequest(),
                NextPotEndpoint).ConfigureAwait(false);

            cancellationToken.ThrowIfCancellationRequested();

            if (IsNotFoundResponse(response))
            {
                logger.Info(
                    MyOperation.RetrieveCredentials,
                    OperationStatus.Success,
                    "No account available");

                return null;
            }

            GetNextPotResponse account = GetValidAccount(response);
            IEnumerable<LogInfo> logInfos = [new(MyLogInfoKey.Username, account.Email)];

            logger.Info(
                MyOperation.RetrieveCredentials,
                OperationStatus.Success,
                logInfos);

            return new AccountCredentials(account.Email, account.Password);
        }

        public async Task UpdatePotLastOpenedAtAsync(
            string emailAddress,
            DateTimeOffset potLastOpenedAt,
            CancellationToken cancellationToken)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(emailAddress);
            ValidateCommonDependencies(cancellationToken);

            // The API client must not be disposed: its disposal frees the injected HttpClient.
            NuciApiClient apiClient = new(settings.Url, httpClient);
            NuciApiResponse? response = await SendRequestAsync<
                UpdatePotLastOpenedAtRequest,
                NuciApiSuccessResponse>(
                    apiClient,
                    HttpMethod.Put,
                    new UpdatePotLastOpenedAtRequest
                    {
                        PotLastOpenedAt = potLastOpenedAt
                    },
                    PotLastOpenedAtEndpointOf(emailAddress)).ConfigureAwait(false);

            cancellationToken.ThrowIfCancellationRequested();

            if (response is not NuciApiSuccessResponse)
            {
                throw new InvalidOperationException(MissingUpdateConfirmationMessage);
            }
        }

        private static bool IsNotFoundResponse(NuciApiResponse? response)
            => response is NuciApiErrorResponse errorResponse &&
                string.Equals(
                    errorResponse.Code,
                    NuciApiResponseCodes.ErrorCodes.NotFound,
                    StringComparison.Ordinal);

        private GetNextPotResponse GetValidAccount(NuciApiResponse? response)
        {
            GetNextPotResponse? account = response as GetNextPotResponse;

            if (account is null || !account.IsSuccessful)
            {
                throw LogAndCreateInvalidAccountException();
            }

            if (string.IsNullOrWhiteSpace(account.Email))
            {
                throw LogAndCreateInvalidAccountException();
            }

            if (string.IsNullOrWhiteSpace(account.Password))
            {
                throw LogAndCreateInvalidAccountException();
            }

            return account;
        }

        private InvalidOperationException LogAndCreateInvalidAccountException()
        {
            InvalidOperationException exception = new(InvalidAccountMessage);

            logger.Error(
                MyOperation.RetrieveCredentials,
                OperationStatus.Failure,
                exception);

            return exception;
        }

        private async Task<NuciApiResponse?> SendRequestAsync<TRequest, TResponse>(
            INuciApiClient apiClient,
            HttpMethod method,
            TRequest request,
            string endpoint)
            where TRequest : NuciApiRequest
            where TResponse : NuciApiResponse
        {
            try
            {
                return await apiClient
                    .SendRequestAsync<TRequest, TResponse>(
                        method,
                        request,
                        CreateAuthorisationInfo(),
                        endpoint)
                    .ConfigureAwait(false);
            }
            catch (JsonException exception)
            {
                logger.Error(
                    MyOperation.RetrieveCredentials,
                    OperationStatus.Failure,
                    exception);

                return null;
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.Error(
                    MyOperation.RetrieveCredentials,
                    OperationStatus.Failure,
                    exception);

                throw;
            }
        }

        private void ValidateCommonDependencies(CancellationToken cancellationToken)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(settings.Url);
            ArgumentException.ThrowIfNullOrWhiteSpace(settings.ApiKey);
            ArgumentNullException.ThrowIfNull(httpClient);
            cancellationToken.ThrowIfCancellationRequested();
        }

        private NuciApiRequestAuthorisationInfo CreateAuthorisationInfo()
            => new()
            {
                BearerToken = settings.ApiKey,
                ClientId = ClientIdentifier
            };
    }
}
