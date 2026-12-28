resource "azurerm_application_insights" "app" {
  name                         = "appi-promptcards"
  resource_group_name          = data.azurerm_resource_group.app.name
  location                     = data.azurerm_resource_group.app.location
  workspace_id                 = var.log_analytics_workspace_id
  application_type             = "web"
  retention_in_days            = 30
  local_authentication_enabled = false
}
