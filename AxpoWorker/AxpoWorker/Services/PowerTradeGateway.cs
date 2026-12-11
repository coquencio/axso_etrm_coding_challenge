using Axpo;

namespace AxpoWorker.Services
{

    // I substracted this into an interface for UT purposes

    public interface IPowerTradeGateway
    {
        Task<IEnumerable<PowerTrade>> GetTradesAsync(DateTime date, CancellationToken cancellationToken = default);
    }

    public sealed class PowerServiceGateway : IPowerTradeGateway
    {
        private readonly PowerService _powerService = new();

        public Task<IEnumerable<PowerTrade>> GetTradesAsync(
            DateTime date,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return _powerService.GetTradesAsync(date).WaitAsync(cancellationToken);
        }
    }
}
