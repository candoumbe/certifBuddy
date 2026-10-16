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
Clerk authentication is implemented in the API and portal. Clerk is the
user-facing identity provider; Entra remains only for GitHub-to-Azure OIDC and
the Azure SQL administrator. The API initializes its local SQLite
account/profile/deck database only in Development; production does not initialize
a SQLite file in the deployed package. **Do not deploy this intermediate P0
step for real users:** the Azure SQL application integration, schema
provisioning and data governance are still pending.

## Deployment inputs

`main.bicep` intentionally requires deployment inputs rather than selecting
paid SKUs or a region on the project's behalf. Set the following variables in
the GitHub `production` environment before merging a deployment change:

| Variable | Purpose |
| --- | --- |
| `AZURE_CLIENT_ID` | Entra application/client ID configured for GitHub OIDC |
| `AZURE_TENANT_ID` | Entra tenant ID |
| `CLERK_ISSUER` | Issuer URL of the Clerk instance used for user sign-in |
| `CLERK_PUBLISHABLE_KEY` | Public Clerk publishable key (`pk_live_...` for production) |
| `CLERK_AUTHORIZED_PARTIES` | Comma-separated exact portal origins permitted in JWT `azp` |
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

Bicep sets `Clerk__Issuer`, `Clerk__PublishableKey`, `Clerk__Audience`,
`Clerk__JwtTemplate` and `Clerk__AuthorizedParties` on App Service. It does not
create or configure a Clerk instance. Configure **Invite-only** access in the
Clerk Dashboard, create the `certif-buddy-api` JWT template with
`aud=certif-buddy-api`, and use the exact HTTPS portal origin for
`CLERK_AUTHORIZED_PARTIES`. The API retrieves signing keys from Clerk's public
JWKS endpoint and validates issuer, audience, lifetime, algorithm and `azp`.
No Clerk secret key is needed in the portal, API or deployment configuration.
If a future maintenance operation needs a role, configure the `roles` claim
from administrator-managed Clerk public metadata; it never grants private-data
access.

The production API refuses to start with missing or invalid Clerk settings. The
deployment workflow validates the Clerk variables before signing in to Azure.
Local signed-JWT tests prove application checks, not the configuration of a
real Clerk instance: complete an invited-user sign-in test after setup. No
Azure deployment or real provider login has been performed by this change.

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
