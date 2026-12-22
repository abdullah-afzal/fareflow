using FlightSearch;
using Booking;
var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddFlightSearch();
builder.Services.AddBooking();
var app = builder.Build();

app.UseHttpsRedirection();

app.MapBooking();
app.Run();

