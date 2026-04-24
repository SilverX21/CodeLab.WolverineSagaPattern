using CodeLab.WolverineSagaPattern.Api.Features.Register;
using Wolverine;

namespace CodeLab.WolverineSagaPattern.Api.Features.Onboarding;

// Orchestrates the user onboarding flow: verification email → user verifies → welcome email.
// Wolverine persists saga state to PostgreSQL between steps.
// NOTE: saga.Id is NOT the user's ID — it's a separate Guid created in Start().
public class UserOnboardingSaga : Saga
{
    public Guid Id { get; set; }
    public string Email { get; set; }
    public string FirstName { get; set; }
    public string LastName { get; set; }
    public bool IsVerificationEmailSent { get; set; }
    public bool IsEmailVerified { get; set; }
    public bool IsWelcomeEmailSent { get; set; }
    public DateTime StartedAt { get; set; }

    // Triggered by UserRegistered. Returns the new saga + initial outgoing messages.
    // Tuple return tells Wolverine: persist this saga, then dispatch these messages.
    public static (UserOnboardingSaga, SendVerificationEmail, OnboardingTimedOut) Start(UserRegistered @event, ILogger<UserOnboardingSaga> logger)
    {
        logger.LogInformation("Starting onboarding saga for user {UserID}", @event.Id);

        var saga = new UserOnboardingSaga
        {
            Id = Guid.NewGuid(),
            Email = @event.Email,
            FirstName = @event.FirstName,
            LastName = @event.LastName,
        };

        return (saga,
            new SendVerificationEmail(saga.Id, saga.Email),
            new OnboardingTimedOut(saga.Id)); // auto-cancelled if saga completes first
    }

    // Confirmation that the verification email was dispatched by the handler.
    public void Handle(VerificationEmailSent @event, ILogger<UserOnboardingSaga> logger)
    {
        logger.LogInformation("Verification email sent for user {UserID}", Id);
        IsVerificationEmailSent = true;
    }

    // User clicked the verification link. Kick off the welcome email step.
    public SendWelcomeEmail Handle(VerifyUserEmail command, ILogger<UserOnboardingSaga> logger)
    {
        logger.LogInformation("Email verified for user {UserID}", Id);
        IsEmailVerified = true;
        return new SendWelcomeEmail(Id, Email, FirstName);
    }

    // Welcome email confirmed — onboarding done. MarkCompleted() removes saga from the store.
    public void Handle(WelcomeEmailSent @event, ILogger<UserOnboardingSaga> logger)
    {
        logger.LogInformation("Onboarding complete for user {UserID}", Id);

        IsWelcomeEmailSent = true;

        MarkCompleted();
    }

    // User never verified within 5 minutes. Close the saga gracefully.
    // Extend this to send a reminder email or flag the account for follow-up.
    public void Handle(OnboardingTimedOut timeout, ILogger<UserOnboardingSaga> logger)
    {
        if (IsEmailVerified)
        {
            logger.LogWarning("Timeout ignored - email already verified for user {UserID}", Id);
        }

        logger.LogInformation("Onboarding timed out for user {UserID} - email not verified", Id);
        MarkCompleted();
    }

    // Guards against late-arriving messages after the saga has already completed.
    public static void NotFound(VerifyUserEmail command, ILogger<UserOnboardingSaga> logger)
    {
        logger.LogWarning("Verify email received but onboarding saga {UserID} no longer exists", command.Id);
    }

    public static void NotFound(OnboardingTimedOut timeout, ILogger<UserOnboardingSaga> logger)
    {
        logger.LogWarning("Timeout received for already-completed saga {UserID}", timeout.Id);
    }
}