#:sdk Aspire.AppHost.Sdk@13.6.0
#:property AspireUseCliBundle=true
#:package Aspire.Hosting.JavaScript@13.6.0

var builder = DistributedApplication.CreateBuilder(args);

var api = builder.AddProject("api", "./src/CertifBuddy.Api/CertifBuddy.Api.csproj")
    .WithExternalHttpEndpoints();

builder.AddViteApp("portal", "./src/CertifBuddy.Portal")
    .WithEnvironment("API_PROXY_TARGET", api.GetEndpoint("http"))
    .WaitFor(api)
    .WithExternalHttpEndpoints()
    .WithEnvironment("BROWSER", "none");

builder.Build().Run();