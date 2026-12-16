namespace ServiceA.Bookings.Models;

public sealed class Booking
{
    public string Id { get; set; } = string.Empty;
    public string ResourceId { get; set; } = string.Empty;
    public string CustomerName { get; set; } = string.Empty;
    public int Seats { get; set; }
    public string Status { get; set; } = "Confirmed";
}

public sealed record CreateBookingRequest(string ResourceId, string CustomerName, int Seats);
public sealed record UpdateBookingRequest(int Seats);