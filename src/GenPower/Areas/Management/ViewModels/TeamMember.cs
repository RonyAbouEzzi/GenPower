namespace GenPower.Admin.ViewModels;

public sealed record TeamMember(string Id, string Name, string Email, string Role, string? ManagerId, string? BusinessName);
