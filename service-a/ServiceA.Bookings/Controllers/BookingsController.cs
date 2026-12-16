using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ServiceA.Bookings.Models;
using ServiceA.Bookings.Protos;
using ServiceA.Bookings.Services;
using ServiceA.Bookings.WebSockets;

namespace ServiceA.Bookings.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public sealed class BookingsController : ControllerBase
{
    private const int MaxSeatsPerBooking = 3;
    private readonly BookingStore _store;
    private readonly CapacityService.CapacityServiceClient _capacityClient;
    private readonly BookingWebSocketManager _wsManager;

    public BookingsController(
        BookingStore store,
        CapacityService.CapacityServiceClient capacityClient,
        BookingWebSocketManager wsManager)
    {
        _store = store;
        _capacityClient = capacityClient;
        _wsManager = wsManager;
    }

    [HttpGet]
    public ActionResult<IEnumerable<Booking>> GetAll() => Ok(_store.GetAll());

    [HttpGet("{id}")]
    public ActionResult<Booking> GetById(string id)
    {
        if (!_store.TryGet(id, out var booking) || booking is null)
            return NotFound(new { message = $"Booking '{id}' not found." });

        return Ok(booking);
    }

    [HttpPost]
    public async Task<ActionResult<Booking>> Create([FromBody] CreateBookingRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.ResourceId) || string.IsNullOrWhiteSpace(request.CustomerName))
            return BadRequest(new { message = "ResourceId and CustomerName are required." });

        if (request.Seats < 1 || request.Seats > MaxSeatsPerBooking)
            return BadRequest(new { message = $"Business rule violation: Seats must be between 1 and {MaxSeatsPerBooking}." });

        var bookingId = $"BKG-{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}";

        try
        {
            var reserveRes = await _capacityClient.ReserveCapacityAsync(new CapacityChangeRequest
            {
                BookingId = bookingId,
                ResourceId = request.ResourceId.Trim(),
                Seats = request.Seats
            }, cancellationToken: ct);

            if (!reserveRes.Success)
                return Conflict(new { message = reserveRes.Message, remainingCapacity = reserveRes.RemainingCapacity });

            var booking = new Booking
            {
                Id = bookingId,
                ResourceId = request.ResourceId.Trim(),
                CustomerName = request.CustomerName.Trim(),
                Seats = request.Seats,
                Status = "Confirmed"
            };

            _store.TryAdd(booking);

            await _wsManager.BroadcastEventAsync(
                booking.Id,
                booking.ResourceId,
                "Created",
                reserveRes.RemainingCapacity,
                ct);

            return CreatedAtAction(nameof(GetById), new { id = booking.Id }, new
            {
                booking,
                remainingCapacity = reserveRes.RemainingCapacity
            });
        }
        catch (Exception ex)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new { message = "Capacity service unavailable via gRPC. Booking was not created.", detail = ex.Message });
        }
    }

    [HttpPut("{id}")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult> Update(string id, [FromBody] UpdateBookingRequest request, CancellationToken ct)
    {
        if (request.Seats < 1 || request.Seats > MaxSeatsPerBooking)
            return BadRequest(new { message = $"Business rule violation: Seats must be between 1 and {MaxSeatsPerBooking}." });

        if (!_store.TryGet(id, out var existing) || existing is null)
            return NotFound(new { message = $"Booking '{id}' not found." });

        try
        {
            var adjustRes = await _capacityClient.AdjustCapacityAsync(new AdjustCapacityRequest
            {
                BookingId = existing.Id,
                ResourceId = existing.ResourceId,
                NewSeats = request.Seats
            }, cancellationToken: ct);

            if (!adjustRes.Success)
                return Conflict(new { message = adjustRes.Message, remainingCapacity = adjustRes.RemainingCapacity });

            var updated = new Booking
            {
                Id = existing.Id,
                ResourceId = existing.ResourceId,
                CustomerName = existing.CustomerName,
                Seats = request.Seats,
                Status = existing.Status
            };

            _store.TryUpdate(id, updated);

            await _wsManager.BroadcastEventAsync(
                updated.Id,
                updated.ResourceId,
                "Updated",
                adjustRes.RemainingCapacity,
                ct);

            return Ok(new { booking = updated, remainingCapacity = adjustRes.RemainingCapacity });
        }
        catch (Exception ex)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new { message = "Capacity service unavailable via gRPC. Booking was not updated.", detail = ex.Message });
        }
    }

    [HttpDelete("{id}")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult> Delete(string id, CancellationToken ct)
    {
        if (!_store.TryGet(id, out var existing) || existing is null)
            return NotFound(new { message = $"Booking '{id}' not found." });

        try
        {
            var releaseRes = await _capacityClient.ReleaseCapacityAsync(new ReleaseCapacityRequest
            {
                BookingId = existing.Id,
                ResourceId = existing.ResourceId
            }, cancellationToken: ct);

            if (!releaseRes.Success)
                return Conflict(new { message = releaseRes.Message, remainingCapacity = releaseRes.RemainingCapacity });

            _store.TryRemove(id, out _);

            await _wsManager.BroadcastEventAsync(
                existing.Id,
                existing.ResourceId,
                "Cancelled",
                releaseRes.RemainingCapacity,
                ct);

            return Ok(new { message = "Booking cancelled and capacity released.", remainingCapacity = releaseRes.RemainingCapacity });
        }
        catch (Exception ex)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new { message = "Capacity service unavailable via gRPC. Booking was not deleted.", detail = ex.Message });
        }
    }

    [HttpPost("reset")]
    public async Task<ActionResult> ResetAll(CancellationToken ct)
    {
        try
        {
            var res = await _capacityClient.ResetCapacityAsync(new ResetCapacityRequest(), cancellationToken: ct);
            _store.Reset();
            return Ok(new { message = res.Message });
        }
        catch (Exception ex)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                new { message = "Failed to reset capacity service.", detail = ex.Message });
        }
    }
}