using System.Threading.Tasks;

namespace HoneygainPotOpener.Service
{
    public interface IBotService
    {
        public Task<ExecutionReport> RunAsync();
    }
}
