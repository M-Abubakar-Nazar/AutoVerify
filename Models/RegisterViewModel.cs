
using System.ComponentModel.DataAnnotations;

namespace AutoVerifyMVC.Models
{
    public class SellerProfileInputModel
    {
        [Required, StringLength(200)]
        public string FullName { get; set; } = string.Empty;

        [Required, Phone, StringLength(30)]
        public string PhoneNumber { get; set; } = string.Empty;
    }

    public class RegisterViewModel
    {
        [Required, StringLength(200)]
        public string FullName { get; set; } = string.Empty;

        [Required]
        [EmailAddress]
        public string Email { get; set; } = string.Empty;

        [Required]
        [MinLength(12)]
        [DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;

        [Required]
        public string Role { get; set; } = "Buyer";

        [Phone, MaxLength(30)]
        public string? PhoneNumber { get; set; }

        // Honeypot field. Real users never see or fill it.
        public string? Website { get; set; }
    }

    public sealed class EmailInputModel
    {
        [Required, EmailAddress, StringLength(254)]
        public string Email { get; set; } = string.Empty;
    }

    public sealed class ResetPasswordInputModel
    {
        [Required, StringLength(254)]
        public string UserId { get; set; } = string.Empty;
        [Required]
        public string Token { get; set; } = string.Empty;
        [Required, MinLength(12), DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;
        [Required, Compare(nameof(Password)), DataType(DataType.Password)]
        public string ConfirmPassword { get; set; } = string.Empty;
    }

    public sealed class ConfirmEmailInputModel
    {
        [Required, StringLength(450)] public string UserId { get; set; } = string.Empty;
        [Required, StringLength(2048)] public string Token { get; set; } = string.Empty;
    }

    public sealed class RegistrationNoticeViewModel
    {
        public string Email { get; set; } = string.Empty;
        public bool EmailDelivered { get; set; }
    }

    public sealed class EmailRequestNoticeViewModel
    {
        public string Message { get; set; } = string.Empty;
    }

    public sealed class ConfirmationResultViewModel
    {
        public bool Succeeded { get; set; }
        public bool PasswordReset { get; set; }
    }

    public class AuthenticatorInputModel
    {
        [Required, RegularExpression("^[0-9]{6}$")]
        public string Code { get; set; } = string.Empty;
    }

    public sealed class TwoFactorLoginViewModel
    {
        [Required, StringLength(32, MinimumLength = 6), RegularExpression("^[A-Za-z0-9-]{6,32}$")]
        public string Code { get; set; } = string.Empty;
        public bool RememberMe { get; set; }
    }

    public sealed class AuthenticatorSetupViewModel : AuthenticatorInputModel
    {
        public string SharedKey { get; set; } = string.Empty;
        public string AuthenticatorUri { get; set; } = string.Empty;
        public IReadOnlyList<string> RecoveryCodes { get; set; } = [];
    }
}
