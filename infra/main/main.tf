# Created by platform's bootstrap (platform ADR-0007), not here. Reading it
# proves the CI identity and the backend work before any resources exist.
data "azurerm_resource_group" "app" {
  name = var.resource_group_name
}
