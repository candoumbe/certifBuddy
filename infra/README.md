# Azure infrastructure

This is the first Azure foundation for the architecture in
`specifications/04-architecture-donnees-api-azure.md`:

- Linux App Service for the ASP.NET API and the built Vite portal.
- Azure SQL Database with Microsoft Entra-only server authentication.
- A StorageV2 account with private `sources`, `exports`, and `temporary` Blob
  containers.
- A system-assigned App Service identity with Blob Data Contributor access.
- SQL and Storage public endpoints restricted to the App Service outbound IPs;
  Blob anonymous access and Storage shared-key authentication are disabled.

The catalog still uses an in-memory repository. SQL and Blob are infrastructure
foundations and are not yet consumed by application code. The AI model is not
provisioned: its service, region, deployment, quota, and budget remain open in
the specification and must be selected before adding it.
Entra authentication is implemented in the API and portal. The API initializes
its local SQLite account/profile/deck database only in Development; production
does not initialize a SQLite file in the deployed package. **Do not deploy this
intermediate P0 step for real users:** the Azure SQL application integration,
schema provisioning and data governance are still pending.

## Deployment inputs

`main.bicep` intentionally requires deployment inputs rather than selecting
paid SKUs or a region on the project's behalf. Set the following variables in
the GitHub `production` environment before merging a deployment change:

| Variable | Purpose |
| --- | --- |
| `AZURE_CLIENT_ID` | Entra application/client ID configured for GitHub OIDC |
| `AZURE_TENANT_ID` | Entra tenant ID |
| `ENTRA_TENANT_ID` | Tenant admitted by the application (not inferred from deployment credentials) |
| `ENTRA_API_CLIENT_ID` | Dedicated single-tenant API app registration client ID |
| `ENTRA_PORTAL_CLIENT_ID` | Distinct single-tenant SPA app registration client ID |
| `AZURE_SUBSCRIPTION_ID` | Azure subscription ID |
| `AZURE_RESOURCE_GROUP` | Existing resource group used for this deployment |
| `AZURE_LOCATION` | Region for the deployment |
| `APP_SERVICE_PLAN_SKU_NAME` | App Service plan SKU name |
| `APP_SERVICE_PLAN_SKU_TIER` | App Service plan SKU tier |
| `STORAGE_SKU_NAME` | Storage account redundancy/performance SKU |
| `SQL_SKU_NAME` | Azure SQL Database SKU name |
| `SQL_SKU_TIER` | Azure SQL Database SKU tier |
| `SQL_CAPACITY` | Azure SQL Database vCore capacity |
| `SQL_ADMIN_LOGIN` | Microsoft Entra SQL administrator login |
| `SQL_ADMIN_OBJECT_ID` | Object ID of the Microsoft Entra SQL administrator |
| `RESOURCE_OWNER` | Owner value applied to resource tags |

These identifiers are not credentials. GitHub OIDC is used instead of a
long-lived Azure client secret. Configure a federated credential for this
repository's `production` environment. The GitHub identity needs Contributor
and role-assignment permissions scoped to the target resource group. Create
that resource group separately; the workflow does not grant itself
subscription-wide access.

Review SKU pricing and select a monthly budget before populating the SKU
variables. The SQL firewall and Storage IP rules use the App Service outbound
IP list returned at deployment time; re-run the infrastructure deployment
after changing the App Service plan or region. This is IP allowlisting, not a
private endpoint or a private-network guarantee. When the API begins using
SQL, add its managed identity as a contained database user and grant only the
permissions required by the application; no SQL credential is configured on
the App Service.

## Application identity

Bicep passes the three `ENTRA_*` identifiers to App Service as `Entra__TenantId`,
`Entra__ApiClientId` and `Entra__PortalClientId`. It does not create the Entra
app registrations or grant consent. Follow the [application setup](../README.md#connexion-entra-id--première-sous-tâche-p0):
API v2 access tokens, delegated `access_as_user` scope, mandatory optional
`acct` access-token claim, and exact SPA redirect origins. No client secret is
needed in the portal or API. Configure the optional `Maintenance` user app role
only for the future maintenance operations; it never grants private-data access.

The production API refuses to start with missing or invalid identity settings.
The deployment workflow validates all three environment variables before
signing in to Azure. Local signed-JWT tests prove application checks, not the
correct setup of an actual tenant: complete a real member/guest sign-in test
after configuration. No Azure deployment or real tenant validation has been
performed by this change.

## Pipelines

`.github/workflows/ci-cd.yml`:

- Runs .NET tests (including JWT and ownership HTTP tests), portal client tests,
  lint/build, and Bicep compilation on pull requests
  and pushes to `main`.
- After a successful push to `main`, previews the Bicep changes with
  `what-if`, applies the infrastructure, builds one deployable package
  containing the API and portal, and deploys it to App Service.
- Does not run a cloud deployment for pull requests.

The workflow is defined but has not been run against Azure. A merge to `main`
will deploy automatically once the GitHub environment variables, federated
credential, resource group, and Azure role assignments are configured.
