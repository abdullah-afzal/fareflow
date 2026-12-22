using FlightSearch.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Booking;

public static class BookingModule
{
    public static IServiceCollection AddBooking(this IServiceCollection services) =>
        services.AddScoped<BookingService>();

    public static void MapBooking(this IEndpointRouteBuilder app) =>
        app.MapPost("/bookings/{offerId:guid}",
            async (Guid offerId, BookingService bookings) =>
                await bookings.Start(offerId) is { } offer
                    ? Results.Ok(offer)
                    : Results.NotFound("Offer expired or unknown"));
}

internal class BookingService(IFlightSearch search)
{
    public async Task<FlightOffer?> Start(Guid offerId)
    {
        var offer = await search.GetOffer(offerId);
        return offer is null || offer.ExpiresAt <= DateTimeOffset.UtcNow ? null : offer;
    }
}