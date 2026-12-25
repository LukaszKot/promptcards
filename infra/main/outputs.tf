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
