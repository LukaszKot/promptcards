# Infrastructure

One Terraform config, `main/`. It runs only in GitHub Actions (`.github/workflows/terraform.yml`): `fmt -check`, `validate` and `plan` on pull requests that touch `infra/main/**`, and `apply` on push to `main`. It's never initialised, planned or applied locally against real infrastructure.

There's no bootstrap in this repo. The resource group `rg-promptcards`, the `promptcards` state container and the GitHub Actions OIDC identity are created by `platform`'s bootstrap (platform ADR-0007, PA-262). The identity has Contributor and User Access Administrator on `rg-promptcards`, and Storage Blob Data Contributor on its own state container only.

CI signs in with OIDC and has no client secret. The azurerm provider and the azurerm backend request their own federated token (`ARM_USE_OIDC`), so the workflow has no `azure/login` step.

## GitHub Actions settings

This repo is public, and so are its Actions logs. Identifiers are therefore **Secrets**, which GitHub masks in logs. Only plain names that are already in the spec are **Variables**. Masking a common word like `promptcards` would hide it everywhere in the logs. No values are committed here.

Copy them from `platform/infra/bootstrap`'s outputs (`terraform output -json apps` for the per-app values) into **Settings → Secrets and variables → Actions**:

| Name | Kind | Platform bootstrap output |
|---|---|---|
| `AZURE_CLIENT_ID` | Secret | `apps["promptcards"].github_actions_client_id` |
| `AZURE_TENANT_ID` | Secret | `azure_tenant_id` |
| `AZURE_SUBSCRIPTION_ID` | Secret | `azure_subscription_id` |
| `TFSTATE_RESOURCE_GROUP` | Secret | `tfstate_resource_group_name` |
| `TFSTATE_STORAGE_ACCOUNT` | Secret | `tfstate_storage_account_name` |
| `CONTAINER_APPS_ENVIRONMENT_ID` | Secret | `container_apps_environment_id` (platform `infra/main`, not bootstrap) |
| `LOG_ANALYTICS_WORKSPACE_ID` | Secret | `log_analytics_workspace_id` (platform `infra/main`) |
| `SQL_SERVER_FQDN` | Secret | `sql_server_fqdn` (platform `infra/main`) |
| `SQL_DATABASE_NAME` | Variable | `promptcards_database_name` (platform `infra/main`), `sqldb-promptcards` |
| `EXTERNAL_ID_TENANT_ID` | Secret | `external_id_tenant_id` (platform `infra/main`) |
| `EXTERNAL_ID_AUTHORITY` | Secret | `external_id_authority` (platform `infra/main`) |
| `EXTERNAL_ID_CI_CLIENT_ID` | Secret | `apps["promptcards"].external_id_ci_client_id` |
| `EXTERNAL_ID_APPLE_PROVIDER_ID` | Secret | None: the tenant's Apple identity provider ID (PA-175) |
| `WEB_CLIENT_ID` | Secret | None: `web_client_id` from this repo's `infra/main` |
| `API_SCOPE` | Secret | None: `api_scope` from this repo's `infra/main` |
| `AZURE_RESOURCE_GROUP` | Variable | `apps["promptcards"].resource_group_name` |
| `TFSTATE_CONTAINER` | Variable | `apps["promptcards"].tfstate_container_name` |

Terraform shortens long resource IDs in its `Still modifying...` lines and keeps only the first 23 characters of the subscription ID, which no longer match the Secret. The workflow therefore masks that prefix too. When you upgrade Terraform, check that it still cuts IDs at the same place.

Don't use the `azurerm_client_config` data source. Terraform logs its ID, which is the client, object, subscription and tenant IDs in base64, and masking doesn't recognise encoded values. Pass the ID you need from a Secret instead, as `azure_tenant_id` does.

The state key is `main.tfstate`, set in the workflow.

## `infra/main` outputs

