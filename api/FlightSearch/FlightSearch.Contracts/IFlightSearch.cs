namespace FlightSearch.Contracts;

public record FlightOffer(Guid OfferId, string FlightNumber, decimal Total,
    string Currency, DateTimeOffset ExpiresAt);

public interface IFlightSearch
{
    Task<FlightOffer?> GetOffer(Guid offerId);
}