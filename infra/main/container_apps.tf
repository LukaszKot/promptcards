# The API container app and the two Jobs, in platform's shared Container Apps
# environment (ADR-0001, platform ADR-0004). Images come from public GHCR
# packages, so there's no registry block.
#
# Terraform only sets the first image. CI rolls out each new sha- tag
# (.github/workflows/ci.yml, deploy job), so the image is ignored here.

locals {
  # Apps and jobs must be in the environment's region (West Europe).
  container_apps_location = "westeurope"

  sql_connection_string = "Server=tcp:${var.sql_server_fqdn},1433;Database=${var.sql_database_name};Authentication=Active Directory Managed Identity;Encrypt=True;Connect Timeout=60"

  media_container_uri = "${azurerm_storage_account.app.primary_blob_endpoint}${azurerm_storage_container.media.name}"
}

resource "azurerm_user_assigned_identity" "api" {
  name                = "id-promptcards-api"
  resource_group_name = data.azurerm_resource_group.app.name
  location            = data.azurerm_resource_group.app.location
}

# Shared by the nightly and migration jobs.
resource "azurerm_user_assigned_identity" "jobs" {
  name                = "id-promptcards-jobs"
  resource_group_name = data.azurerm_resource_group.app.name
  location            = data.azurerm_resource_group.app.location
}

resource "azurerm_container_app" "api" {
  name                         = "ca-promptcards-api"
  resource_group_name          = data.azurerm_resource_group.app.name
  container_app_environment_id = var.container_apps_environment_id
  revision_mode                = "Single"
  workload_profile_name        = "Consumption"

  identity {
    type         = "UserAssigned"
    identity_ids = [azurerm_user_assigned_identity.api.id]
  }

  # Container Apps ingress only serves TLS 1.2 and 1.3; there's no setting
  # for it on the app.
  ingress {
    external_enabled           = true
    target_port                = 8080
    allow_insecure_connections = false

    traffic_weight {
      latest_revision = true
      percentage      = 100
    }
  }

  template {
    min_replicas = 0
    max_replicas = 1

    container {
      name   = "api"
      image  = "ghcr.io/lukaszkot/promptcards-api:latest"
      cpu    = 0.25
      memory = "0.5Gi"

      env {
        name  = "ConnectionStrings__PromptCards"
        value = "${local.sql_connection_string};User Id=${azurerm_user_assigned_identity.api.client_id}"
      }

      env {
        name  = "ServiceBus__FullyQualifiedNamespace"
        value = "${azurerm_servicebus_namespace.promptcards.name}.servicebus.windows.net"
      }

      env {
        name  = "ServiceBus__QueueName"
        value = azurerm_servicebus_queue.integration_events.name
      }

      env {
        name  = "ServiceBus__ClientId"
        value = sensitive(azurerm_user_assigned_identity.api.client_id)
      }

      env {
        name  = "Authentication__Authority"
        value = "${trimsuffix(var.external_id_authority, "/")}/${var.external_id_tenant_id}/v2.0"
      }

      env {
        name  = "Authentication__Audience"
        value = sensitive(azuread_application.api.client_id)
      }

      env {
        name  = "Cors__AllowedOrigins__0"
        value = local.web_origin
      }

      env {
        name  = "Cors__AllowedOrigins__1"
        value = "http://localhost:5173"
      }

      env {
        name  = "DataProtection__BlobUri"
        value = "${azurerm_storage_account.app.primary_blob_endpoint}${azurerm_storage_container.data_protection.name}/keys.xml"
      }

      env {
        name  = "DataProtection__KeyIdentifier"
        value = "${azurerm_key_vault.app.vault_uri}keys/${azapi_resource.data_protection_key.name}"
      }

      env {
        name  = "DataProtection__ClientId"
        value = sensitive(azurerm_user_assigned_identity.api.client_id)
      }

      env {
        name  = "Media__ContainerUri"
        value = local.media_container_uri
      }

      env {
        name  = "Media__ClientId"
        value = sensitive(azurerm_user_assigned_identity.api.client_id)
      }
    }

    http_scale_rule {
      name                = "http"
      concurrent_requests = "10"
    }

    custom_scale_rule {
      name             = "integration-events"
      custom_rule_type = "azure-servicebus"
      identity_id      = azurerm_user_assigned_identity.api.id
      metadata = {
        namespace = azurerm_servicebus_namespace.promptcards.name
        queueName = azurerm_servicebus_queue.integration_events.name
      }
    }
  }

  lifecycle {
    ignore_changes = [template[0].container[0].image]
  }

  depends_on = [
    azurerm_role_assignment.api_integration_events,
    azurerm_role_assignment.api_data_protection_blobs,
    azurerm_role_assignment.api_data_protection_key,
    azurerm_role_assignment.api_media_blobs,
    azurerm_role_assignment.api_blob_delegator,
  ]
}

# Deletes unused media (PA-231), Trash and old audit entries (PA-237). The schedule is UTC.
resource "azurerm_container_app_job" "nightly" {
  name                         = "caj-promptcards-nightly"
  resource_group_name          = data.azurerm_resource_group.app.name
  location                     = local.container_apps_location
  container_app_environment_id = var.container_apps_environment_id
  workload_profile_name        = "Consumption"
  replica_timeout_in_seconds   = 1800
  replica_retry_limit          = 1

  schedule_trigger_config {
    cron_expression = "0 2 * * *"
  }

  identity {
    type         = "UserAssigned"
    identity_ids = [azurerm_user_assigned_identity.jobs.id]
  }

  template {
    container {
      name   = "jobs"
      image  = "ghcr.io/lukaszkot/promptcards-jobs:latest"
      args   = ["nightly"]
      cpu    = 0.25
      memory = "0.5Gi"

      env {
        name  = "ConnectionStrings__PromptCards"
        value = "${local.sql_connection_string};User Id=${azurerm_user_assigned_identity.jobs.client_id}"
      }

      env {
        name  = "Media__ContainerUri"
        value = local.media_container_uri
      }

      env {
        name  = "Media__ClientId"
        value = sensitive(azurerm_user_assigned_identity.jobs.client_id)
      }
    }
  }

  lifecycle {
    ignore_changes = [template[0].container[0].image]
  }

  depends_on = [azurerm_role_assignment.jobs_media_blobs]
}

# Runs EF Core migrations. CI starts it before each API rollout (PA-218).
resource "azurerm_container_app_job" "migrate" {
  name                         = "caj-promptcards-migrate"
  resource_group_name          = data.azurerm_resource_group.app.name
  location                     = local.container_apps_location
  container_app_environment_id = var.container_apps_environment_id
  workload_profile_name        = "Consumption"
  replica_timeout_in_seconds   = 1800
  replica_retry_limit          = 0

  manual_trigger_config {}

  identity {
    type         = "UserAssigned"
    identity_ids = [azurerm_user_assigned_identity.jobs.id]
  }

  template {
    container {
      name   = "jobs"
      image  = "ghcr.io/lukaszkot/promptcards-jobs:latest"
      args   = ["migrate"]
      cpu    = 0.25
      memory = "0.5Gi"

      env {
        name  = "ConnectionStrings__PromptCards"
        value = "${local.sql_connection_string};User Id=${azurerm_user_assigned_identity.jobs.client_id}"
      }
    }
  }

  lifecycle {
    ignore_changes = [template[0].container[0].image]
  }
}
