using CodeLab.WolverineSagaPattern.Api.Data;
using CodeLab.WolverineSagaPattern.Api.Entities;
using Wolverine;

namespace CodeLab.WolverineSagaPattern.Api.Features.Register;

public class RegisterUserHandler(ApplicationDbContext dbContext, IMessageBus bus)
{
    // Persists the user to the DB, then publishes UserRegistered to kick off the onboarding saga.
    // Uses bus.PublishAsync (fire-and-forget) so the HTTP response isn't blocked by saga steps.
    public async Task<Guid> Handle(RegisterUser command)
    {
        var user = new User
        {
            Id = Guid.NewGuid(),
            Email = command.Email,
            FirstName = command.FirstName,
            LastName = command.LastName,
            CreatedAt = DateTime.UtcNow
        };
        dbContext.Users.Add(user);
        await dbContext.SaveChangesAsync();

        //return new UserRegistered(user.Id);

        await bus.PublishAsync(new UserRegistered(user.Id, user.Email, user.FirstName, user.LastName));

        return user.Id;
    }
}