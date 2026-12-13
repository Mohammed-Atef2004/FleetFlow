namespace Application.Features.Users
{
    public static class AuditActions
    {
        public const string UserRegistered = "User.Registered";
        public const string UserLogin = "User.Login";
        public const string UserLoginFailed = "User.LoginFailed";
        public const string UserLogout = "User.Logout";
        public const string UserRevokeAllSessions = "User.RevokeAllSessions";
        public const string UserRefreshToken = "User.RefreshToken";
        public const string UserConfirmEmail = "User.ConfirmEmail";
        public const string UserForgotPassword = "User.ForgotPassword";
        public const string UserResetPassword = "User.ResetPassword";
        public const string UserChangePassword = "User.ChangePassword";
        public const string UserChangeEmail = "User.ChangeEmail";
        public const string UserEmailChangeFailed = "User.EmailChangeFailed";
        public const string UserChangeName = "User.ChangeName";
        public const string UserSetPhoneNumber = "User.SetPhoneNumber";
        public const string UserRemovePhoneNumber = "User.RemovePhoneNumber";
        public const string UserChangeRole = "User.ChangeRole";
        public const string UserDeactivated = "User.Deactivated";
        public const string UserReactivated = "User.Reactivated";
        public const string UserDeleted = "User.Deleted";
        public const string UserUnlocked = "User.Unlocked";
        public const string User2FAEnabled = "User.2FAEnabled";
        public const string User2FADisabled = "User.2FADisabled";
        public const string ClaimSubmitted = "Claim.Submitted";
        public const string ClaimReviewStarted = "Claim.ReviewStarted";
        public const string ClaimApproved = "Claim.Approved";
        public const string ClaimRejected = "Claim.Rejected";
        public const string ClaimPaymentProcessed = "Claim.PaymentProcessed";
        public const string InvoiceCreated = "Invoice.Created";
        public const string InvoiceItemAdded = "Invoice.ItemAdded";
        public const string InvoiceIssued = "Invoice.Issued";
        public const string InvoicePaid = "Invoice.Paid";
        public const string InvoiceCancelled = "Invoice.Cancelled";
        public const string PaymentProcessed = "Payment.Processed";
        public const string PaymentRefunded = "Payment.Refunded";
    }
}
