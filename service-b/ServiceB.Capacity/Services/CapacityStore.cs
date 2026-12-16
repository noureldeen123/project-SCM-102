using System.Collections.Concurrent;

namespace ServiceB.Capacity.Services;

public sealed class CapacityStore
{
    // السعة الأولية الكلية لكل مورد: 102-R1 = 122, 102-R2 = 127, 102-R3 = 132
    private static readonly Dictionary<string, int> InitialCapacities = new(StringComparer.OrdinalIgnoreCase)
    {
        ["102-R1"] = 122,
        ["102-R2"] = 127,
        ["102-R3"] = 132
    };

    private readonly object _lock = new();
    private Dictionary<string, int> _remaining = new(StringComparer.OrdinalIgnoreCase);
    // لتتبع الحجوزات النشطة ومنع تكرار الإطلاق (duplicate release)
    private readonly Dictionary<string, (string ResourceId, int Seats)> _activeReservations = new(StringComparer.Ordinal);

    public CapacityStore()
    {
        Reset();
    }

    public void Reset()
    {
        lock (_lock)
        {
            _remaining = new Dictionary<string, int>(InitialCapacities, StringComparer.OrdinalIgnoreCase);
            _activeReservations.Clear();
        }
    }

    public (bool Found, int Remaining, string Message) GetCapacity(string resourceId)
    {
        lock (_lock)
        {
            if (!_remaining.TryGetValue(resourceId, out var rem))
                return (false, 0, $"Resource '{resourceId}' not found.");

            return (true, rem, "OK");
        }
    }

    public (bool Success, int Remaining, string Message) Reserve(string bookingId, string resourceId, int seats)
    {
        if (string.IsNullOrWhiteSpace(bookingId) || string.IsNullOrWhiteSpace(resourceId) || seats <= 0 || seats > 3)
            return (false, 0, "Invalid reservation request. Seats must be between 1 and 3.");

        lock (_lock)
        {
            if (_activeReservations.ContainsKey(bookingId))
                return (false, 0, $"Booking '{bookingId}' already has an active reservation.");

            if (!_remaining.TryGetValue(resourceId, out var rem))
                return (false, 0, $"Resource '{resourceId}' not found.");

            if (rem < seats)
                return (false, rem, $"Insufficient capacity for '{resourceId}'. Available: {rem}, requested: {seats}.");

            _remaining[resourceId] = rem - seats;
            _activeReservations[bookingId] = (resourceId, seats);
            return (true, _remaining[resourceId], "Reserved.");
        }
    }

    public (bool Success, int Remaining, string Message) Adjust(string bookingId, string resourceId, int newSeats)
    {
        if (string.IsNullOrWhiteSpace(bookingId) || string.IsNullOrWhiteSpace(resourceId) || newSeats <= 0 || newSeats > 3)
            return (false, 0, "Invalid adjustment request. Seats must be between 1 and 3.");

        lock (_lock)
        {
            if (!_activeReservations.TryGetValue(bookingId, out var current))
                return (false, 0, $"Active reservation '{bookingId}' not found.");

            if (!string.Equals(current.ResourceId, resourceId, StringComparison.OrdinalIgnoreCase))
                return (false, 0, $"Booking '{bookingId}' does not belong to resource '{resourceId}'.");

            if (!_remaining.TryGetValue(resourceId, out var rem))
                return (false, 0, $"Resource '{resourceId}' not found.");

            int delta = newSeats - current.Seats; // موجب = محتاج مقاعد إضافية، سالب = هيرجع مقاعد
            if (delta > 0 && rem < delta)
                return (false, rem, $"Insufficient capacity to increase reservation. Available: {rem}, extra needed: {delta}.");

            _remaining[resourceId] = rem - delta;
            _activeReservations[bookingId] = (resourceId, newSeats);
            return (true, _remaining[resourceId], "Adjusted.");
        }
    }

    public (bool Success, int Remaining, string Message) Release(string bookingId, string resourceId)
    {
        if (string.IsNullOrWhiteSpace(bookingId) || string.IsNullOrWhiteSpace(resourceId))
            return (false, 0, "Invalid release request.");

        lock (_lock)
        {
            if (!_activeReservations.TryGetValue(bookingId, out var current))
                return (false, 0, $"Reservation '{bookingId}' not found or already released.");

            if (!string.Equals(current.ResourceId, resourceId, StringComparison.OrdinalIgnoreCase))
                return (false, 0, $"Booking '{bookingId}' does not belong to resource '{resourceId}'.");

            if (!_remaining.TryGetValue(resourceId, out var rem))
                return (false, 0, $"Resource '{resourceId}' not found.");

            _remaining[resourceId] = rem + current.Seats;
            _activeReservations.Remove(bookingId);
            return (true, _remaining[resourceId], "Released.");
        }
    }
}