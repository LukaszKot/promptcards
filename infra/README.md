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
| `AZURE_RESOURCE_GROUP` | Variable | `apps["promptcards"].resource_group_name` |
| `TFSTATE_CONTAINER` | Variable | `apps["promptcards"].tfstate_container_name` |

The state key is `main.tfstate`, set in the workflow.

## `infra/main` outputs

| Output | What it is |
|---|---|
| `resource_group_location` | The location of `rg-promptcards`. Nothing consumes it. It shows that CI can read the resource group. |

Nothing outside this repo reads `infra/main` outputs yet. Like platform, they're visible in the merge-to-main run's `Terraform apply` step log.
