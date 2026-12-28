locals {
  api_scope_id = "10f2fb5c-9438-409f-a23d-7303b62a699a"

  web_origin = "https://${azurerm_static_web_app.web.default_host_name}"
  owners     = [data.azuread_client_config.ci.object_id]
}

data "azuread_client_config" "ci" {}

data "azuread_application_published_app_ids" "well_known" {}

data "azuread_service_principal" "graph" {
  client_id = data.azuread_application_published_app_ids.well_known.result["MicrosoftGraph"]
}

resource "azuread_application" "api" {
  display_name     = "promptcards-api"
  sign_in_audience = "AzureADMyOrg"
  owners           = local.owners

  api {
    requested_access_token_version = 2

    oauth2_permission_scope {
      id                         = local.api_scope_id
      value                      = "access_as_user"
      type                       = "User"
      enabled                    = true
      admin_consent_display_name = "Use PromptCards"
      admin_consent_description  = "Lets the app call the PromptCards API as the signed-in user."
      user_consent_display_name  = "Use PromptCards"
      user_consent_description   = "Lets the app call the PromptCards API as you."
    }
  }

  lifecycle {
    prevent_destroy = true
    ignore_changes  = [identifier_uris]
  }
}

resource "azuread_application_identifier_uri" "api" {
  application_id = azuread_application.api.id
  identifier_uri = "api://${azuread_application.api.client_id}"
}

resource "azuread_application" "web" {
  display_name     = "promptcards-web"
  sign_in_audience = "AzureADMyOrg"
  owners           = local.owners

  api {
    requested_access_token_version = 2
  }

  single_page_application {
    redirect_uris = ["${local.web_origin}/", "http://localhost:5173/"]
  }

  required_resource_access {
    resource_app_id = data.azuread_service_principal.graph.client_id

    resource_access {
      id   = data.azuread_service_principal.graph.oauth2_permission_scope_ids["openid"]
      type = "Scope"
    }

    resource_access {
      id   = data.azuread_service_principal.graph.oauth2_permission_scope_ids["offline_access"]
      type = "Scope"
    }
  }

  required_resource_access {
    resource_app_id = azuread_application.api.client_id

    resource_access {
      id   = local.api_scope_id
      type = "Scope"
    }
  }

  lifecycle {
    prevent_destroy = true
  }
}

resource "azuread_application" "ios" {
  display_name     = "promptcards-ios"
  sign_in_audience = "AzureADMyOrg"
  owners           = local.owners

  api {
    requested_access_token_version = 2
  }

  public_client {
    redirect_uris = ["msauth.com.lukaszkot.promptcards://auth"]
  }

  required_resource_access {
    resource_app_id = data.azuread_service_principal.graph.client_id

    resource_access {
      id   = data.azuread_service_principal.graph.oauth2_permission_scope_ids["openid"]
      type = "Scope"
    }

    resource_access {
      id   = data.azuread_service_principal.graph.oauth2_permission_scope_ids["offline_access"]
      type = "Scope"
    }
  }

  required_resource_access {
    resource_app_id = azuread_application.api.client_id

    resource_access {
      id   = local.api_scope_id
      type = "Scope"
    }
  }

  lifecycle {
    prevent_destroy = true
  }
}

resource "azuread_service_principal" "api" {
  client_id = azuread_application.api.client_id
  owners    = local.owners
}

resource "azuread_service_principal" "web" {
  client_id = azuread_application.web.client_id
  owners    = local.owners
}

resource "azuread_service_principal" "ios" {
  client_id = azuread_application.ios.client_id
  owners    = local.owners
}

resource "azuread_application_pre_authorized" "web" {
  application_id       = azuread_application.api.id
  authorized_client_id = azuread_application.web.client_id
  permission_ids       = [local.api_scope_id]
}

resource "azuread_application_pre_authorized" "ios" {
  application_id       = azuread_application.api.id
  authorized_client_id = azuread_application.ios.client_id
  permission_ids       = [local.api_scope_id]
}

resource "msgraph_resource" "web_sign_in_consent" {
  url = "oauth2PermissionGrants"
  body = {
    clientId    = azuread_service_principal.web.object_id
    consentType = "AllPrincipals"
    resourceId  = data.azuread_service_principal.graph.object_id
    scope       = "openid offline_access"
  }
}

resource "msgraph_resource" "ios_sign_in_consent" {
  url = "oauth2PermissionGrants"
  body = {
    clientId    = azuread_service_principal.ios.object_id
    consentType = "AllPrincipals"
    resourceId  = data.azuread_service_principal.graph.object_id
    scope       = "openid offline_access"
  }
}

resource "msgraph_resource" "user_flow" {
  url = "identity/authenticationEventsFlows"
  body = {
    "@odata.type" = "#microsoft.graph.externalUsersSelfServiceSignUpEventsFlow"
    displayName   = "promptcards"
    conditions = {
      applications = {
        includeApplications = [
          { appId = azuread_application.web.client_id },
          { appId = azuread_application.ios.client_id },
        ]
      }
    }
    onInteractiveAuthFlowStart = {
      "@odata.type"   = "#microsoft.graph.onInteractiveAuthFlowStartExternalUsersSelfServiceSignUp"
      isSignUpAllowed = false
    }
    onAuthenticationMethodLoadStart = {
      "@odata.type" = "#microsoft.graph.onAuthenticationMethodLoadStartExternalUsersSelfServiceSignUp"
      identityProviders = [
        { id = "EmailPassword-OAUTH" },
        { id = var.apple_identity_provider_id },
      ]
    }
  }

  depends_on = [
    azuread_service_principal.web,
    azuread_service_principal.ios,
  ]

  lifecycle {
    prevent_destroy = true
  }
}
