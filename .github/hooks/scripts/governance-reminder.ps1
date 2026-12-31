# Prepends a governance-doc reminder to every model-facing prompt.
# Reads the userPromptTransformed JSON payload from stdin and writes
# { "modifiedTransformedPrompt": "<reminder>\r\n\r\n<original transformed prompt>" } to stdout.

$payload = $input | Out-String

$reminder = "Before you respond, confirm you have read and are following the governing documents for this repository. AGENTS.md and .github/copilot-instructions.md load automatically; as the task requires, also read: GLOSSARY.md (use its vocabulary), docs/Documentation-Manifest.md (the authority register), docs/ADR/ (each by its status), the related <Component>-Design.md and <Component>-Protocol.md, the agent skills under docs/agents/, and the instruction files under .github/instructions/. Do not create or edit these files. If the task conflicts with any of them, stop and report the conflict to the user. Read any you have not read before acting.`r`n`r`n Respond in chat with 'Reminder Acknowledged' confirming that you have read and understood the governing documents."

$object = $payload | ConvertFrom-Json
$original = $object.transformedPrompt
$modified = $reminder + $original

@{ modifiedTransformedPrompt = $modified } | ConvertTo-Json -Compress
