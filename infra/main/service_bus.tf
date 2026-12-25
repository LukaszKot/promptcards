resource "random_string" "service_bus_suffix" {
  length  = 6
  upper   = false
  special = false
}

resource "azurerm_servicebus_namespace" "promptcards" {
  name                = "sb-promptcards-${random_string.service_bus_suffix.result}"
  resource_group_name = data.azurerm_resource_group.app.name
  location            = data.azurerm_resource_group.app.location
  sku                 = "Basic"
  local_auth_enabled  = false
  minimum_tls_version = "1.2"
}

resource "azurerm_servicebus_queue" "integration_events" {
  name         = "integration-events"
  namespace_id = azurerm_servicebus_namespace.promptcards.id
}

resource "azurerm_role_assignment" "api_integration_events" {
  for_each = toset([
    "Azure Service Bus Data Sender",
    "Azure Service Bus Data Receiver",
    "Azure Service Bus Data Owner",
  ])

  scope                = azurerm_servicebus_queue.integration_events.id
  role_definition_name = each.value
  principal_id         = sensitive(azurerm_user_assigned_identity.api.principal_id)
  principal_type       = "ServicePrincipal"
}
