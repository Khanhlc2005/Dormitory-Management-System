namespace Dorm.Application.Modules.Housing.Dtos;

public class BedListQuery
{
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
}

/// <summary>IsOccupied: tinh tai hom nay (BR-06). IsAvailable: chi co khi truyen from/to.</summary>
public record BedDto(int Id, int RoomId, string BedCode, string Status, bool IsOccupied, bool? IsAvailable);
public record CreateBedRequest(string BedCode);
public record UpdateBedRequest(string BedCode, string Status);
