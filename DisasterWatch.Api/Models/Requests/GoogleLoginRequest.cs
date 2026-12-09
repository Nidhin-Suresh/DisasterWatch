using System.ComponentModel.DataAnnotations;

namespace DisasterWatch.Api.Models.Requests;

public class GoogleLoginRequest
{
    [Required]
    [StringLength(16384)]
    public string Credential { get; set; } = string.Empty;
}