| Output | What it is |
|---|---|
| `resource_group_location` | The location of `rg-promptcards`. Nothing consumes it. It shows that CI can read the resource group. |
| `api_fqdn` | The API's public hostname. |
| `api_identity_client_id`, `jobs_identity_client_id` | Client IDs of the API and Jobs managed identities. Sensitive. `platform` creates database users from them (PA-259). |
| `api_identity_principal_id`, `jobs_identity_principal_id` | Principal IDs of the same identities, for role assignments. Sensitive. |
| `web_default_hostname` | The web app's default hostname on Static Web Apps. |
| `service_bus_namespace` | Name of the Service Bus namespace, `sb-promptcards-<suffix>`. |
| `service_bus_queue_name` | The integration events queue, `integration-events`. |
| `web_client_id`, `ios_client_id` | Client IDs of `promptcards-web` and `promptcards-ios`, for PA-226 and PA-227. Sensitive. |
| `api_scope` | The scope the clients request, `api://<api client ID>/access_as_user`. Sensitive. |
| `key_vault_name`, `key_vault_uri` | The Key Vault's name and URI. |
| `storage_account_name` | The storage account for media and the Data Protection key ring. |
| `application_insights_name` | The Application Insights resource, `appi-promptcards`, for PA-348. |

Non-sensitive outputs are visible in the merge-to-main run's `Terraform apply` step log. Sensitive ones aren't, because the logs are public. To read an identity's client ID, use the portal or:

```sh
az identity show -g rg-promptcards -n id-promptcards-api --query clientId -o tsv
az identity show -g rg-promptcards -n id-promptcards-jobs --query clientId -o tsv
```

## Container apps

`container_apps.tf` puts the API container app (`ca-promptcards-api`, scales to zero) and two Container Apps Jobs into platform's shared environment, in West Europe:

- `caj-promptcards-nightly` runs on a schedule (02:00 UTC) with the argument `nightly`;
- `caj-promptcards-migrate` is triggered manually, with the argument `migrate`.

Both jobs run the Jobs image under the `id-promptcards-jobs` identity. The API runs under `id-promptcards-api`.

