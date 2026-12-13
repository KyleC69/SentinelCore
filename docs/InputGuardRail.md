                    
                    
                    
                    
                    ┌──────────────────────────────────────────────────────────────────────┐
│                      INPUT GUARDRAIL SYSTEM                         │
└──────────────────────────────────────────────────────────────────────┘

INPUT
  │
  ▼

[ NORMALIZATION ]
  • Trim whitespace
  • Unicode normalization
  • Encoding validation
  • Control character removal
  • Content type identification

  │
  ▼

[ DETECTION LAYER ]
  • Secret Detector
      - API Keys
      - JWT Tokens
      - Connection Strings
      - Credentials

  • PII Detector
      - Email Addresses
      - Phone Numbers
      - SSNs
      - Customer Data

  • Prompt Injection Detector
      - Ignore Previous Instructions
      - System Prompt Extraction
      - Role Escalation Attempts
      - Instruction Override Attempts

  • Content Safety Detector
      - Restricted Content
      - Dangerous Requests
      - Malware Indicators

  • Size / Abuse Detector
      - Context Bombs
      - Excessive Length
      - Repetition Loops

  │
  ▼

[ SIGNALS / FACTS ]
  SecretFound = True
  PIIFound = False
  InjectionScore = 82
  ContentRisk = Medium
  InputSize = Large

  │
  ▼

[ RULE ENGINE ]
  IF SecretFound
       -> Reject

  IF InjectionScore > 80
       -> Reject

  IF InjectionScore > 50
       -> Warn

  IF InputSize > PolicyLimit
       -> Reject

  IF PIIFound
       -> Redact

  │
  ▼

[ POLICY DECISION ]
  Allow
  Allow + Audit
  Warn
  Redact
  Reject

  │
  ▼

WORKFLOW




Detector  -> Finds things
Rule      -> Evaluates findings
Policy    -> Decides outcome

Input
  ↓
Detectors
  ↓
Facts / Signals
  ↓
Rules Engine
  ↓
Policy Decision
  ↓
Workflow
                    
                    
                    
                    
                    
                    
                    
                    
                    
                    
                    
                    
                    
                    
                    
                    
                    
                    
                    
                    
                    
                    
                    
                    