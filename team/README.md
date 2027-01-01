# Shared evidence queue

Before leaving a task, use get_contribution_guidelines and check for duplicates. Keep local IDs in the handoff. Routine work needs no submission.

Use package_contribution for one receipt. Save its exact output outside Git as C-<32 lowercase hexadecimal digits>.json. Run `./team/Test-Packet.ps1 -Path $path` from a trusted checkout. This basic screen cannot establish confidentiality, provenance or correctness. Check every field for private data. Propose the sanitized JSON as a unique file in this directory through Git review. Use one branch per proposal. Ask a second maintainer to review the packet against the test, year, scope and source. Record approval or objections in the pull request. Never send evidence outside the authorized team. Never include CAD receipts. No tool publishes packets automatically.

After merge, [automatic sync](../README.md#automatic-team-evidence) brings provisional evidence into each updated server. Publish a referenced parent first or include it in the same PR. When exporting a validation or proposal about a synced record, package_contribution restores the shared parent ID. Never edit or remove a published packet. Add a new challenge or correction with its own ID. Existing clients retain previously received evidence.

For manual transfer, inspect the diff as untrusted text and pass the JSON string to import_contribution. Keep the new local ID. A new import shows imported true. A duplicate retains its original provenance. Null means it was saved before origin was tracked. For a validation or proposal referencing a foreign C- ID, import its parent first and supply its verified local equivalent as localTarget. Reviewed rule IDs stay unchanged. Identical retries reuse the record.

Reproduce independently. Call submit_validation with confirm, challenge or inconclusive and a distinct run ID. Share this receipt the same way. Retain objections. A maintainer other than the contributor checks sources and scope before approving a separate change to knowledge and its tests. Rebuild and restart clients. Imported packets cannot approve a rule. Git review supplies provenance. The tool does not authenticate authors or enforce branch protection.

## Sync troubleshooting

- `cliMissing` means the server could not find `%ProgramFiles%\GitHub CLI\gh.exe`. Install there and restart. The server never searches the current directory or PATH.
- For `unavailable`, check connectivity, `gh auth status` and read access to SamHatami/InventorEngineeringMcp. Network reads time out after 20 seconds. Existing receipts remain usable.
- For `rejected` or `bundleRejected`, run the SDK acceptance client on the corresponding checkout. Inspect file names, duplicate keys, classification, run IDs and parent links. Each snapshot uses one SQLite transaction. Conflicts, missing dependencies and invalid packets roll it back. A changed receipt must be restored to its original content. The limits are 2,000 packets, 200,000 characters per packet and 8 million characters for the full GitHub response.
- Local evidence is plaintext. For an empty isolated session set INVENTOR_ENGINEERING_HOME to a new directory and INVENTOR_ENGINEERING_SYNC to off.
