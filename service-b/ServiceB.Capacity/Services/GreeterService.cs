using Grpc.Core;
using ServiceB.Capacity.Protos;

namespace ServiceB.Capacity.Services;

public sealed class CapacityGrpcService : CapacityService.CapacityServiceBase
{
    private readonly CapacityStore _store;

    public CapacityGrpcService(CapacityStore store)
    {
        _store = store;
    }

    public override Task<CapacityResponse> GetCapacity(GetCapacityRequest request, ServerCallContext context)
    {
        var (found, rem, msg) = _store.GetCapacity(request.ResourceId);
        return Task.FromResult(new CapacityResponse
        {
            Found = found,
            ResourceId = request.ResourceId,
            RemainingCapacity = rem,
            Message = msg
        });
    }

    public override Task<CapacityOperationResponse> ReserveCapacity(CapacityChangeRequest request, ServerCallContext context)
    {
        var (ok, rem, msg) = _store.Reserve(request.BookingId, request.ResourceId, request.Seats);
        return Task.FromResult(new CapacityOperationResponse
        {
            Success = ok,
            ResourceId = request.ResourceId,
            RemainingCapacity = rem,
            Message = msg
        });
    }

    public override Task<CapacityOperationResponse> AdjustCapacity(AdjustCapacityRequest request, ServerCallContext context)
    {
        var (ok, rem, msg) = _store.Adjust(request.BookingId, request.ResourceId, request.NewSeats);
        return Task.FromResult(new CapacityOperationResponse
        {
            Success = ok,
            ResourceId = request.ResourceId,
            RemainingCapacity = rem,
            Message = msg
        });
    }

    public override Task<CapacityOperationResponse> ReleaseCapacity(ReleaseCapacityRequest request, ServerCallContext context)
    {
        var (ok, rem, msg) = _store.Release(request.BookingId, request.ResourceId);
        return Task.FromResult(new CapacityOperationResponse
        {
            Success = ok,
            ResourceId = request.ResourceId,
            RemainingCapacity = rem,
            Message = msg
        });
    }

    public override Task<ResetCapacityResponse> ResetCapacity(ResetCapacityRequest request, ServerCallContext context)
    {
        _store.Reset();
        return Task.FromResult(new ResetCapacityResponse
        {
            Success = true,
            Message = "Capacity reset to initial values (122, 127, 132)."
        });
    }
}