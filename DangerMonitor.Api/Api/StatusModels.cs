using DangerMonitor.Api.Domain;

namespace DangerMonitor.Api.Api;

public sealed record LocationDto(
    LocationScope LocationScope,
    string? LocationName,
    string? RawLocation);

public sealed record StatusPartDto(
    DangerLevel Level,
    int NumericLevel,
    bool Stale,
    DateTimeOffset? UpdatedAt,
    string Reason,
    LocationDto? Location,
    double Confidence);

public sealed record StatusResponse(
    StatusPartDto Overall,
    StatusPartDto Drone,
    StatusPartDto Missile);
