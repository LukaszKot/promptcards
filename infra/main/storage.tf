resource "azurerm_storage_account" "app" {
  name                            = "stpromptcards${local.name_suffix}"
  resource_group_name             = data.azurerm_resource_group.app.name
  location                        = data.azurerm_resource_group.app.location
  account_kind                    = "StorageV2"
  account_tier                    = "Standard"
  account_replication_type        = "LRS"
  min_tls_version                 = "TLS1_2"
  https_traffic_only_enabled      = true
  allow_nested_items_to_be_public = false
  shared_access_key_enabled       = false
  default_to_oauth_authentication = true
  local_user_enabled              = false

  blob_properties {
    cors_rule {
      allowed_methods    = ["GET"]
      allowed_origins    = ["*"]
      allowed_headers    = ["*"]
      exposed_headers    = ["Content-Length"]
      max_age_in_seconds = 3600
    }

    delete_retention_policy {
      days = 7
    }

    container_delete_retention_policy {
      days = 7
    }
  }

  lifecycle {
    prevent_destroy = true
  }
}

resource "azurerm_storage_container" "media" {
  name                  = "media"
  storage_account_id    = azurerm_storage_account.app.id
  container_access_type = "private"
}

resource "azurerm_storage_container" "data_protection" {
  name                  = "data-protection"
  storage_account_id    = azurerm_storage_account.app.id
  container_access_type = "private"
}

resource "azurerm_role_assignment" "api_media_blobs" {
  scope                = azurerm_storage_container.media.id
  role_definition_name = "Storage Blob Data Contributor"
  principal_id         = sensitive(azurerm_user_assigned_identity.api.principal_id)
  principal_type       = "ServicePrincipal"
}

resource "azurerm_role_assignment" "jobs_media_blobs" {
  scope                = azurerm_storage_container.media.id
  role_definition_name = "Storage Blob Data Contributor"
  principal_id         = sensitive(azurerm_user_assigned_identity.jobs.principal_id)
  principal_type       = "ServicePrincipal"
}

resource "azurerm_role_assignment" "api_data_protection_blobs" {
  scope                = azurerm_storage_container.data_protection.id
  role_definition_name = "Storage Blob Data Contributor"
  principal_id         = sensitive(azurerm_user_assigned_identity.api.principal_id)
  principal_type       = "ServicePrincipal"
}

resource "azurerm_role_assignment" "api_blob_delegator" {
  scope                = azurerm_storage_account.app.id
  role_definition_name = "Storage Blob Delegator"
  principal_id         = sensitive(azurerm_user_assigned_identity.api.principal_id)
  principal_type       = "ServicePrincipal"
}
