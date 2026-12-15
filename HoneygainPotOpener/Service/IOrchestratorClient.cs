using System;
using System.Threading;
using System.Threading.Tasks;

using HoneygainPotOpener.Configuration;

namespace HoneygainPotOpener.Service
{
    public interface IOrchestratorClient
    {
        public Task<AccountCredentials?> GetNextPotAccountAsync(
            CancellationToken cancellationToken);

        public Task UpdatePotLastOpenedAtAsync(
            string emailAddress,
            DateTimeOffset potLastOpenedAt,
            CancellationToken cancellationToken);
    }
}
