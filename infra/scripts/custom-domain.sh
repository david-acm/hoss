#!/usr/bin/env bash
# The web app's custom domain (prod: playhoss.app) and its free Azure-managed certificate (docs/deploy.md#custom-domain).
#
# Usage:
#   custom-domain.sh certificate <resource-group> <environment> <hostname>
#       Prints the id of the environment's issued managed certificate for <hostname>, or nothing. The deploy passes it
#       to the Bicep (CUSTOM_DOMAIN_CERTIFICATE_ID), which then declares the domain bound to it, so a Bicep deploy
#       never unbinds it.
#   custom-domain.sh bind <resource-group> <app> <environment> <hostname>
#       After the Bicep: when <hostname> is not bound yet (the Bicep added it with bindingType Disabled because no
#       certificate existed), asks Azure for a managed certificate (HTTP validation, which an apex domain needs) and
#       binds it. Waits while Azure validates and issues it (minutes). The next deploy's Bicep then holds the binding.
#
# An empty <hostname> (dev) does nothing. DNS comes first, at the registrar: an A record on the domain to the
# environment's static IP and a TXT record asuid.<hostname> with its custom domain verification ID.
# Tested by tests/scripts/custom-domain.test.sh (fake az).
set -euo pipefail

usage() {
  echo "usage: custom-domain.sh certificate <resource-group> <environment> <hostname>" >&2
  echo "       custom-domain.sh bind <resource-group> <app> <environment> <hostname>" >&2
  exit 2
}

# certificate_id <group> <environment> <hostname>: the issued managed certificate's id, or nothing.
certificate_id() {
  az containerapp env certificate list -g "$1" -n "$2" --managed-certificates-only \
    --query "[?properties.subjectName=='$3' && properties.provisioningState=='Succeeded'].id | [0]" \
    -o tsv 2>/dev/null || true
}

[ $# -ge 1 ] || usage
case "$1" in
  certificate)
    [ $# -eq 4 ] || usage
    [ -n "$4" ] || exit 0
    certificate_id "$2" "$3" "$4"
    ;;
  bind)
    [ $# -eq 5 ] || usage
    group="$2"; app="$3"; env="$4"; host="$5"
    if [ -z "$host" ]; then
      echo "No custom domain for this target: nothing to bind."
      exit 0
    fi
    binding=$(az containerapp show -g "$group" -n "$app" \
      --query "properties.configuration.ingress.customDomains[?name=='$host'].bindingType | [0]" -o tsv)
    if [ "$binding" = SniEnabled ]; then
      echo "$host is already bound to its certificate: nothing to do."
      exit 0
    fi
    echo "Issuing a managed certificate for $host and binding it (Azure validates over HTTP; this takes a few minutes)."
    if ! az containerapp hostname bind -g "$group" -n "$app" --hostname "$host" --environment "$env" \
         --validation-method HTTP -o none; then
      echo "::error::Could not issue or bind the certificate for $host. Check at the registrar that $host has an A record" \
        "to the environment's static IP and that asuid.$host has a TXT record with its custom domain verification ID" \
        "(az containerapp env show -g $group -n $env --query 'properties.[staticIp, customDomainConfiguration.customDomainVerificationId]')." >&2
      exit 1
    fi
    echo "Bound: https://$host"
    ;;
  *) usage ;;
esac
