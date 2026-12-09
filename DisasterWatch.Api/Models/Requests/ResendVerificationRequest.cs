using System.ComponentModel.DataAnnotations;

namespace DisasterWatch.Api.Models.Requests;

public class ResendVerificationRequest
{
    [Required]
    [EmailAddress]
    public string Email { get; set; } = string.Empty;
}