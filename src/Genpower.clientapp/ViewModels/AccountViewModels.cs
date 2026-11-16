using System.ComponentModel.DataAnnotations;
namespace GenPower.Client.ViewModels;

public sealed class LoginViewModel
{
    [Required, EmailAddress] public string Email { get; set; } = "";
    [Required, DataType(DataType.Password)] public string Password { get; set; } = "";
    public bool RememberMe
    {
        get; set;
    }
    public string? ReturnUrl
    {
        get; set;
    }
}
public sealed class RegisterViewModel
{
    [Required, Range(-90d, 90d)]
    public double? Latitude
    {
        get; set;
    }
    [Required, Range(-180d, 180d)]
    public double? Longitude
    {
        get; set;
    }

    [Required, StringLength(120)] public string FullName { get; set; } = "";
    [Required, EmailAddress, StringLength(256)] public string Email { get; set; } = "";
    [Required, StringLength(30), Phone] public string Phone { get; set; } = "";
    [Required, StringLength(400)] public string Address { get; set; } = "";
    [Required, StringLength(100, MinimumLength = 10), DataType(DataType.Password)] public string Password { get; set; } = "";
    [Compare(nameof(Password)), DataType(DataType.Password)] public string ConfirmPassword { get; set; } = "";
}
