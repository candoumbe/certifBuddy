#:sdk Aspire.AppHost.Sdk@13.6.0
#:property AspireUseCliBundle=true
#:package Aspire.Hosting.JavaScript@13.6.0

var builder = DistributedApplication.CreateBuilder(args);

var api = builder.AddProject("api", "./src/CertifBuddy.Api/CertifBuddy.Api.csproj")
    .WithExternalHttpEndpoints();

foreach (var setting in new[]
{
    (ConfigurationKey: "Entra:TenantId", EnvironmentKey: "Entra__TenantId"),
    (ConfigurationKey: "Entra:ApiClientId", EnvironmentKey: "Entra__ApiClientId"),
    (ConfigurationKey: "Entra:PortalClientId", EnvironmentKey: "Entra__PortalClientId"),
    (ConfigurationKey: "Entra:RequiredScope", EnvironmentKey: "Entra__RequiredScope")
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