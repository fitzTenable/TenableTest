# Translation QA Report

## btn_save — PASS (after retry)
- Source: `Save changes`
- First attempt: `Enregistrer les modifications` (rejected)
  - Reason: Code check failed: Translation is 29 characters; the limit is 20.
- Retry: `Enregistrer` (approved)
  - Reason: "Enregistrer" is the standard, natural French UI label for saving, and omitting "les modifications" is a normal shortening given the 20-character limit, with the meaning preserved.

## err_invalid_email — PASS (first attempt)
- Source: `Please enter a valid email address containing an {domain} placeholder.`
- First attempt: `Veuillez saisir une adresse e-mail valide contenant un espace réservé {domain}.` (approved)
  - Reason: The translation conveys the full meaning of the source and reads naturally, using the standard French UI terms "adresse e-mail valide" and "espace réservé" for "placeholder".

## msg_welcome — PASS (first attempt)
- Source: `Welcome back, {user_name}!`
- First attempt: `Bon retour parmi nous, {user_name} !` (approved)
  - Reason: "Bon retour parmi nous" is a natural, idiomatic French equivalent of "Welcome back" that keeps the same welcoming meaning, and the space before the exclamation mark follows French typographic conventions.

## btn_cancel — PASS (first attempt)
- Source: `Cancel`
- First attempt: `Annuler` (approved)
  - Reason: "Annuler" is the standard, natural French UI label for "Cancel" and conveys exactly the same meaning.

## btn_OK — PASS (first attempt)
- Source: `OK - remove`
- First attempt: `OK - supprimer` (approved)
  - Reason: "Supprimer" accurately conveys "remove" and "OK" is standard in French UI, so the label keeps the source meaning and reads naturally to a native speaker.

## Token usage and cost
- claude-sonnet-5-6: 6 calls, 463 input tokens, 88 output tokens, $0.0018
- claude-opus-5-6: 5 calls, 1102 input tokens, 448 output tokens, $0.0134
- Total: $0.0152