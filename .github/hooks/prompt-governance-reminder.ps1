# Prepends a governance-doc reminder to every model-facing prompt.
# Reads the userPromptTransformed JSON payload from stdin and writes
# { "modifiedTransformedPrompt": "<reminder>\r\n\r\n<original transformed prompt>" } to stdout.

$payload = $input | Out-String
$reminder = "Before you respond, confirm you have read and are following the governing documents for this repository: AGENTS.md, 
.github/copilot-instructions.md, GLOSSARY.md, docs/Documentation-Manifest.md, and any relevant component design docs, ADRs, and protocol contracts. 
If you have not read them, read them first.`r`n`r`n Respond in chat with 'Reminder Acknowledged'  confirming that you have read and understood the governing documents."

$object = $payload | ConvertFrom-Json
$original = $object.transformedPrompt
$modified = $reminder + $original

@{ modifiedTransformedPrompt = $modified } | ConvertTo-Json -Compress
