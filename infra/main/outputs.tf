output "resource_group_location" {
  value = data.azurerm_resource_group.app.location
}

output "api_fqdn" {
  description = "The API's public ingress FQDN."
  value       = azurerm_container_app.api.ingress[0].fqdn
}

# Identifiers, so sensitive: apply logs are public. PA-259 reads the client
# IDs to create the database users; see infra/README.md.
output "api_identity_client_id" {
  value     = azurerm_user_assigned_identity.api.client_id
  sensitive = true
}

output "api_identity_principal_id" {
  value     = azurerm_user_assigned_identity.api.principal_id
  sensitive = true
}

output "jobs_identity_client_id" {
  value     = azurerm_user_assigned_identity.jobs.client_id
  sensitive = true
}

output "jobs_identity_principal_id" {
  value     = azurerm_user_assigned_identity.jobs.principal_id
  sensitive = true
}

output "web_default_hostname" {
  description = "The web app's default hostname on Static Web Apps."
  value       = azurerm_static_web_app.web.default_host_name
}

output "service_bus_namespace" {
  description = "The Service Bus namespace's name."
  value       = azurerm_servicebus_namespace.promptcards.name
}

output "service_bus_queue_name" {
  description = "The queue for module integration events."
  value       = azurerm_servicebus_queue.integration_events.name
}

output "web_client_id" {
  description = "Client ID of promptcards-web, for PA-226."
  value       = azuread_application.web.client_id
  sensitive   = true
}

output "ios_client_id" {
  description = "Client ID of promptcards-ios, for PA-227."
  value       = azuread_application.ios.client_id
  sensitive   = true
}

output "api_scope" {
  description = "The scope the clients request, api://<api client ID>/access_as_user."
  value       = "${azuread_application_identifier_uri.api.identifier_uri}/access_as_user"
  sensitive   = true
}

output "key_vault_name" {
  description = "The Key Vault's name."
  value       = azurerm_key_vault.app.name
}

output "key_vault_uri" {
  description = "The Key Vault's URI."
  value       = azurerm_key_vault.app.vault_uri
}

output "storage_account_name" {
  description = "The storage account for media and the Data Protection key ring."
  value       = azurerm_storage_account.app.name
}

output "application_insights_name" {
  description = "The Application Insights resource's name, for PA-348."
  value       = azurerm_application_insights.app.name
}
