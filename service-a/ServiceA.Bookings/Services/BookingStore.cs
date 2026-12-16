using System.Collections.Concurrent;
using ServiceA.Bookings.Models;

namespace ServiceA.Bookings.Services;

public sealed class BookingStore
{
    private readonly ConcurrentDictionary<string, Booking> _bookings = new(StringComparer.OrdinalIgnoreCase);

    public IEnumerable<Booking> GetAll() => _bookings.Values;

    public bool TryGet(string id, out Booking? booking) => _bookings.TryGetValue(id, out booking);

    public bool TryAdd(Booking booking) => _bookings.TryAdd(booking.Id, booking);

    public bool TryUpdate(string id, Booking updated)
    {
        while (_bookings.TryGetValue(id, out var existing))
        {
            if (_bookings.TryUpdate(id, updated, existing))
                return true;
        }
        return false;
    }

    public bool TryRemove(string id, out Booking? removed) => _bookings.TryRemove(id, out removed);

    public void Reset() => _bookings.Clear();
}