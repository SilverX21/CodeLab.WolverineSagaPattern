using JasperFx.Core;
using Wolverine;

namespace CodeLab.WolverineSagaPattern.Api.Features.Onboarding;

// Commands — tell a handler to do something
public record SendVerificationEmail(Guid UserId, string Email);
public record SendWelcomeEmail(Guid UserId, string Email, string FirstName);

// Events — signal that something happened (routed back to the saga)
public record VerificationEmailSent(Guid Id);
public record WelcomeEmailSent(Guid Id);

// External trigger — arrives from the HTTP endpoint when the user clicks the link
public record VerifyUserEmail(Guid Id);

// Timeout — Wolverine auto-schedules this when the saga starts; fires after 5 minutes
public record OnboardingTimedOut(Guid Id) : TimeoutMessage(5.Minutes());