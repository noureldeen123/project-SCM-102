using System.Runtime.Serialization;
using CoreWCF;
using ServiceA.Bookings.Protos;

namespace ServiceA.Bookings.Soap;

[ServiceContract(Namespace = "http://scm102.edu/availability/soap")]
public interface IAvailabilitySoapService
{
    [OperationContract]
    Task<SoapAvailabilityResult> GetAvailability(string resourceId);
}

[DataContract(Namespace = "http://scm102.edu/availability/soap")]
public sealed class SoapAvailabilityResult
{
    [DataMember] public string ResourceId { get; set; } = string.Empty;
    [DataMember] public int RemainingCapacity { get; set; }
    [DataMember] public string Status { get; set; } = string.Empty;
}

public sealed class AvailabilitySoapService : IAvailabilitySoapService
{
    private readonly CapacityService.CapacityServiceClient _capacityClient;

    public AvailabilitySoapService(CapacityService.CapacityServiceClient capacityClient)
    {
        _capacityClient = capacityClient;
    }

    public async Task<SoapAvailabilityResult> GetAvailability(string resourceId)
    {
        if (string.IsNullOrWhiteSpace(resourceId))
        {
            throw new FaultException(
                new FaultReason("ResourceId cannot be empty."),
                new FaultCode("Client"),
                "GetAvailability");
        }

        var response = await _capacityClient.GetCapacityAsync(new GetCapacityRequest
        {
            ResourceId = resourceId.Trim()
        });

        if (!response.Found)
        {
            throw new FaultException(
                new FaultReason($"Invalid resource ID '{resourceId.Trim()}': resource not found."),
                new FaultCode("Client"),
                "GetAvailability");
        }

        return new SoapAvailabilityResult
        {
            ResourceId = response.ResourceId,
            RemainingCapacity = response.RemainingCapacity,
            Status = response.RemainingCapacity > 0 ? "Available" : "SoldOut"
        };
    }
}