using System.ComponentModel.DataAnnotations;

namespace DisasterWatch.Api.Models.Requests;

public class ForgotPasswordRequest
{
    [Required]
    [EmailAddress]
    [StringLength(256)]
    public string Email { get; set; } = string.Empty;
}