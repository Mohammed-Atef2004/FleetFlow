namespace Application.Features.Users.Commands.Profile.ChangePassword
{
    public sealed class ChangePasswordCommandValidator : AbstractValidator<ChangePasswordCommand>
    {
        public ChangePasswordCommandValidator()
        {
            RuleFor(x => x.UserId)
                .NotEmpty().WithMessage("User ID is required.");

            RuleFor(x => x.CurrentPassword)
                .NotEmpty().WithMessage("Current password is required to verify your identity.");

            RuleFor(x => x.NewPassword)
                .NotEmpty().WithMessage("New password is required.")
                .MinimumLength(8).WithMessage("Password must be at least 8 characters long.")
                .NotEqual(x => x.CurrentPassword).WithMessage("New password cannot be the same as the current password.");

            RuleFor(x => x.TwoFactorCode)
                .Matches(@"^\d{6}$").WithMessage("2FA code must be exactly 6 digits.")
                .When(x => !string.IsNullOrEmpty(x.TwoFactorCode));
        }
    }
}