The API gets `ServiceBus__FullyQualifiedNamespace` and `ServiceBus__QueueName` from `service_bus.tf`, and `ServiceBus__ClientId`, the client ID of `id-promptcards-api`. It also gets `Authentication__Authority` and `Authentication__Audience` (`promptcards-api`'s client ID), so it accepts only tokens issued for it, and the CORS origins: the Static Web App's and `http://localhost:5173`. `DataProtection__BlobUri`, `DataProtection__KeyIdentifier` and `DataProtection__ClientId` tell it where to keep its Data Protection key ring, which key wraps it, and which identity to use. Without `DataProtection__BlobUri`, as in local runs and tests, the keys aren't persisted there. `Media__ContainerUri` and `Media__ClientId` tell it where media is stored and which identity to use. The nightly job gets the same two, with its own identity.

It has two scale rules (ADR-0007):

- `http`: 10 concurrent requests. Container Apps drops its default HTTP rule once an app has any rule, so this one is explicit;
- `integration-events`: KEDA `azure-servicebus` on the queue, authenticated as `id-promptcards-api`.

Terraform sets only the first image (`:latest`) and then ignores it. On every merge to `main`, the `deploy` job in `.github/workflows/ci.yml` rolls out the new `sha-<short>` images in this order:

1. It points `caj-promptcards-migrate` at the new Jobs image, starts it and waits for the execution to finish. If the execution fails, or doesn't finish in 32 minutes, the step fails, and the API keeps its old revision.
2. It points `ca-promptcards-api` at the new API image.
3. It points `caj-promptcards-nightly` at the new Jobs image.

Images are public GHCR packages, so no registry credentials are needed.

## Static Web App

`static_web_app.tf` creates `stapp-promptcards`, the React SPA's host, on the Free plan (ADR-0001). It's in West Europe because Static Web Apps isn't offered in Poland Central. Terraform only creates it. `.github/workflows/web.yml` builds `web/` and deploys it:

- **Production** on merge to `main`, and a **preview environment** for each same-repo PR. Closing the PR removes its preview. Free allows 3 previews at a time. Dependabot and fork PRs only build and test, because they get no secrets.
- **Token.** CI signs in with OIDC, reads the deployment token with `az staticwebapp secrets list` and masks it. The token isn't stored in GitHub.
- **Settings.** The build gets the API's URL from `ca-promptcards-api`'s ingress, and the sign-in settings from the secrets above.
- **Previews show only the sign-in page.** Their hostnames aren't registered redirect URIs, and the API's CORS doesn't allow them.
- **Routing and caching** are set in `web/public/staticwebapp.config.json`. After each deploy, CI checks both on the deployed site.
- **Order.** The web app and the API deploy in separate workflows, so a merge that changes both can put the web app live first.

A deploy records the repository and branch on the app, so Terraform ignores `repository_branch` and `repository_url`.

The provider stores the site's deployment token (`api_key`) in Terraform state. This is an accepted exception to "no secrets in state" (spec §9.4). Never output the token.

## External ID tenant

`identity.tf` registers PromptCards in platform's shared External ID tenant (ADR-0009):

- `promptcards-api`, which exposes the scope `access_as_user`;
- `promptcards-web`, the SPA, with redirect URIs for the Static Web App and `http://localhost:5173/`;
- `promptcards-ios`, a public client with `msauth.com.lukaszkot.promptcards://auth`;
- the user flow `promptcards`: email with password plus Apple, with sign-up off.

Other apps have their own registrations and flows in this tenant. Never change them from here. The Apple provider is configured by hand for the whole tenant (PA-175).

### CI identity

The `azuread` and `msgraph` providers sign in to this tenant as `promptcards-github-actions-identity`, not as the identity that manages Azure. Platform's bootstrap creates it, with its federated credentials and Graph permissions (platform ADR-0008, PA-547). It has no client secret.

### Letting someone in

Each person uses either Apple or email, not both. Adding an Apple identity to an email account breaks its email sign-in (PA-175).

- **Email.** Create the user in the portal (**Users → New user → Create new external user**) and send them the password to change.
- **Apple.** The account can't be created up front, because Apple's user ID is only known after the first sign-in:
  1. Sign in with `az login --tenant <tenant id> --allow-no-subscriptions`, find the `promptcards` flow's ID, and turn sign-up on:
     ```sh
     az rest --method PATCH --url "https://graph.microsoft.com/beta/identity/authenticationEventsFlows/<flow id>" \
       --body '{"@odata.type":"#microsoft.graph.externalUsersSelfServiceSignUpEventsFlow","onInteractiveAuthFlowStart":{"@odata.type":"#microsoft.graph.onInteractiveAuthFlowStartExternalUsersSelfServiceSignUp","isSignUpAllowed":true}}'
     ```
  2. The person signs in to PromptCards with Apple once.
  3. Run the same call with `"isSignUpAllowed":false`.

## Service Bus

`service_bus.tf` creates the namespace `sb-promptcards-<random suffix>` on the Basic tier and one queue, `integration-events`, for module integration events (ADR-0007). The API sends to the queue and reads from it (ADR-0008).

- **Access.** SAS is off (`local_auth_enabled = false`), so no key or connection string works. The provider still stores the namespace's generated keys in Terraform state, an accepted exception (spec §9.4). Never output them. `id-promptcards-api` has three roles on the queue:
  - Azure Service Bus Data Sender, to publish;
  - Azure Service Bus Data Receiver, to consume;
  - Azure Service Bus Data Owner, because the KEDA scale rule reads the queue's message count, and that needs Manage rights.
- **Public logs.** The API identity's client and principal IDs are wrapped in `sensitive()`, so the plan doesn't print them.
- **Resource provider.** The subscription must have `Microsoft.ServiceBus` registered. CI's identity is scoped to `rg-promptcards` and can't register it. Check with `az provider show -n Microsoft.ServiceBus --query registrationState`.
- **Messages keep the API running.** A message in the queue wakes the API within about 30 seconds and keeps a replica running until the message is completed or dead-lettered. Remove a stuck message in the portal: open the namespace, then **Service Bus Explorer**, then **Receive** in receive-and-delete mode. That needs a data role on the queue for your own account.
- **Cost.** Basic has no base fee and costs $0.05 per million operations. PromptCards' traffic is well under that.

## Key Vault

`key_vault.tf` creates `kv-promptcards-<suffix>`, with the same random suffix as the Service Bus namespace.

- **RBAC only.** `id-promptcards-api` and `id-promptcards-jobs` have Key Vault Secrets User on the vault, so they can read secrets but not change them. The vault has no secrets yet. Set secret values outside Terraform, so they never reach its state.
- **The key `data-protection`** wraps the Data Protection key ring. Only `id-promptcards-api` can use it: Key Vault Crypto Service Encryption User on this key allows read, wrap and unwrap. Jobs doesn't use Data Protection, so it has no access.
- **The key is an `azapi_resource`**, because that creates it through Azure Resource Manager, where CI's Contributor role is enough. `azurerm_key_vault_key` would need a data-plane role on the vault. Azure Resource Manager can only create a key, not change or rotate it.
- **Purge protection is on** and can't be turned off. Without the key, the key ring can't be read.

## Storage account

`storage.tf` creates `stpromptcards<suffix>` with two private containers: `media` (PA-231), and `data-protection`, which holds the key ring in `keys.xml`.

- **No account keys.** Shared key authorization is off, so the only SAS links that work are user-delegation ones. For that, `id-promptcards-api` has Storage Blob Delegator on the account, and Storage Blob Data Contributor on each container. The provider still stores the account keys in Terraform state, an accepted exception (spec §9.4). Never output them.
- **Jobs** has Storage Blob Data Contributor on `media` only, because the nightly job deletes unused media (ADR-0013).
- **CORS** allows `GET` from any origin. After the API's redirect to a signed URL, browsers send `Origin: null`, so a list of sites can't work. Every read still needs a signature.
- **Provider settings.** `storage_use_azuread = true` and `data_plane_available = false`, because the provider's default storage calls use an account key.
- **Soft delete** keeps deleted blobs and containers for 7 days.

## Application Insights

`monitoring.tf` creates `appi-promptcards` on platform's shared Log Analytics workspace, where the 30-day retention is set. The API doesn't send telemetry to it yet (PA-348).

- **Entra only.** Ingestion with the instrumentation key is off. PA-348 has to give the API's identity Monitoring Metrics Publisher. The provider still stores the instrumentation key and connection string in Terraform state, an accepted exception (spec §9.4).
- **Azure adds its own alert rule**, `Failure Anomalies - appi-promptcards`, outside Terraform. Don't turn it off with the provider setting `disable_generated_rule`: it made Stashflow's apply hang and fail (PA-413).

## Database

PromptCards' database is `sqldb-promptcards` on platform's shared SQL server (platform ADR-0005). Platform creates the database and its users (PA-259). This repo owns everything inside it.

- **Connection.** The API and both jobs get `ConnectionStrings__PromptCards` from Terraform. It uses `Authentication=Active Directory Managed Identity`, with `User Id` set to the app's identity client ID, so there's no password. `Connect Timeout=60` covers a paused database resuming. EF Core also retries transient errors.
- **Roles.**
  - `id-promptcards-jobs` is `db_owner`, granted by platform's users script (PA-266), because the migrate job runs as it. The nightly job runs as the same identity.
  - `id-promptcards-api` gets `db_datareader` and `db_datawriter` from Learning's first migration. It can't change the schema.
  - Local and test databases have no `id-promptcards-api` user, so the migration skips the grant there.
- **Migrations.** `PromptCards.Jobs migrate` applies every module's migrations. Each module has its own schema and history table (`learning.__EFMigrationsHistory`). The API never migrates.
- **Backward compatibility.** The old API revision runs against the new schema until the rollout ends, and for good if the rollout fails. Add first and remove in a later release.
- **Infra changes.** Terraform and CI both start on a merge to `main`. If a deploy needs something Terraform adds in the same merge, such as a new environment variable, it can run first and fail. Re-run the `deploy` job once the Terraform apply has finished.
