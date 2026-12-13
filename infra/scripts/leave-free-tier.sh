#!/usr/bin/env bash
# Takes the target's database off the Azure SQL free offer before a deploy moves it to another tier.
#
# Usage: leave-free-tier.sh <resource-group> <target-database-sku>
#
# Microsoft Learn: leaving the free offer and changing the service tier are two separate updates, the
# first finished before the second is sent (https://learn.microsoft.com/azure/azure-sql/database/free-tier-upgrade-to-hyperscale).
# So when the Bicep is about to set a SKU other than FreeServerless and the database still has its free
# limit on, this turns it off (`az sql db update --use-free-limit false`, which waits) and checks it took.
# The database stays General Purpose serverless, in place with its data, until the Bicep deploy right
# after it scales it. Leaving the free offer is permanent for that database.
#
# Does nothing when the target stays on FreeServerless (dev), on a first deploy (no group or database yet),
# or once the free limit is already off (every later prod deploy).
set -euo pipefail

if [ $# -ne 2 ]; then
  echo "usage: leave-free-tier.sh <resource-group> <target-database-sku>" >&2
  exit 2
fi
group="$1"
sku="$2"
# Same name as in infra/modules/workload.bicep.
database=sqldb-hoss

if [ "$sku" = FreeServerless ]; then
  echo "Target database SKU is FreeServerless: nothing to change."
  exit 0
fi
if [ "$(az group exists --name "$group")" != true ]; then
  echo "No resource group $group yet: nothing to change."
  exit 0
fi
server=$(az sql server list -g "$group" --query '[0].name' -o tsv)
free=""
if [ -n "$server" ]; then
  free=$(az sql db show -g "$group" -s "$server" -n "$database" --query useFreeLimit -o tsv 2>/dev/null || true)
fi
if [ "$free" != true ]; then
  echo "$database is not on the free offer: nothing to change."
  exit 0
fi

echo "$database on $server is on the free offer; turning its free limit off before the deploy moves it to $sku."
az sql db update -g "$group" -s "$server" -n "$database" --use-free-limit false -o none
free=$(az sql db show -g "$group" -s "$server" -n "$database" --query useFreeLimit -o tsv)
if [ "$free" = true ]; then
  echo "::error::$database is still on the free offer after the update; not changing its tier." >&2
  exit 1
fi
echo "$database left the free offer (General Purpose serverless, paid, until the deploy scales it to $sku)."
