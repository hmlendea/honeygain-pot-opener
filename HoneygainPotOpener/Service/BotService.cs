using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

using NuciLog.Core;

using HoneygainPotOpener.Configuration;
using HoneygainPotOpener.Logging;
using HoneygainPotOpener.Processors;

namespace HoneygainPotOpener.Service
{
    public sealed class BotService(
        IHoneygainProcessor processor,
        IOrchestratorClient orchestratorClient,
        AccountCredentials credentials,
        TimeProvider timeProvider,
        ILogger logger) : IBotService
    {
        public async Task<ExecutionReport> RunAsync()
        {
            List<Operation> failedOperations = [];

            await ExecuteOperationAsync(
                MyOperation.LogIn,
                processor.LogIn,
                false,
                failedOperations).ConfigureAwait(false);

            await ExecuteOperationAsync(
                MyOperation.ClaimReward,
                processor.ClaimReward,
                true,
                failedOperations).ConfigureAwait(false);

            bool potWasOpened = await ExecuteOperationAsync(
                MyOperation.OpenPot,
                processor.OpenPot,
                false,
                failedOperations).ConfigureAwait(false);

            if (potWasOpened)
            {
                await ExecuteOperationCoreAsync(
                    MyOperation.UpdatePotLastOpenedAt,
                    UpdatePotLastOpenedAtAsync,
                    false,
                    failedOperations).ConfigureAwait(false);
            }

            return new ExecutionReport { FailedOperations = failedOperations };
        }

        private Task UpdatePotLastOpenedAtAsync()
            => orchestratorClient.UpdatePotLastOpenedAtAsync(
                credentials.EmailAddress,
                timeProvider.GetUtcNow(),
                CancellationToken.None);

        private Task<bool> ExecuteOperationAsync(
            Operation operation,
            Action action,
            bool isFailureExpected,
            List<Operation> failedOperations)
            => ExecuteOperationCoreAsync(
                operation,
                () => RunSynchronously(action),
                isFailureExpected,
                failedOperations);

        private static Task RunSynchronously(Action action)
        {
            action();

            return Task.CompletedTask;
        }

        private async Task<bool> ExecuteOperationCoreAsync(
            Operation operation,
            Func<Task> action,
            bool isFailureExpected,
            List<Operation> failedOperations)
        {
            IEnumerable<LogInfo> logInfos = CreateLogInfos();

            logger.Info(operation, OperationStatus.Started, logInfos);

            try
            {
                await action().ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                LogFailure(operation, exception, isFailureExpected, logInfos);

                if (!isFailureExpected)
                {
                    failedOperations.Add(operation);
                }

                return false;
            }

            logger.Info(operation, OperationStatus.Success, logInfos);

            return true;
        }

        private void LogFailure(
            Operation operation,
            Exception exception,
            bool isFailureExpected,
            IEnumerable<LogInfo> logInfos)
        {
            if (isFailureExpected)
            {
                logger.Warn(operation, OperationStatus.Failure, exception, logInfos);

                return;
            }

            logger.Error(operation, OperationStatus.Failure, exception, logInfos);
        }

        private LogInfo[] CreateLogInfos()
            => [new(MyLogInfoKey.Username, credentials.EmailAddress)];
    }
}
