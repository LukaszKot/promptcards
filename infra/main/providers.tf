terraform {
  required_version = ">= 1.7.0"

  required_providers {
    azurerm = {
      source  = "hashicorp/azurerm"
      version = ">= 4.2.0, < 5.0.0"
    }
    random = {
      source  = "hashicorp/random"
      version = "~> 3.6"
    }
  }

  # Partial config on purpose. The state account and container come from
  # platform's bootstrap (platform ADR-0007) and are passed with
  # `-backend-config` at `terraform init` in CI
  # (.github/workflows/terraform.yml). See infra/README.md.
  backend "azurerm" {}
}

# The subscription comes from ARM_SUBSCRIPTION_ID, set in CI.
provider "azurerm" {
  features {}
}
