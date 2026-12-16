using System.Threading;
using System.Threading.Tasks;

using OpenQA.Selenium;

namespace HoneygainPotOpener
{
    public interface IWebDriverFactory
    {
        Task<IWebDriver> CreateAsync(CancellationToken cancellationToken);
    }
}
