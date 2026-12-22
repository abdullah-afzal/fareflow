using Microsoft.Extensions.DependencyInjection;
using FlightSearch.Contracts;

namespace FlightSearch;

public static class FlightSearchModule
{
    public static IServiceCollection AddFlightSearch(this IServiceCollection services) =>
        services.AddSingleton<IFlightSearch, FakeFlightSearch>();
}

internal class FakeFlightSearch : IFlightSearch
{
    public Task<FlightOffer?> GetOffer(Guid offerId) =>
        Task.FromResult<FlightOffer?>(new FlightOffer(offerId, "FF101", 108m, "USD",
            DateTimeOffset.UtcNow.AddMinutes(15)));
}