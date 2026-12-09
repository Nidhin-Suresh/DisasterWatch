using System.ComponentModel.DataAnnotations;

namespace DisasterWatch.Api.Models.Requests;

public class VerifyEmailRequest
{
    [Required]
    public string UserId { get; set; } = string.Empty;

    [Required]
    public string Token { get; set; } = string.Empty;
}