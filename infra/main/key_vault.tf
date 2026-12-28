data "azurerm_client_config" "current" {}

locals {
  name_suffix = random_string.service_bus_suffix.result
}

resource "azurerm_key_vault" "app" {
  name                       = "kv-promptcards-${local.name_suffix}"
  resource_group_name        = data.azurerm_resource_group.app.name
  location                   = data.azurerm_resource_group.app.location
  tenant_id                  = data.azurerm_client_config.current.tenant_id
  sku_name                   = "standard"
  rbac_authorization_enabled = true
  soft_delete_retention_days = 7
  purge_protection_enabled   = true

  lifecycle {
    prevent_destroy = true
  }
}

resource "azapi_resource" "data_protection_key" {
  type      = "Microsoft.KeyVault/vaults/keys@2024-11-01"
  name      = "data-protection"
  parent_id = azurerm_key_vault.app.id

  body = {
    properties = {
      kty     = "RSA"
      keySize = 2048
      keyOps  = ["wrapKey", "unwrapKey"]
    }
  }

  lifecycle {
    prevent_destroy = true
  }
}

resource "azurerm_role_assignment" "api_key_vault_secrets" {
  scope                = azurerm_key_vault.app.id
  role_definition_name = "Key Vault Secrets User"
  principal_id         = sensitive(azurerm_user_assigned_identity.api.principal_id)
  principal_type       = "ServicePrincipal"
}

resource "azurerm_role_assignment" "jobs_key_vault_secrets" {
  scope                = azurerm_key_vault.app.id
  role_definition_name = "Key Vault Secrets User"
  principal_id         = sensitive(azurerm_user_assigned_identity.jobs.principal_id)
  principal_type       = "ServicePrincipal"
}

resource "azurerm_role_assignment" "api_data_protection_key" {
  scope                = azapi_resource.data_protection_key.id
  role_definition_name = "Key Vault Crypto Service Encryption User"
  principal_id         = sensitive(azurerm_user_assigned_identity.api.principal_id)
  principal_type       = "ServicePrincipal"
}
