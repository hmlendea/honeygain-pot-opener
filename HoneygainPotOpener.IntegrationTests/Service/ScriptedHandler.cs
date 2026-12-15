using System;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace HoneygainPotOpener.IntegrationTests.Service
{
    internal sealed class ScriptedHandler : HttpMessageHandler
    {
        internal string Body { get; set; } = string.Empty;

        internal HttpStatusCode StatusCode { get; set; } = HttpStatusCode.OK;

        internal Exception? Exception { get; set; }

        internal int RequestCount { get; private set; }

        internal HttpRequestMessage? Request { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Request = request;
            RequestCount++;

            if (Exception is not null)
            {
                return Task.FromException<HttpResponseMessage>(Exception);
            }

            return Task.FromResult(new HttpResponseMessage(StatusCode)
            {
                Content = new StringContent(Body)
            });
        }
    }
}
