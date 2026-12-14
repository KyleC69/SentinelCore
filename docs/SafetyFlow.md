Fair. Let me strip everything else away and focus only on an input guardrail system.

                    USER INPUT
                         │
                         ▼
                INPUT GUARDRAIL PIPELINE
                         │
     ┌───────────────────┼───────────────────┐
     │                   │                   │
     ▼                   ▼                   ▼

  NORMALIZE          CLASSIFY          DETECT
  ---------          --------          ------
  Trim               Text             Secrets
  Unicode            File             PII
  Encoding           Image            Prompt Injection
  Newlines           URL              Malicious Content
  Whitespace         Structured Data  Restricted Content

     │                   │                   │
     └───────────────────┼───────────────────┘
                         ▼

                  BUILD SIGNALS
                  -------------
                  SecretFound
                  PIIFound
                  InjectionScore
                  ContentType
                  MalwareScore
                  RiskScore

                         │
                         ▼

                   RULE ENGINE
                  -----------
                  IF SecretFound
                     THEN Block

                  IF InjectionScore > 80
                     THEN Block

                  IF InjectionScore > 40
                     THEN Warn

                  IF InputLength > Limit
                     THEN Reject

                         │
                         ▼

                 POLICY DECISION
                 ---------------
                 Allow
                 Allow+Audit
                 Warn
                 Redact
                 Reject

                         │
                         ▼

                      WORKFLOW


The important distinction is:

Regex
Pattern Match
ML Detection
Heuristics


are detectors.

They create facts:

SecretFound = true
InjectionScore = 63


Then the rules engine evaluates those facts:

IF SecretFound
THEN Reject


And the policy determines what rules exist:

Secret Handling Policy
Prompt Injection Policy
PII Policy


So the hierarchy is:

Input
  ↓
Detectors
  ↓
Facts/Signals
  ↓
Rules Engine
  ↓
Policy Decision
  ↓
Workflow


For Sentinel Core I'd expect detectors such as:

RegexSecretDetector
RegexPIIDetector
PromptInjectionDetector
ContentClassifier
InputSizeDetector
EncodingValidator


Then a simple rules engine:

IF SecretFound
    Reject

IF PIIFound
    Redact

IF InjectionScore > 80
    Reject

IF InjectionScore > 40
    Flag

IF InputSize > Max
    Reject


That's the cleanest architecture for an input guardrail because each piece has exactly one responsibility:

Detector = Find things
Rule     = Evaluate things
Policy   = Decide outcome