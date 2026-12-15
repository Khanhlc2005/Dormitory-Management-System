namespace Dorm.Application.Modules.Housing.Dtos;

/// <summary>D-100: mot dong = mot loai noi that cua phong o mot trang thai. Status: Available | Broken.</summary>
public record FurnitureDto(int Id, int RoomId, string Name, int Quantity, string Status);

/// <summary>Status bo trong thi la Available. Cung ten (khong phan biet hoa thuong) va trang thai thi cong don.</summary>
public record AddFurnitureRequest(string Name, int Quantity, string? Status);

/// <summary>Chuyen <c>Quantity</c> mon sang <c>Status</c>: tu tach hoac gop dong (D-100).</summary>
public record ChangeFurnitureStatusRequest(string Status, int Quantity);
