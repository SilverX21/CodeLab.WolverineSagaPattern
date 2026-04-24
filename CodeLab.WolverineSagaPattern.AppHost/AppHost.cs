var builder = DistributedApplication.CreateBuilder(args);

var db = builder.AddPostgres("postgres")
    .WithPgAdmin()
    .WithLifetime(ContainerLifetime.Persistent)
    .WithDataVolume()
    .AddDatabase("user-mgmt");

var rmq = builder.AddRabbitMQ("rmq")
    .WithLifetime(ContainerLifetime.Persistent)
    .WithManagementPlugin();

builder.AddProject<Projects.CodeLab_WolverineSagaPattern_Api>("codelab-wolverinesagapattern-api")
    .WithReference(db)
    .WithReference(rmq)
    .WaitFor(db)
    .WaitFor(rmq);

builder.Build().Run();