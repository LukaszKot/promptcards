variable "resource_group_name" {
  description = "The app's resource group, created by platform's bootstrap. Set from the AZURE_RESOURCE_GROUP GitHub Actions variable."
  type        = string
}

variable "container_apps_environment_id" {
  description = "The shared Container Apps environment's resource ID, from platform's container_apps_environment_id output. Set from the CONTAINER_APPS_ENVIRONMENT_ID GitHub Actions secret."
  type        = string
}

variable "log_analytics_workspace_id" {
  description = "The shared Log Analytics workspace's resource ID, from platform's log_analytics_workspace_id output. Set from the LOG_ANALYTICS_WORKSPACE_ID GitHub Actions secret."
  type        = string
  sensitive   = true

  validation {
    condition     = length(var.log_analytics_workspace_id) > 0
    error_message = "Set the LOG_ANALYTICS_WORKSPACE_ID GitHub Actions secret."
  }
}

variable "sql_server_fqdn" {
  description = "The shared SQL server's FQDN, from platform's sql_server_fqdn output. Set from the SQL_SERVER_FQDN GitHub Actions secret."
  type        = string
  sensitive   = true

  validation {
    condition     = length(var.sql_server_fqdn) > 0
    error_message = "Set the SQL_SERVER_FQDN GitHub Actions secret."
  }
}

variable "sql_database_name" {
  description = "PromptCards' database on the shared server, from platform's promptcards_database_name output. Set from the SQL_DATABASE_NAME GitHub Actions variable."
  type        = string

  validation {
    condition     = length(var.sql_database_name) > 0
    error_message = "Set the SQL_DATABASE_NAME GitHub Actions variable."
  }
}

variable "external_id_tenant_id" {
  description = "The shared External ID tenant's ID, from platform's external_id_tenant_id output. Set from the EXTERNAL_ID_TENANT_ID GitHub Actions secret."
  type        = string
  sensitive   = true

  validation {
    condition     = length(var.external_id_tenant_id) > 0
    error_message = "Set the EXTERNAL_ID_TENANT_ID GitHub Actions secret."
  }
}

variable "external_id_authority" {
  description = "The External ID authority, https://<tenant name>.ciamlogin.com/, from platform's external_id_authority output. Set from the EXTERNAL_ID_AUTHORITY GitHub Actions secret."
  type        = string
  sensitive   = true

  validation {
    condition     = length(var.external_id_authority) > 0
    error_message = "Set the EXTERNAL_ID_AUTHORITY GitHub Actions secret."
  }
}

variable "external_id_ci_client_id" {
  description = "Client ID of promptcards-github-actions-identity in the External ID tenant, which the azuread and msgraph providers sign in as. Set from the EXTERNAL_ID_CI_CLIENT_ID GitHub Actions secret."
  type        = string
  sensitive   = true

  validation {
    condition     = length(var.external_id_ci_client_id) > 0
    error_message = "Set the EXTERNAL_ID_CI_CLIENT_ID GitHub Actions secret."
  }
}

variable "apple_identity_provider_id" {
  description = "ID of the tenant's Apple identity provider, configured by hand (PA-175). Set from the EXTERNAL_ID_APPLE_PROVIDER_ID GitHub Actions secret."
  type        = string
  sensitive   = true

  validation {
    condition     = length(var.apple_identity_provider_id) > 0
    error_message = "Set the EXTERNAL_ID_APPLE_PROVIDER_ID GitHub Actions secret."
  }
}

variable "azure_tenant_id" {
  description = "The Entra tenant's ID, which the key vault authenticates against. Set from the AZURE_TENANT_ID GitHub Actions secret."
  type        = string
  sensitive   = true

  validation {
    condition     = length(var.azure_tenant_id) > 0
    error_message = "Set the AZURE_TENANT_ID GitHub Actions secret."
  }
}
