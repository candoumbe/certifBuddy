#:sdk Aspire.AppHost.Sdk@13.6.0
#:property AspireUseCliBundle=true
#:package Aspire.Hosting.JavaScript@13.6.0

var builder = DistributedApplication.CreateBuilder(args);

var api = builder.AddProject("api", "./src/CertifBuddy.Api/CertifBuddy.Api.csproj")
    .WithExternalHttpEndpoints();

foreach (var setting in new[]
{
    (ConfigurationKey: "Clerk:Issuer", EnvironmentKey: "Clerk__Issuer"),
    (ConfigurationKey: "Clerk:PublishableKey", EnvironmentKey: "Clerk__PublishableKey"),
    (ConfigurationKey: "Clerk:Audience", EnvironmentKey: "Clerk__Audience"),
    (ConfigurationKey: "Clerk:JwtTemplate", EnvironmentKey: "Clerk__JwtTemplate"),
    (ConfigurationKey: "Clerk:AuthorizedParties", EnvironmentKey: "Clerk__AuthorizedParties")
})
{
    var value = builder.Configuration[setting.ConfigurationKey];
    if (!string.IsNullOrWhiteSpace(value))
    {
        api.WithEnvironment(setting.EnvironmentKey, value);
    }
}

builder.AddViteApp("portal", "./src/CertifBuddy.Portal")
    .WithEnvironment("API_PROXY_TARGET", api.GetEndpoint("http"))
    .WaitFor(api)
    .WithExternalHttpEndpoints()
    .WithEnvironment("BROWSER", "none");

builder.Build().Run();