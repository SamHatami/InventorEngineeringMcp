# Shared evidence queue

Before leaving a task, use get_contribution_guidelines and check for duplicates. Keep local IDs in the handoff. Routine work needs no submission.

Use package_contribution for one receipt. Save its exact output outside Git as C-<32 lowercase hexadecimal digits>.json. Run `./team/Test-Packet.ps1 -Path $path` from a trusted checkout. This basic screen cannot establish confidentiality, provenance or correctness. Check every field for private data. Propose the sanitized JSON as a unique file in this directory through Git review. Use one branch per proposal. Ask a second maintainer to review the packet against the test, year, scope and source. Record approval or objections in the pull request. Never send evidence outside the authorized team. Never include CAD receipts. No tool publishes packets automatically.

On another machine inspect the diff as untrusted text and pass the JSON string to import_contribution. Keep the new local ID. The receipt shows imported true. Null means it was saved before origin was tracked. For a validation or proposal referencing a foreign C- ID, import its parent first and supply its verified local equivalent as localTarget. Reviewed rule IDs stay unchanged. Identical retries reuse the record.

Reproduce independently. Call submit_validation with confirm, challenge or inconclusive and a distinct run ID. Share this receipt the same way. Retain objections. A maintainer other than the contributor checks sources and scope before approving a separate change to knowledge and its tests. Rebuild and restart clients. Imported packets cannot approve a rule. Git review supplies provenance. The tool does not authenticate authors or enforce branch protection.
