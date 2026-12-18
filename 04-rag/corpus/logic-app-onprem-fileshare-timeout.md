---
id: logic-app-onprem-fileshare-timeout
title: Logic App cannot reach on-premises file share
status: current
version: 1
owner: integration-platform-team
updated: 2026-09-08
url: https://runbooks.example.internal/logic-app-onprem-fileshare-timeout
---

# Logic App cannot reach on-premises file share

## Symptom

A Logic App (Standard) workflow that reads or writes files on an on-premises SMB file share fails with a timeout or with "network path not found".

## What to check first

1. Confirm the Logic App has **VNet integration** enabled and is connected to the integration subnet.
2. From the Kudu console of the Logic App, run `tcpping <fileserver>:445`. If it fails, the problem is network, not the workflow.
3. Check that the DNS name of the file server resolves from the VNet. Private DNS zones and custom DNS servers are a common cause.
4. Check the VPN or ExpressRoute connection to the on-premises network.

## Resolution

- **Port 445 blocked:** ask the network team to allow SMB from the integration subnet to the file server.
- **DNS does not resolve:** add the on-premises DNS server as a custom DNS server on the VNet, or add a conditional forwarder.
- **Credentials rejected:** rotate the service account password and update the connection settings in Key Vault.

## Escalation

Network changes go through the network team's change process. Raise the request with the subnet range and the file server's IP address.
