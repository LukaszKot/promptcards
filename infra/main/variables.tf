variable "resource_group_name" {
  description = "The app's resource group, created by platform's bootstrap. Set from the AZURE_RESOURCE_GROUP GitHub Actions variable."
  type        = string
}
