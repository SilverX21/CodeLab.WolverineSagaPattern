# CodeLab.WolverineSagaPattern

A .NET 10 implementation of the **Saga Pattern** using [Wolverine](https://wolverine.netlify.app/) for message orchestration, RabbitMQ as the message broker, and PostgreSQL for persistence — all wired together with .NET Aspire.

---

## What Is the Saga Pattern?

A Saga is a long-running process that coordinates a sequence of steps across multiple services or handlers. Instead of a single transaction, each step publishes an event when it completes, and the next step reacts to that event.

If a step fails or times out, the saga handles compensation logic (e.g., cleanup, retries, notifications) rather than a hard rollback.

---

## How This Project Works

### Flow

```
POST /users
    └── RegisterUserHandler
            └── publishes UserRegistered
                    └── UserOnboardingSaga.Start()
                            ├── sends SendVerificationEmail  ──► SendVerificationEmailHandler
                            │                                         └── publishes VerificationEmailSent
                            │                                                 └── Saga.Handle(VerificationEmailSent)
                            │
                            └── schedules OnboardingTimedOut (5 min)

POST /users/{id}/verify-email
    └── publishes VerifyUserEmail
            └── Saga.Handle(VerifyUserEmail)
                    └── sends SendWelcomeEmail  ──► SendWelcomeEmailHandler
                                                          └── publishes WelcomeEmailSent
                                                                  └── Saga.Handle(WelcomeEmailSent)
                                                                          └── MarkCompleted()
```

---

## Step-by-Step Breakdown

### 1. `POST /users` — Register a User
- Receives a `RegisterUser` command via the HTTP endpoint.
- `RegisterUserHandler` persists the user to PostgreSQL and publishes `UserRegistered`.
- Returns the new `userId` synchronously (`InvokeAsync<Guid>`).

### 2. `UserOnboardingSaga.Start` — Saga Begins
- Wolverine routes `UserRegistered` to the saga's `Start` method (because it returns a new saga instance).
- The saga persists its state to PostgreSQL via Wolverine's message store.
- It immediately emits two messages:
  - `SendVerificationEmail` — kicks off the email step.
  - `OnboardingTimedOut` — a scheduled timeout message (5 minutes).

### 3. `SendVerificationEmailHandler` — Send the Email
- Handles `SendVerificationEmail` and simulates sending an email.
- Returns `VerificationEmailSent`, which Wolverine routes back to the saga.

### 4. `Saga.Handle(VerificationEmailSent)` — Acknowledge Email Sent
- Updates `IsVerificationEmailSent = true` on the saga state.
- Saga waits for the user to verify.

### 5. `POST /users/{id}/verify-email` — User Verifies Email
- Publishes `VerifyUserEmail` to the message bus.
- The saga handles it, sets `IsEmailVerified = true`, and emits `SendWelcomeEmail`.

### 6. `SendWelcomeEmailHandler` — Send Welcome Email
- Handles `SendWelcomeEmail` and simulates sending a welcome email.
- Returns `WelcomeEmailSent`.

### 7. `Saga.Handle(WelcomeEmailSent)` — Complete
- Sets `IsWelcomeEmailSent = true` and calls `MarkCompleted()`.
- Wolverine deletes the saga state from the store.

### 8. `Saga.Handle(OnboardingTimedOut)` — Timeout Path
- If the timeout fires before `VerifyUserEmail` arrives, the saga completes without the welcome email.
- If the email was already verified, logs a warning and exits gracefully.
- `NotFound` handlers guard against late-arriving messages after the saga is gone.

---

## Infrastructure

| Component   | Role                                               |
|-------------|----------------------------------------------------|
| PostgreSQL  | User data (EF Core) + Wolverine saga/message store |
| RabbitMQ    | Message transport between handlers                 |
| .NET Aspire | Container orchestration & service discovery        |

Wolverine uses **conventional routing** over RabbitMQ — handler names determine the queue/exchange names automatically. `AutoProvision()` creates queues/exchanges on startup.

---

## Common Mistakes

**Using the wrong saga ID.**
The `UserOnboardingSaga.Id` is a new `Guid` created inside `Start()`, not the user's ID. `VerifyUserEmail` and the timeout both reference this saga ID. If you pass the user's ID as the route param, you'll get a `NotFound` hit.

**Forgetting `MarkCompleted()`.**
Without it, the saga record stays in the database forever and keeps receiving messages it shouldn't.

**Publishing instead of returning from a handler.**
`SendVerificationEmailHandler` returns `VerificationEmailSent` directly — Wolverine handles routing it back to the saga. Manually publishing causes duplicate processing.

**Saga state not being saved.**
Wolverine persists saga state at the end of each message handling cycle. Avoid mutating state outside of handler methods, as changes made in background threads won't be captured.

**Not handling `NotFound`.**
Late-arriving messages (e.g., a timeout fires after saga completion) will throw unless you define `static void NotFound(...)` handlers. Always add them for timeout and external event messages.

---

## Best Practices

- **Keep saga state minimal.** Store only what's needed to make routing decisions — avoid duplicating the full entity.
- **Make handlers idempotent.** Messages can be redelivered. Setting `IsVerificationEmailSent = true` twice should be safe.
- **Use timeouts for every saga.** Always schedule a `TimeoutMessage` to prevent sagas from living forever due to a missed event.
- **Separate handler logic from saga logic.** Sagas coordinate; handlers do the work. Don't put business logic inside saga `Handle` methods.
- **Log with structured fields.** Use `{UserID}` and similar named properties in log messages for easy filtering in tools like Seq or Grafana.
- **Test saga transitions independently.** Each `Handle` method can be unit-tested by passing in a message and asserting the returned messages and state changes.

---

## Project Structure

```
Features/
├── Register/
│   ├── RegisterUser.cs              # Command: input from HTTP
│   ├── RegisterUserHandler.cs       # Persists user, publishes UserRegistered
│   └── UserRegistered.cs            # Event: triggers saga start
│
└── Onboarding/
    ├── Messages.cs                  # All onboarding message types
    ├── UserOnboardingSaga.cs        # Saga: orchestrates the onboarding flow
    ├── SendVerificationEmailHandler.cs
    └── SendWelcomeEmailHandler.cs
```