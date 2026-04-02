using System.ComponentModel.DataAnnotations;

namespace ProductApi.Models;

public class RegisterRequest
{
    [Required(ErrorMessage = "Sähköposti on pakollinen")]
    [EmailAddress(ErrorMessage = "Virheellinen sähköpostiosoite")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Salasana on pakollinen")]
    [MinLength(8, ErrorMessage = "Salasanan on oltava vähintään 8 merkkiä")]
    public string Password { get; set; } = string.Empty;
}

public class LoginRequest
{
    [Required(ErrorMessage = "Sähköposti on pakollinen")]
    [EmailAddress(ErrorMessage = "Virheellinen sähköpostiosoite")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Salasana on pakollinen")]
    public string Password { get; set; } = string.Empty;
}
